import { createHash } from "node:crypto";
import { isDeepStrictEqual } from "node:util";

const EXPECTED_REVIEWER = { login: "VictorJer", id: 185847552 };
const EXPECTED_ENVIRONMENT = "render-production";
const EXPECTED_BRANCH_POLICIES = [
  { name: "main", type: "branch" },
  { name: "refs/pull/*/merge", type: "branch" },
];
const MANIFEST_PATH = ".github/deploy-evidence/fnr-026-production.json";
const EVIDENCE_DOCUMENT_PATH = "docs/AMBIENTE.md";
const EXPECTED_MANIFEST = {
  schemaVersion: "fnr-026-production-migration-evidence/v1",
  destinationAlias: "neon-production",
  postgresMajor: 18,
  migrationTarget: "20261128011938_AddInvestmentPortfolio",
  latestAppliedMigration: "20261128011938_AddInvestmentPortfolio",
  preflight: {
    mode: "authenticated-read-only",
    exitCode: 0,
    applied: 9,
    pending: 0,
    unknown: 0,
  },
  migrationSqlSha256:
    "435C0DE742537BB834AFD248F4CDA6284D11BC4D16AF1721F05F84A8A255177C",
  source: {
    path: "docs/AMBIENTE.md",
    section:
      "FNR-026 — aplicação e verificação da primeira migration (tarefa 2.4, 30/11/2026)",
  },
  sequenceException: {
    scope: "first-hosted-deployment-only",
    note: "PRs #57/#58 preceded this migration; it was applied and verified before any deploy. This exception does not change the permanent pre-merge order.",
  },
};
const REQUIRED_EVIDENCE_TEXT = [
  "Os PRs #57 e #58 já estavam integrados antes da migration",
  "somente para a primeira implantação",
  "O requisito original pré-merge não foi cumprido",
  "20261128011938_AddInvestmentPortfolio",
  "435C0DE742537BB834AFD248F4CDA6284D11BC4D16AF1721F05F84A8A255177C",
  "database update` terminou com código **0**",
  "9 aplicadas / 0 pendentes / 0 desconhecidas",
  "antes de qualquer deploy",
];
const REQUIRED_FRONTEND_RESULTS = [
  "backendNoPostgres",
  "backendPostgres",
  "frontendValidation",
];

// Mantém mensagens de recusa sanitizadas e distintas para testes e logs de CI.
export class ProductionGateError extends Error {}

function reject(message) {
  throw new ProductionGateError(message);
}

// Exige o SHA hexadecimal completo para que consultas Contents sejam imutáveis.
function isSha(value) {
  return typeof value === "string" && /^[a-f0-9]{40}$/i.test(value);
}

// Decodifica um arquivo da API Contents e confere seu identificador Git blob antes de interpretar bytes.
function decodeGitHubFile(file, expectedPath) {
  if (
    file?.type !== "file" ||
    file?.path !== expectedPath ||
    file?.encoding !== "base64" ||
    typeof file?.content !== "string" ||
    !/^[a-f0-9]{40}$/i.test(file?.sha ?? "")
  ) {
    reject(
      `A API GitHub não confirmou o arquivo versionado esperado: ${expectedPath}.`,
    );
  }

  const encoded = file.content.replace(/\s+/g, "");
  const bytes = Buffer.from(encoded, "base64");
  if (bytes.length === 0 || bytes.toString("base64") !== encoded) {
    reject(`O conteúdo versionado de ${expectedPath} não é base64 íntegro.`);
  }

  const gitHeader = Buffer.from(`blob ${bytes.length}\0`, "utf8");
  const gitSha = createHash("sha1")
    .update(Buffer.concat([gitHeader, bytes]))
    .digest("hex");
  if (gitSha !== file.sha.toLowerCase()) {
    reject(
      `O hash Git do arquivo ${expectedPath} não corresponde aos bytes recebidos.`,
    );
  }

  return bytes;
}

// Exige a configuração real do único Environment aprovado e exatamente os dois padrões necessários.
export function assertProductionEnvironment(environment, branchPolicyResponse) {
  if (
    environment?.name !== EXPECTED_ENVIRONMENT ||
    environment?.can_admins_bypass !== false ||
    !Array.isArray(environment?.protection_rules) ||
    environment.protection_rules.length !== 2
  ) {
    reject(
      "O Environment render-production está ausente ou tem regras inesperadas.",
    );
  }

  const reviewerRules = environment.protection_rules.filter(
    (rule) => rule?.type === "required_reviewers",
  );
  const branchRules = environment.protection_rules.filter(
    (rule) => rule?.type === "branch_policy",
  );
  if (reviewerRules.length !== 1 || branchRules.length !== 1) {
    reject(
      "O Environment precisa conter exatamente reviewer e política de branch.",
    );
  }

  const [reviewersRule] = reviewerRules;
  const configuredReviewers = reviewersRule?.reviewers;
  const reviewer = configuredReviewers?.[0];
  if (
    reviewersRule?.type !== "required_reviewers" ||
    reviewersRule?.prevent_self_review !== false ||
    !Array.isArray(configuredReviewers) ||
    configuredReviewers.length !== 1 ||
    reviewer?.type !== "User" ||
    reviewer?.reviewer?.login !== EXPECTED_REVIEWER.login ||
    reviewer?.reviewer?.id !== EXPECTED_REVIEWER.id
  ) {
    reject(
      "O reviewer ou prevent_self_review do Environment diverge do escopo aprovado.",
    );
  }

  if (
    environment.deployment_branch_policy?.protected_branches !== false ||
    environment.deployment_branch_policy?.custom_branch_policies !== true ||
    !Array.isArray(branchPolicyResponse?.branch_policies) ||
    branchPolicyResponse.total_count !== EXPECTED_BRANCH_POLICIES.length
  ) {
    reject(
      "A política de branches do Environment não está restrita ao contrato aprovado.",
    );
  }

  const actualPolicies = branchPolicyResponse.branch_policies
    .map(({ name, type }) => ({ name, type }))
    .sort((left, right) => left.name.localeCompare(right.name));
  const expectedPolicies = [...EXPECTED_BRANCH_POLICIES].sort((left, right) =>
    left.name.localeCompare(right.name),
  );
  if (!isDeepStrictEqual(actualPolicies, expectedPolicies)) {
    reject(
      "As branches autorizadas no Environment não correspondem a main e refs/pull/*/merge.",
    );
  }
}

// Confere o manifesto fixado e a prova documental obtidos da árvore imutável do mesmo SHA candidato.
export function assertCandidateEvidence({
  candidateSha,
  repository,
  manifestFile,
  evidenceDocumentFile,
}) {
  if (!isSha(candidateSha) || typeof repository !== "string") {
    reject(
      "O SHA candidato ou repositório não tem formato válido para vincular a evidência.",
    );
  }

  const manifestBytes = decodeGitHubFile(manifestFile, MANIFEST_PATH);
  let manifest;
  try {
    manifest = JSON.parse(manifestBytes.toString("utf8"));
  } catch {
    reject("O manifesto de migration não é JSON válido.");
  }
  if (!isDeepStrictEqual(manifest, EXPECTED_MANIFEST)) {
    reject(
      "O manifesto de migration está ausente, adulterado ou fora do alvo aprovado.",
    );
  }

  const documentBytes = decodeGitHubFile(
    evidenceDocumentFile,
    EVIDENCE_DOCUMENT_PATH,
  );
  const documentText = documentBytes.toString("utf8");
  const sectionHeading = `## ${EXPECTED_MANIFEST.source.section}`;
  const sectionStart = documentText.indexOf(sectionHeading);
  if (sectionStart < 0) {
    reject(
      "A seção documental de evidência não está presente no SHA candidato.",
    );
  }
  const nextSection = documentText.indexOf(
    "\n## ",
    sectionStart + sectionHeading.length,
  );
  const evidenceSection = documentText.slice(
    sectionStart,
    nextSection < 0 ? documentText.length : nextSection,
  );
  if (REQUIRED_EVIDENCE_TEXT.some((text) => !evidenceSection.includes(text))) {
    reject(
      "A evidência documental não confirma integralmente migration, exceção e preflight.",
    );
  }

  const manifestSha256 = createHash("sha256")
    .update(manifestBytes)
    .digest("hex");
  const documentSha256 = createHash("sha256")
    .update(documentBytes)
    .digest("hex");
  const encodedPath = MANIFEST_PATH.split("/")
    .map(encodeURIComponent)
    .join("/");
  const evidencePath = EVIDENCE_DOCUMENT_PATH.split("/")
    .map(encodeURIComponent)
    .join("/");

  return {
    candidateSha,
    manifestBlobSha: manifestFile.sha,
    manifestSha256,
    evidenceDocumentBlobSha: evidenceDocumentFile.sha,
    evidenceDocumentSha256: documentSha256,
    manifestUrl: `https://github.com/${repository}/blob/${candidateSha}/${encodedPath}`,
    evidenceDocumentUrl: `https://github.com/${repository}/blob/${candidateSha}/${evidencePath}`,
  };
}

// Mantém o check `frontend` como agregador fail-closed para PRs e pushes de main.
export function assertFrontendGateResults({ eventName, ref, results }) {
  if (!results || typeof results !== "object") {
    reject(
      "O agregador frontend não recebeu os resultados dos jobs dependentes.",
    );
  }

  const requiredResults = REQUIRED_FRONTEND_RESULTS.map((key) => results[key]);
  if (requiredResults.some((result) => result !== "success")) {
    reject(
      "Um dos jobs obrigatórios de backend/frontend não concluiu com success.",
    );
  }

  if (eventName === "pull_request") {
    if (results.premergeEvidence !== "success") {
      reject("A evidência pré-merge não concluiu com success.");
    }
    if (results.premergeApproval !== "success") {
      reject(
        "A aprovação humana pré-merge em render-production não foi concedida.",
      );
    }
    if (results.premergeRevalidation !== "success") {
      reject(
        "A evidência ou o estado do PR não foi revalidado após a aprovação.",
      );
    }
    return;
  }

  if (eventName === "push" && ref === "refs/heads/main") {
    if (
      results.premergeEvidence !== "skipped" ||
      results.premergeApproval !== "skipped" ||
      results.premergeRevalidation !== "skipped"
    ) {
      reject(
        "Os jobs de aprovação pré-merge não devem ser executados no push de main.",
      );
    }
    return;
  }

  reject("O evento/ref não é permitido para o check obrigatório frontend.");
}

export const productionGateConstants = Object.freeze({
  environment: EXPECTED_ENVIRONMENT,
  canAdminsBypass: false,
  reviewer: EXPECTED_REVIEWER,
  branchPolicies: EXPECTED_BRANCH_POLICIES,
  manifestPath: MANIFEST_PATH,
  evidenceDocumentPath: EVIDENCE_DOCUMENT_PATH,
});
