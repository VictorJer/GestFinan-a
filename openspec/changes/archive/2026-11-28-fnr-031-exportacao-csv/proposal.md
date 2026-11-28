# Proposal

## Why

A lista de movimentos já permite filtrar e paginar, mas ainda não oferece o arquivo CSV previsto no RF13: salvar apenas a página visível perderia parte do conjunto autorizado. FNR-031 conclui o terceiro complemento P1 previsto antes da primeira publicação, sem confundir exportação do histórico persistido com cobertura bancária integral.

## What Changes

- Acrescentar `GET /api/transactions/export` protegido, com os mesmos filtros da lista, sem parâmetros de paginação, para retornar CSV de todos os movimentos próprios correspondentes ao filtro.
- Publicar colunas estáveis de movimentos individuais, datas, moeda e valores, com escaping de CSV e neutralização de texto interpretável como fórmula; não exportar credenciais, identificadores externos nem agregados monetários.
- Oferecer na lista protegida uma ação explícita para baixar a seleção de filtros aplicada, independentemente da página atual, com estados e falhas seguros vinculados à sessão.
- Validar isolamento, filtros, conteúdo/segurança do arquivo e comportamento da interface; documentar limites de cobertura e evidência sem afirmar integração com provedor/hospedagem.
- Fora de escopo: importação/sincronização, exportação de investimentos ou simulações, modificação de fatos persistidos, publicação e encerramento dos gates P0/MQ/FNR-028. Não há mudança incompatível proposta para `GET /api/transactions`.

## Capabilities

### New Capabilities

- `transaction-export`: exportação CSV autenticada do conjunto filtrado de movimentos persistidos, com formato seguro e sem paginação ou vazamento de dados.

### Modified Capabilities

- `web-card-movement-list`: acrescentar a ação de exportar os filtros aplicados, com feedback acessível e proteção contra respostas de sessão anterior.

## Impact

- API/Application/Infrastructure: nova rota em `TransactionsController`, caso de uso e leitor de movimentos reutilizando `TransactionQueryFilterValidator`, `TransactionQueryAccessResolver` e `TransactionMovementFilter` sem limitar a exportação a uma página.
- Frontend: `transaction-list-page`, `transaction-list-state` e serviço HTTP correspondente; testes de API/PostgreSQL e Angular, documentação OpenAPI e evidências locais.
- Rastreabilidade: BACKLOG FNR-031, PRD RF13/RF05 e TDD §11/DT-23/DT-41. O registro histórico do PR #54 no backlog permanece uma reconciliação documental separada, não uma dependência funcional da exportação.
