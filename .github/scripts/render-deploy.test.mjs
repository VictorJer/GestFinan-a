import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import test from "node:test";

import {
  ReleaseGateError,
  assertRuntimeConfig,
  runRenderDeploy,
} from "./render-deploy.mjs";

const repository = "VictorJer/GestFinan-a";
const sha = "a".repeat(40);
const serviceId = "srv-test-service";

// Produz uma fixture sintética equivalente ao evento workflow_run de um push aprovado em main.
function makePayload(overrides = {}) {
  return {
    action: "completed",
    repository: { full_name: repository },
    workflow_run: {
      id: 123,
      run_attempt: 1,
      name: "Finora CI",
      event: "push",
      head_branch: "main",
      head_sha: sha,
      head_repository: { full_name: repository },
      status: "completed",
      conclusion: "success",
      ...overrides,
    },
  };
}

// Cria a resposta sintética do endpoint GitHub para o run exato que originou o evento.
function makeApiRun(overrides = {}) {
  return {
    id: 123,
    run_attempt: 1,
    name: "Finora CI",
    path: ".github/workflows/ci.yml@refs/heads/main",
    event: "push",
    head_branch: "main",
    head_sha: sha,
    head_repository: { full_name: repository },
    repository: { full_name: repository },
    status: "completed",
    conclusion: "success",
    ...overrides,
  };
}

// Os três jobs simulados correspondem aos nomes estáveis definidos no workflow de CI.
function makeJobs(overrides = {}) {
  return ["backend-no-postgres", "backend-postgres", "frontend"].map(
    (name) => ({
      name,
      run_id: 123,
      run_attempt: 1,
      head_sha: sha,
      status: "completed",
      conclusion: "success",
      ...(overrides[name] ?? {}),
    }),
  );
}

// Serviço e deploys são simulados; nenhum teste acessa Render, GitHub ou um serviço hospedado.
function makeService(overrides = {}) {
  return {
    id: serviceId,
    type: "web_service",
    repo: `https://github.com/${repository}.git`,
    branch: "main",
    autoDeployTrigger: "off",
    serviceDetails: { runtime: "docker" },
    ...overrides,
  };
}

// Um fake rastreia chamadas de escrita e permite variar a resposta do Render sem rede.
function makeClient({
  mainShas = [sha, sha, sha],
  payloadRun = makeApiRun(),
  jobs = makeJobs(),
  service = makeService(),
  activeDeploys = [],
  createResponse = {
    status: 201,
    data: { id: "dep-synthetic", commit: { id: sha }, status: "created" },
  },
  queuedDeploys = [],
  deployments = [{ id: "dep-synthetic", status: "live", commit: { id: sha } }],
} = {}) {
  const calls = { renderReads: 0, create: [], fetchedDeploys: [] };
  let mainIndex = 0;
  let deployIndex = 0;
  return {
    calls,
    payloadRun,
    jobs,
    async getWorkflowRun() {
      return payloadRun;
    },
    async listWorkflowRunJobs() {
      return jobs;
    },
    async getMainSha() {
      const value = mainShas[Math.min(mainIndex, mainShas.length - 1)];
      mainIndex += 1;
      return value;
    },
    async getRenderService() {
      calls.renderReads += 1;
      return service;
    },
    async listDeploys({ statuses }) {
      calls.renderReads += 1;
      return statuses.length === 1 && statuses[0] === "queued"
        ? queuedDeploys
        : activeDeploys;
    },
    async createRenderDeploy(id, commitId) {
      calls.create.push({ id, commitId });
      return createResponse;
    },
    async getRenderDeploy(id, deployId) {
      calls.renderReads += 1;
      calls.fetchedDeploys.push({ id, deployId });
      const value = deployments[Math.min(deployIndex, deployments.length - 1)];
      deployIndex += 1;
      return value;
    },
  };
}

// Executa a pipeline com apenas dados sintéticos e sem credenciais operacionais.
function execute(client, payload = makePayload(), options = {}) {
  return runRenderDeploy({
    payload,
    repository,
    serviceId,
    releaseGate: "verified",
    client,
    timeoutMs: 1000,
    pollIntervalMs: 0,
    now: () => new Date("2026-11-29T12:00:00.000Z"),
    sleep: async () => {},
    ...options,
  });
}

// O caminho positivo envia apenas o SHA validado e exige confirmação terminal do mesmo deploy.
test("publica somente o SHA exato após três jobs success e auto-deploy off", async () => {
  const client = makeClient();
  const result = await execute(client);

  assert.equal(result.deployId, "dep-synthetic");
  assert.equal(result.deployedSha, sha);
  assert.deepEqual(client.calls.create, [{ id: serviceId, commitId: sha }]);
});

// Casos negativos do evento e dos checks devem parar antes de qualquer chamada ao Render ou POST.
for (const [name, configure] of [
  [
    "workflow de origem falhou",
    (client) => {
      client.payloadRun.conclusion = "failure";
    },
  ],
  [
    "workflow de origem neutral",
    (client) => {
      client.payloadRun.conclusion = "neutral";
    },
  ],
  [
    "job obrigatório ausente",
    (client) => {
      client.jobs.pop();
    },
  ],
  [
    "job obrigatório ignorado",
    (client) => {
      client.jobs[0].conclusion = "skipped";
    },
  ],
  [
    "job obrigatório neutral",
    (client) => {
      client.jobs[1].conclusion = "neutral";
    },
  ],
  [
    "job obrigatório falhou",
    (client) => {
      client.jobs[2].conclusion = "failure";
    },
  ],
]) {
  test(`bloqueia sem chamar Render quando ${name}`, async () => {
    const client = makeClient();
    configure(client);
    await assert.rejects(execute(client), ReleaseGateError);
    assert.equal(client.calls.renderReads, 0);
    assert.equal(client.calls.create.length, 0);
  });
}

// SHA obsoleto no primeiro HEAD ou em uma rechecagem imediatamente pré-deploy nunca gera POST.
test("bloqueia SHA obsoleto antes de consultar Render", async () => {
  const client = makeClient({ mainShas: ["b".repeat(40)] });
  await assert.rejects(execute(client), /HEAD atual de main/);
  assert.equal(client.calls.renderReads, 0);
  assert.equal(client.calls.create.length, 0);
});

test("bloqueia quando main avança entre preflight e POST", async () => {
  const client = makeClient({ mainShas: [sha, "b".repeat(40)] });
  await assert.rejects(execute(client), /main avançou antes do acionamento/);
  assert.equal(client.calls.create.length, 0);
});

// Se main avança depois que o deploy válido começou, a execução registra a divergência e a fila serial mantém a nova revisão pendente.
test("registra avanço de main enquanto o deploy anterior termina", async () => {
  const newerSha = "b".repeat(40);
  const client = makeClient({ mainShas: [sha, sha, newerSha] });

  const result = await execute(client);

  assert.equal(result.deployedSha, sha);
  assert.equal(result.currentMainSha, newerSha);
  assert.equal(result.mainAdvancedDuringDeploy, true);
  assert.deepEqual(client.calls.create, [{ id: serviceId, commitId: sha }]);
});

// Configuração incorreta ou deploy ativo interrompem o processo antes de criar uma nova publicação.
test("não publica se o auto-deploy nativo estiver ativo", async () => {
  const client = makeClient({
    service: makeService({ autoDeployTrigger: "commit" }),
  });
  await assert.rejects(execute(client), /auto-deploy nativo/);
  assert.equal(client.calls.create.length, 0);
});

test("não sobrepõe deploy Render ainda ativo", async () => {
  const client = makeClient({
    activeDeploys: [{ id: "dep-active", status: "build_in_progress" }],
  });
  await assert.rejects(execute(client), /Há um deploy Render ainda ativo/);
  assert.equal(client.calls.create.length, 0);
});

// A resposta 202 só é acompanhada quando a API permite localizar um único deploy enfileirado do mesmo SHA.
test("acompanha deploy 202 somente quando o ID/SHA enfileirado é único", async () => {
  const queued = { id: "dep-queued", status: "queued", commit: { id: sha } };
  const client = makeClient({
    createResponse: { status: 202, data: null },
    queuedDeploys: [queued],
    deployments: [
      { ...queued },
      { id: "dep-queued", status: "live", commit: { id: sha } },
    ],
  });
  const result = await execute(client);
  assert.equal(result.deployId, "dep-queued");
  assert.equal(result.deployedSha, sha);
});

test("não declara sucesso quando o Render conclui outro SHA", async () => {
  const client = makeClient({
    deployments: [
      { id: "dep-synthetic", status: "live", commit: { id: "b".repeat(40) } },
    ],
  });
  await assert.rejects(
    execute(client),
    /não corresponde ao ID\/SHA solicitado/,
  );
});

// A ausência de credencial ou do gate externo é detectada antes da construção do cliente HTTP.
test("exige credenciais e gate externo antes de iniciar chamadas", () => {
  const environment = {
    FNR_026_RENDER_DEPLOY_GATE: "verified",
    GITHUB_EVENT_PATH: "event.json",
    GITHUB_REPOSITORY: repository,
    GITHUB_TOKEN: "synthetic-github-token",
    RENDER_API_TOKEN: "",
    RENDER_SERVICE_ID: serviceId,
  };
  assert.throws(() => assertRuntimeConfig(environment), ReleaseGateError);
  assert.throws(
    () =>
      assertRuntimeConfig({
        ...environment,
        RENDER_API_TOKEN: "synthetic-render-token",
        FNR_026_RENDER_DEPLOY_GATE: "disabled",
      }),
    ReleaseGateError,
  );
});

// A configuração versionada confirma a serialização sem cancelamento do deploy ativo e o gate desabilitado por padrão.
test("workflow mantém publicação serializada e condicionada ao gate externo", async () => {
  const workflow = await readFile(
    new URL("../workflows/render-deploy.yml", import.meta.url),
    "utf8",
  );
  assert.match(workflow, /group: fnr-026-render-production/);
  assert.match(workflow, /cancel-in-progress: false/);
  assert.match(workflow, /queue: single/);
  assert.match(workflow, /FNR_026_RENDER_DEPLOY_GATE == 'verified'/);
});
