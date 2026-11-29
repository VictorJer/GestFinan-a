# Tasks

## 1. Alinhamento factual e gate documental

- [x] 1.1 Reconciliar em `docs/BACKLOG.md`/`docs/TDD.md` o estado local do PR #55 e o inÃ­cio da FNR-025 como revisÃ£o factual pendente, preservando aprovaÃ§Ãµes anteriores; verificar merge/ancestralidade com Git local e links existentes, sem inferir checks ou publicaÃ§Ã£o.
- [x] 1.2 Conferir a rastreabilidade FNR-025 â†” PRD RNF-01/03/04/09/10 â†” TDD Â§Â§2/5/9/12/14/16/17/20 â†” spec/desenho/tarefas e apresentar os artefatos/revisÃ£o documental para aprovaÃ§Ã£o prÃ©-cÃ³digo; verificar registro explÃ­cito da decisÃ£o antes de iniciar o grupo 2.

**DecisÃ£o de gate (28/11/2026):** o titular aprovou explicitamente no harness a proposta, a spec, o design, as tarefas, o BACKLOG 0.116 e o TDD 0.54 como gate prÃ©-cÃ³digo. A decisÃ£o libera somente o grupo 2 (tarefas 2.1â€“2.3); nÃ£o aceita a implementaÃ§Ã£o, nÃ£o autoriza grupos posteriores, acesso a infraestrutura/serviÃ§os externos, commits, PR, deploy, sync ou arquivamento.

## 2. Imagem e contrato HTTP em contÃªiner

- [x] 2.1 Conferir SDK .NET 10.0.402, imagens SDK/runtime .NET 10 Linux e referÃªncias/digests compatÃ­veis; registrar fonte/referÃªncias sanitizadas em `docs/AMBIENTE.md` e verificar versÃ£o do SDK dentro do estÃ¡gio de build, sem alterar a baseline.
- [x] 2.2 Criar `backend/Dockerfile` multi-stage e `.dockerignore` da raiz para enviar sÃ³ `global.json` e fontes/locks necessÃ¡rios de `backend/`, restaurar em modo bloqueado e publicar Release sem segredos; verificar build real e ausÃªncia de `.env*`, artefatos locais e dados financeiros no contexto/imagem sem expor conteÃºdo sensÃ­vel.
- [x] 2.3 Executar imagem como usuÃ¡rio nÃ£o root e processo principal direto, Production/HTTP 8080 padrÃ£o substituÃ­vel; testar porta padrÃ£o e alternativa, `GET /health` exato e anonimato, OpenAPI/Swagger indisponÃ­veis, e documentar comandos de build/run/stop no guia sem dados reais.

## 3. ConfiguraÃ§Ã£o protegida e ciclo de sessÃ£o

- [x] 3.1 Validar em contÃªiner sem segredos que health continua liveness e login/rota protegida nÃ£o concedem acesso; validar com configuraÃ§Ã£o sintÃ©tica externa e PostgreSQL descartÃ¡vel autorizado que reinÃ­cio mantÃ©m dados e sessÃ£o ainda vÃ¡lida sem volume da API, com testes/saÃ­das sanitizados e registro em `docs/AMBIENTE.md`.
- [x] 3.2 Documentar em `docs/AMBIENTE.md` os nomes das configuraÃ§Ãµes externas, geraÃ§Ã£o protegida de chave JWT de pelo menos 32 bytes, preservaÃ§Ã£o entre reinÃ­cios, rotaÃ§Ã£o coordenada sem chave anterior e Data Protection efÃªmera do reset administrativo; verificar com cenÃ¡rio sintÃ©tico reinÃ­cio sem rotaÃ§Ã£o/rotaÃ§Ã£o e revisar o guia em busca de valores sensÃ­veis.

## 4. Encerramento e recuperaÃ§Ã£o de execuÃ§Ã£o

- [x] 4.1 Testar sinal de encerramento do contÃªiner durante SyncRun sintÃ©tica em PostgreSQL descartÃ¡vel e broker real descartÃ¡vel **apenas quando autorizado e disponÃ­vel**; verificar cancelamento, histÃ³rico preservado, ausÃªncia de sucesso artificial e obrigaÃ§Ã£o/posse recuperÃ¡vel, sem reutilizar volumes, fila ou credenciais preexistentes.

  EvidÃªncia: na pilha descartÃ¡vel `fnr025-g4-shutdown-20261129-02`, login sintÃ©tico HTTP 200 e intenÃ§Ã£o HTTP 202; a mesma execuÃ§Ã£o estava `Running`, tentativa 1, com a chamada ao stub HTTPS suspensa e ativa antes de `docker stop --timeout 45`. O container da imagem API saiu com cÃ³digo 0, sem OOM; o stub confirmou cancelamento. PostgreSQL preservou uma Ãºnica execuÃ§Ã£o em `Pending`, tentativa 1, `PROVIDER_TIMEOUT`, sem `FinishedAtUtc`, com prazo de retry persistido; a lease estava expirada (fencing 1), o marcador de mensagem foi limpo, a fila tinha 0 mensagens prontas/nÃ£o reconhecidas/consumidores e nÃ£o havia outbox nem transaÃ§Ã£o financeira. Reiniciar a mesma imagem sobre o mesmo PostgreSQL e RabbitMQ recuperou a mesma execuÃ§Ã£o: `Succeeded` na tentativa 2 de 3, fencing 2, uma transaÃ§Ã£o sintÃ©tica persistida, sem outbox e sem obrigaÃ§Ã£o pendente. O stub confirmou uma chamada cancelada e a chamada sintÃ©tica subsequente concluÃ­da; apÃ³s parar a API, a fila voltou a 0/0/0. EvidÃªncia sanitizada detalhada em [`docs/AMBIENTE.md`](../../../../docs/AMBIENTE.md), seÃ§Ã£o â€œTarefa 4.1 â€” encerramento da imagem e recuperaÃ§Ã£o pÃ³s-reinÃ­cioâ€. A primeira pilha `-01` nÃ£o foi usada como prova do sinal; sua obrigaÃ§Ã£o de retry foi recuperada antes da limpeza.
- [x] 4.2 Reiniciar a API sobre as mesmas dependÃªncias de teste e verificar retomada/fencing, uma Ãºnica `SyncRun` para a intenÃ§Ã£o e estado final coerente; registrar em `docs/AMBIENTE.md` contagens/limites sanitizados, distinguindo prova local de MQ-P01â€“04 e de operaÃ§Ã£o hospedada. EvidÃªncia: `PostgreSqlRabbitMqSyncRunIntegrationTests` passou 1/1 com PostgreSQL/RabbitMQ descartÃ¡veis reais; hosts `WebApplicationFactory` foram encerrados/reiniciados sobre as mesmas dependÃªncias e a mesma `SyncRun` terminou `Succeeded` na segunda tentativa. Limite: isso nÃ£o reinicia a imagem/processo do contÃªiner.

**Limite identificado antes da prova Docker (29/11/2026):** a integraÃ§Ã£o exercita cancelamento sintÃ©tico e `DisposeAsync()` do host, mas nÃ£o envia sinal Docker ao contÃªiner da API; por isso 4.1 permaneceu aberta naquele ponto. A prova posterior com a imagem estÃ¡ registrada em [`docs/AMBIENTE.md`](../../../../docs/AMBIENTE.md). NÃ£o avanÃ§ar para 5.1 sem autorizaÃ§Ã£o separada.

## 5. VerificaÃ§Ã£o integrada

- [x] 5.1 Executar restore bloqueado, build e testes backend afetados, validaÃ§Ã£o OpenSpec estrita da mudanÃ§a e diff/links; conferir que nÃ£o houve migration/startup automÃ¡tico, alteraÃ§Ã£o de contratos HTTP nem deploy, e registrar somente resultados efetivos e limitaÃ§Ãµes. EvidÃªncia: restore bloqueado passou; build backend passou com 0 avisos/erros; filtro backend sem PostgreSQL/RabbitMQ passou 431/431; OpenSpec estrito, diff whitespace e links locais passaram. RevisÃ£o nÃ£o encontrou migrations no startup, alteraÃ§Ã£o de contrato HTTP ou workflow/deploy. EvidÃªncias e limites em [`docs/AMBIENTE.md`](../../../../docs/AMBIENTE.md), seÃ§Ã£o â€œTarefa 5.1 â€” validaÃ§Ã£o local integradaâ€.

## Workflow follow-up

- ApÃ³s validaÃ§Ã£o e aceite do escopo, solicitar autorizaÃ§Ã£o separada para commits/PR, sync/arquivo e qualquer operaÃ§Ã£o externa conforme o fluxo do projeto; nenhuma tarefa acima autoriza publicaÃ§Ã£o.
