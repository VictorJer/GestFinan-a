# Spec Delta

## ADDED Requirements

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
