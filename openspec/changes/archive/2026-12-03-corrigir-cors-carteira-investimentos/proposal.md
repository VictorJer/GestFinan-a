# Proposal

## Why

Ao confirmar a exclusão na carteira manual local, o navegador mostra falha de conexão e mantém a posição. O preflight reproduz o bloqueio: a API anuncia apenas `GET`, `POST` e `PATCH`, enquanto o contrato já implementado da FNR-029 usa `DELETE` para excluir e `PUT` para editar; `GET /health` 200 não detecta esse problema.

## What Changes

- Permitir o preflight CORS de `PUT` e `DELETE` somente nas rotas de item `/api/investments/{id}` para origens explicitamente configuradas, com os cabeçalhos já necessários (`Authorization` e `Content-Type` quando aplicável).
- Preservar a política base para outras rotas, a exceção `Idempotency-Key` exclusiva dos POSTs de sincronização, autenticação, titularidade e respostas HTTP existentes.
- Adicionar regressões de preflight e das respostas efetivas, sem usar nem excluir dados financeiros reais; validar também, em ambiente local seguro e com consentimento próprio, a navegação real após a implementação.
- Reconciliar no TDD e no backlog o contrato CORS com os endpoints de carteira existentes, preservando o histórico aprovado e submetendo qualquer revisão nova a aprovação própria antes do código dependente.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `api-access-boundary`: permitir no navegador as operações autenticadas de edição/exclusão da carteira por uma concessão CORS restrita à rota e ao método, sem ampliar a política geral nem a chave de idempotência.

## Impact

- Rastreabilidade: FNR-011 (fronteira CORS), FNR-029 (carteira manual), PRD RF10/RF11 e TDD §§5/11 (contrato de rotas), §11 (CORS). Não há novo requisito funcional ou ID de backlog.
- Implementação futura: `backend/Finora.Api/Cors/FinoraCors.cs`, `FinoraCorsPolicyProvider.cs` e testes de contrato em `backend/tests/Finora.Api.Tests/CorsContractTests.cs`; frontend e endpoints de investimento permanecem inalterados.
- Não envolve migration, alteração de investimento, sincronização, Pluggy, broker, publicação ou operação em banco persistente nesta preparação.
