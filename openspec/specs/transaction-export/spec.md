# transaction-export Specification

## Purpose

Permitir ao titular levar os próprios movimentos persistidos filtrados para um arquivo CSV portátil, sem exportar dados de outra sessão, presumir cobertura bancária integral ou calcular totais financeiros.

## Requirements

### Requirement: Exportação do conjunto filtrado inteiro
A API SHALL oferecer `GET /api/transactions/export` com os filtros opcionais `cardId`, `categoryId`, `situation`, `from`, `toExclusive` e `search` da lista, sem paginação. SHALL retornar todos os movimentos persistidos correspondentes aos filtros na mesma ordenação estável da consulta, inclusive quando excedem uma página.

#### Scenario: Mais de uma página e filtro combinado
- **WHEN** o titular exporta uma seleção com mais de 100 movimentos e aplica cartão, categoria, situação, intervalo e busca literal
- **THEN** o CSV contém exatamente todos os movimentos próprios correspondentes, na ordem da lista, sem truncar na página corrente nem acrescentar itens fora dos filtros

#### Scenario: Ausência de filtro de data
- **WHEN** o titular exporta sem intervalo e um movimento próprio tem dia técnico indeterminável
- **THEN** esse movimento continua elegível, com dia técnico ausente no arquivo e sua data original preservada

#### Scenario: Seleção vazia
- **WHEN** nenhum movimento próprio corresponde aos filtros válidos
- **THEN** a API retorna um CSV válido apenas com cabeçalho, sem afirmar que a origem bancária não possui movimentos

#### Scenario: Paginação não aceita
- **WHEN** a requisição de exportação inclui `page` ou `pageSize`
- **THEN** a API responde 400 sanitizado em vez de ignorar a paginação ou truncar o arquivo

### Requirement: Contrato CSV seguro e fiel aos movimentos
O arquivo SHALL usar UTF-8 com BOM, separador `;`, linhas CRLF e cabeçalho fixo `descricao;dataOriginal;dataTecnica;valor;moeda;natureza;situacao;categoria;observacao`. Cada linha SHALL representar um movimento individual; `valor` SHALL ser decimal com ponto e duas casas, sem conversão de moeda, e `dataTecnica` SHALL ser ISO `yyyy-MM-dd` ou vazia. SHALL escapar delimitadores, aspas e quebras e neutralizar fórmulas em células de texto.

#### Scenario: Download privado identificável
- **WHEN** a exportação é concluída
- **THEN** a resposta usa `text/csv; charset=utf-8`, anexo com nome fixo `movimentos.csv` e `Cache-Control: no-store`, sem dados do titular no nome do arquivo

#### Scenario: Valores e datas disponíveis ou ausentes
- **WHEN** o conjunto contém moedas distintas, valores positivos/negativos e um dia técnico ausente
- **THEN** cada linha preserva seu valor e moeda individuais, a data original textual e o dia técnico quando conhecido, sem zero inventado, soma, competência ou total

#### Scenario: Texto com separadores e fórmula
- **WHEN** descrição, data original, nome de categoria ou observação contém `;`, aspas, quebra de linha ou começa, inclusive após espaços/controles, com `=`, `+`, `-` ou `@`
- **THEN** a célula continua dentro de uma única coluna, tem texto interpretável como fórmula neutralizado e não executa expressão ao abrir em planilha

#### Scenario: Nome de categoria própria ou ausência
- **WHEN** há uma categoria pessoal/sistema atribuída ou não existe categoria para o movimento
- **THEN** o campo `categoria` contém somente o nome permitido daquela categoria ou permanece vazio, sem expor identidade ou categoria de outro titular

### Requirement: Autorização e falhas sem efeitos financeiros
A exportação SHALL exigir sessão ativa e derivar o titular da sessão, limitar a leitura à conexão própria e responder com os erros sanitizados da API. Filtro inválido SHALL produzir 400, cartão alheio ou inexistente 404 indistinguível, e conexão ambígua 409. Exportar SHALL não iniciar sincronização, consultar provedor/broker, expor credenciais/IDs externos ou alterar movimentos.

#### Scenario: Sessão ausente ou revogada
- **WHEN** alguém pede exportação sem sessão válida
- **THEN** recebe 401 com challenge Bearer e nenhum arquivo financeiro é produzido

#### Scenario: Cartão alheio e categoria alheia
- **WHEN** uma sessão válida tenta exportar usando cartão alheio ou categoria alheia
- **THEN** cartão alheio recebe o mesmo 404 de cartão inexistente; categoria alheia não retorna movimentos alheios nem revela se existe

#### Scenario: Entrada inválida ou dependência indisponível
- **WHEN** intervalo, UUID, situação ou busca são inválidos, ou a persistência está indisponível
- **THEN** a API responde respectivamente 400 ou 503 sanitizado, sem retornar CSV parcial como se fosse completo

#### Scenario: Leitura independente de sincronização
- **WHEN** provedor ou broker está indisponível, mas os movimentos já persistidos podem ser lidos
- **THEN** a exportação devolve somente esses movimentos sem criar `SyncRun` ou afirmar que a cobertura bancária é integral
