# Spec Delta

## MODIFIED Requirements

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
