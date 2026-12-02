# Spec Delta

## ADDED Requirements

### Requirement: Digitação monetária brasileira da carteira sem perda de centavos
A interface da carteira SHALL aceitar valores digitados com vírgula decimal e exatamente duas casas, com agrupamento brasileiro de milhares opcional e correto, sem mudar o contrato HTTP de strings invariáveis de duas casas. SHALL preservar a representação exata e recusar formato ambíguo, negativo ou fora do limite sem enviar mutação.

#### Scenario: Cadastro com vírgula e milhares
- **WHEN** o titular informa `1.234,56` aplicado e `1.234,57` atual, com nome/classe válidos, e confirma
- **THEN** a API recebe respectivamente `"1234.56"` e `"1234.57"` como strings; a releitura exibe os centavos confirmados

#### Scenario: Edição e compatibilidade com valor canônico
- **GIVEN** uma posição existente tem valores canônicos de duas casas retornados pela API
- **WHEN** o titular edita o valor usando `0,01` ou mantém um valor digitado no formato canônico `0.01`
- **THEN** a edição preserva exatamente um centavo e só o valor canônico é enviado, sem conversão monetária por número binário

#### Scenario: Formato ambíguo ou limite excedido
- **WHEN** o campo contém `1,234.56`, `1.23,45`, `1,234` ou um valor acima de `numeric(19,2)`
- **THEN** o formulário mostra erro de formato ou limite, não faz POST/PUT e conserva o rascunho para correção
