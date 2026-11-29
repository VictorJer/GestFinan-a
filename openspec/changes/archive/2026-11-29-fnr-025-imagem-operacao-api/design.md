# Design

## Context

Ver `proposal.md` para a motivação e `specs/api-container-runtime/spec.md` para o contrato. `backend/Finora.Api` é `net10.0`; `global.json` na raiz fixa o SDK 10.0.402, e os projetos usam locks NuGet. Não há Dockerfile nem `.dockerignore` da aplicação. `launchSettings.json` é exclusivo do desenvolvimento em loopback; `Program.cs` compõe host HTTP, autenticação e, se houver configuração válida, MassTransit/outbox e serviço de recuperação. `GET /health` já é liveness independente de banco/Pluggy; OpenAPI/Swagger só existem em Development. A CLI administrativa percorre o mesmo entry point, mas não depende do listener HTTP.

O backlog delimita FNR-025 à imagem, configuração e prova local; Render/Neon, deploy, broker hospedado e seleção do commit pertencem a FNR-026/027. O achado de imagem RabbitMQ/MQ-P01 e os gates de operação hospedada não são resolvidos pela imagem da API. O merge local #55 ainda precisa de reconciliação factual no BACKLOG/TDD antes de afirmar estado da entrega P1.

## Goals / Non-Goals

**Goals:**
- Empacotar somente a API e suas dependências publicadas, com build repetível, porta previsível e processo apto a receber sinal de encerramento.
- Preservar os contratos já implementados de health, fail-closed, sessão e execução recuperável ao rodar no contêiner, sem persistência local da API.
- Estabelecer roteiro de operação e validação local com evidências e limites verificáveis.

**Non-Goals:**
- Provar prontidão de broker/banco por `GET /health` ou inventar novo endpoint para contornar gates.
- Configurar plataforma de deploy, migração de banco hospedado, geração de secrets em pipeline, monitoramento/SLA ou novo worker de sincronização.
- Atualizar versões de framework/dependências ou alterar as regras de negócio de recuperação.

## Decisions

### D1 — Build reproduzível, contexto mínimo e runtime separado

Usar `backend/Dockerfile` com contexto de build na raiz para incluir `global.json` e os projetos/locks de `backend/`; publicar `Finora.Api` em Release após restore bloqueado, em estágio SDK .NET 10 compatível com o SDK fixado, e executar somente os artefatos publicados em imagem ASP.NET Core .NET 10 Linux. Definir `.dockerignore` na raiz com exclusões/allowlist que impeçam o envio de `.git`, frontend, documentação, `openspec`, `.env*`, segredos, `bin/obj`, logs e dados locais ao daemon. Antes do build, verificar disponibilidade, compatibilidade e proveniência das tags/digests escolhidos; não trocar a baseline do SDK para fazer a imagem compilar. Registrar referências efetivas das imagens usadas na evidência de validação. Alternativas: copiar todo o repositório (risco de incluir segredos e artefatos) ou build somente com contexto `backend/` (perde o pin de SDK em `global.json`).

### D2 — Contrato do processo e da porta

Executar `dotnet Finora.Api.dll` via entry point em formato exec, como usuário não root do runtime, sem `dotnet run`, proxy adicional, CLI ou migration no startup. Em Production, usar HTTP interno na porta 8080 por padrão com `ASPNETCORE_HTTP_PORTS`, substituível por configuração explícita no ambiente de execução; publicar somente a porta de teste no loopback do host. O health externo chama a rota existente `/health`; não adicionar ferramenta de shell/curl à imagem só para implementar um Docker `HEALTHCHECK`. Se a plataforma pedir uma porta específica, mapeamento e política de probe serão definidos em FNR-026, sem fixar o nome de uma variável de provedor agora. Alternativas: manter o perfil Development/porta 5080 (expõe documentação e fixa loopback) ou incluir novo probe que consulta dependências (altera semântica de liveness).

### D3 — Segredos, Identity e ausência de estado local

Injetar `ConnectionStrings__Finora`, `Authentication__Jwt__Issuer`, `Authentication__Jwt__Audience`, `Authentication__Jwt__SigningKeyBase64` e, somente para sincronização autorizada, configuração protegida de RabbitMQ/Pluggy pela fonte externa do ambiente; nunca por `ARG`, `ENV` com valores no Dockerfile, build context, imagem ou logs. Para a chave JWT: gerar pelo menos 32 bytes criptograficamente aleatórios, codificar base64 e armazenar externamente; preservar chave, issuer, audience e banco em reinícios sem rotação. Rotação troca a chave de forma coordenada entre instâncias e exige novo login, sem período de aceitação da chave anterior. O reset administrativo atual usa Data Protection **efêmera somente durante a execução do comando**; seu token não é armazenado nem precisa sobreviver ao processo; credenciais e sessões residem no banco. Documentar o mecanismo real e não propor volume de chaves persistentes fictício. Alternativas: gerar chave no startup, embutir secret na imagem ou persistir tokens de reset no filesystem efêmero — todas quebram os contratos aprovados.

### D4 — Shutdown e prova da retomada

Manter o processo da API como PID principal para receber sinal de encerramento normal; não acrescentar wrapper que oculte o sinal. Usar o cancelamento do host/MassTransit e do `SyncRunExecutionRecoveryService`; exercitar com infraestrutura descartável **autorizada** e dados sintéticos: aceitar uma SyncRun, interromper antes de promoção confirmada, reiniciar sobre o mesmo banco/obrigação, aguardar posse/retomada aplicável e confirmar ausência de duplicata, sucesso artificial e perda dos dados anteriores. Incluir cenário de configuração ausente para mostrar health 200 e acesso protegido fechado. A prova deve separar `202` de execução concluída e registrar limites se o broker real ou engine Docker não estiverem disponíveis; teste somente in-memory não vale como prova do transporte. Alternativa: usar `docker stop` com timeout curto como simulação completa — insuficiente para provar persistência/retomada.

### D5 — Evidência e revisão documental

Registrar comandos sem valores sensíveis, host/porta/ambiente, versão/digest efetivos, saída sanitizada de health e testes de ciclo de vida em `docs/AMBIENTE.md`; reconciliar estado do merge #55 em `docs/BACKLOG.md`/`docs/TDD.md` como revisão factual nova, preservando aprovação anterior e sem alegar verificação GitHub. Executar restore/build/testes backend relevantes e validação OpenSpec; checks locais não são checks GitHub. Alternativa: atualizar README como prova de publicação — ele está historicamente desatualizado e FNR-028 prevê sua atualização após evidência hospedada; não usá-lo para afirmar hospedagem em FNR-025.

## Risks / Trade-offs

- [Imagem base ou daemon indisponível; tag mudou] → conferir metadados/digests e testar build real antes de marcar a tarefa concluída; sem Docker, registrar bloqueio da prova de imagem.
- [Contexto de build contém `.env` ignorado pelo Git] → validar a exclusão efetiva de arquivos locais e inspecionar imagem/contexto sem ler/imprimir o segredo.
- [Porta ou host de bind incompatível com execução sem root] → validar processo non-root e o bind dentro/fora da imagem para porta padrão e alternativa; configuração de Render fica em FNR-026.
- [API inicia sem banco mas health responde 200] → distinguir liveness de prontidão; provar falha fechada nos endpoints protegidos e não usar health isolado como aceite da implantação.
- [Broker indisponível bloqueia host ou shutdown não é gracioso] → testar primeiro cenário sem broker, depois ensaio descartável com broker autorizado; preservar/registrar limitação, sem converter MQ-P01 em aceito.
- [Suspensão/timeout da hospedagem interrompe execução] → validar cancelamento e retomada local; viabilidade no plano e gates MQ-P02–04 permanecem para FNR-026/028.

## Migration Plan

1. Preparar imagem e verificações no ambiente local descartável, sem mudanças de schema, sem `Database.Migrate()` e sem acionar sincronização real ou destino hospedado.
2. Revisar as evidências, os limites e os artefatos OpenSpec antes de qualquer encaminhamento por PR; esta entrega não configura deploy automático.
3. FNR-026 definirá configuração protegida, broker/destino, migration administrativa compatível quando aplicável, seleção do commit e rollback da publicação. Em falha local, descartar somente o contêiner de teste criado para a validação; nunca apagar banco, volume, fila ou segredos existentes. Uma imagem anterior pode ser executada somente se compatível com o schema, sem downgrade automático.
