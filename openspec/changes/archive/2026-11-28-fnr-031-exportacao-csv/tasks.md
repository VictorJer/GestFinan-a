# Tasks

## 1. Alinhamento documental e contrato de filtros

- [x] 1.1 Registrar FNR-031 e as decisões novas de CSV/segurança em `docs/BACKLOG.md` e `docs/TDD.md` §11/DT-41 sem reabrir RF13; conferir diff, rastreabilidade PRD RF13 e links, e apresentar a revisão documental para aprovação própria antes do código dependente.
- [x] 1.2 Extrair os seis filtros comuns de `TransactionQueryFilterValidator` e criar query/handler de exportação com `TransactionQueryAccessResolver`, rejeitando `page`/`pageSize`; testar filtros literais, datas/UUID/situação inválidos, cartão alheio/inexistente, categoria alheia e estados 400/404/409, mantendo testes da lista/dashboard verdes.

## 2. Leitura PostgreSQL do conjunto inteiro

- [x] 2.1 Criar interface e adapter de leitura de exportação com predicado compartilhado, anotação/categoria permitida, ordenação estável e enumeração incremental em snapshot único; provar em testes PostgreSQL descartável que mais de 100 linhas, empates, datas nulas, filtros combinados e movimento alheio não perdem/duplicam linhas nem expõem categorias alheias.
- [x] 2.2 Testar concorrência durante a exportação, cancelamento e indisponibilidade antes de servir bytes, sem saída truncada tida como sucesso e sem `SyncRun`/consulta a broker/provedor; comparar a seleção exportada com o conjunto filtrado da API em snapshot estável.

## 3. CSV e fronteira HTTP

- [x] 3.1 Implementar serialização incremental UTF-8 BOM/`;`/CRLF, cabeçalho fixo, nove colunas, datas ISO, decimal invariant de duas casas e defesa de fórmulas em texto; testar bytes, valores/moedas/sinais, ausências, separadores, aspas, quebras, espaços/controles iniciais e todas as quatro iniciações de fórmula.
- [x] 3.2 Materializar CSV em arquivo temporário privado com remoção em sucesso/falha/cancelamento; testar limpeza, seleção vazia e erro antes de disponibilizar resposta, sem buffer de toda a exportação em memória.
- [x] 3.3 Expor `GET /api/transactions/export` em `TransactionsController`, documentar no OpenAPI Bearer/CSV/anexo, nome fixo e `no-store`; testar HTTP 200 com cabeçalho e todas as linhas, 401 revogada/com challenge, 400/404/409/503 sanitizados, proteção contra vazamento e ausência de mudança nos GETs existentes.

## 4. Download na lista protegida

- [x] 4.1 Adicionar cliente HTTP para Blob CSV com Bearer, parâmetros apenas dos filtros aplicados e validação de content-type/cabeçalho; testar pedido sem `page`/`pageSize`, falha de contrato, 401/403 e ausência de divulgação de resposta bruta.
- [x] 4.2 Integrar ação e estado de download em `transaction-list-page`/`transaction-list-state`, com teclado, foco, texto de progresso/erro, URL temporária liberada e cancelamento por troca de sessão/rota; testar página posterior, rascunho não aplicado, seleção vazia, resposta tardia e repetição somente do GET, sem sincronização implícita.

## 5. Verificação integrada da mudança

- [x] 5.1 Executar restore/build e suítes backend sem PostgreSQL e com PostgreSQL descartável, suíte/build frontend, validação estrita OpenSpec da mudança e das specs principais, diff/links; registrar resultados reais, limites (sem provedor/hospedagem) e pendências para revisão sem marcar FNR-028 ou gates P0/MQ como concluídos.

## Workflow follow-up

- Apresentar proposta, duas delta specs, design e tarefas para aprovação humana pré-código; arquivos completos não autorizam `/opsx-apply` automaticamente.
- Após implementação validada e aceite próprio, encaminhar commits locais com committer e PR conforme autorizações explícitas; sincronizar specs e arquivar após o aceite, respeitando a revisão/integração exigidas pelo projeto.
