# Spec Delta

## Purpose

Garantir que a API hospedada só seja disponibilizada a partir de uma revisão validada, com schema compatível e configuração protegida, e que seu estado operacional seja verificável sem confundi-lo com a conclusão da integração financeira.

## ADDED Requirements

### Requirement: Destino hospedado protegido
A API hospedada SHALL usar conexão cifrada para o banco, configuração sensível externa e acesso HTTPS; SHALL não publicar credenciais, dados financeiros ou rota protegida sem autorização.

#### Scenario: Requisição sem autenticação
- **WHEN** uma pessoa não autenticada tenta consultar dados financeiros no endereço público da API
- **THEN** não recebe dados financeiros e a resposta preserva o contrato de autorização da API

#### Scenario: Configuração ausente ou incompleta
- **WHEN** falta chave de autenticação ou conexão de banco válida no serviço hospedado
- **THEN** as operações protegidas falham fechadas, sem inventar configuração ou revelar segredo

### Requirement: Schema hospedado administrado antes da publicação dependente
Uma versão que dependa de novo schema SHALL ser publicada somente após verificação de compatibilidade e aplicação explícita e bem-sucedida das migrations correspondentes no destino autorizado; a API SHALL não aplicar migrations no startup.

#### Scenario: Atualização compatível
- **GIVEN** o destino e a versão anterior ativa foram conferidos e a atualização é compatível
- **WHEN** a migration administrativa é aplicada e verificada antes da integração que habilita a publicação dependente
- **THEN** a nova versão pode seguir para o gate de publicação preservando o acesso da versão anterior durante a transição

#### Scenario: Preflight ou migration falha
- **WHEN** o destino, a compatibilidade ou a aplicação da migration não são confirmados
- **THEN** a integração que dispararia a nova versão fica bloqueada e o serviço anterior não é substituído por versão dependente do schema incerto

### Requirement: Publicação vinculada à revisão validada
A publicação da API SHALL usar somente o commit integrado aprovado de `main` com os checks aplicáveis concluídos com sucesso; SHALL não existir caminho paralelo de auto-deploy nem permitir que revisão anterior sobrescreva uma mais nova.

#### Scenario: Checks incompletos ou não aprovados
- **WHEN** falta um check aplicável, um check falha ou a revisão a publicar não corresponde ao commit validado
- **THEN** nenhum deploy da revisão é disparado

#### Scenario: Revisão validada
- **GIVEN** os gates documentais, de revisão e de migration aplicáveis foram satisfeitos
- **WHEN** o commit integrado em `main` conclui os checks exigidos e é selecionado para publicação
- **THEN** somente essa revisão é implantada e sua identidade e resultado ficam verificáveis sem expor segredos

#### Scenario: Deploy atrasado
- **WHEN** uma solicitação de publicação antiga termina depois de uma revisão mais nova aprovada
- **THEN** a revisão antiga não substitui a nova no serviço hospedado

### Requirement: Diagnóstico e acesso hospedados verificáveis
A entrega hospedada SHALL permitir conferir liveness, login do titular, autorização e leitura protegida no banco autorizado com evidência sanitizada; SHALL distinguir essas provas de prontidão financeira e de aceite funcional final.

#### Scenario: Liveness sem dependências
- **WHEN** o endpoint público `GET /health` responde 200 com `{"status":"ok"}`
- **THEN** a evidência é registrada apenas como liveness, não como prova de banco, broker ou provedor

#### Scenario: Conta de ensaio autorizada
- **GIVEN** um titular de ensaio foi provisionado por processo autorizado e o schema está compatível
- **WHEN** ele efetua login, consulta uma rota protegida e a mesma rota é chamada sem sessão válida
- **THEN** login e leitura autorizada são confirmados e a chamada não autorizada não revela dados; resultados são registrados sem identidade, token ou conteúdo financeiro

#### Scenario: Falha e recuperação do banco
- **WHEN** a dependência persistente fica indisponível e posteriormente retorna em um ensaio autorizado
- **THEN** a operação protegida não anuncia sucesso indevido e o acesso é recuperável sem recriar dados ou sessões válidas de forma fictícia

### Requirement: Limite explícito do transporte de sincronização
A entrega da API sem broker hospedado validado SHALL não ser declarada pronta para sincronização, importação ou retomada de execuções hospedadas; sua documentação SHALL manter o gate externo de mensageria e a validação final hospedada em aberto.

#### Scenario: Broker ainda não provisionado
- **WHEN** a API é publicada com transporte de mensageria ausente ou não validado
- **THEN** somente os fluxos hospedados efetivamente testados são declarados disponíveis e não há alegação de importação concluída ou de cobertura financeira atualizada

#### Scenario: Health com broker indisponível
- **WHEN** `GET /health` responde mesmo sem broker operacional
- **THEN** a resposta não é usada como aceite de MQ-P01–04, sincronização nem de FNR-028
