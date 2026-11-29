# api-container-runtime Specification

## Purpose

Permitir executar a API em um contêiner de produção verificável, mantendo configuração e dados fora da imagem e preservando os contratos de diagnóstico, autenticação e recuperação já existentes.

## Requirements

### Requirement: Inicialização HTTP configurável da imagem
A imagem de produção da API SHALL iniciar o serviço HTTP em ambiente não Development, com porta configurável e padrão documentado, sem privilégios de root ou dependência de armazenamento persistente no filesystem do contêiner.

#### Scenario: Porta padrão
- **WHEN** o operador inicia a imagem com seu padrão de porta e publica a porta no host
- **THEN** a API atende requisições HTTP nessa porta sem exigir login para `GET /health`

#### Scenario: Porta substituída
- **WHEN** o operador configura uma porta HTTP diferente antes de iniciar o contêiner
- **THEN** a API atende na porta configurada, sem alterar o contrato dos endpoints

### Requirement: Liveness isolada de prontidão financeira
No contêiner, `GET /health` SHALL manter o status, corpo mínimo e anonimato existentes, sem ser apresentado como confirmação de disponibilidade de banco, broker, autenticação ou provedor financeiro.

#### Scenario: Dependências não configuradas
- **GIVEN** a API iniciou sem banco ou credenciais de autenticação e provedor
- **WHEN** o operador consulta `GET /health` no contêiner
- **THEN** recebe HTTP 200 e somente `{"status":"ok"}`, sem informação de dependências nem segredos

#### Scenario: Diagnóstico não habilita acesso protegido
- **GIVEN** as dependências de autenticação estão indisponíveis
- **WHEN** o contêiner responde ao health e uma chamada protegida é feita
- **THEN** o health continua sendo apenas liveness e a chamada protegida não entrega dados sem sessão válida

### Requirement: Configuração sensível externa e armazenamento persistente independente
A imagem SHALL não conter segredos, credenciais ou dados financeiros reais e SHALL aceitar a configuração sensível necessária por fonte externa protegida. Reinicialização do contêiner SHALL preservar dados e sessões que estejam no banco persistente configurado, sem criar estado financeiro local substituto.

#### Scenario: Inspeção da imagem e reinício
- **GIVEN** banco persistente e credenciais são fornecidos por configuração externa
- **WHEN** o operador recria o contêiner com o mesmo banco e a mesma chave de assinatura
- **THEN** dados e sessões ainda válidos permanecem acessíveis conforme as regras existentes, sem depender de um volume de dados da API

#### Scenario: Segredos ausentes
- **WHEN** o operador inicia a imagem sem configuração protegida de autenticação
- **THEN** o processo não inventa credenciais, chave ou banco e as operações protegidas falham fechadas conforme o contrato existente

### Requirement: Encerramento e retomada sem sucesso artificial
O contêiner SHALL permitir encerramento sinalizado e reinício preservando as obrigações persistidas de sincronização. Interrupção durante processamento SHALL não anunciar sucesso financeiro sem confirmação, não criar execução paralela e SHALL manter a possibilidade de recuperação segundo o contrato de execução existente.

#### Scenario: Interrupção durante execução
- **GIVEN** uma sincronização aceita foi persistida e está em processamento
- **WHEN** o processo do contêiner recebe sinal de encerramento antes da promoção confirmada
- **THEN** não marca sucesso artificial nem perde o histórico anterior e a mesma execução fica recuperável conforme sua posse e obrigação persistidas

#### Scenario: Retomada após reinício
- **GIVEN** a execução anterior permanece pendente ou tem posse expirada
- **WHEN** a API reinicia com o mesmo banco e transporte autorizados
- **THEN** a obrigação pode ser retomada sem criar outra `SyncRun` para a mesma intenção

### Requirement: Instruções operacionais sem exposição de chaves
O projeto SHALL disponibilizar procedimento reproduzível para construir, iniciar, verificar e encerrar a imagem, incluindo geração e rotação coordenada da chave de assinatura e explicação da proteção de tokens administrativos Identity, sem revelar valores reais nem confundir liveness local com publicação hospedada.

#### Scenario: Operação documentada
- **WHEN** um operador autorizado segue as instruções para construir, iniciar e verificar a imagem em ambiente de teste
- **THEN** consegue identificar porta, health, fonte externa de configuração, limites da prova e procedimento de encerramento sem consultar segredos versionados

#### Scenario: Rotação da chave de assinatura
- **WHEN** o operador precisa substituir a chave de assinatura entre reinicializações
- **THEN** as instruções exigem troca protegida e reinício coordenado, esclarecem que tokens anteriores deixam de validar e não alegam aceitação simultânea de chave antiga
