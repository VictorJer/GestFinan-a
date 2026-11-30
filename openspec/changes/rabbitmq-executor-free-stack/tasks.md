# Tasks

**Aprovação histórica (29/11/2026):** o titular aprovou explicitamente no harness o TDD 0.58, o BACKLOG 0.120 e a versão inicial dos quatro artefatos desta mudança como gate de planejamento pré-código FNR-040. Essa aprovação histórica não é transferida automaticamente para revisões posteriores.

**Aprovação vigente (29/11/2026):** o titular aprovou explicitamente no harness as revisões de spec, design e tasks como gate de planejamento pré-código FNR-040. A aprovação não autoriza implementação, provisionamento, cobrança, acesso a secrets, migration, deploy, operações Neon ou operações Git. FNR-026 permanece em 7/15, sem alteração nesta mudança.

**Revisão de direção (30/11/2026):** o titular aprovou no harness a postura conservadora de não presumir retenção CloudAMQP após 28 dias e o desenho de recovery da mesma SyncRun como direção de planejamento. A aprovação não confirma a política do fornecedor, não fecha a tarefa 1.3, não define intervalo/orçamento numéricos e não autoriza implementação.

## 1. Planejamento e compatibilidade — sem operações externas

- [x] 1.1 Vincular FNR-040 a FNR-013/014/026/028, DT-50–53/61–62 e RF/RNF existentes; verificar referências em proposal/design/Backlog e confirmar que FNR-026 continua em 7/15.
- [x] 1.2 Conferir documentação oficial de Render, CloudAMQP, Neon, RabbitMQ e MassTransit; registrar datas, quotas, limites e lacunas com links verificáveis, distinguindo fatos publicados de compatibilidade e operação ainda não comprovadas.
- [ ] 1.3 Obter esclarecimento oficial verificável sobre o limite CloudAMQP de 28 dias para filas não vazias e mensagens persistentes; registrar a resposta e sua fonte. Sem resposta inequívoca, manter o gate de retenção aberto e a aceitação hospedada indisponível.
- [x] 1.4 Especificar e revisar a reconciliação limitada a partir de PostgreSQL/outbox para a mesma SyncRun, incluindo ausência de lease/outbox pendente, orçamento de recovery separado das tentativas financeiras e estado observável ao esgotar; verificar cenários na spec e coerência no design. Intervalo e limite numéricos continuam gate explícito antes da habilitação.

## 2. Implementação local após aprovação própria

**Evidência local (30/11/2026; não encerra tarefas):** smoke descartável com RabbitMQ `4.4.1-management@sha256:bb7063462df99b69afdc435746c053e036816ca5a53937f8f2e095d3e0be9951` em `linux/amd64` e PostgreSQL 18 passou em `tmpfs`, saúde/prontidão e binds loopback. No SHA `a1fe6372784ef22357ad56cb372cb4d7e43fb2eb`, `RabbitMqApiFlowPersistsBeforeAckAndRecoversSameRunAcrossRestart` falhou na linha 190: `retryAcceptance` esperava `Accepted`, recebeu HTTP 429 `TooManyRequests`; duração 58,891 s. O TRX temporário identificou o teste, a assertion e a stack e foi removido após análise. A política padrão de cinco minutos retorna `MinimumIntervalActive`, mapeado pela API para 429; a nova intenção de chave distinta ocorria antes do prazo. Isso confirma colisão da configuração do teste, não falha demonstrada do broker.

**Correção e regressão local (30/11/2026):** `CreateApiConfiguration` agora configura `MinimumRequestInterval=00:00:01` somente nos hosts sintéticos da integração; nenhum default de produção ou assertion foi alterado. A cobertura PostgreSQL separada `OnEntryCooldownReturns429AndNextAllowedAtWithoutCreatingRunOrOutbox` continua verificando 429 e o prazo de cinco minutos. Após `dotnet build backend/Finora.slnx --no-restore` (0 avisos/erros), a seleção PostgreSQL da CI passou 257/257 e a classe RabbitMQ/PostgreSQL passou 1/1 em 1m27s, usando as imagens pinadas, tmpfs e dados sintéticos. A stack do projeto temporário foi removida com zero containers, redes ou volumes. Uma invocação intermediária `--no-build` executou o assembly antigo; só a rodada posterior ao build é evidência do código corrigido. Os três checks remotos permanecem no SHA antigo porque a correção não foi enviada.

**Impacto no PR #57:** o diff não inclui migration nem mudança de schema, operação Neon, ativação de serviço ou implementação produtiva de recovery RabbitMQ. FNR-026 2.3/2.4 são dependências de uma futura alteração que toque o destino/schema, não deste PR sem migration; FNR-026 3.2/4.1–4.4/5.2 permanecem gates de ativação/publicação e validação hospedada. O workflow Render exige `FNR_026_RENDER_DEPLOY_GATE=verified`, e a consulta de 30/11 não encontrou variáveis ou secrets configurados. FNR-040 1.3 e 2.1–2.4 continuam necessários antes de afirmar compatibilidade, retenção, recovery ou habilitar sincronização hospedada, mas não são dependências de merge do planejamento/evidências enquanto esses limites permanecerem explícitos. Na fotografia anterior à integração, a consulta reportava `REVIEW_REQUIRED` para o head do PR #57 e três checks `SUCCESS`; essa qualificação é histórica.

**Atualização factual posterior (30/11/2026):** PR #57 foi integrado no merge `0322268260f977218fb7861443dbf30d55fceb5a` a partir do head `fed3f354f505d79f456789526671eba1cd20c622`; PR #58 foi integrado no merge `f52102c5b0d6e5a8becd147d45a831909f80997e` a partir do head `2f85e41e490c208ea32fd77ef43614764ba93f4d`. As consultas reportaram `SUCCESS` nos três jobs de cada head, `reviews: []` e `reviewDecision` vazio. A configuração de proteção não foi reconsultada; esses dados não significam aceite humano nem confirmação da política ativa. FNR-040 permanece em 3/13: 1.3 e 2.1–2.4 seguem abertas, assim como os gates hospedados 3.1–3.3 e 4.1–4.2. Não foi obtida nova evidência de broker, recovery ou operação hospedada; os testes locais descritos acima não comprovam tais gates. FNR-026 permanece em 7/15 e seus gates 2.3/2.4, 3.2, 4.1–4.4 e 5.2 continuam abertos.

- [ ] 2.1 Selecionar e registrar a versão usada na validação local; configurar TLS, publisher confirms, roteamento e fila durável/persistente compatível. Verificar com testes de configuração/topologia que ausência ou incompatibilidade falha fechada; compatibilidade CloudAMQP real continua exigindo evidência própria antes de habilitar.
- [ ] 2.2 Implementar estado persistido de recovery e reconciliação transacional pela outbox, respeitando outbox ainda pendente, intervalo e limite finitos, mesma SyncRun/janela, lock, lease/fencing e separação do orçamento financeiro. Validar com testes focados de domínio e PostgreSQL descartável, incluindo migration aditiva se necessária.
- [ ] 2.3 Testar configuração ausente ou incompatível em modo fail-closed; verificar que a sincronização permanece indisponível e que testes/capturas não expõem secrets.
- [ ] 2.4 Provar localmente outbox pendente, confirmação seguida de ausência de início, mensagem original atrasada após reenvio, interrupção durante consumo, lease expirada, redelivery, duplicata, commit antes de ack, concorrência de recovery e orçamento esgotado. Verificar mesma SyncRun, ausência de efeitos duplicados e estado bloqueado observável usando somente PostgreSQL/RabbitMQ descartáveis e dados sintéticos.

## 3. Validação hospedada somente com autorização operacional futura

- [ ] 3.1 Antes de configurar qualquer serviço, obter autorizações específicas; confirmar destino, custo zero, secrets protegidos e compatibilidade real. Registrar evidências sanitizadas; sem autorização, não executar a operação e manter o gate aberto.
- [ ] 3.2 Somente após autorização, medir suspensão e retomada por requisição HTTP real e verificar fila, limites, persistência e redelivery com dados sintéticos. Registrar latência observada, sem pings artificiais, SLA ou sync financeira real.
- [ ] 3.3 Somente após autorização específica independente, confirmar recuperação Neon aplicável e gates de migration FNR-026 antes de alterar schema ou habilitar uso dependente. Sem autorização/evidência, manter a tarefa bloqueada; esta mudança não opera Neon.

## 4. Fechamento

- [ ] 4.1 Executar validações proporcionais, `openspec validate rabbitmq-executor-free-stack --strict`, conferência de diff/links e testes/builds pertinentes; registrar resultados reais, limitações e bloqueios.
- [ ] 4.2 Conferir critérios de aceite FNR-040, atualizar estado do Backlog com evidência verdadeira e submeter a validação final FNR-028; não declarar disponibilidade contínua nem aceite hospedado sem prova.

## Workflow follow-up

- Após validação e aceite da implementação, sincronizar a delta spec com a spec consolidada e arquivar a mudança conforme o fluxo autorizado; registrar base/branch e referências reais sem tratar sync ou archive como merge, publicação ou evidência operacional.
