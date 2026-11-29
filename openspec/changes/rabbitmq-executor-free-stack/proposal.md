# Proposal

## Why

A FNR-026 mantém broker e consumer fora de seu escopo aprovado. O titular escolheu planejar uma composição gratuita para uso pessoal/acadêmico, mas habilitar o executor exige uma mudança separada, compatibilidade MassTransit/RabbitMQ comprovada e limites de recuperação explícitos.

## What Changes

- Manter Cloudflare Pages para o frontend e planejar Render Free + Neon Free para a API e o banco.
- Planejar CloudAMQP Little Lemur como RabbitMQ externo; o consumer e a recuperação permanecem no processo da API, sem worker separado.
- Preservar outbox PostgreSQL, idempotência por SyncRun, lease, fencing e retomada da mesma execução.
- Não habilitar sincronização até verificar topologia, retenção do broker e recuperação de mensagens ausentes.
- Registrar suspensão, retomada, quotas e lacunas de backup/disponibilidade sem prometer execução contínua.

## Traceability

FNR-040, dependente de FNR-013/014 e FNR-026, antecede a validação final FNR-028. Referências: RF02/RF03/RF08/RF16, RNF-01/03/04/05/09/10 e TDD DT-50–53/61–62/§20. A FNR-026 e sua mudança OpenSpec não são alteradas.

## Non-Goals

Provisionar ou cobrar serviços, mudar planos, obter secrets, executar migration, publicar/deploy, sincronizar dados financeiros reais, manter a API acordada por pings ou criar garantia de SLA/execução contínua.
