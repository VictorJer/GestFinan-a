# Spec Delta

## ADDED Requirements

### Requirement: Seletor de categoria corresponde à associação confirmada
A linha SHALL indicar a categoria confirmada pelo servidor e o seletor SHALL iniciar na opção do mesmo ID, inclusive na opção virtual “Sem categoria” quando o ID for nulo. Se a opção correspondente ainda não estiver carregada, SHALL indicar ausência de seleção editável, sem escolher outra categoria nem enviar PATCH automaticamente.

#### Scenario: Categoria Saúde após carregar opções de forma assíncrona
- **GIVEN** o movimento retornou ID da categoria Saúde e o catálogo ainda não chegou
- **WHEN** as opções passam a incluir Saúde e Alimentação
- **THEN** a linha e o seletor mostram Saúde, e nenhum PATCH é enviado sem ação explícita

#### Scenario: Sem categoria ou opção indisponível
- **WHEN** o movimento tem categoria nula ou um ID que o catálogo da sessão não contém
- **THEN** o seletor mostra respectivamente “Sem categoria” ou escolha indisponível; não seleciona Alimentação como padrão nem altera a associação persistida

#### Scenario: Salvar e reler com erro
- **GIVEN** o titular selecionou outra categoria e enviou o PATCH explícito
- **WHEN** a API confirma a mudança ou recusa a gravação/releitura
- **THEN** a interface reflete somente categoria confirmada, sinaliza quando a leitura ainda é anterior e não sobrescreve o dado original ou campo de observação

### Requirement: Motivos internos conhecidos com rótulos fiéis
A lista SHALL apresentar rótulos em português para os códigos de motivo publicados pela API para natureza, situação e data; códigos não contratados SHALL manter aviso de desconhecimento sem exibir o código bruto ou inventar uma classificação financeira.

#### Scenario: Código conhecido em cada dimensão
- **WHEN** a API retorna `UNKNOWN_OPERATION_TYPE` para natureza, `NOT_EFFECTIVE` para situação ou `MISSING_DATE_OFFSET` para data
- **THEN** cada motivo mostra seu rótulo específico em português, sem alterar a natureza, situação ou data recebidas

#### Scenario: Código externo não contratado
- **WHEN** a resposta contém um motivo diferente dos códigos permitidos
- **THEN** a lista mostra “Motivo não reconhecido”, sem refletir o texto externo nem descartar o movimento

### Requirement: Linhas compactas com detalhes por movimento
A lista SHALL mostrar em cada linha fechada descrição, data identificada, valor e moeda individuais, natureza/situação e categoria confirmada, com ação para expandir detalhes do mesmo movimento. Observação e sua edição, edição de categoria, motivos, metadados e revisão de recorrência SHALL permanecer acessíveis nos detalhes sem outra lista nem perda de rascunhos ao alternar expansão.

#### Scenario: Consultar e organizar movimento com teclado
- **GIVEN** há uma lista paginada e uma sugestão de recorrência associada a uma linha
- **WHEN** o titular expande essa linha com teclado e altera categoria, observação ou decisão de recorrência
- **THEN** encontra as ações e o feedback no contexto do mesmo movimento e as gravações ocorrem somente após confirmação explícita

#### Scenario: Recolher após erro ou edição não salva
- **WHEN** o titular fecha e reabre detalhes com rascunho ainda não confirmado ou erro de gravação
- **THEN** a categoria confirmada continua distinta do rascunho, o erro continua compreensível e nenhuma alteração é enviada por expandir/recolher

#### Scenario: Tela estreita e filtros existentes
- **WHEN** a lista é usada em celular com busca, filtros e paginação já aplicados
- **THEN** informações principais e acesso aos detalhes são legíveis com foco visível; filtros, contagem integral, CSV e cobertura permanecem disponíveis sem totais de movimentos
