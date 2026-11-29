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

### Requirement: Sync hospedada depende de retenção e recuperação comprovadas

A API SHALL manter indisponível a aceitação de sync hospedada enquanto a compatibilidade da fila durável/persistente, a política de retenção e a recuperação de mensagens ausentes não forem verificadas. Uma vez habilitada, interrupção ou redelivery SHALL preservar a mesma SyncRun e não produzir efeitos financeiros duplicados.

#### Scenario: Consumer interrompido com mensagem não reconhecida

- **GIVEN** o consumer interrompe durante uma execução e o broker preserva a mensagem persistente
- **WHEN** a API e o consumer retomam
- **THEN** a mensagem pode ser redeliverada e a execução continua sob os mesmos controles de idempotência, lease e fencing

#### Scenario: Política do broker pode remover mensagem confirmada

- **GIVEN** a retenção do broker pode remover fila/mensagem confirmada e a aplicação ainda não consegue reconciliar essa perda
- **WHEN** a composição hospedada é avaliada para habilitar sync
- **THEN** a aceitação permanece indisponível até que a política seja esclarecida ou a recuperação da mesma SyncRun seja implementada e comprovada
