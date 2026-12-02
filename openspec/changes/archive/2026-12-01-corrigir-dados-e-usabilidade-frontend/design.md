# Design

## Context

Ver [proposal.md](proposal.md) para a motivação e as sete deltas em `specs/` para o comportamento. `docs/PRD.md` RF01/03/04/06/08/09/10/12/14/15/16 e `docs/TDD.md` DT-41/42/43/44/50–53/58/59/62 continuam as referências; `docs/BACKLOG.md` FNR-012/015/017/019–023/029/030 reaproveitam entregas anteriores, FNR-040 é a dependência de executor/recuperação e FNR-028 continua validação final. A branch atual `feature/refinar-frontend-prototipo-planejamento` contém o refinamento anterior; seu PR #63 não tem merge declarado no backlog. Conferir base/estado antes de aplicar, sem misturar alterações alheias.

**Confirmado por inspeção, não por consulta real:** `PluggyAccountResponse` contém só ID/tipo/subtipo/item/moeda; `TransactionImportAccount` não contém nome/final; `PluggyTransactionImportReader` descarta esses campos; `FinancialTransactionImportPromoter` cria `CardAccount` com campos opcionais nulos e só atualiza moeda no cartão existente. `CurrentCardsReader` e `CardsController` já projetam `Name`/`LastFour` nullable, e as telas mostram ausência honestamente. `TransactionsController.MapReason` publica 14 códigos `SNAKE_CASE`, mas `TransactionListPage.reasonLabel` procura formas concatenadas; o teste atual inclusive espera “Motivo não reconhecido” para `UNKNOWN_OPERATION_TYPE`. A home mantém “Entre para acessar...” em texto fixo mesmo com `isAuthenticated()`. A tabela atual usa oito colunas e largura mínima de 1500 px. Carteira/simulador exigem ponto nas strings dos campos; a API aprovada exige esse formato e duas casas.

**Relatos/hipóteses ainda não demonstrados:** não há prova local de que a resposta da conta Pluggy contenha nome ou final confiável; o protótipo localizado em `C:/Users/victo/Documents/Codex/2026-11-07/cha/outputs/Finora-prototipo.html` traz somente dados fictícios. A divergência entre o rótulo “Saúde”/“Sem categoria” e o seletor “Alimentação” não está reproduzida com a API real; hipótese forte é a seleção nativa com opções carregadas depois do `[value]`/opção virtual. O tracker encerra polling automático em 60 s, porém `SyncIntentCoordinator`/`canRequestManual` continuam bloqueando execução não confirmada: não se conclui daí que o broker, consumer ou registro persistido esteja travado. Os registros FNR-026/FNR-040 não comprovam executor hospedado nem sincronização real.

## Goals / Non-Goals

**Goals:**
- Tornar verificável o caminho dos campos opcionais do cartão e os limites de proveniência; reconciliar apenas por ID externo já aprovado.
- Reparar correspondência entre dados confirmados e controles/rótulos, preservando organização pessoal e contratos HTTP.
- Permitir leitura rápida da lista/resumo e recuperação observacional da atualização sem ação financeira implícita.

**Non-Goals:**
- Nenhum acesso real à Pluggy, banco pessoal/hospedado, alteração de registros, migration, mudança no contrato JSON monetário, novo endpoint, worker ou deploy nesta proposta.
- Não resolver infraestrutura FNR-040 dentro desta mudança, nem antecipar testes MQ-P01–04 ou aceitar execução travada como concluída; não criar indicadores/somas de gastos, nomes/finais fictícios ou regras novas de compra/competência.

## Decisions

### D1 — Sequência e gates

Executar em três incrementos **após aprovação humana deste planejamento e novo pedido de apply**: A, UI pura (categoria/motivos/home/inputs/apresentação); B, importação de cartão com testes backend/HTTP e revisão da tela; C, orientação e releitura de atualização pendente. C não habilita recuperação do executor: qualquer implementação nessa camada pertence à FNR-040 já em andamento, com gates próprios e revisão dos artefatos de ambas as mudanças se a interface precisar de novo contrato. Alternativa de corrigir tudo num único PR misturaria regressão visual com broker não publicado; rejeitada. Planejamento não altera PRD/TDD aprovados: acrescentar nome e final opcionais aos DTOs internos, snapshot e promoção do cartão conforme D2 já integra o escopo e não exige nova pausa por “novos campos”. Somente campos não previstos, alteração de contrato público, schema/migration, regra financeira, endpoint ou decisão arquitetural fora do escopo aprovado exigem interromper a etapa e submeter revisão documental/artefatos para aprovação antes do código correspondente.

### D2 — Caminho Pluggy → cartão

Identificar primeiro no contrato/documentação de contas o(s) campo(s) opcionais de nome e final **sem consultar a conexão real**; acrescentar somente campos de apresentação comprovados/allowlisted ao DTO de conta, ao snapshot transitório e à promoção. Aceitar final somente se origem fornecer quatro dígitos confiáveis (ou representação mascarada cujo final seja comprovadamente extraível); nunca usar número completo nem guardar/exibir identificadores bancários em logs/testes. Se o provedor não fornecer representação confiável, manter null e informar indisponibilidade; não inventar outro campo nem transformar esta hipótese em sucesso. Na promoção transacional, atualizar identificação não vazia de cartões existentes sem limpar valor confirmado quando campo posterior faltar; criar novos com o que estiver disponível. Reutilizar `CardAccount`, `GET /api/cards` e tela atual, sem mudança de schema/rota. Alternativa de backfill direto, cadastro manual, dedução de ID ou usar nome/final para reconciliação viola RF03/privacidade/identidade e foi descartada.

### D3 — Categoria confirmada e motivos

Reproduzir em teste de componente a ordem GET de movimentos → catálogo, categoria `Saúde` por ID, nulo virtual, catálogo faltante/erro e PATCH seguido de releitura; inspecionar `HTMLSelectElement.value`/`selectedIndex` além de texto. Representar ausência temporária de opção com placeholder desabilitado em vez da primeira opção nativa; vincular a escolha ao ID efetivamente confirmado sem fazer PATCH ao carregar opções, separar rascunho e categoria persistida quando leitura após escrita falhar. Motivos da API são códigos fixos; mapear exatamente os 14 `SNAKE_CASE` no frontend com teste de tabela comparando `TransactionsController.MapReason`, sem mudar os códigos persistidos/HTTP. Desconhecidos reais conservam fallback fixo. Alternativa de selecionar pelo nome, aplicar categoria inicial automaticamente ou flexibilizar qualquer texto remoto descartada.

### D4 — Atualização presa: observar antes de intervir

Usar `GET` protegido do status da `SyncRun` já aceita (`getSyncRunStatus`) e GET do snapshot para distinguir `Pending`, `Running`, terminal e erro de leitura. Na UI, após limite local de polling, permitir reconsulta da **mesma execução** por ação explícita, informando que o limite de 60 s é só de acompanhamento, não timeout da importação; manter bloqueio de nova intenção enquanto aceite/execução persistir e replays somente com a chave original em caso indeterminado. Reproduzir sinteticamente: 202 → pendente por 60 s → GET manual; indisponibilidade do broker/consumer e estado terminal; conferir políticas e testes existentes FNR-013/FNR-040 e registrar diagnóstico sanitizado e gate operacional sem ler/escrever ambiente real. Se a leitura não puder confirmar recuperação por causa do executor suspenso, orientar espera/checagem operacional em vez de liberar botão, cancelar run, criar POST novo ou marcar falha artificial. Alternativa de destravar via relógio local/novo ID criaria duplicação e viola `sync-execution`.

### D5 — Detalhes e visão do protótipo

Preservar **uma** tabela/lista e filtros/contagem/CSV/cobertura. Linha principal: descrição, data explicitada, valor/moeda individual, natureza/situação, categoria confirmada; um controle expansível por movimento revela data técnica/original, motivos, parcela, observação, edição e decisão de recorrência na mesma identidade. Preferir controle semântico nativo para expansão com foco/estado anunciados; usar chave estável do movimento e manter rascunhos por ID no estado atual. Reorganizar painel da visão em cartões compactos de contagens não monetárias, com cobertura e limitações visíveis; detalhes técnicos secundários sem ocultar `Unknown`, filtros ou janela. Referência de tokens/composição em `docs/DESING.md` §§2–5, 6.1/6.3, 7, 9, 11, 13 e HTML fornecido; **não** copiar saldos, gastos, 4821, banco ou gráficos monetários fictícios. Alternativa de transformar cada movimento em cartão duplicado perde paginação/semântica da lista; descartada. Verificar teclado, 560/900 px, zoom e feedback de mutação.

### D6 — Entrada BRL de precisão textual e home

Criar normalização textual compartilhada **só na borda dos formulários** para valores monetários: aceitar `1234,56`, `1.234,56` e a forma canônica pré-existente `1234.56`, exigir exatamente dois decimais, agrupamento `.` correto quando houver vírgula, sem `Number`/`parseFloat`, moeda/símbolo, sinal ou escala implícita; rejeitar `1,234.56`, `1.23,45`, `1,234`, excedentes e forma ambígua. Manter texto editável em rascunho, validar limites com comparação decimal textual/centavos inteiros, enviar apenas strings com ponto e duas casas (`DT-58/59`), manter taxa e prazo conforme contrato atual. Valores canônicos recebidos e cópia da carteira continuam aceitos; resultados vêm da API. A home usa a mesma condição de sessão já usada no link também para a frase, sem GET financeiro. Alternativa de converter BRL em float ou ampliar o parser HTTP viola centavos/compatibilidade e foi rejeitada.

## Risks / Trade-offs

- [A origem não oferece identificação confiável] → manter ambos opcionais, apresentar ausência verdadeira, bloquear alegação de critério de identificação preenchida; verificar contrato/fixtures sem consulta real nesta fase.
- [O select nativo usa primeira opção antes do catálogo] → testes DOM com diferentes ordens de chegada, catálogos parciais e ID nulo, sem PATCH implícito; não confundir texto da linha com valor do controle.
- [Broker suspenso ou obrigação não recuperável] → a UI só observa; FNR-040 mantém gate de recovery e não se declara integração/aceite do executor por teste sintético.
- [Expansão oculta feedback ou muda foco] → manter IDs/chaves e estados de rascunho independentes da expansão, teste de teclado/leitor de tela/zoom e eixos de rolagem em largura estreita.
- [Normalização localizada perde centavos ou aceita formato ambíguo] → parser estrito e testes nos extremos, round-trip da string, sem alteração de DTO JSON nem cálculo financeiro local.

## Migration Plan

Sem migration de schema ou correção automática de dados. A aplicação futura ocorrerá somente por branch/PR com checks aplicáveis; backend compatível com `Name`/`LastFour` nullable existentes. Cartões já persistidos sem identificação continuam assim até importação **normal autorizada e bem-sucedida** que traga dados confiáveis; falha preserva o anterior. Reversão de código não apaga nem transforma dados confirmados; qualquer mudança incompatível observada exige revisão do plano e aprovação antes de publicar. Os gates de publicação/migration da FNR-026 e recuperação da FNR-040 permanecem independentes.
