# Proposal

## Why

A FNR-025 entregou a imagem verificável da API, mas não há banco nem serviço publicados com um processo que impeça deploy de código não validado ou migration fora de ordem. A FNR-026 prepara a publicação controlada da API em Render com PostgreSQL Neon, mantendo os gates de mensageria e da entrega funcional hospedada separados.

## What Changes

- Configurar o destino Neon e o serviço Docker Render com TLS, configuração protegida e acesso restrito ao titular, sem incluir credenciais ou dados reais no repositório.
- Estabelecer preflight de compatibilidade de PostgreSQL, backup/recuperação e migrations administrativas explícitas antes da integração que disparar versão dependente; impedir publicação quando preflight, migration ou checks exigidos falharem.
- Acionar publicação automatizada somente para o commit de `main` cujos checks aplicáveis tenham sucesso, sem auto-deploy paralelo ou sobrescrita por versão antiga; registrar commit efetivamente publicado.
- Verificar em ambiente hospedado liveness, login, negação de acesso sem sessão, leitura protegida e falhas/recuperação, com evidências sanitizadas; não confundir `/health` com prontidão de banco ou broker.
- Tratar broker RabbitMQ hospedado como dependência/gate externo: não provisionar broker nesta mudança nem declarar sincronização, importação ou recuperação hospedada aceitas enquanto não houver transporte validado.

## Capabilities

### New Capabilities

- `hosted-api-delivery`: publicação controlada da API hospedada, esquema do banco administrado antes do deploy, segurança operacional e evidência de acesso no destino.

### Modified Capabilities

Nenhuma: os requisitos de `api-container-runtime`, `financial-data-persistence`, `authenticated-sessions` e `sync-execution` permanecem como estão; esta mudança adiciona garantias de entrega hospedada, não altera os contratos existentes.

## Impact

- FNR-026 (dependências FNR-024/025), PRD RNF-01/02/03/04/09/10 e TDD §§2/5/9/12/14/16/17/20; reconciliar o merge local do PR #56 no backlog antes do gate pré-código, sem inferir deploy ou checks atuais.
- Infraestrutura/integração Render e Neon, processo de migrations EF Core, configuração externa da API, pipeline de publicação posterior ao CI e guia operacional/evidências em `docs/AMBIENTE.md`; código de domínio e contratos HTTP permanecem inalterados salvo ajuste mínimo de hospedagem justificado.
- Fora do escopo: publicar Angular/Cloudflare (FNR-027), prover RabbitMQ hospedado ou fechar MQ-P01–04, coleta Pluggy real, aceite de FNR-020/021-M-03 e validação final P0/P1 hospedada (FNR-028). Planejamento não autoriza provisionamento, acesso a dados persistentes, migrations, deploy, commits ou PR.
