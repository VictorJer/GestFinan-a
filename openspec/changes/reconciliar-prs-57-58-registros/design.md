# Design

## Context

Ver [proposal.md](proposal.md). A consulta GitHub de 30/11/2026 confirmou PR #57 `MERGED` em `0322268260f977218fb7861443dbf30d55fceb5a` (head `fed3f35`, 17:02:41 UTC) e PR #58 `MERGED` em `f52102c5b0d6e5a8becd147d45a831909f80997e` (head `2f85e41`, 17:20:26 UTC). Cada PR reportou os três jobs `SUCCESS` para seu próprio head e `reviews: []` na consulta; nenhum desses fatos comprova publicação ou aceite da implementação. `origin/main` local aponta para `f52102c`; na fotografia anterior à criação desta branch, `main` local estava dois commits de merge à frente mas com árvore idêntica à de `origin/main`. Isso não requer reset, push ou limpeza de commits.

Os registros atuais em `docs/BACKLOG.md` e `docs/TDD.md` descrevem o PR #57 como aberto; a linha corrente FNR-026 do backlog ainda atribui uma aprovação GitHub obrigatória a `main`, embora outra seção registre a alteração da política. O OpenSpec indica FNR-026 em 7/15 e FNR-040 em 3/13; a linha corrente FNR-040 no backlog mantém 0/12 como fotografia inicial. `docs/AMBIENTE.md` contém fotografia operacional anterior à nova proteção; as duas mudanças ativas incluem referências ao review exigido e ao PR #57 aberto. O histórico antigo não deve ser reclassificado como falso.

## Goals / Non-Goals

**Goals:** produzir uma fotografia posterior rastreável por fonte, momento, PR, head e merge; deixar consistentes os resumos correntes sem apagar os estados históricos; separar checks de PR, checks de `main`, decisão humana, migration e deploy.

**Non-Goals:** definir o mecanismo substituto do gate humano de FNR-026 3.2, validar recuperação Neon/CloudAMQP, executar operações Git externas, alterar `ci.yml`, código, schema ou configuração hospedada, conceder novo aceite humano.

## Decisions

### D1 — Adição factual, sem reescrita retroativa

Introduzir revisão factual posterior em BACKLOG e TDD (aprovação documental própria pendente) e uma seção de evidências em AMBIENTE. Nas linhas de estado corrente FNR-026/040 e nos trechos correntes dos artefatos OpenSpec, substituir apenas qualificações prospectivamente incorretas ou acrescentar nota posterior que identifique a fotografia anterior. Manter a linha 0.121/0.59 e demais revisões históricas como registros datados, sem atribuir-lhes aprovação nova. Alternativa rejeitada: substituir em massa ocorrências de `OPEN`, `REVIEW_REQUIRED` e 0/12, apagando a cronologia e atribuindo evidência nova a medições antigas.

### D2 — Fonte e granularidade explícitas

Usar os merges e checks consultados nos PRs #57/#58 como prova de integração dos respectivos PRs, não do deploy FNR-026; registrar `reviews: []` sem denominar o aceite no harness como review formal. Distinguir o head do PR (`fed3f35`/`2f85e41`), os merges (`0322268`/`f52102c`), a referência `origin/main` local e a árvore da `main` local observada. Para checks do push em `main` ou para o estado Render/Neon, somente registrar sucesso/configuração se houver nova consulta específica; caso contrário manter a prova como não verificada. Alternativa rejeitada: extrapolar o check verde do PR ao SHA de merge ou converter merge em publicação.

### D3 — Gates e progresso independentes

Conservar FNR-026 7/15 e FNR-040 3/13 sem marcar qualquer tarefa por reconciliação de texto. Registrar FNR-026 2.3/2.4, 3.2, 4.1–4.4 e 5.2 abertas; FNR-040 1.3, 2.1–2.4 e validação hospedada abertas. Ausência de exigência de review formal no GitHub não satisfaz o bloqueio humano equivalente de revisão/migration antes de ativar `FNR_026_RENDER_DEPLOY_GATE`; ausência de migration no PR #57 não fecha o preflight/schema do primeiro deploy. Alternativa rejeitada: concluir tarefas de produção por haver PR integrado sem implantação verificada.

## Risks / Trade-offs

- [Documentação pode ficar divergente novamente após outros merges] → consultar fontes no início do apply, datar as evidências e evitar linguagem de estado absoluto em fotografias históricas.
- [Aprovação histórica confundida com revisão da nova versão] → preservar versões e estados de aprovação, marcar a revisão factual posterior como pendente até decisão explícita.
- [Descrição de checks ou configuração como prova de deploy] → registrar separadamente SHA e escopo de cada check e manter status hospedado como não verificado quando não consultado.
- [Novo planejamento concorre com FNR-026/040] → limitar a mudança nova à reconciliação de documentação; não absorver tarefas técnicas nem alterar deltas de comportamento.

## Migration Plan

Não há migration de banco ou implantação. Durante o apply autorizado, conferir novamente referências Git/GitHub, atualizar os documentos na feature branch e validar links, diff e OpenSpec estrito. Se algum fato remoto tiver mudado, registrar a nova fotografia sem apagar a anterior. Submeter o resultado a revisão documental própria antes de qualquer encaminhamento Git autorizado; nenhum rollback operacional é requerido para alterações apenas textuais.
