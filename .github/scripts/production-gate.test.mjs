import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { readFile } from "node:fs/promises";
import test from "node:test";

import {
  assertCandidateEvidence,
  assertFrontendGateResults,
  assertProductionEnvironment,
  ProductionGateError,
  productionGateConstants,
} from "./production-gate.mjs";

const candidateSha = "a".repeat(40);
const repository = "VictorJer/GestFinan-a";

// Monta respostas sintéticas da API Contents com o mesmo Git blob SHA esperado pelo validador.
function makeGitHubFile(path, bytes) {
  const content = Buffer.isBuffer(bytes) ? bytes : Buffer.from(bytes, "utf8");
  const header = Buffer.from(`blob ${content.length}\0`, "utf8");
  const sha = createHash("sha1")
    .update(Buffer.concat([header, content]))
    .digest("hex");
  return {
    type: "file",
    path,
    sha,
    encoding: "base64",
    content: content.toString("base64"),
  };
}

// Usa os artefatos versionados reais como fixture, sem consultar GitHub, Neon ou Render.
const manifestBytes = await readFile(
  new URL("../deploy-evidence/fnr-026-production.json", import.meta.url),
);
const evidenceDocumentBytes = await readFile(
  new URL("../../docs/AMBIENTE.md", import.meta.url),
);
const validManifestFile = makeGitHubFile(
  productionGateConstants.manifestPath,
  manifestBytes,
);
const validEvidenceDocumentFile = makeGitHubFile(
  productionGateConstants.evidenceDocumentPath,
  evidenceDocumentBytes,
);

// Reproduz somente as regras públicas esperadas do Environment configurado.
function makeEnvironment(overrides = {}) {
  return {
    name: "render-production",
    can_admins_bypass: false,
    protection_rules: [
      {
        id: 1,
        type: "required_reviewers",
        prevent_self_review: false,
        reviewers: [
          {
            type: "User",
            reviewer: { login: "VictorJer", id: 185847552 },
          },
        ],
      },
      { id: 2, type: "branch_policy" },
    ],
    deployment_branch_policy: {
      protected_branches: false,
      custom_branch_policies: true,
    },
    ...overrides,
  };
}

// Mantém os dois refs permitidos exatos: branch de produção e merge ref de PR.
function makeBranchPolicies(overrides = {}) {
  const branchPolicies = [
    { name: "main", type: "branch" },
    { name: "refs/pull/*/merge", type: "branch" },
  ];
  return {
    total_count: branchPolicies.length,
    branch_policies: branchPolicies,
    ...overrides,
  };
}

// Cria o registro de resultados para os jobs que alimentam o check obrigatório `frontend`.
function makeFrontendResults(overrides = {}) {
  return {
    backendNoPostgres: "success",
    backendPostgres: "success",
    frontendValidation: "success",
    premergeEvidence: "success",
    premergeApproval: "success",
    premergeRevalidation: "success",
    ...overrides,
  };
}

// O caminho positivo confirma reviewer, política exata, hash Git e permalinks do SHA candidato.
test("aceita somente o Environment, refs e manifesto esperados no mesmo SHA", () => {
  assert.doesNotThrow(() =>
    assertProductionEnvironment(makeEnvironment(), makeBranchPolicies()),
  );
  const evidence = assertCandidateEvidence({
    candidateSha,
    repository,
    manifestFile: validManifestFile,
    evidenceDocumentFile: validEvidenceDocumentFile,
  });

  assert.equal(evidence.candidateSha, candidateSha);
  assert.equal(
    evidence.manifestUrl,
    `https://github.com/${repository}/blob/${candidateSha}/.github/deploy-evidence/fnr-026-production.json`,
  );
  assert.match(evidence.manifestSha256, /^[a-f0-9]{64}$/);
  assert.doesNotMatch(
    manifestBytes.toString("utf8"),
    /candidateSha|candidate-sha|commitSha/i,
  );
});

// Divergências de reviewer ou de autoaprovação devem impedir ambos os gates humanos.
test("falha se o reviewer ou prevent_self_review divergir", () => {
  const missingReviewer = makeEnvironment({
    protection_rules: [
      {
        id: 1,
        type: "required_reviewers",
        prevent_self_review: false,
        reviewers: [],
      },
    ],
  });
  const selfReviewPrevented = makeEnvironment({
    protection_rules: [
      {
        ...makeEnvironment().protection_rules[0],
        prevent_self_review: true,
      },
    ],
  });

  assert.throws(
    () => assertProductionEnvironment(missingReviewer, makeBranchPolicies()),
    ProductionGateError,
  );
  assert.throws(
    () =>
      assertProductionEnvironment(selfReviewPrevented, makeBranchPolicies()),
    ProductionGateError,
  );
});

// O bypass administrativo precisa estar desligado para que não exista caminho sem aprovação.
test("falha se administradores puderem ignorar a aprovação", () => {
  assert.throws(
    () =>
      assertProductionEnvironment(
        makeEnvironment({ can_admins_bypass: true }),
        makeBranchPolicies(),
      ),
    ProductionGateError,
  );
});

// Regras abertas, ausentes ou ampliadas não podem habilitar o Environment de produção.
for (const [label, environment, policies] of [
  [
    "Environment sem custom branch policies",
    makeEnvironment({
      deployment_branch_policy: {
        protected_branches: true,
        custom_branch_policies: false,
      },
    }),
    makeBranchPolicies(),
  ],
  [
    "ref de pull request ausente",
    makeEnvironment(),
    makeBranchPolicies({
      total_count: 1,
      branch_policies: [{ name: "main", type: "branch" }],
    }),
  ],
  [
    "branch extra liberada",
    makeEnvironment(),
    makeBranchPolicies({
      total_count: 3,
      branch_policies: [
        ...makeBranchPolicies().branch_policies,
        { name: "feature/*", type: "branch" },
      ],
    }),
  ],
]) {
  test(`falha com ${label}`, () => {
    assert.throws(
      () => assertProductionEnvironment(environment, policies),
      ProductionGateError,
    );
  });
}

// Alteração de campo, campo adicional, arquivo ausente ou hash Git inconsistente são tratados como adulteração.
test("rejeita manifesto ausente ou adulterado e SHA do blob divergente", () => {
  const altered = makeGitHubFile(
    productionGateConstants.manifestPath,
    manifestBytes.toString("utf8").replace('"pending": 0', '"pending": 1'),
  );
  const extraField = makeGitHubFile(
    productionGateConstants.manifestPath,
    manifestBytes
      .toString("utf8")
      .replace(
        '"schemaVersion":',
        '"candidateSha": "' + candidateSha + '",\n  "schemaVersion":',
      ),
  );
  const badBlobSha = {
    ...validManifestFile,
    sha: "f".repeat(40),
  };

  for (const manifestFile of [null, altered, extraField, badBlobSha]) {
    assert.throws(
      () =>
        assertCandidateEvidence({
          candidateSha,
          repository,
          manifestFile,
          evidenceDocumentFile: validEvidenceDocumentFile,
        }),
      ProductionGateError,
    );
  }
});

// A evidência documental precisa existir e confirmar todos os fatos da primeira implantação.
test("rejeita documento de evidência incompleto, adulterado ou associado a outro caminho", () => {
  const alteredDocument = makeGitHubFile(
    productionGateConstants.evidenceDocumentPath,
    evidenceDocumentBytes
      .toString("utf8")
      .replace(
        "9 aplicadas / 0 pendentes / 0 desconhecidas",
        "8 aplicadas / 1 pendente / 0 desconhecidas",
      ),
  );
  const wrongPath = makeGitHubFile("docs/OUTRO.md", evidenceDocumentBytes);

  for (const evidenceDocumentFile of [null, alteredDocument, wrongPath]) {
    assert.throws(
      () =>
        assertCandidateEvidence({
          candidateSha,
          repository,
          manifestFile: validManifestFile,
          evidenceDocumentFile,
        }),
      ProductionGateError,
    );
  }
});

// O contexto `frontend` só pode fechar com o Environment aprovado no PR e sem gates de PR no push.
test("aceita sucesso completo no PR e no push de main com pré-merge não aplicável", () => {
  assert.doesNotThrow(() =>
    assertFrontendGateResults({
      eventName: "pull_request",
      ref: "refs/pull/42/merge",
      results: makeFrontendResults(),
    }),
  );
  assert.doesNotThrow(() =>
    assertFrontendGateResults({
      eventName: "push",
      ref: "refs/heads/main",
      results: makeFrontendResults({
        premergeEvidence: "skipped",
        premergeApproval: "skipped",
        premergeRevalidation: "skipped",
      }),
    }),
  );
});

// Ausência de aprovação ou qualquer job não-success mantém o check obrigatório em falha.
for (const [label, overrides] of [
  ["aprovação não concedida", { premergeApproval: "skipped" }],
  ["aprovação recusada", { premergeApproval: "failure" }],
  ["revalidação pós-aprovação ausente", { premergeRevalidation: "skipped" }],
  ["evidência ausente", { premergeEvidence: "skipped" }],
  ["backend neutro", { backendPostgres: "neutral" }],
  ["testes frontend ignorados", { frontendValidation: "skipped" }],
]) {
  test(`falha o check frontend se houver ${label}`, () => {
    assert.throws(
      () =>
        assertFrontendGateResults({
          eventName: "pull_request",
          ref: "refs/pull/42/merge",
          results: makeFrontendResults(overrides),
        }),
      ProductionGateError,
    );
  });
}

// Ref principal incorreta ou jobs pré-merge inesperados em push não podem produzir success.
test("rejeita eventos/ref inesperados e gate de PR executado em push", () => {
  assert.throws(
    () =>
      assertFrontendGateResults({
        eventName: "push",
        ref: "refs/heads/feature/test",
        results: makeFrontendResults({
          premergeEvidence: "skipped",
          premergeApproval: "skipped",
          premergeRevalidation: "skipped",
        }),
      }),
    ProductionGateError,
  );
  assert.throws(
    () =>
      assertFrontendGateResults({
        eventName: "push",
        ref: "refs/heads/main",
        results: makeFrontendResults(),
      }),
    ProductionGateError,
  );
});
