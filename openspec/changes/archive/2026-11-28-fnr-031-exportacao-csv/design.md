# Design

## Context

Ver [proposal.md](proposal.md) e as deltas `transaction-export`/`web-card-movement-list`. `GET /api/transactions` já valida os seis filtros e pagina até 100 movimentos por chamada. `TransactionMovementFilter.Build` concentra o predicado de titular/conexão/cartão/categoria/situação/datas/busca literal; `TransactionMovementReader` usa ordenação técnica estável e snapshot PostgreSQL para contagem e página. A lista Angular separa filtros aplicados de rascunho, página e geração de sessão. RF13/TDD §11 prevê CSV dos movimentos filtrados; não há exportação implementada nem contrato CSV prévio.

## Goals / Non-Goals

**Goals:**
- Uma única seleção autorizada e estável por exportação, independente da paginação e sem carregar todo o conjunto no processo da API.
- Contrato de arquivo portátil e previsível, seguro diante de textos não confiáveis e falhas antes do início do download.
- Download acionado pelo titular, preso aos filtros aplicados e à geração de sessão que o solicitou.

**Non-Goals:**
- Criar entidade/migration, rever os contratos JSON da lista, introduzir biblioteca CSV ou armazenar o arquivo para reutilização futura.
- Provar cobertura integral do banco/provedor ou alterar políticas de sincronização, CI/deploy e gates operacionais pendentes.

## Decisions

### D1 — Compartilhar fronteira de filtros e autorização sem herdar a paginação

Criar query/handler de exportação usando o mesmo parser dos seis filtros da lista, extraindo do validador comum apenas o parsing compartilhável em vez de construir uma falsa `GetTransactionsQuery` paginada e concatenar respostas HTTP. Reutilizar `TransactionQueryAccessResolver`: titular exclusivamente de `JwtTokenValidation.ReadSessionClaims`, conexão própria única e cartão próprio validado; categoria alheia continua conjunto vazio indistinguível. Rejeitar explicitamente `page`/`pageSize`. No controller, declarar a rota literal `export` antes/independentemente das rotas parametrizadas, reutilizar os códigos sanitizados e descrever o sucesso CSV no OpenAPI. **Alternativa descartada:** pedir páginas sucessivas da API no browser; sofre alterações entre páginas, limites de paginação e vazamento de filtros/lógica de segurança ao cliente.

### D2 — Leitor dedicado e snapshot único para todas as linhas

Adicionar contrato de leitura dedicado na Application e adapter Infrastructure que aplicam `TransactionMovementFilter.Build`, left join da anotação própria e lookup de nome de categoria de sistema ou do titular, sem N+1. Ordenar como a lista: dia técnico conhecido decrescente, nulos depois, ID interno decrescente. Ler assíncrona e incrementalmente sob snapshot PostgreSQL `RepeatableRead`, projetando somente as nove colunas allowlisted e sem calcular totais. Garantir que escopo de transação, enumeração e stream terminem antes de disponibilizar o anexo; cancelamento encerra leitura/transação. **Alternativa descartada:** `ToArray` de todas as linhas ou `Skip/Take` repetido sem snapshot, que eleva memória ou pode perder/duplicar linhas sob escrita concorrente. Não adicionar migration.

### D3 — Arquivo pronto antes de responder e serialização CSV explícita

Serializar incrementalmente em arquivo temporário privado por requisição, com permissões restritas do processo, UTF-8 com BOM, `;`, CRLF, cabeçalho fixo da spec e escaping de campos conforme CSV. Colunas textuais (incluindo descrição, data original, categoria, observação e códigos textuais) têm controles iniciais perigosos removidos/normalizados e prefixo literal seguro quando a primeira expressão útil seria `=`, `+`, `-` ou `@`; a proteção é aplicada **antes** do escaping CSV. Valor decimal usa `InvariantCulture` e duas casas exatas, preservando o sinal; data técnica usa ISO ou célula vazia. Concluir geração, fechar/levar o arquivo ao response como anexo `movimentos.csv`, `text/csv; charset=utf-8`, `Cache-Control: no-store`, e sempre excluir o temporário em sucesso, erro ou cancelamento. Falha de banco/IO antes de concluir o arquivo produz erro sanitizado, não CSV parcial. **Alternativa descartada:** escrever diretamente no response HTTP, que pode devolver 200 e arquivo parcial quando a leitura falha; memória integral também não escala. Restringir o local temporário e monitorar espaço: não impor corte silencioso incompatível com o filtro inteiro.

### D4 — Download Angular com filtros confirmados e resposta de sessão atual

Adicionar GET tipado para Blob/headers em `transaction-list-api` usando o interceptor Bearer existente e `state.filters` (não `draft` nem `snapshot.response.items`), sem `page`/`pageSize`. Orquestrar em estado de exportação separado do carregamento da lista para permitir feedback acessível e cancelar ao sair da rota, ao trocar/encerrar sessão ou ao iniciar outra exportação. Conferir geração ativa, status, `Content-Type` e prefixo/cabeçalho do arquivo antes de criar URL temporária e clicar no link local; revogar URL e limpar Blob após a tentativa. Download com nome fixo, sem persistência no frontend; mensagens de erro classificadas sem ecoar payload/erro remoto. **Alternativa descartada:** link direto com Bearer em URL ou baixar via `window.location`, que ignora interceptor/sessão e favorece vazamento de token.

## Risks / Trade-offs

- [Arquivos temporários com dados privados/uso de disco] → diretório restrito, nomes aleatórios, remoção em `finally`, cancelamento e testes de falha; documentar/monitorar capacidade e retenção em caso de encerramento abrupto do processo.
- [Leitura longa sob snapshot mantém recursos no banco] → projeção mínima e leitura incremental; medir volume de múltiplas páginas e falhas sem impor limite funcional oculto.
- [CSV aberto por planilhas varia por locale e tratamento de apóstrofo] → testes de bytes, escaping e casos de formula injection com controles/espaços; documentar `;`, UTF-8 BOM e decimal com ponto como formato contratual, sem promessa de conversão local automática.
- [Alterações após a página consultada] → a exportação representa snapshot próprio do instante da requisição; não garante identidade temporal com um GET anterior da lista, mas preserva filtros e ordenação.
- [Download em curso durante revogação/expiração] → API confere sessão ao começar; UI descarta respostas de geração antiga. Arquivo já baixado é posse local do titular e não pode ser revogado retroativamente.

## Migration Plan

Nenhuma migration ou mudança de dados. Publicar rota e UI no mesmo PR após validações, conferir matriz OpenAPI/Bearer e testes de isolamento; rollback da versão remove a ação e a rota sem alterar dados persistidos. Antes da primeira publicação seguem os gates FNR-025–028 e demais bloqueios próprios, independentemente desta mudança.
