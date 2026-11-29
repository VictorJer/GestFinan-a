# Tasks

**Aprovação do planejamento (29/11/2026):** o titular aprovou explicitamente no harness a revisão TDD 0.58, BACKLOG 0.120 e os quatro artefatos desta mudança como gate de planejamento pré-código FNR-040. A aprovação não autoriza implementação, provisionamento, cobrança, acesso a secrets, migration, deploy ou operações Git.

## 1. Planejamento e compatibilidade — sem operações externas

- [ ] 1.1 Vincular FNR-040 a FNR-013/014/026/028, DT-50–53/61–62 e RF/RNF existentes; preservar FNR-026 em 7/15.
- [ ] 1.2 Conferir documentação atual de Render, CloudAMQP, Neon e MassTransit, registrar versões/quotas com fontes oficiais e obter esclarecimento documental sobre fila não vazia após 28 dias e persistência; sem provisionar broker.
- [ ] 1.3 Fechar o desenho para recuperação de mensagem confirmada e posteriormente removida; se não houver solução limitada e segura, manter sync fora de serviço.

## 2. Implementação local após aprovação própria

- [ ] 2.1 Configurar explicitamente transporte TLS, publisher confirms e fila classic durável/persistente compatível; validar versão e permissões antes de habilitar aceitação.
- [ ] 2.2 Ajustar a reconciliação persistente para recuperar obrigação ausente sem criar SyncRun paralela, preservando outbox, idempotência, lease, fencing e limites de tentativas.
- [ ] 2.3 Testar falhas de topologia/configuração fechadas: configuração ausente/incompatível mantém sync indisponível e não expõe segredo.
- [ ] 2.4 Provar localmente outbox pendente, confirmação seguida de queda, interrupção durante consumo, lease expirada, redelivery, duplicata e commit antes de ack.

## 3. Validação hospedada somente com autorização operacional futura

- [ ] 3.1 Antes de configurar qualquer serviço, obter autorizações específicas; confirmar destino, custo zero, secrets protegidos e compatibilidade real. Sem autorização, registrar bloqueio.
- [ ] 3.2 Medir suspensão após inatividade e retomada por requisição HTTP real; com dados sintéticos, verificar fila, limites, persistência e redelivery. Registrar latência observada, sem pings artificiais ou SLA; não executar sync financeira real.
- [ ] 3.3 Confirmar recuperação Neon aplicável e os gates de migration da FNR-026 antes de alterar schema ou habilitar uso dependente.

## 4. Fechamento

- [ ] 4.1 Executar validações proporcionais, `openspec validate` e diff/links; registrar apenas evidências reais e limitações.
- [ ] 4.2 Conferir FNR-040, atualizar estado do backlog e submeter a validação final FNR-028; não declarar disponibilidade contínua ou aceite hospedado sem prova.
