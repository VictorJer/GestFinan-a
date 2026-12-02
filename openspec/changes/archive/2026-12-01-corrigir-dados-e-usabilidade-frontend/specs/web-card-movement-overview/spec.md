# Spec Delta

## ADDED Requirements

### Requirement: Resumo compacto sem perder limites dos dados
A visão SHALL apresentar contagem filtrada, natureza, situação e cobertura em cartões compactos de hierarquia clara, com textos breves de uso e detalhes técnicos subordinados. SHALL preservar filtros aplicados, universo persistido e janela confirmada identificáveis perto de seus números, sem gráficos, totais ou saldos monetários de movimentos.

#### Scenario: Resumo com cobertura parcial e situação desconhecida
- **WHEN** a API retorna contagem filtrada, natureza desconhecida, situação pendente e janela parcial
- **THEN** a leitura inicial distingue contagens por eixo e informa perto delas que o conjunto é filtrado; a cobertura é parcial apenas para a janela pedida, com acesso aos detalhes operacionais e à lista única

#### Scenario: Resumo vazio ou falha de leitura
- **WHEN** a seleção tem zero movimentos persistidos ou a consulta falha após uma resposta anterior da mesma sessão
- **THEN** os cartões não sugerem gastos zero nem sucesso novo; a tela mantém estado vazio/erro e ação de reler somente o GET

#### Scenario: Larguras e navegação diferentes
- **WHEN** o titular abre a visão em desktop, largura intermediária e celular com teclado ou ampliação
- **THEN** os cartões se reorganizam sem ocultar filtros, cobertura, estados desconhecidos ou o caminho para a lista, com foco e ordem de leitura preservados
