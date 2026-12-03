# web-card-connection Specification

## Purpose

Permitir ao titular acompanhar seus cartões persistidos e o estado verdadeiro da conexão no navegador, solicitar atualizações elegíveis e distinguir aceitação, importação concluída e falhas sem expor credenciais ou dados fictícios como reais.

## Requirements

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

### Requirement: Estado da conexão com horários e cobertura honestos
A visão SHALL apresentar separadamente o último sucesso completo no Finora, a última tentativa, o horário da origem apenas quando informado, a execução recente e a cobertura conhecida, sem representar dado ausente como zero, importação completa do banco ou sucesso novo após uma falha.

#### Scenario: Sucesso anterior e falha recente
- **GIVEN** existe último sucesso completo e uma execução posterior falhou
- **WHEN** o titular consulta o estado da conexão
- **THEN** vê o horário antigo de sucesso preservado, a falha recente e a cobertura disponível, sem anúncio de atualização concluída

#### Scenario: Origem ou cobertura desconhecida
- **WHEN** o estado da API não informa horário da origem ou cobertura confirmada
- **THEN** a tela rotula esses dados como não disponíveis, sem substituí-los pelo horário de acesso ou declarar histórico integral

#### Scenario: Conexão inexistente ou indisponível
- **WHEN** a consulta de estado recebe ausência de conexão própria ou falha operacional
- **THEN** a tela informa a condição sem mostrar conexão fictícia, não apaga histórico já exibido por uma falha transitória e oferece ação de nova leitura quando cabível

### Requirement: Uma avaliação automática por entrada autenticada
Uma entrada autenticada SHALL enviar a intenção explícita de avaliação ao servidor uma vez por sessão de login, sem depender de relógio local, por padrão. A única exceção SHALL ser o opt-in `syncMode=manual-only` em loopback (`localhost`, `127.0.0.1` ou `::1`): para a geração autenticada atual, SHALL suprimir `on-entry`, inclusive em reentradas, mantendo as leituras GET e a ação manual. O servidor continua decidindo elegibilidade e antiguidade.

#### Scenario: Login e entrada na área protegida
- **WHEN** o titular conclui login e entra na área autenticada sem o modo local válido
- **THEN** a aplicação solicita uma avaliação de entrada uma vez e exibe a decisão do servidor, sujeita à política de execução ativa e intervalo mínimo

#### Scenario: Navegação repetida
- **GIVEN** a avaliação automática já foi enviada na sessão atual
- **WHEN** o titular sai da visão, volta, consulta estado ou navega entre páginas
- **THEN** nenhuma nova intenção automática é enviada por essas leituras ou navegações

#### Scenario: Atualização dispensada ou reautorização exigida
- **WHEN** a avaliação automática retorna `not_required` ou `reauthorization_required`
- **THEN** a tela informa respectivamente que não há atualização automática necessária ou que é preciso renovar acesso no provedor, sem afirmar nova importação ou repetir automaticamente a solicitação

#### Scenario: Entrada em modo manual-only no loopback
- **GIVEN** o titular autenticado abre `/area?syncMode=manual-only` em `localhost`, `127.0.0.1` ou `::1`
- **WHEN** a área protegida é inicializada
- **THEN** as leituras GET continuam, a interface identifica o modo de validação local, nenhuma intenção `on-entry` é enviada e a ação manual permanece disponível

#### Scenario: Reentrada protegida na mesma geração manual-only
- **GIVEN** o modo manual-only foi aceito para a geração autenticada atual
- **WHEN** o titular sai de `/area` e volta durante essa mesma geração
- **THEN** nenhuma intenção automática é enviada, mesmo que a navegação não carregue novamente o parâmetro na URL

#### Scenario: Modo ausente, inválido ou fora do loopback
- **WHEN** `syncMode` está ausente, não é exatamente `manual-only`, aparece duplicado ou a origem do navegador não é um host loopback permitido
- **THEN** o modo manual-only não é ativado e a avaliação automática padrão permanece inalterada

#### Scenario: Redirecionamento de visitante preserva somente o opt-in local
- **GIVEN** um visitante sem sessão abre `/area?syncMode=manual-only` em um host loopback e conclui o login
- **WHEN** a guarda redireciona ao login e a autenticação é concluída
- **THEN** somente o parâmetro reconhecido `syncMode=manual-only` é mantido até `/area`, ativando o modo local sem transportar outros parâmetros da URL

### Requirement: Pedido manual único e tratamento de bloqueios
O titular SHALL poder pedir uma atualização manual com intenção diferente da entrada, sujeito à decisão do servidor. A tela SHALL evitar pedidos concorrentes pelo botão, explicar execução ativa ou intervalo mínimo quando conhecidos e não tratar bloqueio, falta de permissão ou falha de rede como sucesso.

#### Scenario: Pedido aceito
- **WHEN** o titular aciona o botão manual e o servidor responde `202` com identificador de execução
- **THEN** a tela informa solicitação aceita, inicia o acompanhamento dessa execução e não anuncia dados atualizados

#### Scenario: Botão acionado durante pedido em andamento
- **WHEN** o titular tenta acionar novamente o botão enquanto uma intenção manual aguarda decisão ou uma execução ativa já está sendo acompanhada
- **THEN** a interface não envia uma segunda intenção concorrente

#### Scenario: Intervalo mínimo ou execução ativa
- **WHEN** o servidor recusa nova intenção por intervalo mínimo ou execução ativa
- **THEN** a tela informa o bloqueio e, se fornecidos, o próximo instante permitido ou a execução existente, sem criar nova intenção por conta própria

### Requirement: Aceitação idempotente e resultado incerto
Cada intenção SHALL manter uma chave idempotente estável nas repetições da mesma intenção e SHALL usar outra chave para uma intenção nova ou de outro modo. Após timeout ou confirmação indeterminada, a interface SHALL não afirmar rejeição ou sucesso e SHALL oferecer tentativa de reconciliação da mesma intenção sem gerar uma duplicata silenciosa.

#### Scenario: Resposta perdida após aceite
- **GIVEN** o titular enviou uma intenção e a resposta não chegou
- **WHEN** ele solicita repetição da mesma intenção na sessão ainda válida
- **THEN** a aplicação reenvia a mesma chave e modo, sem criar nova intenção com outra chave

#### Scenario: Aceite indeterminado
- **WHEN** o servidor sinaliza `ACCEPTANCE_RESULT_INDETERMINATE` ou a resposta se perde durante o pedido
- **THEN** a tela informa que o resultado não foi confirmado e não habilita um novo pedido independente antes de resolver ou encerrar a tentativa pendente

#### Scenario: Repetição resolvida
- **WHEN** o replay idempotente retorna uma execução previamente aceita
- **THEN** a tela acompanha essa execução sem declarar que outra importação foi iniciada

### Requirement: Acompanhamento limitado e dados preservados
Uma execução aceita SHALL ser consultada por identificador próprio até estado terminal, expiração da sessão ou limite de acompanhamento; a tela SHALL permitir atualizar o estado sem reenviar POST. Somente conclusão confirmada SHALL atualizar o horário de sucesso; falha, espera e perda de contato SHALL preservar os dados anteriores e oferecer orientação honesta.

#### Scenario: Execução ainda ativa
- **WHEN** a consulta protegida indica execução em andamento ou aguardando retomada
- **THEN** a tela informa o estado sem confundir aceitação com importação completa e não dispara nova sincronização

#### Scenario: Execução concluída
- **WHEN** a execução termina com sucesso e a nova leitura de estado confirma o horário de sucesso
- **THEN** a tela apresenta a conclusão e o estado atualizado, sem inferir cobertura além do informado

#### Scenario: Falha ou limite de acompanhamento
- **WHEN** a execução falha, a consulta fica indisponível ou o limite de acompanhamento é alcançado
- **THEN** a tela preserva os dados já exibidos, informa que não há confirmação de novo sucesso e permite leitura manual do estado sem novo POST

#### Scenario: Sessão encerrada durante acompanhamento
- **WHEN** o titular sai, a sessão expira ou é revogada enquanto há consultas pendentes
- **THEN** a tela deixa de mostrar dados protegidos e respostas atrasadas não restauram cartões nem iniciam novas consultas

### Requirement: Estados compreensíveis, acessíveis e privados
A visão SHALL identificar carregamento, ausência, erro e recuperação em português, com controles operáveis por teclado e atualização textual acessível. SHALL não expor token, chave idempotente, identificador externo, resposta bruta, senha bancária nem dados simulados como reais.

#### Scenario: Falha e retorno de leitura
- **WHEN** a API de cartões ou de estado falha e posteriormente volta a responder
- **THEN** o titular encontra mensagem sanitizada, ação de repetir leitura e estados atualizados sem que a leitura provoque importação

#### Scenario: Teclado e informações sensíveis
- **WHEN** o titular navega e pede atualização com teclado mesmo diante de falha HTTP com corpo externo
- **THEN** botão, mensagens e foco permanecem utilizáveis e não exibem conteúdo bruto, credenciais ou chave de idempotência

### Requirement: Identificação do cartão fiel à resposta protegida
A visão de cartão SHALL usar nome e final mascarado somente quando presentes na resposta protegida da sessão atual, conservando indicação textual de indisponibilidade para cada campo ausente. A atualização da leitura SHALL refletir identificação confirmada por importação sem requerer uma nova conexão nem exibir ID externo ou número completo.

#### Scenario: Importação confirmou identificação depois de cartão sem nome
- **GIVEN** a leitura anterior do cartão não possuía nome ou final
- **WHEN** a próxima consulta protegida retorna ambos após importação confirmada
- **THEN** a visão mostra o nome e somente o final mascarado retornados

#### Scenario: Identificação continua ausente
- **WHEN** a resposta protegida mantém nome ou final ausente
- **THEN** cada campo ausente aparece como indisponível, sem banco, bandeira, final ou nome inventados

### Requirement: Orientação recuperável para atualização não concluída
A visão SHALL distinguir aceitação, execução pendente/em curso, falha, sucesso confirmado e acompanhamento não confirmado. Ao esgotar o acompanhamento, SHALL oferecer releitura do estado da mesma execução ou do estado persistido, sem emitir novo pedido de sincronização; nova intenção SHALL continuar bloqueada enquanto houver execução ativa ou aceite indeterminado não reconciliado.

#### Scenario: Execução pendente após limite de acompanhamento
- **GIVEN** o servidor ainda informa execução pendente após o tempo máximo de acompanhamento local
- **WHEN** a tela deixa de consultar automaticamente
- **THEN** informa que a conclusão não está confirmada, preserva último sucesso/histórico e oferece reconsultar status sem novo POST nem anunciar falha ou conclusão

#### Scenario: Retomada por leitura da mesma execução
- **GIVEN** o titular reconsulta o status de sua execução ainda ativa
- **WHEN** a API responde pendente, concluída ou falha
- **THEN** a tela informa respectivamente espera/recuperação possível, sucesso apenas após confirmação de estado persistido, ou falha sem apagar dados antigos; não duplica a intenção

#### Scenario: Infraestrutura indisponível ou estado inconclusivo
- **WHEN** broker, API ou leitura do estado está indisponível, ou o servidor não confirma término
- **THEN** a tela orienta a tentar novamente a leitura mais tarde e, se a espera persistir, verificar o executor com apoio operacional; não oferece uma nova intenção como forma automática de destravar nem apresenta 202 como atualização concluída
