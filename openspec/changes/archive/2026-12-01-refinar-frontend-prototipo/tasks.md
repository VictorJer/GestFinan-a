# Tasks

## 1. Entrada e shell compartilhado

- [x] 1.1 Ajustar `frontend/src/index.html`, `home/home.html` e, se preciso, `home/home.ts` para retirar “em preparação”, oferecer login a visitantes e `/area/visao` a sessão válida; verificar em `app.spec.ts`/`app.routes.spec.ts` que `/` não lê finanças nem envia `on-entry`, sessão expirada exige login e login continua entrando por `/area`.
- [x] 1.2 Refinar `frontend/src/styles.css` e `app/app.html` (e `app.ts` somente se necessário) com sidebar escura 232/76 px, topo claro, barra mobile ~65 px, marca, painéis 18 px, roxo/lavanda e foco visível; verificar `app.spec.ts` em navegação desktop/mobile, item ativo, logout e todos os destinos protegidos sem ocultação.

## 2. Telas de acesso e leitura

- [x] 2.1 Ajustar `auth/login/login.html` e `auth/area/dashboard-overview-page.html` para títulos/painéis/ações coerentes e texto breve sem perder ajuda de login, universo filtrado, natureza/situação e cobertura; verificar specs de login e `dashboard-overview-page.spec.ts` com loading, erro e dados anteriores, sem soma de movimentos.
- [x] 2.2 Ajustar `auth/area/authenticated-area.html` para cartão em gradiente com apenas nome/final mascarado/moeda confirmados, estados de conexão e ações reais; verificar `authenticated-area.spec.ts` e testes de rota que ausência de campos não inventa limite/titular/banco, 202 não é conclusão e `on-entry` acontece uma vez por sessão, mesmo após ir à visão e voltar.

## 3. Lista única de movimentos

- [x] 3.1 Refinar `auth/area/transaction-list-page.html` com filtros legíveis, tabela de valores individuais e ações de categoria, observação, recorrência e CSV, retirando jargão repetido; verificar `transaction-list-page.spec.ts`/jornada existente para filtros e exportação, vazio/erro/cobertura, rolagem horizontal e nenhum total monetário nem POST por navegação/filtro.

## 4. Carteira e simulação

- [x] 4.1 Ajustar `auth/area/investment-portfolio-page.html` e `investment-simulation-page.html` com mesma hierarquia de painéis, formulários e resultado, mantendo ajuda essencial de valores manuais e projeção nominal; verificar specs das duas páginas e da jornada que CRUD, resumo autorizado, série/cenários, limites e leitura opcional da carteira não mudaram.

## 5. Conferência integrada

- [x] 5.1 Rodar suíte `npm test -- --watch=false` e `npm run build` em `frontend/`; conferir visualmente ~360, 560, 561, 900, 901 e 1440 px em login/home/visão/cartões/movimentos/investimentos/simulador, com Tab/Shift+Tab, foco, contraste, zoom e menus/estados sem corte; registrar limitações de ensaio sem API/dados reais.
- [x] 5.2 Validar `openspec validate refinar-frontend-prototipo --strict`, revisar diff/documentação e confirmar ausência de backend, dados fictícios e textos de estágio nas telas/título; registrar resultado sem marcar aceite, commit ou deploy.
