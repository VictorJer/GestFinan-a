import { appendFile, readFile } from "node:fs/promises";
import { pathToFileURL } from "node:url";

import {
  createApiClient,
  ReleaseGateError,
  validateReleaseCandidate,
} from "./render-deploy.mjs";
import {
  assertCandidateEvidence,
  assertFrontendGateResults,
  assertProductionEnvironment,
  ProductionGateError,
  productionGateConstants,
} from "./production-gate.mjs";

// Evita mostrar tokens, respostas completas da API ou dados operacionais nos logs.
function reject(message) {
  throw new ProductionGateError(message);
}

// Lê exclusivamente o payload entregue pelo runner e interrompe se o JSON não for íntegro.
async function readEventPayload(eventPath) {
  try {
    return JSON.parse(await readFile(eventPath, "utf8"));
  } catch {
    reject(
      "O payload do evento GitHub não pôde ser lido; o gate foi interrompido.",
    );
  }
}

// Cria apenas o cliente de leitura GitHub; este comando nunca recebe nem cria cliente Render.
function createReadOnlyClient(environment) {
  if (!environment.GITHUB_REPOSITORY) {
    reject("Falta repositório; o gate não foi executado.");
  }
  return createApiClient({
    // As leituras de PR/Contents/Environment são públicas; não expõe token ao código do candidato.
    githubToken: environment.GITHUB_TOKEN || "",
    renderToken: "",
    githubApiUrl: environment.GITHUB_API_URL || "https://api.github.com",
  });
}

// Confere que o evento e a API ainda descrevem o mesmo PR, merge ref, base e head.
export async function validatePullRequestCandidate({
  payload,
  environment,
  client,
}) {
  const repository = environment.GITHUB_REPOSITORY;
  const pullRequest = payload?.pull_request;
  const pullNumber = Number(pullRequest?.number);
  const candidateSha = environment.GITHUB_SHA;
  const allowedActions = new Set([
    "opened",
    "reopened",
    "synchronize",
    "ready_for_review",
  ]);

  if (
    environment.GITHUB_EVENT_NAME !== "pull_request" ||
    !allowedActions.has(payload?.action) ||
    payload?.repository?.full_name?.toLowerCase() !==
      repository.toLowerCase() ||
    !Number.isSafeInteger(pullNumber) ||
    pullNumber <= 0 ||
    pullRequest?.base?.ref !== "main" ||
    pullRequest?.base?.repo?.full_name?.toLowerCase() !==
      repository.toLowerCase() ||
    !/^[a-f0-9]{40}$/i.test(pullRequest?.base?.sha ?? "") ||
    !/^[a-f0-9]{40}$/i.test(candidateSha ?? "") ||
    !/^[a-f0-9]{40}$/i.test(pullRequest?.head?.sha ?? "") ||
    pullRequest?.merge_commit_sha !== candidateSha ||
    environment.GITHUB_REF !== `refs/pull/${pullNumber}/merge`
  ) {
    reject(
      "O evento não é um PR aberto válido para main com SHA candidato verificável.",
    );
  }

  const currentPullRequest = await client.getPullRequest(
    repository,
    pullNumber,
  );
  if (
    currentPullRequest?.state !== "open" ||
    currentPullRequest?.base?.ref !== "main" ||
    currentPullRequest?.base?.repo?.full_name?.toLowerCase() !==
      repository.toLowerCase() ||
    currentPullRequest?.base?.sha !== pullRequest.base.sha ||
    currentPullRequest?.head?.sha !== pullRequest.head.sha ||
    currentPullRequest?.merge_commit_sha !== candidateSha
  ) {
    reject(
      "O PR foi fechado, redirecionado ou atualizado depois deste SHA candidato.",
    );
  }

  return {
    repository,
    pullNumber,
    candidateSha,
    baseSha: currentPullRequest.base.sha,
    mergeSha: currentPullRequest.merge_commit_sha,
    pullHeadSha: currentPullRequest.head.sha,
  };
}

// Revalida rules, PR aberto e arquivos de evidência no próprio SHA antes/depois da aprovação humana.
async function validatePremergeGate({ payload, environment, client }) {
  const pull = await validatePullRequestCandidate({
    payload,
    environment,
    client,
  });
  const [
    configuredEnvironment,
    branchPolicies,
    manifestFile,
    evidenceDocumentFile,
  ] = await Promise.all([
    client.getProductionEnvironment(pull.repository),
    client.listProductionBranchPolicies(pull.repository),
    client.getRepositoryContent(
      pull.repository,
      productionGateConstants.manifestPath,
      pull.candidateSha,
    ),
    client.getRepositoryContent(
      pull.repository,
      productionGateConstants.evidenceDocumentPath,
      pull.candidateSha,
    ),
  ]);

  assertProductionEnvironment(configuredEnvironment, branchPolicies);
  const evidence = assertCandidateEvidence({
    candidateSha: pull.candidateSha,
    repository: pull.repository,
    manifestFile,
    evidenceDocumentFile,
  });
  return { ...pull, evidence };
}

// Registra SHA e permalinks imutáveis no resumo visível antes da aprovação do Environment.
async function writeSummary(title, candidate, details) {
  const lines = [
    `## ${title}`,
    "",
    `- PR: #${candidate.pullNumber}`,
    `- SHA do merge testado: \`${candidate.candidateSha}\``,
    `- SHA head do PR: \`${candidate.pullHeadSha}\``,
    `- Environment: \`${productionGateConstants.environment}\``,
    `- Reviewer: \`${productionGateConstants.reviewer.login}\` (` +
      "`prevent_self_review=false`, `can_admins_bypass=false`)",
    `- Manifesto SHA-256: \`${candidate.evidence.manifestSha256}\``,
    `- Manifesto: ${candidate.evidence.manifestUrl}`,
    `- Evidência documental SHA-256: \`${candidate.evidence.evidenceDocumentSha256}\``,
    `- Evidência documental: ${candidate.evidence.evidenceDocumentUrl}`,
    ...details.map((detail) => `- ${detail}`),
    "",
  ];
  const summaryPath = process.env.GITHUB_STEP_SUMMARY;
  if (!summaryPath) reject("O runner não forneceu o arquivo de resumo do job.");
  await appendFile(summaryPath, `${lines.join("\n")}\n`, "utf8");
}

// Confere apenas a conclusão do agregador; o workflow injeta os resultados reais dos jobs `needs`.
function validateFrontendAggregation(environment) {
  assertFrontendGateResults({
    eventName: environment.GITHUB_EVENT_NAME,
    ref: environment.GITHUB_REF,
    results: {
      backendNoPostgres: environment.NEEDS_BACKEND_NO_POSTGRES,
      backendPostgres: environment.NEEDS_BACKEND_POSTGRES,
      frontendValidation: environment.NEEDS_FRONTEND_VALIDATION,
      premergeEvidence: environment.NEEDS_PREMERGE_EVIDENCE,
      premergeApproval: environment.NEEDS_PREMERGE_APPROVAL,
      premergeRevalidation: environment.NEEDS_PREMERGE_REVALIDATION,
    },
  });
}

// A etapa de preflight de produção só lê GitHub e apresenta os dados imutáveis antes de aguardar aprovação.
async function validateDeployPreflight({ payload, environment, client }) {
  if (environment.GITHUB_EVENT_NAME !== "workflow_run") {
    reject("O preflight de publicação só aceita workflow_run.");
  }
  if (!environment.GITHUB_TOKEN) {
    reject(
      "Falta token read-only para conferir workflow e jobs antes da publicação.",
    );
  }
  const validation = await validateReleaseCandidate({
    payload,
    repository: environment.GITHUB_REPOSITORY,
    client,
  });
  const summaryPath = environment.GITHUB_STEP_SUMMARY;
  if (!summaryPath) reject("O runner não forneceu o arquivo de resumo do job.");
  await appendFile(
    summaryPath,
    [
      "## Preflight Render — aguardando aprovação em render-production",
      "",
      `- Workflow run: \`${validation.candidate.runId}\` / tentativa \`${validation.candidate.runAttempt}\``,
      `- SHA candidato e HEAD de main: \`${validation.candidate.sha}\``,
      "- Checks obrigatórios: `backend-no-postgres`, `backend-postgres`, `frontend` = `success` para o mesmo SHA/run.",
      `- Manifesto SHA-256: \`${validation.evidence.manifestSha256}\``,
      `- Manifesto: ${validation.evidence.manifestUrl}`,
      `- Evidência documental SHA-256: \`${validation.evidence.evidenceDocumentSha256}\``,
      `- Evidência documental: ${validation.evidence.evidenceDocumentUrl}`,
      `- Reviewer do Environment: \`${productionGateConstants.reviewer.login}\``,
      "- Proteções: `prevent_self_review=false`, `can_admins_bypass=false`.",
      "- A API Render ainda não foi chamada; o job separado aguarda aprovação antes de qualquer escrita.",
      "",
    ].join("\n"),
    "utf8",
  );
  console.log(
    `Preflight aprovado localmente para SHA ${validation.candidate.sha}; aguardando Environment.`,
  );
}

// Seleciona comandos read-only por evento; somente o job separado pós-aprovação recebe credencial Render.
async function main() {
  const mode = process.argv[2];
  const environment = process.env;

  if (mode === "--aggregate-frontend") {
    validateFrontendAggregation(environment);
    console.log(
      "O contexto obrigatório frontend confirmou todos os jobs/gates do evento.",
    );
    return;
  }

  const payload = await readEventPayload(environment.GITHUB_EVENT_PATH);
  const client = createReadOnlyClient(environment);
  if (mode === "--premerge-check" || mode === "--post-approval-check") {
    const candidate = await validatePremergeGate({
      payload,
      environment,
      client,
    });
    const title =
      mode === "--premerge-check"
        ? "Evidência pré-merge — aprovar somente após revisar este SHA"
        : "Evidência e Environment revalidados após aprovação pré-merge";
    const details =
      mode === "--premerge-check"
        ? [
            "`backend-no-postgres`, `backend-postgres` e os testes frontend concluíram `success` antes deste gate.",
            "O manifesto foi lido pelo Contents API com `ref` igual ao SHA do merge testado; ele não contém SHA autorreferente.",
          ]
        : [
            "O job só iniciou depois da aprovação de `render-production` e releu reviewer/políticas e evidência no SHA atual.",
          ];
    await writeSummary(title, candidate, details);
    console.log(
      `Gate pré-merge validado para PR #${candidate.pullNumber}, SHA ${candidate.candidateSha}.`,
    );
    return;
  }

  if (mode === "--release-preflight") {
    await validateDeployPreflight({ payload, environment, client });
    return;
  }

  reject("Modo do gate FNR-026 desconhecido.");
}

if (
  process.argv[1] &&
  import.meta.url === pathToFileURL(process.argv[1]).href
) {
  main().catch((error) => {
    if (
      error instanceof ProductionGateError ||
      error instanceof ReleaseGateError
    ) {
      console.error(`Gate FNR-026 bloqueado: ${error.message}`);
    } else {
      console.error(
        "Falha inesperada no gate FNR-026; detalhes omitidos para evitar exposição operacional.",
      );
    }
    process.exitCode = 1;
  });
}
