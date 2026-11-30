# Proposal

## Why

Os registros correntes ainda descrevem o PR #57 como aberto e a política anterior de review como vigente, embora #57 e #58 tenham sido integrados. Isso dificulta distinguir fatos posteriores, evidências históricas e gates de publicação ainda pendentes nas FNR-026/040.

## What Changes

- Reconciliar o estado Git/GitHub dos PRs #57/#58 e o progresso OpenSpec real nas referências canônicas, sem reescrever fotografias históricas.
- Registrar em BACKLOG, TDD e AMBIENTE os commits, checks observados e limites da evidência, separando integração por PR, estado da `main` local, aceite humano, migration e deploy.
- Atualizar somente as afirmações de estado corrente nos artefatos existentes FNR-026/040 que se tornaram incorretas; preservar tarefas, aprovações e gates que não foram atendidos.
- Não alterar comportamento do produto, configuração operacional, regras de proteção, código de aplicação ou specs de requisitos; `skip_specs: true` registra a natureza documental desta mudança.

## Capabilities

### New Capabilities

Nenhuma. Não há comportamento novo a especificar.

### Modified Capabilities

Nenhuma. Os requisitos de `api-container-runtime` e `sync-execution` e as deltas ativas de FNR-026/040 permanecem inalterados.

## Impact

- Item principal: reconciliação documental do backlog FNR-026 com referências à FNR-040 e aos PRs #57/#58; sem iniciar a execução de FNR-040 como segunda mudança principal.
- Documentos afetados no futuro apply: `docs/BACKLOG.md`, `docs/TDD.md`, `docs/AMBIENTE.md`, `openspec/changes/fnr-026-api-hospedada/design.md`, `openspec/changes/fnr-026-api-hospedada/tasks.md` e `openspec/changes/rabbitmq-executor-free-stack/tasks.md`.
- Não há migration, deploy, provisionamento, atualização de branch protection, sincronização financeira, alteração de PRD ou spec consolidada, sync/arquivo de mudanças existentes, ou autorização implícita de operações Git externas.
