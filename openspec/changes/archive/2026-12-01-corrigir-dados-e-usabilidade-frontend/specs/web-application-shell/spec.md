# Spec Delta

## ADDED Requirements

### Requirement: Mensagem inicial coerente com a sessão
A home pública SHALL adaptar seu texto e a ação principal ao estado da sessão local: orientar login somente visitantes e oferecer abertura da visão protegida a quem já está autenticado. A própria home SHALL continuar sem consulta financeira e sem intenção automática de atualização.

#### Scenario: Sessão local válida
- **GIVEN** o titular concluiu login e a sessão local continua válida
- **WHEN** abre a página inicial
- **THEN** encontra mensagem para continuar na área e link à visão geral, sem convite para entrar novamente nem POST de sincronização

#### Scenario: Visitante ou sessão encerrada
- **WHEN** alguém abre a home sem sessão local válida ou após logout/expiração
- **THEN** vê convite ao login sem dados privados, link protegido exposto nem requisição financeira
