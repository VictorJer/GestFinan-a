# Proposal

## Why

A entrada em `/area` sempre envia a intenção automática `on-entry`; por isso, uma validação que precisa executar somente uma atualização manual pode disparar primeiro uma intenção distinta e obter `not_required`. Um modo explícito, restrito a loopback, permite validar uma única intenção manual sem alterar o comportamento padrão da aplicação.

## What Changes

- Aceitar `syncMode=manual-only` somente em URLs servidas por `localhost`, `127.0.0.1` ou loopback IPv6 (`::1`); sem o parâmetro exato, com valor inválido ou fora desses hosts, manter a avaliação automática atual.
- Preservar somente esse parâmetro reconhecido entre o login e a entrada protegida, inclusive no redirecionamento de visitante, sem transportar outros parâmetros da URL.
- No modo local, suprimir a intenção `on-entry` durante a geração autenticada atual, inclusive ao reabrir `/area`; conservar os GETs, o botão manual, a idempotência, o acompanhamento da mesma `SyncRun` e os tratamentos de falha existentes.
- Identificar visualmente o modo de validação local e testar a não regressão do comportamento automático padrão.
- Não alterar API/backend, política do servidor, dados persistidos, execução no startup ou integração/deploy.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `web-card-connection`: acrescentar uma exceção local explicitamente opt-in para suprimir `on-entry`, preservando a avaliação automática padrão e a intenção manual existente.

## Impact

- Frontend Angular: roteamento/guard de sessão, redirecionamento de login, `AuthenticatedAreaPage` e `SyncIntentCoordinator`, com testes focados nas rotas e intenções HTTP.
- Documentação técnica: registrar a opção temporária loopback-only no TDD sem alterar o contrato padrão de sincronização; rastrear o suporte como mudança separada, sem novo ID funcional.
- Nenhuma alteração de endpoint, dependência, migration, banco, broker ou configuração hospedada. A validação real subsequente continuará exigindo uma única ação manual autorizada e evidência sanitizada, fora dos testes sintéticos desta mudança.
