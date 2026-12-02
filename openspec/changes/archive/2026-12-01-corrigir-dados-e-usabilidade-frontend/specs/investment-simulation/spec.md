# Spec Delta

## ADDED Requirements

### Requirement: Entradas monetárias localizadas no simulador
O formulário SHALL aceitar valor inicial e aporte com vírgula decimal e exatamente duas casas, com milhares brasileiros opcionais e corretamente agrupados; SHALL enviar apenas strings decimais invariáveis de duas casas à API existente. Taxa, prazo, tetos e caráter efêmero dos cenários SHALL permanecer inalterados; entradas inválidas SHALL não exibir projeção anterior como atual.

#### Scenario: Simular com vírgula e copiar carteira
- **WHEN** o titular digita `10.000,01` como valor inicial e `500,02` como aporte, ou copia por ação explícita um total canônico da carteira
- **THEN** o pedido válido usa `"10000.01"` e `"500.02"` ou o valor copiado inalterado; a carteira não é gravada e a projeção depende da confirmação da API

#### Scenario: Limites e projeção exata
- **WHEN** o titular digita `0,00`, `10.000.000,00` ou `1.000.000,00` nos campos monetários correspondentes com taxa/prazo válidos
- **THEN** as entradas inclusivas são aceitas e convertidas textualmente sem arredondamento intermediário ou alteração do algoritmo no servidor

#### Scenario: Entrada ambígua ou fora do teto
- **WHEN** valor inicial/aporte contém `1,234.56`, separadores mal agrupados, mais de duas casas ou excede seu limite
- **THEN** o campo apresenta erro, não envia simulação dessas entradas e não mantém resultado anterior como se fosse atual

#### Scenario: Cenários de sessão preservados
- **GIVEN** um cenário foi confirmado a partir de entradas com vírgula
- **WHEN** o titular guarda, revisita ou encerra a sessão
- **THEN** o cenário mantém as entradas e valores canônicos precisos somente enquanto a sessão atual existir, com limite de cinco e descarte vigente após encerramento/recarga
