# Spec Delta

## ADDED Requirements

### Requirement: Identificação opcional do cartão na importação
A importação SHALL preservar o nome e os quatro últimos dígitos do cartão somente quando a origem os fornecer em campos confiáveis. Para a mesma identidade externa, uma nova importação bem-sucedida SHALL atualizar esses campos disponíveis sem mudar o ID interno nem a política atual de moeda, movimentos ou anotações; ausência na origem SHALL não apagar valor anteriormente confirmado.

#### Scenario: Primeira coleta com identificação disponível
- **WHEN** o cartão elegível contém nome e final mascarado válidos na resposta da origem e a importação confirma a promoção
- **THEN** a consulta posterior do mesmo cartão apresenta esses dois campos sem número completo ou identificação fictícia

#### Scenario: Identificação ausente ou parcialmente recebida
- **GIVEN** o cartão possui ou não identificação anteriormente confirmada
- **WHEN** uma nova resposta omite nome ou final ou informa campo vazio
- **THEN** o campo omitido mantém o último valor confirmado, ou permanece indisponível se nunca houve valor confirmado; nenhum dado é derivado de ID, descrição ou número completo

#### Scenario: Atualização idempotente com anotações
- **GIVEN** há cartão e movimentos identificados pela origem e anotados pelo titular
- **WHEN** a mesma coleta é confirmada duas vezes, com identificação válida nova ou igual
- **THEN** existe o mesmo cartão e os mesmos movimentos sem duplicação; categoria, observação e decisões de recorrência não são modificadas

#### Scenario: Falha antes da promoção
- **GIVEN** um cartão persistido tem dados anteriormente confirmados
- **WHEN** a coleta ou a promoção falha antes do commit
- **THEN** nome, final, movimentos e horário de último sucesso anteriores permanecem, sem atualização parcial da identificação
