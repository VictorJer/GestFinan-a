# Spec Delta

## MODIFIED Requirements

### Requirement: Página inicial pública sem dados simulados
O aplicativo SHALL abrir uma página inicial pública em português que identifique o Finora e ofereça entrada para visitantes e acesso destacado à visão geral descritiva para sessão local válida, sem tela ou mensagem de “em preparação”/“em desenvolvimento” e sem apresentar dados financeiros fictícios como reais.

#### Scenario: Primeira visita sem API ou sessão
- **WHEN** uma pessoa abre a aplicação sem sessão autenticada, inclusive com a API indisponível
- **THEN** encontra uma entrada clara para login, sem depender de consulta financeira, sem dados fictícios e sem alegar que a API está disponível

#### Scenario: Visita com sessão local válida
- **GIVEN** existe sessão local válida
- **WHEN** o titular abre a página inicial
- **THEN** encontra acesso destacado à visão geral protegida, sem consultar dados financeiros ou enviar intenção automática de atualização na própria home

## ADDED Requirements

### Requirement: Identidade e linguagem consistentes nas telas entregues
O aplicativo SHALL aplicar identidade Finora coerente à navegação, login, visão geral, cartões/conexão, movimentos, investimentos e simulador. SHALL usar textos breves voltados à tarefa, sem repetição de justificativas técnicas ou mensagens de estágio de desenvolvimento; SHALL manter visíveis estados reais, cobertura e limites relevantes.

#### Scenario: Navegação pelas telas em desktop e mobile
- **GIVEN** uma sessão local válida
- **WHEN** o titular percorre as telas disponíveis em largura de desktop, intermediária ou celular
- **THEN** encontra marca e navegação reconhecíveis, item ativo identificável, títulos/painéis/botões/tabelas com hierarquia comum, links utilizáveis sem sobreposição e foco visível por teclado

#### Scenario: Cartão com metadados parciais
- **WHEN** a API retorna cartão com nome ou final mascarado ausente
- **THEN** o cartão visual indica o campo ausente e não fabrica banco, titular, número, limite, vencimento ou gasto

#### Scenario: Falha ou cobertura incompleta
- **WHEN** uma leitura falha, não traz registros ou informa cobertura parcial/desconhecida
- **THEN** a tela mantém o estado e a orientação necessários em texto legível, sem substituí-los por métricas fictícias ou sinal de sucesso

#### Scenario: Caminho para visão e para entrada de atualização
- **GIVEN** há sessão local válida
- **WHEN** o titular abre a visão geral pela home ou pelo menu e depois visita cartões/conexão
- **THEN** a visão não inicia atualização por navegação e cartões/conexão conserva a avaliação `on-entry` uma vez por sessão, sem duplicá-la em visitas subsequentes
