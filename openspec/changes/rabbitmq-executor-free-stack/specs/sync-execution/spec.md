# Spec Delta

## Purpose

Acrescentar as condições operacionais da composição gratuita sem enfraquecer aceitação, idempotência, lease, fencing ou recuperação existentes.

## ADDED Requirements

### Requirement: Suspensão da API não declara execução contínua

A solução hospedada SHALL tratar a suspensão da API como interrupção do consumer e do recovery. SHALL manter a execução pendente/recuperável, sem registrar sucesso artificial, prometer prazo ou gerar tráfego artificial para manter o serviço acordado.

#### Scenario: API suspensa por inatividade

- **GIVEN** não houve tráfego HTTP/WebSocket de entrada por 15 minutos
- **WHEN** Render Free suspende a API
- **THEN** consumer e recovery param, as obrigações persistidas não são declaradas concluídas e nenhuma requisição artificial é enviada

#### Scenario: Retomada por uso real

- **GIVEN** a API está suspensa e existe uma execução aceita
- **WHEN** o titular faz uma requisição HTTP real e a API volta
- **THEN** a execução pode retomar com o mesmo SyncRunId, respeitando idempotência, lease, fencing e orçamento persistido, sem garantia de tempo de conclusão

### Requirement: Aceitação hospedada permanece bloqueada enquanto os gates estiverem abertos

A aceitação de sincronização hospedada SHALL permanecer indisponível até haver evidência verificável de compatibilidade/topologia, política de retenção aplicável e recuperação limitada da obrigação persistida. Confirmação de publicação ou configuração durável, isoladamente, SHALL NOT fechar esses gates.

#### Scenario: Retenção do broker permanece ambígua

- **GIVEN** a documentação disponível não esclarece se o limite de inatividade de 28 dias remove uma fila não vazia
- **WHEN** a aceitação hospedada é avaliada
- **THEN** a aceitação permanece indisponível e nenhuma retenção garantida é presumida

#### Scenario: Recuperação ainda não foi comprovada

- **GIVEN** a política de retenção é conhecida, mas a reconciliação limitada da mesma SyncRun ainda não foi comprovada
- **WHEN** a aceitação hospedada é avaliada
- **THEN** a aceitação permanece indisponível até que a prova de recuperação seja concluída

### Requirement: Confirmação do broker não significa execução ou retenção indefinida

Uma confirmação de publicação SHALL significar somente que o broker confirmou a publicação; não SHALL significar início do consumer, sucesso financeiro ou preservação indefinida da fila/mensagem. A obrigação aceita permanece representada pelo estado persistido da SyncRun.

#### Scenario: Mensagem confirmada não inicia a execução

- **GIVEN** o broker confirmou a publicação de uma mensagem persistente destinada a uma fila durável
- **WHEN** nenhum consumer adquiriu lease para a SyncRun
- **THEN** a execução não é declarada iniciada ou concluída e a obrigação persiste independentemente da confirmação do broker

#### Scenario: Mensagem confirmada é removida antes do consumo

- **GIVEN** o broker confirmou a publicação, mas a mensagem deixou de estar disponível antes de qualquer consumer adquirir lease
- **WHEN** a reconciliação detecta a obrigação elegível
- **THEN** a mesma SyncRun permanece recuperável e não é marcada como sucesso

### Requirement: Obrigação sem entrega disponível é reconciliada com a mesma SyncRun

A aplicação SHALL reconciliar obrigações não terminais e elegíveis a partir do estado persistido, preservando SyncRunId, janela aceita, lease e fencing, com orçamento persistente e finito de recuperação separado das tentativas financeiras.

#### Scenario: Outbox ainda contém entrega pendente

- **GIVEN** uma SyncRun elegível ainda possui sua mensagem pendente na outbox
- **WHEN** o reconciliador avalia a obrigação
- **THEN** a entrega existente permanece sob responsabilidade do despachante e nenhuma nova mensagem de recuperação é criada

#### Scenario: Mensagem deixa de estar disponível antes de adquirir lease

- **GIVEN** uma SyncRun não terminal está elegível, não há lease vigente, não há entrega pendente na outbox, o intervalo persistido de recuperação venceu e ainda há orçamento de recuperação
- **WHEN** o reconciliador processa a obrigação
- **THEN** registra atomicamente um novo despacho pela outbox para a mesma SyncRunId e janela, sem criar outra SyncRun ou incrementar tentativa financeira antes da aquisição de lease

#### Scenario: Consumer interrompido com mensagem não reconhecida

- **GIVEN** o consumer interrompe durante uma execução e o broker preserva a mensagem persistente
- **WHEN** a API e o consumer retomam
- **THEN** a mensagem pode ser redeliverada e a execução continua sob os mesmos controles de idempotência, lease e fencing

#### Scenario: Mensagem original chega após um reenvio de recuperação

- **GIVEN** a mensagem original e uma mensagem de recuperação da mesma SyncRun chegam ao consumer
- **WHEN** ambas são processadas
- **THEN** somente a tentativa que obtém posse vigente pode executar e confirmar efeitos financeiros, sem duplicação nem descarte silencioso da obrigação

### Requirement: Esgotamento da recuperação permanece observável e não terminal

Ao esgotar o orçamento finito de recuperação, a aplicação SHALL interromper reenvios automáticos, manter a mesma obrigação não terminal e visível com motivo sanitizado e impedir nova aceitação para a conexão até intervenção controlada.

#### Scenario: Orçamento de recuperação esgotado

- **GIVEN** a SyncRun permanece elegível sem lease e atingiu o limite persistido de reenvios de recuperação
- **WHEN** o reconciliador avalia novamente a obrigação
- **THEN** não cria novo despacho, não registra sucesso ou falha financeira terminal, preserva o motivo observável e mantém bloqueada outra aceitação para a conexão
