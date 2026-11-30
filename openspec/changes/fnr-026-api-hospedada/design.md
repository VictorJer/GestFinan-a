# Design

## Context

Ver [proposal.md](proposal.md) e [hosted-api-delivery](specs/hosted-api-delivery/spec.md). O merge `f238ebd` (PR #56) está em `main`/`origin/main` locais, mas BACKLOG 0.117/TDD 0.55 ainda são fotografias anteriores e carecem de revisão factual; não há prova de publicação. `backend/Dockerfile` já empacota a API para Production; `.github/workflows/ci.yml` roda três jobs em PR e push de `main` sem deploy, e o histórico registra ausência de required checks configurados. `FinoraDbContextFactory` lê `ConnectionStrings__Finora` para migrations explícitas; `Program.cs` não migra no startup. `appsettings.json` restringe `AllowedHosts` a loopback e CORS está fechado por padrão. Sem configuração RabbitMQ completa, a composição da API não registra consumer nem aceita intenções de sync.

## Goals / Non-Goals

**Goals:**

- Fazer o deploy da API em revisão exata de `main` apenas após a seleção dos três checks com sucesso efetivo e preflight/migrations previamente aprovados, sem caminho nativo concorrente.
- Preservar schema, chaves, sessão e dados entre reinícios; provar o acesso de titular de ensaio no destino sem expor identidade ou payloads.
- Separar liveness da disponibilidade de banco, broker e provedor e documentar ações seguras diante de falhas.

**Non-Goals:**

- Broker hospedado, consumidor funcionando continuamente, integração Pluggy real, Cloudflare Pages, alterações de contrato financeiro ou aceite do marco FNR-028.
- Nova migration de domínio por causa da hospedagem; provisionamento de usuário/finanças reais sem autorização específica.

## Decisions

### D1 — Uma única fonte de deploy, commit exato e falha fechada

Criar serviço Docker Render com contexto na raiz e `backend/Dockerfile`; desligar auto-deploy nativo **antes da primeira publicação**. Um workflow de publicação separado dos jobs de CI reage somente ao sucesso do workflow `Finora CI` no `push` de `main`; usa API GitHub com permissões mínimas para confirmar repositório/evento/SHA, identidade do HEAD de `main` e conclusão `success` (não `neutral`/`skipped`) dos três jobs `backend-no-postgres`, `backend-postgres` e `frontend` **para o mesmo SHA**. Conferir também o gate humano de revisão/PR e o registro da migration aplicável antes de permitir a integração: se a proteção de branch não puder garantir isso, não ativar deploy automatizado até adotar um bloqueio equivalente aprovado. O workflow não executa código do PR com segredo de deploy. Usar API Render com commit explícito, auto-deploy desabilitado, token protegido e confirmação de término, sem publicar URL do token; limitar permissões e nunca registrar payload sensível. Serializar publicações com concorrência por serviço, comparar HEAD e última revisão aprovada imediatamente antes do acionamento e não deixar publicação antiga substituir uma mais nova. Falhas/ausência de checks ou revisão desconhecida interrompem o acionamento. Alternativas: auto-deploy `On Commit` ignora gates; `After CI Checks Pass` do Render admite conclusões `neutral`/`skipped`, insuficiente para as guardas estritas do CI; deploy manual perde o gatilho automático exigido pelo TDD. Confirmar na implementação as opções atuais da API Render e a forma de consultar o deploy antes de fixar chamadas.

**Revisão de D1 (30/11/2026; aprovação documental própria pendente):** o titular escolheu retirar a aprovação GitHub obrigatória e a aprovação do último push para permitir PR de autor único. Manter PR obrigatório, os três checks estritos e a proteção de administradores. A ausência de review formal deixa de impedir o merge, mas não constitui revisão humana aprovada. O bloqueio equivalente de revisão/migration exigido por D1/DT-61 ainda não foi definido nem verificado; manter o gate Render desabilitado e a tarefa 3.2 aberta, sem declarar a entrega hospedada pronta.

**Fotografia observada antes das integrações (30/11/2026):** a consulta de política então registrada confirmou zero aprovações obrigatórias e última aprovação desabilitada, preservando PR obrigatório, três checks estritos e aplicação da proteção a administradores. Naquela fotografia, o PR #57 estava aberto e mergeável após checks; isso não comprovava o bloqueio humano equivalente nem habilitava o deploy FNR-026.

**Estado factual posterior (30/11/2026):** PR #57 foi integrado pelo merge `0322268` (head `fed3f35`) e PR #58 pelo merge `f52102c` (head `2f85e41`). Cada PR reportou `SUCCESS` nos três jobs do próprio head; as consultas retornaram `reviews: []`. A configuração ativa de proteção não foi reconsultada nesta atualização, e os resultados não comprovam checks do merge ou publicação. FNR-026 continua em 7/15; permanecem abertos o gate humano equivalente de revisão/migration, a tarefa 3.2 e os gates operacionais registrados nas tarefas. Nenhuma aprovação documental ou prontidão hospedada é inferida.

### D2 — Destino de banco e migrations com autorização separada

Criar destino Neon isolado do banco local, verificar major/versão, limite de conexões e compatibilidade com Npgsql/EF Core antes de tocar schema. Preferir conexão direta com TLS e verificação do host para a factory de migration e, inicialmente, para o runtime único da API; manter papéis/credenciais distintos e mínimos, sem incluir URLs ou senhas em workflow de testes. Pooler transacional pode ser avaliado depois de provar a compatibilidade de transações/Identity/outbox; não presumir que a conexão `postgresql://` da console é aceita diretamente pela factory Npgsql (espera string em formato Npgsql). Configurar `ConnectionStrings__Finora` somente em fonte protegida separada por função; `FINORA_TEST_CONNECTION_STRING` continua exclusivo de fixtures locais descartáveis. Antes de cada alteração no destino: autorização operacional específica, conferência sanitizada de host/database/major/histórico e backup/restauração verificáveis, script/diff da migration e compatibilidade com a versão anterior ativa. Executar `dotnet-ef database update` administrativamente pela factory de Infrastructure, usando credencial direta do destino validado; verificar migrations aplicadas antes de liberar merge/deploy. Em falha/incerteza, parar: não aplicar downgrade destrutivo automático nem substituir a versão ativa. Alternativas: migration no startup ou pipeline pós-merge violariam a ordem do TDD; pooler na migration pode quebrar estado de sessão.

### D3 — Configuração de hospedagem e provas mínimas

No Render, usar variáveis protegidas `ConnectionStrings__Finora`, `Authentication__Jwt__Issuer`, `Authentication__Jwt__Audience` e `Authentication__Jwt__SigningKeyBase64`, com chave aleatória estável por ambiente (>=32 bytes), `AllowedHosts` para host definitivo, `ASPNETCORE_ENVIRONMENT=Production`, porta HTTP configurável e health HTTP `/health`. HTTPS termina na plataforma; validar requisições externas HTTPS e TLS da conexão Neon, sem desabilitar validação de certificado. Manter CORS fechado até a origem Cloudflare aprovada na FNR-027. Sem broker, não configurar `Messaging__RabbitMq__*`: a composição existente deixa SyncRun indisponível e não inicia consumer. Um titular de ensaio só pode ser provisionado por comando administrativo autorizado depois das migrations; validar login, leitura protegida, 401 anônimo, reentrada após suspensão e negação sanitizada durante falha de banco, sem registrar credenciais/PII. Nunca interpretar 200 de `/health` como integração funcional. Alternativas: chave efêmera quebra tokens em reinício; host wildcard/permitir todas as origens amplia exposição; simular broker como prova hospedada mascara gate MQ.

## Risks / Trade-offs

- [Render Free pode suspender a instância; broker não a desperta] → testar primeira requisição após inatividade, registrar latência observada sem prometer disponibilidade contínua; manter MQ/FNR-028 abertos.
- [CI sem required checks e auto-deploy nativo podem publicar antes do gate] → conferir configurações reais, exigir bloqueio efetivo antes de ativar workflow e provar cenários de check faltante/falho/ignorado e SHA obsoleto.
- [Migration aplicada antes do merge enquanto a versão antiga está ativa] → revisar compatibilidade aditiva e backup antes de aplicar; em falha não integrar, conservar banco e plano de recuperação; sem rollback destrutivo implícito.
- [Conexões diretas atingem limites de plano; TLS/CA variam] → medir limites do destino e conexões, parametrizar de forma compatível após ensaio; nunca diminuir segurança TLS para passar no teste.
- [Neon MCP está somente leitura neste ambiente] → provisionamento e migrations exigem operador/canal autorizado fora dessa integração; ausência de acesso bloqueia tarefas operacionais sem simular execução.
- [Sem broker não há prova de sync hospedada] → registrar exatamente os fluxos verificados e manter MQ-P01–04 e FNR-028 pendentes.

## Migration Plan

1. Em feature branch, reconciliar status local PR #56 e TDD/BACKLOG; obter aprovação específica do desenho e das revisões antes de trabalho dependente. Validar configuração, testes e workflow com destinos sintéticos/descartáveis; não usar Neon como banco de CI.
2. Antes de serviço público: obter autorização externa para criar Neon/Render, conferir major, custos/limites, destino, plano de recuperação e segredos sem copiá-los ao Git. Preparar Neon isolado e schema por processo administrativo, com backup quando aplicável; provisionar identidade de ensaio apenas com autorização.
3. Para qualquer migration necessária a uma versão dependente, após revisão e checks do PR e **antes do merge**, aplicar/verificar no banco destino mantendo compatibilidade com a versão ativa. Se falhar ou o destino estiver incerto, suspender merge/deploy; restaurar somente pelo plano autorizado.
4. Com serviço Render pronto, auto-deploy nativo desligado e gates de branch/revisão verificados, integrar via PR; aguardar checks do SHA em `main` e disparar o deploy exato e serializado. Confirmar revisão implantada, liveness, login/negação/leitura e recuperação observável. Para primeira publicação, preparar schema e configuração antes de habilitar o endpoint; não assumir que a criação de serviço é inerte.
5. Se o deploy falhar, manter a versão anterior quando possível e investigar sem reenviar versão obsoleta. Reverter aplicação só para commit compatível com o schema presente e com novo gate/checks; não fazer downgrade automático do banco. Registrar evidências sanitizadas e bloqueios.

## Open Questions

- Nome/ID do serviço, região, endpoint, major oferecido e limites efetivos dos planos são dados operacionais a conferir no preflight autorizado; não alteram os requisitos ou a estratégia de publicação.
