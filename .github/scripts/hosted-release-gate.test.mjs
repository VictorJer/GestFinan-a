import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import test from "node:test";

import {
  ProductionGateError,
  assertFrontendGateResults,
  productionGateConstants,
} from "./production-gate.mjs";
import { validatePullRequestCandidate } from "./hosted-release-gate.mjs";

const repository = "VictorJer/GestFinan-a";
const baseSha = "b".repeat(40);
const headSha = "c".repeat(40);
const mergeSha = "d".repeat(40);

// Monta um payload sintético de PR cujo SHA do evento é o merge ref protegido.
function makePullRequestPayload(overrides = {}) {
  return {
    action: "synchronize",
    repository: { full_name: repository },
    pull_request: {
      number: 42,
      base: {
        ref: "main",
        sha: baseSha,
        repo: { full_name: repository },
      },
      head: { sha: headSha },
      merge_commit_sha: mergeSha,
      ...overrides,
    },
  };
}

// Replica a leitura atual do endpoint PR sem rede, contendo base, head e merge SHA.
function makeClient(overrides = {}) {
  return {
    async getPullRequest() {
      return {
        state: "open",
        base: {
          ref: "main",
          sha: baseSha,
          repo: { full_name: repository },
        },
        head: { sha: headSha },
        merge_commit_sha: mergeSha,
        ...overrides,
      };
    },
  };
}

// O caminho positivo só aceita o merge ref corrente do PR aberto na branch main.
test("vincula gate pré-merge à base, head e merge SHA atuais", async () => {
  const candidate = await validatePullRequestCandidate({
    payload: makePullRequestPayload(),
    environment: {
      GITHUB_REPOSITORY: repository,
      GITHUB_EVENT_NAME: "pull_request",
      GITHUB_SHA: mergeSha,
      GITHUB_REF: "refs/pull/42/merge",
    },
    client: makeClient(),
  });

  assert.equal(candidate.pullNumber, 42);
  assert.equal(candidate.candidateSha, mergeSha);
  assert.equal(candidate.baseSha, baseSha);
  assert.equal(candidate.pullHeadSha, headSha);
  assert.equal(candidate.mergeSha, mergeSha);
});

// O evento não é a fonte autoritativa do SHA sintético; a leitura REST atual precisa coincidir com GITHUB_SHA.
test("aceita payload sem merge_commit_sha quando a API confirma o SHA candidato", async () => {
  const candidate = await validatePullRequestCandidate({
    payload: makePullRequestPayload({ merge_commit_sha: undefined }),
    environment: {
      GITHUB_REPOSITORY: repository,
      GITHUB_EVENT_NAME: "pull_request",
      GITHUB_SHA: mergeSha,
      GITHUB_REF: "refs/pull/42/merge",
    },
    client: makeClient(),
  });

  assert.equal(candidate.mergeSha, mergeSha);
});

// Estado alterado, branch base atualizada ou merge ref diferente invalidam a aprovação anterior.
for (const [label, payload, environment, apiOverrides] of [
  [
    "merge SHA da API divergente",
    makePullRequestPayload(),
    { GITHUB_SHA: mergeSha, GITHUB_REF: "refs/pull/42/merge" },
    { merge_commit_sha: "e".repeat(40) },
  ],
  [
    "ref que não é o merge ref",
    makePullRequestPayload(),
    { GITHUB_SHA: mergeSha, GITHUB_REF: "refs/heads/feature" },
    {},
  ],
  [
    "head atualizado após o evento",
    makePullRequestPayload(),
    { GITHUB_SHA: mergeSha, GITHUB_REF: "refs/pull/42/merge" },
    { head: { sha: "e".repeat(40) } },
  ],
  [
    "base main atualizada após o evento",
    makePullRequestPayload(),
    { GITHUB_SHA: mergeSha, GITHUB_REF: "refs/pull/42/merge" },
    {
      base: {
        ref: "main",
        sha: "e".repeat(40),
        repo: { full_name: repository },
      },
    },
  ],
  [
    "merge ref refeito após o evento",
    makePullRequestPayload(),
    { GITHUB_SHA: mergeSha, GITHUB_REF: "refs/pull/42/merge" },
    { merge_commit_sha: "e".repeat(40) },
  ],
  [
    "PR fechado antes da aprovação",
    makePullRequestPayload(),
    { GITHUB_SHA: mergeSha, GITHUB_REF: "refs/pull/42/merge" },
    { state: "closed" },
  ],
]) {
  test(`bloqueia gate pré-merge se houver ${label}`, async () => {
    await assert.rejects(
      validatePullRequestCandidate({
        payload,
        environment: {
          GITHUB_REPOSITORY: repository,
          GITHUB_EVENT_NAME: "pull_request",
          ...environment,
        },
        client: makeClient(apiOverrides),
      }),
      ProductionGateError,
    );
  });
}

// A aprovação humana e a revalidação pós-aprovação devem concluir antes do check frontend.
test("agregador frontend exige aprovação e revalidação vinculadas ao Environment", () => {
  assert.doesNotThrow(() =>
    assertFrontendGateResults({
      eventName: "pull_request",
      ref: "refs/pull/42/merge",
      results: {
        backendNoPostgres: "success",
        backendPostgres: "success",
        frontendValidation: "success",
        premergeEvidence: "success",
        premergeApproval: "success",
        premergeRevalidation: "success",
      },
    }),
  );
});

// Mantém referências de Environment no teste para que mudança acidental seja percebida na revisão.
test("usa somente o Environment e reviewer aprovados", () => {
  assert.equal(productionGateConstants.environment, "render-production");
  assert.equal(productionGateConstants.reviewer.login, "VictorJer");
  assert.equal(productionGateConstants.canAdminsBypass, false);
});

// Garante somente leitura no acesso REST e mantém credenciais Render fora dos gates de PR.
test("workflow CI mantém frontend requerido e separa aprovação de revalidação", async () => {
  const workflow = await readFile(
    new URL("../workflows/ci.yml", import.meta.url),
    "utf8",
  );
  const evidenceJob = workflow
    .split("  premerge-evidence:")[1]
    ?.split("  premerge-approval:")[0];
  const approvalJob = workflow
    .split("  premerge-approval:")[1]
    ?.split("  premerge-revalidation:")[0];
  const revalidationJob = workflow
    .split("  premerge-revalidation:")[1]
    ?.split("  frontend:")[0];

  assert.match(workflow, /  frontend-validation:/);
  assert.match(workflow, /  frontend:\s+name: frontend/);
  assert.match(workflow, /  premerge-evidence:/);
  assert.match(workflow, /  premerge-revalidation:/);
  assert.match(workflow, /NEEDS_PREMERGE_REVALIDATION:/);
  assert.match(workflow, /environment:\s+name: render-production/);
  assert.match(workflow, /Checkout candidate gate code/);
  assert.ok(evidenceJob, "a validação da evidência precisa existir");
  assert.ok(
    approvalJob,
    "o job de aprovação precisa existir entre os dois gates",
  );
  assert.ok(revalidationJob, "a revalidação pós-aprovação precisa existir");
  const readOnlyPermissions =
    /permissions:\s+actions:\s+read\s+contents:\s+read\s+pull-requests:\s+read/;
  const repositoryToken =
    /GITHUB_TOKEN:\s*\$\{\{\s*secrets\.GITHUB_TOKEN\s*\}\}/;
  assert.match(evidenceJob, readOnlyPermissions);
  assert.match(revalidationJob, readOnlyPermissions);
  assert.match(evidenceJob, repositoryToken);
  assert.match(revalidationJob, repositoryToken);
  assert.doesNotMatch(evidenceJob, /RENDER_API_TOKEN/);
  assert.doesNotMatch(revalidationJob, /RENDER_API_TOKEN/);
  assert.doesNotMatch(
    approvalJob,
    /actions\/checkout|GITHUB_TOKEN|RENDER_API_TOKEN/,
  );
});
