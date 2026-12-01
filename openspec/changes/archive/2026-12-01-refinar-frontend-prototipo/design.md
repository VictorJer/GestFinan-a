# Design

## Context

Ver [proposal.md](proposal.md). O HTML original foi lido: shell com sidebar escura de 232 px, topo claro, conteúdo até 1.480 px, painéis de borda fina, botão roxo, cartão em gradiente, tipografia DM Sans/Manrope, sidebar compacta até 900 px e barra inferior até 560 px. `docs/DESING.md` §§4–5/9/13 confirma e limita a adaptação: o protótipo usa valores, banco, pessoa e indicadores fictícios. Hoje `app.html` já contém navegação responsiva e `styles.css` já define tokens; `home.html` e o título de `index.html` ainda são provisórios. `AuthenticatedAreaPage.ngOnInit` em `/area` emite a avaliação `on-entry`; `/area/visao` só consulta resumo, e o login já conduz à área autenticada.

## Goals / Non-Goals

**Goals:** Reusar shell/tokens/componentes existentes e tornar a home/identidade coerentes com os fluxos efetivamente entregues; melhorar hierarquia visual e concisão sem perder a informação obrigatória nem alterar os contratos das [delta specs](specs/web-application-shell/spec.md).

**Non-Goals:** Copiar o HTML/JS de demonstração, criar nova home com dados financeiros, importação, indicadores de renda/gasto, navegação de protótipo sem rotas, recursos de privacidade visual não aprovados ou alterar backend/contratos/cálculos.

## Decisions

1. **Home como escolha de rota, não redirecionamento automático.** `home.html` oferece “Entrar” se visitante e “Abrir visão geral” (`/area/visao`) se já autenticado; não consulta API nem monta o componente de `/area`. O login conserva seu destino atual `/area`, onde a única avaliação de entrada continua coordenada por sessão. Alternativa rejeitada: redirecionar `/` para a visão ou mover `on-entry` ao shell/visão (poderia suprimir/duplicar a intenção). Atualizar título de `index.html` e asserções de navegação.
2. **Refinar a base existente, sem nova biblioteca.** Ajustar `frontend/src/styles.css` e o markup de `app.html`: navegação lateral ~232 px em desktop, ~76 px na faixa intermediária e barra inferior ~65 px no mobile; topo ~80 px desktop; conteúdo com largura útil até ~1.480 px, painéis 18 px, separação ~22 px, borda `#EAECF2`, fundo `#F6F7FB`, navegação `#20222F`, ação `#7850CF` e superfície lavanda `#F0EAFA`. Preservar os tokens de contraste já ajustados e as fontes declaradas com fallback; não introduzir CDN/fontes externas apenas para fidelidade. Alternativa rejeitada: copiar o CSS/DOM monolítico e os controles fictícios da referência.
3. **Composição por informação real.** Ajustar cabeçalhos, cartões e tabelas nos templates de login, visão, cartões, lista, carteira e simulador, reaproveitando estilos/tokens em vez de duplicar lógica. Ilustração de cartão usa gradiente e somente nome/final/moeda autorizados; campos ausentes dizem “Não disponível”, sem bandeira, saldo, limite ou titular inventados. Visão mantém contagens/cobertura e link à única lista; lista mantém filtros/valores individuais e CSV, sem total; carteira e simulação mantêm apenas resumos/cálculos já aprovados. Alternativa rejeitada: replicar quatro indicadores, rosca/histórico de gastos e saldo do HTML.
4. **Microtexto com estado preservado.** Remover slogans de estágio e explicações de infraestrutura repetidas, preferir rótulos de ação e ajuda contextual curta; manter junto ao dado as ressalvas que mudam sua interpretação (origem da data, universo filtrado, cobertura, sucesso anterior versus falha, caráter nominal da simulação), além de autenticação, carregamento, erro, vazio e recuperação. Alternativa rejeitada: esconder avisos ou trocar indisponibilidade por “sem dados”.
5. **Responsividade/a11y acima da fidelidade literal.** Conferir ~360/560/561/900/901/1440 px: tabela de movimentos com rolagem horizontal própria, menus sem destinos ocultos, indicadores/formulários reorganizados sem alterar ordem de leitura. Foco destacado em sidebar escura e superfícies claras, labels e estado ativo textuais/acessíveis, controles tocáveis e texto auxiliar legível (não copiar 8–11 px do protótipo); sem animação essencial. Alternativa rejeitada: ocultar opções mobile do HTML ou reduzir fonte até caber.

## Risks / Trade-offs

- [Fonte/cores originais podem não se reproduzir exatamente em cada dispositivo] → manter fallback sem chamadas a terceiros e conferir contraste/legibilidade em viewport real antes do aceite visual.
- [Novo acesso à visão pode ser confundido com “entrada” e alterar sincronização] → manter destino do login em `/area` e testar sequências home → login → `/area` → visão → cartões, incluindo número de POSTs `on-entry` por sessão.
- [Enxugar textos pode esconder cobertura, dado anterior ou premissa de cálculo] → revisar explicitamente erros, indisponibilidade, vazio e dados parciais em cada página com respostas sintéticas; manter avisos perto do conteúdo.

## Migration Plan

Sem migration. Entregar somente frontend após aprovação, testes/build, revisão visual e checks do PR aplicáveis; para reverter, restaurar apenas esta camada visual mantendo rotas, estado e contratos preservados. Sem autorização nesta etapa para commit, PR ou deploy.
