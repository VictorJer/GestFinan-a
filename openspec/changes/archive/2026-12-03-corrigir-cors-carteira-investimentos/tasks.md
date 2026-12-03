# Tasks

## 1. Gate documental FNR-011/FNR-029

- [x] 1.1 Preparar revisões pontuais de `docs/TDD.md` (política CORS versus rotas `PUT`/`DELETE`) e `docs/BACKLOG.md` (correção FNR-011/FNR-029 e limite da prova); verificar diff, links e preservação das aprovações anteriores, sem alterar PRD RF10/RF11.
- [x] 1.2 Apresentar revisões canônicas e artefatos OpenSpec ao titular e obter aprovação explícita antes de editar código; verificar a decisão registrada no harness e deixar pendências explícitas se não houver aceite.

## 2. Política CORS delimitada para carteira

- [x] 2.1 Implementar seleção de política exclusiva para `PUT`/`DELETE /api/investments/{id}` em `FinoraCors` e `FinoraCorsPolicyProvider`, preservando política base e exceção de sincronização; verificar em testes de host que o preflight autoriza o método correto, somente na rota contratada e sem Bearer no OPTIONS.
- [x] 2.2 Ampliar `CorsContractTests` para negar origem vazia/não listada, rota vizinha, cabeçalho desconhecido e `Idempotency-Key` na carteira, além de conservar base/sincronização; verificar execução focal sem PostgreSQL e ausência de novas permissões fora da carteira.
- [x] 2.3 Cobrir `PUT`/`DELETE` efetivos com `Origin` e sessão inválida (401 + challenge + cabeçalho de origem) sem escrita; se houver prova autenticada de sucesso, usar somente fixture sintética descartável e verificar 200/204 mais releitura sem dados do usuário.

## 3. Verificação integrada e encaminhamento

- [x] 3.1 Executar restore locked, build e regressão backend pertinente, validar delta OpenSpec estritamente e `git diff --check`; registrar resultados locais reais e limites, sem alegar teste com dados reais, publicação ou checks GitHub.
- [x] 3.2 Validar Chromium isolado: OPTIONS 204 para PUT/DELETE com IDs sintéticos e Bearers inválidos; OPTIONS diretos preservaram base/sync sem POST efetivo. Auditoria local em transação PostgreSQL `READ ONLY`/`ROLLBACK` não encontrou SyncRun, tentativa, enqueue/outbox, recebimento inbox ou lease desde o restart; não há evidência de execução financeira. RabbitMQ conectou após fallback para User Secrets e a API foi parada; consulta ao management API foi negada com 401, sem ACK ou alteração de container. Mock sem credenciais reproduziu `Access-Control-Allow-Credentials: true` apenas no evento CDP `Preflight`, embora a resposta HTTP direta não tenha o cabeçalho; Kestrel/testes também o omitem. Preservados frontend/containers.

## Workflow follow-up

- Apresentar implementação validada para aceite; commits locais, PR, integração, sincronização das specs e arquivo seguem autorizações e gates próprios do projeto.
