import { readFile } from "node:fs/promises";
import { setTimeout as delay } from "node:timers/promises";
import { pathToFileURL } from "node:url";
import {
  assertCandidateEvidence,
  assertProductionEnvironment,
} from "./production-gate.mjs";

const EXPECTED_WORKFLOW_NAME = "Finora CI";
const EXPECTED_WORKFLOW_PATH = ".github/workflows/ci.yml";
const REQUIRED_CI_JOBS = [
  "backend-no-postgres",
  "backend-postgres",
  "frontend",
];
const ACTIVE_DEPLOY_STATUSES = [
  "created",
  "queued",
  "build_in_progress",
  "update_in_progress",
  "pre_deploy_in_progress",
];
const FAILED_DEPLOY_STATUSES = new Set([
  "build_failed",
  "update_failed",
  "pre_deploy_failed",
  "canceled",
  "deactivated",
]);

// Erros de gate usam mensagens controladas para não propagar respostas HTTP ou segredos para os logs.
export class ReleaseGateError extends Error {}

function reject(message) {
  throw new ReleaseGateError(message);
}

function isSha(value) {
  return typeof value === "string" && /^[a-f0-9]{40}$/i.test(value);
}

function normalizeWorkflowPath(value) {
  return typeof value === "string" ? value.split("@", 1)[0] : "";
}

function normalizeRepositoryUrl(value) {
  if (typeof value !== "string") return "";
  return value
    .trim()
    .replace(/^git@github\.com:/i, "")
    .replace(/^https?:\/\/github\.com\//i, "")
    .replace(/\.git$/i, "")
    .replace(/\/$/, "")
    .toLowerCase();
}

// Seleciona somente um run concluído do CI em push para main no próprio repositório.
export function candidateFromEvent(payload, repository) {
  const run = payload?.workflow_run;
  const repositoryName = payload?.repository?.full_name;
  const runId = Number(run?.id);
  const runAttempt = Number(run?.run_attempt);

  if (payload?.action !== "completed")
    reject("O evento workflow_run não está concluído.");
  if (
    !repository ||
    repositoryName?.toLowerCase() !== repository.toLowerCase()
  ) {
    reject("O evento não pertence ao repositório esperado.");
  }
  if (run?.name !== EXPECTED_WORKFLOW_NAME)
    reject("O workflow de origem não é o Finora CI.");
  if (run?.event !== "push" || run?.head_branch !== "main") {
    reject("A origem não é um push concluído em main.");
  }
  if (run?.status !== "completed" || run?.conclusion !== "success") {
    reject("O workflow de origem não concluiu com sucesso.");
  }
  if (
    !Number.isSafeInteger(runId) ||
    runId <= 0 ||
    !Number.isSafeInteger(runAttempt) ||
    runAttempt <= 0
  ) {
    reject("O identificador ou a tentativa do workflow são inválidos.");
  }
  if (!isSha(run?.head_sha))
    reject("O workflow de origem não contém um SHA válido.");
  if (
    run?.head_repository?.full_name &&
    run.head_repository.full_name.toLowerCase() !== repository.toLowerCase()
  ) {
    reject("O SHA de origem não pertence ao repositório esperado.");
  }

  return { runId, runAttempt, sha: run.head_sha, repository };
}

// Confirma pela API que o evento ainda corresponde ao workflow, repositório e tentativa esperados.
export function assertWorkflowRunMatches(candidate, run) {
  const runRepository =
    run?.head_repository?.full_name ?? run?.repository?.full_name;
  if (Number(run?.id) !== candidate.runId)
    reject("A API retornou outro workflow run.");
  if (
    run?.name !== EXPECTED_WORKFLOW_NAME ||
    normalizeWorkflowPath(run?.path) !== EXPECTED_WORKFLOW_PATH
  ) {
    reject("A API retornou um workflow diferente do CI configurado.");
  }
  if (
    run?.event !== "push" ||
    run?.head_branch !== "main" ||
    run?.status !== "completed" ||
    run?.conclusion !== "success"
  ) {
    reject("O workflow run consultado não satisfaz os gates de push/sucesso.");
  }
  if (
    run?.head_sha !== candidate.sha ||
    runRepository?.toLowerCase() !== candidate.repository.toLowerCase()
  ) {
    reject("O SHA ou repositório do workflow run diverge do evento.");
  }
  if (Number(run?.run_attempt) !== candidate.runAttempt)
    reject("A tentativa atual do workflow run diverge do evento.");

  return { ...candidate, runAttempt: Number(run.run_attempt) };
}

// Localiza os três contextos obrigatórios sem confundi-los com jobs auxiliares do workflow.
export function assertRequiredJobs(candidate, jobs) {
  if (!Array.isArray(jobs)) {
    reject("A lista de jobs do CI está ausente ou não é válida.");
  }

  const required = new Map(
    REQUIRED_CI_JOBS.map((name) => [
      name,
      jobs.filter((job) => job?.name === name),
    ]),
  );
  if ([...required.values()].some((matches) => matches.length !== 1)) {
    reject("Os jobs do CI estão ausentes, duplicados ou inesperados.");
  }

  for (const [name, [job]] of required) {
    if (job?.status !== "completed" || job?.conclusion !== "success") {
      reject(`O job obrigatório ${name} não concluiu com sucesso.`);
    }
    if (
      job?.head_sha !== candidate.sha ||
      Number(job?.run_id) !== candidate.runId ||
      Number(job?.run_attempt) !== candidate.runAttempt
    ) {
      reject(
        `O job obrigatório ${job.name} não pertence ao SHA/tentativa validada.`,
      );
    }
  }
}

// Faz chamadas autenticadas sem expor corpo de erro, cabeçalhos ou tokens em logs.
function makeRequest(fetchImpl, token, serviceName) {
  return async (url, { method = "GET", body } = {}) => {
    let response;
    try {
      response = await fetchImpl(url, {
        method,
        headers: {
          Accept: "application/json",
          ...(token ? { Authorization: `Bearer ${token}` } : {}),
          ...(body ? { "Content-Type": "application/json" } : {}),
          ...(serviceName === "GitHub"
            ? { "X-GitHub-Api-Version": "2022-11-28" }
            : {}),
        },
        ...(body ? { body: JSON.stringify(body) } : {}),
      });
    } catch {
      reject(
        `Não foi possível consultar ${serviceName}; nenhum resultado foi confirmado.`,
      );
    }

    let data = null;
    const text = await response.text();
    if (text) {
      try {
        data = JSON.parse(text);
      } catch {
        reject(`A resposta de ${serviceName} não é JSON válido.`);
      }
    }
    if (!response.ok)
      reject(
        `${serviceName} respondeu HTTP ${response.status}; a publicação foi interrompida.`,
      );
    return { status: response.status, data };
  };
}

// Cria clientes mínimos para leitura do CI e para operações explicitamente permitidas no serviço Render.
export function createApiClient({
  fetchImpl = fetch,
  githubToken,
  renderToken,
  githubApiUrl = "https://api.github.com",
  renderApiUrl = "https://api.render.com/v1",
}) {
  const requestGitHub = makeRequest(fetchImpl, githubToken, "GitHub");
  const requestRender = makeRequest(fetchImpl, renderToken, "Render");
  const githubBase = `${githubApiUrl.replace(/\/+$/, "")}/`;
  const renderBase = `${renderApiUrl.replace(/\/+$/, "")}/`;

  function githubUrl(path) {
    return new URL(path.replace(/^\/+/, ""), githubBase).toString();
  }

  function renderUrl(path) {
    return new URL(path.replace(/^\/+/, ""), renderBase).toString();
  }

  function repositoryPath(repository) {
    const [owner, name, ...extra] = repository.split("/");
    if (!owner || !name || extra.length > 0)
      reject("GITHUB_REPOSITORY não tem o formato esperado.");
    return `repos/${encodeURIComponent(owner)}/${encodeURIComponent(name)}`;
  }

  return {
    // Consulta os metadados do run e a lista completa da tentativa mais recente.
    async getWorkflowRun(repository, runId) {
      const path = `${repositoryPath(repository)}/actions/runs/${runId}`;
      return (await requestGitHub(githubUrl(path))).data;
    },
    async listWorkflowRunJobs(repository, runId) {
      const jobs = [];
      const path = `${repositoryPath(repository)}/actions/runs/${runId}/jobs`;
      let totalCount = null;
      for (let page = 1; page <= 20; page += 1) {
        const url = new URL(githubUrl(path));
        url.searchParams.set("filter", "latest");
        url.searchParams.set("per_page", "100");
        url.searchParams.set("page", String(page));
        const response = (await requestGitHub(url.toString())).data;
        if (
          !Array.isArray(response?.jobs) ||
          !Number.isInteger(response?.total_count)
        ) {
          reject(
            "A API não retornou a lista de jobs do CI no formato esperado.",
          );
        }
        totalCount = response.total_count;
        jobs.push(...response.jobs);
        if (jobs.length >= totalCount) return jobs;
        if (response.jobs.length === 0)
          reject(
            "A paginação da lista de jobs terminou antes do total informado.",
          );
      }
      reject("A lista de jobs do CI excedeu o limite de páginas permitido.");
    },
    async getMainSha(repository) {
      const path = `${repositoryPath(repository)}/git/ref/heads/main`;
      const response = (await requestGitHub(githubUrl(path))).data;
      if (!isSha(response?.object?.sha))
        reject("A API não confirmou um SHA atual válido para main.");
      return response.object.sha;
    },
    // Lê a configuração pública do único Environment e seus padrões de branch autorizados.
    async getProductionEnvironment(repository) {
      const path = `${repositoryPath(repository)}/environments/render-production`;
      return (await requestGitHub(githubUrl(path))).data;
    },
    async listProductionBranchPolicies(repository) {
      const policies = [];
      const path = `${repositoryPath(repository)}/environments/render-production/deployment-branch-policies`;
      for (let page = 1; page <= 10; page += 1) {
        const url = new URL(githubUrl(path));
        url.searchParams.set("per_page", "100");
        url.searchParams.set("page", String(page));
        const response = (await requestGitHub(url.toString())).data;
        if (
          !Array.isArray(response?.branch_policies) ||
          !Number.isInteger(response?.total_count)
        ) {
          reject(
            "A API não retornou as políticas de branch do Environment no formato esperado.",
          );
        }
        policies.push(...response.branch_policies);
        if (policies.length >= response.total_count) {
          return {
            total_count: response.total_count,
            branch_policies: policies,
          };
        }
        if (response.branch_policies.length === 0) {
          reject(
            "A paginação das políticas de branch terminou antes do total informado.",
          );
        }
      }
      reject(
        "As políticas de branch do Environment excederam o limite de páginas permitido.",
      );
    },
    // Obtém bytes versionados por ref imutável para que evidência e SHA não dependam do checkout do runner.
    async getRepositoryContent(repository, filePath, ref) {
      const encodedPath = filePath.split("/").map(encodeURIComponent).join("/");
      const path = `${repositoryPath(repository)}/contents/${encodedPath}`;
      const url = new URL(githubUrl(path));
      url.searchParams.set("ref", ref);
      return (await requestGitHub(url.toString())).data;
    },
    // Reconfere pela API que o PR ainda aponta para o head e a base que originaram a aprovação.
    async getPullRequest(repository, pullNumber) {
      const path = `${repositoryPath(repository)}/pulls/${pullNumber}`;
      return (await requestGitHub(githubUrl(path))).data;
    },
    // Consulta serviço e deploys para falhar fechado antes de qualquer POST de publicação.
    async getRenderService(serviceId) {
      return (
        await requestRender(
          renderUrl(`services/${encodeURIComponent(serviceId)}`),
        )
      ).data;
    },
    async listDeploys({ serviceId, statuses, createdAfter }) {
      const deploys = [];
      let cursor = null;
      const seenCursors = new Set();
      for (let page = 1; page <= 20; page += 1) {
        const url = new URL(
          renderUrl(`services/${encodeURIComponent(serviceId)}/deploys`),
        );
        url.searchParams.set("limit", "100");
        for (const status of statuses)
          url.searchParams.append("status", status);
        if (createdAfter) url.searchParams.set("createdAfter", createdAfter);
        if (cursor) url.searchParams.set("cursor", cursor);
        const response = (await requestRender(url.toString())).data;
        if (!Array.isArray(response))
          reject("A API Render não retornou a lista de deploys esperada.");
        deploys.push(...response.map((item) => item?.deploy ?? item));
        const nextCursor = response.at(-1)?.cursor;
        if (!nextCursor) return deploys;
        if (seenCursors.has(nextCursor))
          reject("A paginação de deploys Render repetiu um cursor.");
        seenCursors.add(nextCursor);
        cursor = nextCursor;
      }
      reject(
        "A lista de deploys Render excedeu o limite de páginas permitido.",
      );
    },
    async createRenderDeploy(serviceId, commitId) {
      return requestRender(
        renderUrl(`services/${encodeURIComponent(serviceId)}/deploys`),
        {
          method: "POST",
          body: { commitId },
        },
      );
    },
    async getRenderDeploy(serviceId, deployId) {
      return (
        await requestRender(
          renderUrl(
            `services/${encodeURIComponent(serviceId)}/deploys/${encodeURIComponent(deployId)}`,
          ),
        )
      ).data;
    },
  };
}

// Confirma vínculo, branch Docker e auto-deploy nativo desligado antes de acionar a API.
export function assertRenderService(service, { serviceId, repository }) {
  if (service?.id !== serviceId || service?.type !== "web_service") {
    reject("O serviço Render não corresponde ao destino web esperado.");
  }
  if (
    normalizeRepositoryUrl(service?.repo) !== repository.toLowerCase() ||
    service?.branch !== "main"
  ) {
    reject(
      "O serviço Render não está vinculado ao repositório e branch main esperados.",
    );
  }
  if (service?.serviceDetails?.runtime !== "docker")
    reject("O serviço Render não usa runtime Docker.");

  const autoDeployDisabled =
    service?.autoDeployTrigger === "off" ||
    (!service?.autoDeployTrigger && service?.autoDeploy === "no");
  if (!autoDeployDisabled)
    reject(
      "O auto-deploy nativo do Render não está confirmado como desligado.",
    );
}

// Recusa sobreposição conhecida para que a próxima execução não ultrapasse um deploy ainda ativo.
export function assertNoActiveDeploys(deploys) {
  if (!Array.isArray(deploys))
    reject("O estado de deploys Render não foi confirmado.");
  const active = deploys.find((deploy) =>
    ACTIVE_DEPLOY_STATUSES.includes(deploy?.status),
  );
  if (active)
    reject(
      `Há um deploy Render ainda ativo (${active.status}); nenhum novo deploy foi solicitado.`,
    );
}

// Localiza um deploy aceito com HTTP 202 somente se houver um único ID para o SHA e janela consultados.
function findQueuedDeploy(deploys, candidateSha) {
  const matching = deploys.filter(
    (deploy) =>
      deploy?.status === "queued" && deploy?.commit?.id === candidateSha,
  );
  if (matching.length !== 1 || !matching[0]?.id) {
    reject(
      "Render aceitou uma fila sem fornecer um deploy único verificável; nenhum sucesso foi declarado.",
    );
  }
  return matching[0];
}

// Aguarda a conclusão terminal do deploy para manter a serialização até o Render confirmar o resultado.
async function waitForRenderDeploy({
  client,
  serviceId,
  deployId,
  commitId,
  timeoutMs,
  pollIntervalMs,
  now,
  sleep,
}) {
  const deadline = now().getTime() + timeoutMs;
  while (now().getTime() <= deadline) {
    const deploy = await client.getRenderDeploy(serviceId, deployId);
    if (deploy?.id !== deployId || deploy?.commit?.id !== commitId) {
      reject("O deploy Render retornado não corresponde ao ID/SHA solicitado.");
    }
    if (deploy.status === "live") return deploy;
    if (FAILED_DEPLOY_STATUSES.has(deploy?.status)) {
      reject(`O deploy Render terminou sem sucesso (${deploy.status}).`);
    }
    if (!ACTIVE_DEPLOY_STATUSES.includes(deploy?.status)) {
      reject(
        "O deploy Render retornou um estado desconhecido; resultado não confirmado.",
      );
    }
    await sleep(pollIntervalMs);
  }
  reject(
    "O deploy Render não chegou a um estado terminal no prazo; a próxima execução deve revalidar deploys ativos.",
  );
}

// Revalida workflow, jobs, Environment, evidência imutável e HEAD sem chamar Render.
export async function validateReleaseCandidate({
  payload,
  repository,
  client,
}) {
  const eventCandidate = candidateFromEvent(payload, repository);
  const apiRun = await client.getWorkflowRun(repository, eventCandidate.runId);
  const candidate = assertWorkflowRunMatches(eventCandidate, apiRun);
  const jobs = await client.listWorkflowRunJobs(repository, candidate.runId);
  assertRequiredJobs(candidate, jobs);

  const [environment, branchPolicies, manifestFile, evidenceDocumentFile] =
    await Promise.all([
      client.getProductionEnvironment(repository),
      client.listProductionBranchPolicies(repository),
      client.getRepositoryContent(
        repository,
        ".github/deploy-evidence/fnr-026-production.json",
        candidate.sha,
      ),
      client.getRepositoryContent(
        repository,
        "docs/AMBIENTE.md",
        candidate.sha,
      ),
    ]);
  assertProductionEnvironment(environment, branchPolicies);
  const evidence = assertCandidateEvidence({
    candidateSha: candidate.sha,
    repository,
    manifestFile,
    evidenceDocumentFile,
  });

  const currentMainSha = await client.getMainSha(repository);
  if (currentMainSha !== candidate.sha) {
    reject("O SHA validado já não é o HEAD atual de main.");
  }

  return { candidate, currentMainSha, evidence };
}

// Combina os gates do CI, HEAD atual e configuração Render antes de enviar somente o commit validado.
export async function runRenderDeploy({
  payload,
  repository,
  serviceId,
  releaseGate,
  client,
  timeoutMs = 55 * 60 * 1000,
  pollIntervalMs = 10 * 1000,
  now = () => new Date(),
  sleep = (milliseconds) => delay(milliseconds),
}) {
  if (releaseGate !== "verified")
    reject(
      "O gate externo de publicação ainda não foi marcado como verificado.",
    );
  const firstValidation = await validateReleaseCandidate({
    payload,
    repository,
    client,
  });
  const candidate = firstValidation.candidate;

  const service = await client.getRenderService(serviceId);
  assertRenderService(service, { serviceId, repository });
  const activeDeploys = await client.listDeploys({
    serviceId,
    statuses: ACTIVE_DEPLOY_STATUSES,
  });
  assertNoActiveDeploys(activeDeploys);

  // Rele a aprovação, os checks e os bytes da evidência depois do Environment e antes de consultar Render outra vez.
  const immediatelyBeforeRenderValidation = await validateReleaseCandidate({
    payload,
    repository,
    client,
  });
  if (immediatelyBeforeRenderValidation.candidate.sha !== candidate.sha) {
    reject(
      "O SHA do candidato mudou durante a aprovação; deploy interrompido.",
    );
  }

  const finalService = await client.getRenderService(serviceId);
  assertRenderService(finalService, { serviceId, repository });
  const finalActiveDeploys = await client.listDeploys({
    serviceId,
    statuses: ACTIVE_DEPLOY_STATUSES,
  });
  assertNoActiveDeploys(finalActiveDeploys);

  // A leitura de HEAD final é imediatamente anterior ao POST para reduzir a janela de corrida.
  const immediatelyBeforeDeploySha = await client.getMainSha(repository);
  if (immediatelyBeforeDeploySha !== candidate.sha)
    reject(
      "main avançou antes do acionamento; o SHA antigo não será publicado.",
    );

  const requestStartedAt = now().toISOString();
  const response = await client.createRenderDeploy(serviceId, candidate.sha);
  let deploy;
  if (response.status === 201) {
    deploy = response.data;
  } else if (response.status === 202) {
    const queuedDeploys = await client.listDeploys({
      serviceId,
      statuses: ["queued"],
      createdAfter: requestStartedAt,
    });
    deploy = findQueuedDeploy(queuedDeploys, candidate.sha);
  } else {
    reject(
      `A API Render retornou HTTP ${response.status}; deploy não confirmado.`,
    );
  }
  if (
    !deploy?.id ||
    (deploy?.commit?.id && deploy.commit.id !== candidate.sha)
  ) {
    reject(
      "A resposta de criação Render não confirmou um ID/SHA de deploy válido.",
    );
  }

  const completedDeploy = await waitForRenderDeploy({
    client,
    serviceId,
    deployId: deploy.id,
    commitId: candidate.sha,
    timeoutMs,
    pollIntervalMs,
    now,
    sleep,
  });
  const currentMainSha = await client.getMainSha(repository);
  return {
    deployId: completedDeploy.id,
    deployedSha: completedDeploy.commit.id,
    currentMainSha,
    mainAdvancedDuringDeploy: currentMainSha !== candidate.sha,
    manifestSha256: immediatelyBeforeRenderValidation.evidence.manifestSha256,
    manifestUrl: immediatelyBeforeRenderValidation.evidence.manifestUrl,
  };
}

// Valida a presença das credenciais antes de criar clientes ou iniciar qualquer chamada externa.
export function assertRuntimeConfig(environment) {
  const required = [
    ["FNR_026_RENDER_DEPLOY_GATE", environment.FNR_026_RENDER_DEPLOY_GATE],
    ["GITHUB_EVENT_PATH", environment.GITHUB_EVENT_PATH],
    ["GITHUB_REPOSITORY", environment.GITHUB_REPOSITORY],
    ["GITHUB_TOKEN", environment.GITHUB_TOKEN],
    ["RENDER_API_TOKEN", environment.RENDER_API_TOKEN],
    ["RENDER_SERVICE_ID", environment.RENDER_SERVICE_ID],
  ];
  if (required.some(([, value]) => !value))
    reject("Falta configuração necessária; nenhum serviço foi chamado.");
  if (environment.FNR_026_RENDER_DEPLOY_GATE !== "verified")
    reject("O gate externo de publicação não está verificado.");
}

// A execução de produção só inicia após validar as entradas e nunca imprime tokens nem corpos de API.
async function main() {
  const environment = process.env;
  assertRuntimeConfig(environment);
  let payload;
  try {
    payload = JSON.parse(await readFile(environment.GITHUB_EVENT_PATH, "utf8"));
  } catch {
    reject(
      "O payload do evento GitHub não pôde ser lido; deploy interrompido.",
    );
  }

  const client = createApiClient({
    githubToken: environment.GITHUB_TOKEN,
    renderToken: environment.RENDER_API_TOKEN,
    githubApiUrl: environment.GITHUB_API_URL || "https://api.github.com",
    renderApiUrl:
      environment.RENDER_API_BASE_URL || "https://api.render.com/v1",
  });
  const result = await runRenderDeploy({
    payload,
    repository: environment.GITHUB_REPOSITORY,
    serviceId: environment.RENDER_SERVICE_ID,
    releaseGate: environment.FNR_026_RENDER_DEPLOY_GATE,
    client,
  });
  console.log(
    `Render confirmou deploy ${result.deployId} para SHA ${result.deployedSha}.`,
  );
  if (result.mainAdvancedDuringDeploy) {
    console.log(
      `main avançou para ${result.currentMainSha}; a execução mais nova permanece serializada na fila.`,
    );
  }
}

if (
  process.argv[1] &&
  import.meta.url === pathToFileURL(process.argv[1]).href
) {
  main().catch((error) => {
    if (error instanceof ReleaseGateError) {
      console.error(`Deploy bloqueado: ${error.message}`);
    } else {
      console.error(
        "Falha inesperada; detalhes omitidos para evitar exposição de dados operacionais.",
      );
    }
    process.exitCode = 1;
  });
}
