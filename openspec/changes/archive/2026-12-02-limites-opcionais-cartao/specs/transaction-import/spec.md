# Spec Delta

## ADDED Requirements

### Requirement: Limites opcionais obtidos da conta de crédito
A importação SHALL capturar separadamente os dois limites informados em `creditData` para cada cartão elegível, vinculando cada valor recebido à moeda `currencyCode` dessa conta. Ausência/nulo SHALL ser distinto de zero explícito; a importação SHALL NOT calcular um limite a partir do outro, de saldo, fatura ou movimentos, nem impor ordem entre os limites.

#### Scenario: Resposta completa com limites
- **WHEN** uma conta `CREDIT/CREDIT_CARD` própria contém `creditData.creditLimit` e `creditData.availableCreditLimit` válidos
- **THEN** ambos são associados ao mesmo cartão e à mesma coleta confirmada na promoção, com moeda da conta, sem derivação de outro dado

#### Scenario: Resposta parcial e zero explícito
- **WHEN** uma conta elegível traz `availableCreditLimit: 0` e omite `creditLimit`, ou `creditData` está ausente
- **THEN** zero permanece conhecido para o campo recebido e cada campo omitido/nulo continua ausente ou preserva seu último valor confirmado, sem se tornar zero

#### Scenario: Nova moeda com somente um limite informado
- **GIVEN** os dois limites estavam confirmados na moeda anterior
- **WHEN** a conta do mesmo cartão informa outro `currencyCode`, novo `creditLimit` e omite `availableCreditLimit`
- **THEN** o novo limite total é associado à nova moeda e à nova coleta; o limite disponível anterior conserva a moeda e a coleta anteriores, sem conversão ou troca silenciosa de rótulo

#### Scenario: Nova moeda sem limites informados
- **GIVEN** há limites confirmados na moeda anterior
- **WHEN** a conta do mesmo cartão informa outro `currencyCode` e omite ambos os limites
- **THEN** os dois valores anteriores conservam suas moedas, confirmações e identidades de coleta, sem serem reapresentados como se fossem valores na moeda nova

#### Scenario: Reimportação parcial na mesma moeda
- **GIVEN** dois limites foram confirmados juntos em uma coleta anterior
- **WHEN** uma coleta posterior, mesmo com os mesmos valores e moeda, informa somente um dos limites
- **THEN** somente o campo recebido passa a integrar a nova coleta; o outro mantém a anterior e os campos deixam de comprovar confirmação conjunta

#### Scenario: Valores negativos ou disponível acima do total
- **WHEN** uma resposta de crédito informa valor negativo representável para um limite ou limite disponível maior que o total
- **THEN** os dois campos recebidos são preservados exatamente com seu sinal e moeda, sem correção, descarte, inversão ou comparação restritiva

#### Scenario: Limite não representável
- **WHEN** um limite recebido não é número finito representável na precisão permitida, sem arredondar
- **THEN** a coleta não publica um valor truncado ou inventado nem confirma parcialmente a promoção

### Requirement: Avisos de limites sem sucesso fictício
A importação SHALL reconhecer `CC_007` como aviso documentado de limite não retornado, não como valor zero ou falha de toda a coleta por si só. SHALL manter a validação de integridade de contas e movimentos; aviso sem vínculo confiável a um cartão SHALL não ser atribuído a um cartão arbitrário.

#### Scenario: Produto atualizado com aviso de limites
- **WHEN** a origem retorna contas e movimentos íntegros, elegíveis para promoção, com aviso `CC_007` em `statusDetail` para cartões de crédito
- **THEN** a ausência de limite é mantida, os valores conhecidos anteriores não são apagados e a coleta pode confirmar apenas o conjunto efetivamente completo, sem afirmar que os limites foram atualizados

#### Scenario: Aviso e produto obrigatório incompleto
- **WHEN** há `CC_007`, mas contas, movimentos ou seu estado exigido para a promoção não são comprovadamente íntegros
- **THEN** a importação não declara sucesso completo nem atualiza os limites ou o horário de confirmação anterior

#### Scenario: Aviso de escopo não demonstrado
- **WHEN** `CC_007` identifica somente o produto de cartões, sem associar de maneira documentada o aviso a um ID de cartão
- **THEN** o sistema não atribui o aviso a uma conta específica nem divulga `message` ou `providerMessage` brutos
