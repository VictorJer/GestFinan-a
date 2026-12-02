# Spec Delta

## ADDED Requirements

### Requirement: Limites do cartão preservados com confirmação independente
A persistência SHALL manter limite total e limite disponível opcionais por cartão, cada um com a moeda, o horário e a identidade da coleta em que foi confirmado. SHALL preservar sinal, zero explícito e valores anteriores quando um campo faltar, sem atualizar sua procedência por omissão. Horários iguais SHALL NOT ser usados como prova de uma mesma coleta.

#### Scenario: Primeiro valor confirmado e revisão parcial
- **GIVEN** o cartão tem ambos os limites confirmados em um instante anterior
- **WHEN** uma nova importação íntegra traz apenas o limite total com novo valor, inclusive zero
- **THEN** só o limite total, sua moeda, confirmação e identidade de coleta são atualizados; o limite disponível e toda a sua procedência anterior permanecem inalterados

#### Scenario: Mudança de moeda sem os dois limites
- **GIVEN** um cartão tem limite total e disponível conhecidos em BRL
- **WHEN** uma promoção íntegra atualiza a moeda da conta para USD sem informar nenhum dos dois limites
- **THEN** ambos os valores continuam vinculados a BRL com os horários e identidades de coleta anteriores; USD não é atribuída retroativamente aos limites

#### Scenario: Mudança de moeda com somente um novo limite
- **GIVEN** um cartão tem dois limites conhecidos em BRL
- **WHEN** uma promoção íntegra atualiza a moeda da conta para USD e informa somente o limite disponível
- **THEN** o limite disponível fica vinculado a USD e à nova coleta/confirmação; o limite total continua vinculado a BRL e à coleta/confirmação anteriores

#### Scenario: Ausência em cartão novo
- **WHEN** um cartão novo é persistido sem qualquer limite informado
- **THEN** ambos os valores, moedas próprias, identidades de coleta e confirmações ficam ausentes, sem registro de zero ou de data de consulta como confirmação

#### Scenario: Dados legados sem procedência temporal
- **WHEN** um cartão existente possui limite salvo anteriormente mas não há registro confiável de quando ou em que moeda esse valor foi informado
- **THEN** o valor continua armazenado sem moeda própria, identidade de coleta ou confirmação inventadas; a leitura pública não o apresenta como valor monetário até que esse campo seja recebido novamente com moeda em promoção confirmada

#### Scenario: Duas confirmações com timestamps iguais
- **GIVEN** os dois limites tinham sido confirmados juntos anteriormente
- **WHEN** um deles é recebido em outra coleta cujo horário coincide com o horário da primeira
- **THEN** somente esse campo recebe a nova identidade de coleta; horários iguais não tornam os dois novamente elegíveis ao cálculo conjunto

#### Scenario: Promoção falha após receber um novo limite
- **GIVEN** há valores, moedas, identidades de coleta e horários anteriores
- **WHEN** a coleta é interrompida ou a promoção sofre rollback
- **THEN** valores, moedas, identidades e horários anteriores permanecem juntos, sem carimbo de atualização ou associação monetária fictícios
