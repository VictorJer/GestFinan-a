# Design

## Context

A composição atual registra consumer MassTransit e recovery na própria Finora.Api quando RabbitMQ está configurado. O recovery roda a cada 15 segundos enquanto o processo está ativo; não existe executável worker-only. A FNR-026 permanece API-only, com 7/15 tarefas.

## Goals / Non-Goals

**Goals:** selecionar uma composição gratuita para uso pessoal, preservar os controles financeiros existentes e tornar explícitos os gates para compatibilidade, suspensão, retenção e recovery.

**Non-Goals:** alterar os artefatos ou progresso da FNR-026, prometer disponibilidade contínua, executar sync com dados financeiros reais, provisionar/configurar recursos, aplicar migrations, publicar ou produzir tráfego artificial.

## Decisions

### D1 — Mudança separada e sequência

FNR-040 não altera proposal/design/tasks/spec da FNR-026. Depende dos gates aplicáveis de FNR-026; FNR-027 continua com Cloudflare Pages; FNR-028 continua sendo validação final.

### D2 — Composição gratuita, sem continuidade prometida

Cloudflare Pages permanece. Render Free hospeda a API Web Service; consumer e recovery executam no mesmo processo. Neon Free armazena estado. CloudAMQP Little Lemur hospeda RabbitMQ. Não haverá worker separado nem tráfego sintético para impedir suspensão.

Render Free suspende o serviço após 15 minutos sem tráfego HTTP/WebSocket de entrada. Uma requisição HTTP real pode acordá-lo; a retomada pode levar cerca de um minuto, sem SLA. Durante a suspensão, consumer e recovery param. Outbox e SyncRun permanecem no PostgreSQL; mensagens já publicadas só retomam se continuarem duráveis e disponíveis no broker.

### D3 — Compatibilidade é gate pré-implementação

A documentação pública consultada indica RabbitMQ compartilhado com TLS; não foi encontrada incompatibilidade explícita com MassTransit. Ainda é obrigatório verificar, antes do código e sem provisionar agora, a versão oferecida, TLS, permissões, publisher confirms e suporte a fila classic durável, mensagem persistente, sem auto-delete/TTL, além dos limites de ack. Render Free não oferece background worker gratuito; qualquer desenho que exija processo worker separado é incompatível com este plano.

A configuração atual não explicita todos esses atributos. A mudança deve validar a versão MassTransit 8.5.12/RabbitMQ oferecida e fixar a topologia necessária. Se qualquer requisito não for suportado, não implementar nem habilitar SyncRun; revisar a composição primeiro.

### D4 — Recuperação não pode depender só do broker

Interrupção de consumer com mensagem persistente não reconhecida deve permitir redelivery pelo broker. O mesmo SyncRunId, idempotência, lease e fencing continuam obrigatórios.

Há uma lacuna conhecida: `SyncRunExecutionRecoveryCoordinator` só reenfileira quando `ExecutionMessageEnqueuedAtUtc` é nulo. Não recupera uma mensagem já confirmada/publicada que seja removida posteriormente. Antes de habilitar sync, a implementação deve detectar e recuperar essa obrigação usando a mesma SyncRun, com duplicatas seguras e republish limitado. Se não houver recuperação comprovável ou a política de retenção do broker continuar ambígua, manter a aceitação indisponível.

### D5 — Limites observados e requisitos não atendidos

- **Render Free:** 0,1 CPU/512 MB, filesystem efêmero, cota de 750 horas/workspace/mês e sem background worker gratuito; suspensão após 15 minutos sem tráfego HTTP/WebSocket e retomada em aproximadamente um minuto. Não garante execução durante suspensão.
- **CloudAMQP Little Lemur:** plano compartilhado; 1 milhão de mensagens/mês (publicação e consumo contam), até 20 conexões, 100 filas e 10.000 mensagens enfileiradas. Há política de inatividade de fila de 28 dias, mas não está esclarecido se remove filas não vazias. Instâncias sem publicação/consumo por dois meses podem ser excluídas após aviso. Não há SLA publicado para o plano compartilhado.
- **Neon Free:** 100 CU-horas/projeto/mês, 1 GB, 5 GB de transferência e suspensão após cinco minutos; histórico de seis horas limitado a 1 GB de alterações, uma snapshot manual, sem backup agendado ou SLA. Isso não demonstra RPO/RTO ou recuperação suficiente para fechar o gate atual de backup/migration da FNR-026.
- O PRD não define SLA de disponibilidade; ainda assim, a composição não atende qualquer expectativa de execução contínua ou prazo de conclusão. RF02/RF03/RF08/RF16 só podem ser demonstrados com API e broker ativos. RNF-04 depende da persistência Neon e permanece exposto à falta de recuperação comprovada.
- Sem confirmação da política de 28 dias e sem correção da lacuna de recovery, não há garantia de recuperação de uma obrigação após remoção da mensagem confirmada; portanto, a sincronização não pode ser habilitada.

### D6 — Fontes e estado das evidências

Os limites acima foram consultados em 29/11/2026 nas fontes oficiais [Render Free](https://render.com/docs/free), [CloudAMQP Plans](https://www.cloudamqp.com/plans.html), [CloudAMQP FAQ](https://www.cloudamqp.com/docs/faq/) e [Neon Plans](https://neon.com/docs/introduction/plans). São limites documentados, não prova de configuração, compatibilidade ou operação dos serviços escolhidos.

## Verification Plan

Usar provas sintéticas e proporcionais: interrupção antes da entrega da outbox, após confirmação do broker, durante consumo com lease e após commit antes do ack; reinício, redelivery e duplicata devem preservar a mesma SyncRun e fencing. Provar limites de recovery localmente com broker isolado. Somente após autorização operacional própria, medir suspensão/retomada por tráfego HTTP real e validar o broker com dados sintéticos; não disparar sync financeira real.

## Risks / Trade-offs

- A suspensão interrompe consumer e recovery → informar atraso sem prometer conclusão; somente requisição real desperta a API.
- A retenção do Little Lemur pode remover uma fila/mensagem → esclarecer a política e provar reconciliação; manter sync indisponível enquanto houver dúvida.
- O recovery atual não repara mensagem confirmada e depois removida → desenhar e testar republish limitado da mesma SyncRun antes de habilitar o transporte.
- Neon Free não oferece backup agendado/SLA → o gate de backup/restauração da FNR-026 permanece bloqueante até existir procedimento aplicável e evidência autorizada.
- Render Free não comporta um worker separado → manter o consumer no processo Web da API ou revisar a composição antes de código.

## Migration Plan

1. Aprovar o planejamento e fechar a compatibilidade/topologia, política de retenção e desenho de recovery antes de qualquer código dependente.
2. Implementar e validar localmente com RabbitMQ/PostgreSQL descartáveis e dados sintéticos, preservando outbox, idempotência, lease e fencing.
3. Só depois de autorizações operacionais específicas, validar limites e recuperação Neon, configurar serviços/secrets e provar suspensão/retomada com requests reais e payloads sintéticos. Sem autorização, manter tarefas operacionais abertas.
4. Habilitar sync hospedada somente se cada gate de broker, recovery, backup, segurança e compatibilidade for comprovado; caso contrário, deixar a aceitação indisponível e revisar a composição.

## Open Questions / Gates

1. CloudAMQP confirma o efeito dos 28 dias em filas não vazias e a preservação de mensagens persistentes?
2. A versão Little Lemur suporta a topologia e os tempos exigidos por MassTransit 8.5.12?
3. Qual mudança persistente permite reconciliar mensagem confirmada e posteriormente removida sem reenfileiramento ilimitado?
4. Como fechar o gate de backup/recuperação Neon Free exigido pela FNR-026?
