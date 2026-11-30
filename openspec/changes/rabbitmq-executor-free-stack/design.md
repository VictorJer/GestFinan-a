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

### D3 — Compatibilidade do alvo é gate; confirmação não prova execução

A documentação pública de CloudAMQP indica RabbitMQ compartilhado com TLS, mas não prova compatibilidade da versão oferecida com MassTransit 8.5.12/RabbitMQ.Client 7.2.2. Antes de código dependente do transporte, devem ser verificados versão e protocolo, TLS, permissões, publisher confirms, roteamento, fila classic durável, mensagem persistente e ausência de auto-delete/TTL incompatíveis, além dos limites de ack. A confirmação do publisher comprova somente a confirmação de publicação pelo broker; roteamento e consumo são verificações distintas. Render Free não oferece background worker gratuito, portanto qualquer desenho que exija processo separado é incompatível com esta composição.

A configuração atual não explicita todos os atributos. Se qualquer requisito necessário não puder ser suportado ou comprovado, não implementar o caminho dependente nem habilitar SyncRun hospedada; revisar a composição primeiro. Uma prova local com broker descartável não comprova os limites ou a política de retenção do serviço CloudAMQP.

### D4 — PostgreSQL mantém a obrigação; recovery limitado reenvia a mesma SyncRun

A aceitação persiste SyncRun e mensagem na bus outbox na mesma transação PostgreSQL. Esse estado persistido continua sendo a fonte da obrigação. `ExecutionMessageEnqueuedAtUtc` é gravado junto da intenção de criar a mensagem na outbox; não é confirmação do publisher, evidência de consumo nem garantia de retenção no broker. A interrupção do consumer com mensagem persistente não reconhecida continua permitindo redelivery; idempotência, lease e fencing permanecem obrigatórios.

Há uma lacuna conhecida: `SyncRunExecutionRecoveryCoordinator` só seleciona execuções com `ExecutionMessageEnqueuedAtUtc` nulo. Não reconcilia uma execução ainda não iniciada cuja mensagem já saiu da outbox e depois deixou de estar disponível. A correção proposta é reconciliar estado persistido enquanto a API estiver ativa:

1. Se a mensagem correspondente ainda estiver pendente na outbox, não criar outra; o despachante da outbox continua responsável por essa entrega.
2. Para SyncRun não terminal e elegível, confirmar sob o lock existente da conexão que não há lease vigente, que não há entrega pendente na outbox e que o intervalo persistido desde o último despacho venceu.
3. Na mesma transação curta, registrar contador/agenda de recovery persistentes e criar outra mensagem na outbox para a mesma SyncRunId e janela original. O reenvio não incrementa `AttemptNumber`; uma tentativa financeira só começa após aquisição efetiva de lease.
4. Limitar os novos despachos por um orçamento finito e persistente, separado do orçamento de tentativas financeiras. Valores de intervalo e limite devem ser escolhidos e justificados com provas locais antes da habilitação hospedada; não são presumidos nesta revisão.
5. Ao esgotar o orçamento de despacho, persistir motivo operacional sanitizado na mesma SyncRun, interromper reenvios automáticos e manter a execução não terminal/visível. A execução ativa continua bloqueando uma nova aceitação para a conexão até intervenção controlada, sem endpoint público irrestrito. O limite de tentativas financeiras já iniciado continua obedecendo ao contrato canônico e não é substituído pelo orçamento de delivery recovery.

O reconciliador não consegue provar que uma mensagem foi removida: ausência de lease e de outbox pendente após um intervalo é um sinal de falta de progresso. Uma mensagem original atrasada pode chegar após o reenvio. Essa duplicidade é intencionalmente tolerada; lock, lease, fencing e idempotência pela SyncRunId impedem processamento financeiro concorrente ou duplicado. O limite evita criar novas mensagens indefinidamente, mas não transforma confirmação do broker em garantia de retenção. Se a política de retenção CloudAMQP permanecer ambígua ou a recuperação não for comprovada, a aceitação hospedada continua indisponível.

### D5 — Limites observados e requisitos não atendidos

- **Render Free:** 0,1 CPU/512 MB, filesystem efêmero, cota de 750 horas/workspace/mês e sem background worker gratuito; suspensão após 15 minutos sem tráfego HTTP/WebSocket e retomada em aproximadamente um minuto. Não garante execução durante suspensão.
- **CloudAMQP Little Lemur:** plano compartilhado; 1 milhão de mensagens/mês (publicação e consumo contam), até 20 conexões, 100 filas e 10.000 mensagens enfileiradas. A documentação publica limite de inatividade de fila de 28 dias, mas não esclarece o efeito em fila não vazia ou em suas mensagens; isso não é garantia de retenção. Instâncias sem publicação/consumo por dois meses podem ser excluídas após aviso. Não há SLA publicado para o plano compartilhado.
- **Neon Free:** 100 CU-horas/projeto/mês, 1 GB, 5 GB de transferência e suspensão após cinco minutos; histórico de seis horas limitado a 1 GB de alterações, uma snapshot manual, sem backup agendado ou SLA. Isso não demonstra RPO/RTO ou recuperação suficiente para fechar o gate atual de backup/migration da FNR-026.
- O PRD não define SLA de disponibilidade; ainda assim, a composição não atende qualquer expectativa de execução contínua ou prazo de conclusão. RF02/RF03/RF08/RF16 só podem ser demonstrados com API e broker ativos. RNF-04 depende da persistência Neon e permanece exposto à falta de recuperação comprovada.
- A confirmação de publicação não prova consumo nem retenção indefinida. Sem esclarecimento verificável da política de 28 dias e sem recovery limitado comprovado para a mesma SyncRun, não se pode alegar recuperação de uma obrigação após remoção da mensagem; a sincronização permanece indisponível.

### D6 — Fontes e estado das evidências

Os limites acima foram consultados em 29/11/2026 nas fontes oficiais [Render Free](https://render.com/docs/free), [CloudAMQP Plans](https://www.cloudamqp.com/plans.html), [CloudAMQP FAQ](https://www.cloudamqp.com/docs/faq/), [RabbitMQ publisher confirms](https://www.rabbitmq.com/docs/confirms), [RabbitMQ TTL](https://www.rabbitmq.com/docs/ttl) e [Neon Plans](https://neon.com/docs/introduction/plans). A documentação de confirms separa a confirmação de publicação da confirmação do consumidor; TTL e a regra de inatividade CloudAMQP não esclarecem, por si, o efeito dos 28 dias em fila não vazia. São limites e semânticas documentados, não prova de configuração, compatibilidade ou operação dos serviços escolhidos.

## Verification Plan

Usar provas sintéticas e proporcionais com PostgreSQL e broker descartáveis: outbox ainda pendente não gera outra mensagem; confirmação seguida de ausência de início e vencimento do intervalo reconcilia a mesma SyncRun; a mensagem original atrasada após reenvio, dois reconciliadores concorrentes e disputa com o consumer não produzem duas posses nem efeitos; lease expirado e fencing permanecem efetivos; orçamento de recovery esgotado deixa motivo sanitizado observável, execução não terminal e nenhuma nova aceitação para a conexão. Repetir interrupção antes da outbox, durante consumo e após commit antes do ack. Medir/justificar intervalo e limite finito antes da habilitação. Somente após autorização operacional própria, medir suspensão/retomada por tráfego HTTP real e validar o broker com dados sintéticos; não disparar sync financeira real.

## Risks / Trade-offs

- A suspensão interrompe consumer e recovery → informar atraso sem prometer conclusão; somente requisição real desperta a API.
- A retenção do Little Lemur pode remover uma fila/mensagem e a documentação é ambígua → obter esclarecimento verificável e provar recovery limitado; manter sync indisponível enquanto qualquer gate estiver aberto.
- A falta de progresso não prova remoção e uma mensagem antiga pode chegar após o reenvio → tolerar duplicatas somente pelo mesmo SyncRunId e validar lock, lease, fencing, idempotência e limite persistido em concorrência.
- O orçamento finito de recovery pode se esgotar sem entrega → deixar a obrigação não terminal, observável e bloqueante até intervenção controlada, sem reenfileiramento automático ilimitado.
- Neon Free não oferece backup agendado/SLA → o gate de backup/restauração da FNR-026 permanece bloqueante até existir procedimento aplicável e evidência autorizada.
- Render Free não comporta um worker separado → manter o consumer no processo Web da API ou revisar a composição antes de código.

## Migration Plan

1. Aprovar os artefatos; fechar compatibilidade/topologia necessária ao código e manter explícitos os gates ainda pendentes do fornecedor e da recuperação hospedada.
2. Implementar e validar localmente com RabbitMQ/PostgreSQL descartáveis e dados sintéticos; qualquer estado persistente novo de recovery recebe migration aditiva provada apenas no PostgreSQL descartável/local.
3. Só depois de autorizações operacionais específicas, validar limites e recuperação Neon, configurar serviços/secrets e provar suspensão/retomada com requests reais e payloads sintéticos. Sem autorização, manter tarefas operacionais abertas; nenhuma operação Neon está autorizada por esta mudança.
4. Habilitar sync hospedada somente se cada gate de broker, retenção, recovery, backup, segurança e compatibilidade for comprovado; caso contrário, deixar a aceitação indisponível e revisar a composição.

## Open Questions / Gates

1. CloudAMQP confirma o efeito dos 28 dias em filas não vazias e a preservação de mensagens persistentes? Até haver resposta verificável, o gate de retenção permanece aberto.
2. A versão Little Lemur suporta a topologia, TLS, roteamento, confirmações e limites exigidos por MassTransit 8.5.12?
3. Quais intervalo mínimo e orçamento finito de novos despachos atendem aos ensaios locais sem consumir tentativas financeiras nem criar reenfileiramento ilimitado? Selecionar e justificar antes da habilitação.
4. Como fechar o gate de backup/recuperação Neon Free exigido pela FNR-026? Esta questão pertence à FNR-026, permanece bloqueada em 2.3 e não autoriza operações Neon nesta mudança.
