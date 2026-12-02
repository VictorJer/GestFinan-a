# Spec Delta

## ADDED Requirements

### Requirement: Limites conhecidos por cartão na consulta protegida
`GET /api/cards` SHALL incluir, para cada cartão próprio, os dois limites opcionais como strings decimais exatas de quatro casas ou `null`, cada qual com moeda e última confirmação próprias quando conhecidas, além da moeda atual da conta. SHALL preservar sinal e zero, sem conversão, comparação de ordem, dedução de limite ausente ou agregado de movimentos; somente a diferença para o percentual especificado abaixo é autorizada.

#### Scenario: Dois cartões com limites distintos
- **WHEN** o titular consulta dois cartões próprios com limites conhecidos e confirmações diferentes
- **THEN** cada objeto traz somente seus próprios valores, moedas e horários por campo, sem combinação entre cartões ou movimentos

#### Scenario: Limite zero e limite ausente
- **WHEN** um cartão tem limite disponível confirmado igual a zero e limite total não informado
- **THEN** a resposta inclui `availableCreditLimit: "0.0000"` com sua moeda confirmada, `totalCreditLimit: null` e moeda própria nula, sem equiparar a ausência a zero

#### Scenario: Valor legado ou preservado
- **WHEN** existe um limite legado armazenado sem moeda própria confiável
- **THEN** a resposta deixa valor, moeda própria e confirmação públicos nulos para esse limite, sem associá-lo por suposição à moeda atual da conta

#### Scenario: Valor preservado após mudança de moeda
- **WHEN** a moeda atual da conta muda de BRL para USD e somente o limite total é novamente informado
- **THEN** o limite total é retornado em USD com nova confirmação e o disponível antigo em BRL com a confirmação antiga, sem exibi-lo como USD

#### Scenario: Negativo, quatro casas e ordem não presumida
- **WHEN** os limites confirmados incluem `availableCreditLimit` negativo ou maior que `totalCreditLimit`, com até quatro casas decimais, em moeda de zero ou duas casas usuais
- **THEN** cada string retorna o sinal e exatamente quatro casas sem arredondamento, preservando valores independentes e moedas próprias

#### Scenario: Sessão ou propriedade inválida
- **WHEN** a consulta não tem sessão válida ou há dados de outro titular no banco
- **THEN** o contrato de autenticação existente permanece e os valores alheios não aparecem, sem expor identificador externo, aviso bruto ou credencial

### Requirement: Percentual do limite comprometido por cartão
`GET /api/cards` SHALL retornar percentual, faixa de resultado e data de confirmação somente quando ambos os limites próprios tiverem sido confirmados na mesma coleta, na mesma moeda e com limite total positivo. SHALL usar `((total - disponível) / total) × 100` sem movimentos; indisponibilidade SHALL ser `null`, sem apagar os dois limites conhecidos.

#### Scenario: Percentuais de referência
- **WHEN** total confirmado é `100.0000` e disponível confirmado na mesma coleta/moeda é respectivamente `100.0000`, `50.0000` ou `0.0000`
- **THEN** o percentual retorna respectivamente `"0.00"`, `"50.00"` ou `"100.00"`, faixa dentro de 0–100 e data daquela confirmação

#### Scenario: Campo ausente ou total não positivo
- **WHEN** falta um limite ou a moeda/procedência de algum deles é desconhecida, ou o total informado é zero ou negativo
- **THEN** percentual, faixa e data do cálculo são nulos; os limites conhecidos continuam na resposta individualmente

#### Scenario: Moedas distintas
- **WHEN** os dois limites conhecidos do cartão têm moedas próprias diferentes, mesmo com valores e horários presentes
- **THEN** percentual, faixa e data do cálculo são nulos, sem conversão monetária

#### Scenario: Coletas diferentes com o mesmo horário
- **WHEN** um limite é reconfirmado em outra coleta, mesmo com horário e moeda coincidentes com os do outro campo
- **THEN** percentual, faixa e data do cálculo são nulos, pois os valores não foram confirmados juntos

#### Scenario: Mesmo par preservado após nova coleta sem limites
- **WHEN** os dois limites confirmados juntos são omitidos numa nova coleta e seus valores/moedas/procedências antigas permanecem
- **THEN** o percentual continua derivável daquele par e mostra a data antiga, sem se anunciar como informação atualizada

#### Scenario: Resultados fora da faixa e arredondamento
- **WHEN** o disponível é superior ao total positivo ou é negativo, com ambos confirmados juntos na mesma moeda
- **THEN** o percentual preserva o resultado negativo ou superior a 100, com sinal e faixa correta aferida antes do arredondamento; o texto decimal tem duas casas com empate afastado de zero, sem limitar o valor ao intervalo 0–100

#### Scenario: Arredondamento alcança a borda
- **WHEN** um valor matematicamente abaixo de 0% ou acima de 100% arredonda a `0.00` ou `100.00` em duas casas
- **THEN** a faixa ainda identifica corretamente que o resultado verdadeiro está fora de 0–100, sem apresentar a borda arredondada como valor exato dentro da faixa
