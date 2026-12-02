# Spec Delta

## MODIFIED Requirements

### Requirement: Cartões próprios disponíveis na área autenticada
A área protegida SHALL apresentar os cartões retornados pela API para a sessão atual usando somente nome, final mascarado, moeda da conta e limites opcionais por cartão, cada valor com sua moeda e última confirmação quando conhecidas, sem número completo, identificação externa, limite presumido ou gasto calculado. Lista vazia SHALL ser distinguida de falha de consulta e de ausência comprovada de cartões na origem.

#### Scenario: Cartões consultáveis
- **GIVEN** o titular possui uma sessão válida e a API retorna cartões próprios
- **WHEN** abre a visão de cartão
- **THEN** vê somente os campos de apresentação disponíveis para cada cartão, inclusive os limites recebidos e sua confirmação quando conhecida, sem dados financeiros calculados ou credenciais

#### Scenario: Sem cartões persistidos
- **WHEN** a consulta protegida retorna uma lista vazia
- **THEN** a tela informa que não há cartões disponíveis nos dados persistidos e não afirma que a origem não possui cartões

#### Scenario: Dados de apresentação incompletos
- **WHEN** a origem não informa nome ou final de um cartão
- **THEN** a tela mostra indisponibilidade desses campos sem inventar final, bandeira ou limite

#### Scenario: Limites parciais, zero e desatualização
- **GIVEN** um cartão tem limite disponível igual a zero confirmado anteriormente, e a última coleta omitiu esse campo
- **WHEN** a visão mostra também limite total ausente
- **THEN** exibe zero como valor conhecido com sua última confirmação antiga, e “Não disponível” para o limite total, sem insinuar atualização do zero na última coleta

#### Scenario: Valor antigo sem confirmação conhecida
- **WHEN** um limite recebido possui moeda comprovada, mas não tem horário confiável de confirmação
- **THEN** a visão indica que a data da informação não está disponível, sem apresentar o horário de acesso ou a última importação como se fossem a atualização daquele limite

#### Scenario: Legado sem moeda comprovável
- **WHEN** um limite antigo armazenado não tem moeda própria confiável e a API não o publica como valor monetário
- **THEN** a visão informa “Não disponível” para esse limite e não o rotula com a moeda atual da conta

#### Scenario: Moeda da conta mudou e só um limite foi atualizado
- **GIVEN** o limite disponível permaneceu conhecido em BRL com confirmação anterior
- **WHEN** a API retorna moeda atual da conta USD e limite total novo em USD
- **THEN** a visão exibe cada limite com sua própria moeda e confirmação, sinalizando que o disponível é informação anterior em BRL, sem conversão ou apresentação do valor antigo como USD

#### Scenario: Moeda da conta mudou e nenhum limite foi atualizado
- **GIVEN** os dois limites foram confirmados em BRL
- **WHEN** a moeda atual da conta passa a USD e ambos os limites são omitidos na nova coleta
- **THEN** a visão mantém ambos os valores identificados como antigos em BRL, sem atribuir-lhes USD nem afirmar que foram atualizados

#### Scenario: Sinal e quatro casas independentes da moeda usual
- **WHEN** o cartão retorna limite disponível negativo ou superior ao limite total, ou montantes em BRL e JPY com fração até quatro casas
- **THEN** a visão mostra sinal explícito e exatamente quatro casas para cada limite com a respectiva moeda, sem arredondar para as casas usuais de BRL/JPY nem corrigir a relação entre eles

#### Scenario: Falha ou encerramento da sessão
- **WHEN** uma leitura falha, ou a sessão é encerrada enquanto uma resposta de cartão está pendente
- **THEN** a tela conserva o tratamento atual de falha sem fabricar limites; após o encerramento não exibe valores protegidos de uma resposta tardia

## ADDED Requirements

### Requirement: Indicador acessível do percentual do limite comprometido
A visão SHALL apresentar por cartão os dois limites e, quando a API comprovar mesma coleta/moeda e total positivo, o percentual `((total - disponível) / total) × 100` como cálculo baseado nos limites informados, com data de confirmação e barra acessível. SHALL NOT chamá-lo de gasto ou fatura nem somar movimentos. Quando indisponível, SHALL mostrar “Percentual indisponível” sem ocultar os limites conhecidos.

#### Scenario: Zero por cento
- **WHEN** os dois limites válidos e confirmados juntos são iguais e o total é positivo
- **THEN** a visão informa `0,00%`, a data de confirmação e barra com preenchimento de 0%, sem chamar o valor de gasto

#### Scenario: Cinquenta por cento
- **WHEN** o disponível é metade do total positivo na mesma coleta e moeda
- **THEN** a visão informa `50,00%`, a data de confirmação e barra com preenchimento de 50%

#### Scenario: Cem por cento
- **WHEN** o disponível é zero e o total positivo foi confirmado na mesma coleta/moeda
- **THEN** a visão informa `100,00%`, a data de confirmação e barra com preenchimento de 100%, sem chamar o resultado de fatura

#### Scenario: Limite ausente ou total zero
- **WHEN** falta um dos limites, sua proveniência é desconhecida, ou o total confirmado é zero ou negativo
- **THEN** a visão informa “Percentual indisponível”, não exibe barra calculada e mantém visíveis os limites que forem conhecidos

#### Scenario: Moedas ou coletas diferentes
- **WHEN** os dois limites conhecidos pertencem a moedas diferentes ou a coletas distintas, mesmo quando os horários coincidirem
- **THEN** a visão informa “Percentual indisponível” e mantém os valores individuais com suas moedas e datas próprias

#### Scenario: Dado conjunto antigo
- **WHEN** os dois limites foram confirmados juntos anteriormente e uma nova coleta omite ambos
- **THEN** o percentual derivado continua associado à data de confirmação antiga e a tela não sugere atualização recente

#### Scenario: Resultado negativo ou acima de cem
- **WHEN** a API informa percentual matemático abaixo de 0% ou acima de 100%
- **THEN** a visão conserva o percentual textual fora da faixa, explica respectivamente que disponível excede total ou que disponível é negativo, e limita apenas o preenchimento da barra a 0% ou 100%

#### Scenario: Arredondamento na borda
- **WHEN** o percentual exato está fora de 0–100 mas as duas casas arredondadas coincidem com `0,00%` ou `100,00%`
- **THEN** o texto informa “abaixo de 0%” ou “acima de 100%”, sem atribuir falsamente a borda ao percentual calculado

#### Scenario: Barra para teclado e leitor de tela
- **WHEN** há resultado calculável, inclusive fora da faixa
- **THEN** o indicador tem nome e descrição textuais associados ao cartão, informa o percentual verdadeiro e o motivo de qualquer limitação visual sem depender de cor, foco obrigatório ou largura da barra como única fonte de informação
