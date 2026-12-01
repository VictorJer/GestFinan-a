# Proposal

## Why

A entrada pública ainda diz que o Finora está “em preparação” e as telas entregues conservam linguagem operacional repetitiva. O HTML original agora está disponível para orientar um refinamento visual coerente, sem importar seus dados fictícios nem seus cálculos de gastos, adiados no PRD.

## What Changes

- Trocar a home provisória por entrada objetiva: visitantes chegam ao login; sessão local válida encontra acesso destacado à visão geral descritiva (`/area/visao`). A home continua pública e não dispara consultas financeiras.
- Aproximar shell e telas entregues da composição original: sidebar escura, topo claro, marca, hierarquia DM Sans/Manrope, superfícies claras, lavanda, botões, tabelas e ilustração de cartão apenas com campos confirmados da API.
- Unificar apresentação de login, visão geral, cartões/conexão, movimentos, investimentos e simulador; retirar mensagens de etapa de desenvolvimento e redundâncias técnicas sem remover estados de carregamento, erro, vazio, cobertura ou premissas necessárias.
- Preservar sessão/guard, filtros e CSV, categorias/observações/recorrência, avaliação única `on-entry` por sessão no destino existente e cálculos aprovados de carteira/simulador. Movimentos continuam com valores individuais, sem totais monetários.
- Revisar desktop/intermediário/mobile e teclado, foco, contraste e legibilidade. **Mudança de comportamento:** substitui a exigência histórica de avisar na home sobre “entregas posteriores” por acesso às funcionalidades já disponíveis e estados honestos de indisponibilidade.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `web-application-shell`: home útil conforme sessão e apresentação/navegação visual consistente nas telas existentes, substituindo o texto provisório sem alterar os contratos das capabilities financeiras.

## Impact

- Referências: refinamento visual de FNR-019/FNR-023 em `docs/BACKLOG.md` (§7), PRD RF04–RF17 (§8/§13), TDD §§3, 5, 11 e 13, `docs/DESING.md` §§2–5, 7, 9, 11–14 e HTML original em `C:/Users/victo/Documents/Codex/2026-11-07/cha/outputs/Finora-prototipo.html` (consultado nesta preparação).
- Previsão de arquivos: `frontend/src/index.html` (título atual ainda “em preparação”), `frontend/src/styles.css`, `frontend/src/app/app.{html,ts}`, `frontend/src/app/home/home.{html,ts}`, `frontend/src/app/auth/login/login.html`, templates de `frontend/src/app/auth/area/{authenticated-area,dashboard-overview-page,transaction-list-page,investment-portfolio-page,investment-simulation-page}.html` e testes próximos (`app.spec.ts`, `app.routes.spec.ts` e specs das páginas afetadas). Ajustar lógica/rotas somente se indispensável ao encaminhamento da home; não mover `on-entry` da rota `/area`.
- Nenhuma alteração prevista em backend, contrato da API, dependências, dados reais, publicação ou deploy. A revisão da spec e destes artefatos aguarda aprovação humana antes de código.
