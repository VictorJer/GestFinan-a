# transaction-import Specification

## Purpose

Importar os movimentos disponíveis de cartões de uma conexão financeira de forma segura e repetível, preservando a identidade, o histórico e as anotações do titular sem declarar cobertura ou semântica financeira não comprovadas.

## Requirements

### Requirement: Coleta delimitada por conexão, titular e janela
A importação SHALL operar somente para uma conexão existente pertencente ao titular informado e para os cartões dessa conexão. A primeira coleta SHALL solicitar até doze meses anteriores à referência fixada no início, respeitando a disponibilidade da origem; SHALL preservar movimentos futuros devolvidos pela origem sem criá-los artificialmente.

#### Scenario: Titular ou conexão incompatível
- **WHEN** uma importação é solicitada para conexão inexistente ou pertencente a outro titular
- **THEN** nenhuma coleta ou gravação financeira para essa conexão é realizada e o resultado não revela dados do outro titular

#### Scenario: Primeira janela com parcelas futuras
- **WHEN** a coleta inicia numa data de referência e a origem devolve movimentos históricos disponíveis e parcelas futuras
- **THEN** todas as páginas do intervalo solicitado são processadas e os movimentos futuros recebidos são preservados com sua situação própria, sem prometer doze meses de histórico observado

### Requirement: Paginação íntegra e continuação segura
A importação SHALL anexar `next` exatamente como recebido ao endpoint fixo, sem acrescentar filtros ou reconstruir `after`, até o término válido. SHALL preservar a conta e os filtros conforme o contrato da origem, sem exigir `dateFrom` literal em `next`. SHALL rejeitar origem/caminho inseguros, conta ou filtro explicitamente conflitante, continuação repetida, conta alheia, resposta inválida ou limite excedido. Página vazia ou fim da paginação não comprovam cobertura bancária integral.

#### Scenario: Várias páginas válidas
- **WHEN** a origem fornece duas ou mais páginas válidas para o mesmo cartão e filtros e encerra a continuação
- **THEN** os registros de todas as páginas são considerados para publicação, sem limitar a coleta à primeira

#### Scenario: Continuação sem `dateFrom` literal
- **GIVEN** a primeira página foi solicitada com `dateFrom` fixo
- **WHEN** `next` é uma query relativa válida para o mesmo endpoint e conta, sem `dateFrom` explícito e sem filtro conflitante
- **THEN** o cliente a segue sem alterar `next`, conforme a garantia documental de preservação dos filtros; o teste sintético não comprova o comportamento real da origem

#### Scenario: Falha na segunda página ou cursor inválido
- **WHEN** uma página posterior falha, declara outra conta ou filtro explicitamente conflitante, repete o cursor ou aponta para destino não autorizado
- **THEN** a coleta falha ou é marcada incompleta, não publica o intervalo como completo, não renova o último sucesso e não segue o destino inseguro

### Requirement: Publicação consistente do conjunto coletado
A importação SHALL validar o conjunto antes de torná-lo visível como resultado bem-sucedido e SHALL aplicar suas alterações de forma atômica. Falha de coleta, persistência ou cancelamento antes da confirmação SHALL preservar o conjunto anterior e o horário do último sucesso.

#### Scenario: Falha após páginas já recebidas
- **GIVEN** existe um histórico anteriormente confirmado
- **WHEN** a coleta é interrompida após receber parte das páginas
- **THEN** os movimentos anteriores permanecem disponíveis, as páginas parciais não são publicadas como nova importação completa e o horário de sucesso não avança

#### Scenario: Falha durante a gravação
- **WHEN** a gravação de um movimento ou cartão do conjunto completo falha antes da confirmação
- **THEN** nenhuma alteração parcial do conjunto ou avanço do último sucesso permanece confirmado

### Requirement: Identidade estável e importação repetível
A importação SHALL identificar cartão pela conexão e identificador externo, e movimento pelo cartão e identificador externo opaco. SHALL atualizar registros mutáveis com o mesmo identificador interno e preservar categoria e observação pessoais; SHALL não deduplicar por nome, final, descrição, data ou valor, nem excluir por ausência numa resposta.

#### Scenario: Repetição idêntica e conteúdo coincidente
- **WHEN** o mesmo conjunto é importado duas vezes, contendo movimentos diferentes com descrição, data e valor iguais
- **THEN** a segunda importação não cria duplicatas, os movimentos de IDs externos distintos continuam distintos e suas anotações permanecem vinculadas

#### Scenario: Pendência alterada e movimento ausente
- **GIVEN** um movimento possui anotação pessoal e outro foi importado anteriormente
- **WHEN** uma nova coleta traz nova situação ou valor para o primeiro, mas não devolve o segundo
- **THEN** o primeiro mantém sua identidade e anotação com fatos de origem atualizados e o segundo não é excluído

#### Scenario: ID repetido de forma contraditória na mesma coleta
- **WHEN** duas páginas da mesma coleta retornam o mesmo identificador externo e conta com conteúdo contraditório
- **THEN** o conjunto não é publicado por arbitragem silenciosa entre versões

### Requirement: Reconexão conservadora
A importação SHALL exigir prova de continuidade entre identidades de conexão/cartão antes de reutilizar movimentos após reconexão. SHALL interromper a reconciliação ambígua sem fundir contas por nome, final do cartão ou coincidência de valores; SHALL preservar o histórico confirmado e as anotações.

#### Scenario: Continuidade demonstrável
- **WHEN** um identificador de conexão muda e há vínculo verificável entre a identidade anterior e a nova para o mesmo titular, provedor e cartão
- **THEN** movimentos já conhecidos mantêm identidade e anotações, sem criar segunda carteira

#### Scenario: Mesmo final de cartão sem prova de continuidade
- **WHEN** duas contas compartilham nome ou últimos dígitos, mas não há vínculo confiável entre as identidades externas
- **THEN** a importação não as funde nem publica uma reconciliação presumida

#### Scenario: Reconexão solicitada por chamador interno confiável
- **GIVEN** um chamador interno confiável solicita reconectar a conexão existente a um novo item e a leitura completa do novo item retorna exatamente o conjunto não vazio de IDs externos de cartões já persistidos
- **WHEN** a promoção confirma o mesmo titular/provedor e que o item candidato não pertence a outra conexão/titular nem consta como identidade aposentada
- **THEN** a troca do item ativo, o registro do item anterior como aposentado e a reconciliação de cartões/movimentos ocorrem atomicamente, preservando UUIDs e anotações; nenhum endpoint HTTP aceita o item candidato

#### Scenario: Repetição de item aposentado
- **GIVEN** o item anterior de uma conexão já foi registrado como identidade aposentada
- **WHEN** uma reconexão posterior tenta reativar esse mesmo ID externo
- **THEN** a promoção é recusada sem alterar conexão, histórico, movimentos, anotações ou último sucesso

### Requirement: Interpretação conservadora e campos fiéis à origem
A importação SHALL preservar IDs, valor decimal individual representável, moeda, data original, tipo, status, operação e metadados opcionais permitidos. SHALL aplicar somente as regras conservadoras de natureza, situação e data existentes; campos essenciais inválidos SHALL causar falha do conjunto, sem preencher ausências com zero ou derivar compra, competência ou soma.

#### Scenario: Operação ambígua e parcela futura
- **WHEN** a origem devolve um `PAGAMENTO` ambíguo e uma parcela futura sustentada pelos metadados permitidos
- **THEN** o primeiro conserva natureza desconhecida com motivo e a segunda sua situação própria, sem classificar ambos como compra ou gerar parcelas não recebidas

#### Scenario: Valor ou dado obrigatório inválido
- **WHEN** um registro não traz conta, identidade, valor, moeda ou data de origem obrigatórios, ou seu valor não cabe sem arredondamento na precisão persistida
- **THEN** a importação não grava substitutos nem publica o conjunto como sucesso

### Requirement: Limites opcionais obtidos da conta de crédito
A importação SHALL capturar separadamente os dois limites informados em `creditData` para cada cartão elegível, vinculando cada valor recebido à moeda `currencyCode` dessa conta. Ausência/nulo SHALL ser distinto de zero explícito; a importação SHALL NOT calcular um limite a partir do outro, de saldo, fatura ou movimentos, nem impor ordem entre os limites.

#### Scenario: Resposta completa com limites
- **WHEN** uma conta `CREDIT/CREDIT_CARD` própria contém `creditData.creditLimit` e `creditData.availableCreditLimit` válidos
- **THEN** ambos são associados ao mesmo cartão e à mesma coleta confirmada na promoção, com moeda da conta, sem derivação de outro dado

#### Scenario: Resposta parcial e zero explícito
- **WHEN** uma conta elegível traz `availableCreditLimit: 0` e omite `creditLimit`, ou `creditData` está ausente
- **THEN** zero permanece conhecido para o campo recebido e cada campo omitido/nulo continua ausente ou preserva seu último valor confirmado, sem se tornar zero

#### Scenario: Nova moeda com somente um limite informado
- **GIVEN** os dois limites estavam confirmados na moeda anterior
- **WHEN** a conta do mesmo cartão informa outro `currencyCode`, novo `creditLimit` e omite `availableCreditLimit`
- **THEN** o novo limite total é associado à nova moeda e à nova coleta; o limite disponível anterior conserva a moeda e a coleta anteriores, sem conversão ou troca silenciosa de rótulo

#### Scenario: Nova moeda sem limites informados
- **GIVEN** há limites confirmados na moeda anterior
- **WHEN** a conta do mesmo cartão informa outro `currencyCode` e omite ambos os limites
- **THEN** os dois valores anteriores conservam suas moedas, confirmações e identidades de coleta, sem serem reapresentados como se fossem valores na moeda nova

#### Scenario: Reimportação parcial na mesma moeda
- **GIVEN** dois limites foram confirmados juntos em uma coleta anterior
- **WHEN** uma coleta posterior, mesmo com os mesmos valores e moeda, informa somente um dos limites
- **THEN** somente o campo recebido passa a integrar a nova coleta; o outro mantém a anterior e os campos deixam de comprovar confirmação conjunta

#### Scenario: Valores negativos ou disponível acima do total
- **WHEN** uma resposta de crédito informa valor negativo representável para um limite ou limite disponível maior que o total
- **THEN** os dois campos recebidos são preservados exatamente com seu sinal e moeda, sem correção, descarte, inversão ou comparação restritiva

#### Scenario: Limite não representável
- **WHEN** um limite recebido não é número finito representável na precisão permitida, sem arredondar
- **THEN** a coleta não publica um valor truncado ou inventado nem confirma parcialmente a promoção

### Requirement: Avisos de limites sem sucesso fictício
A importação SHALL reconhecer `CC_007` como aviso documentado de limite não retornado, não como valor zero ou falha de toda a coleta por si só. SHALL manter a validação de integridade de contas e movimentos; aviso sem vínculo confiável a um cartão SHALL não ser atribuído a um cartão arbitrário.

#### Scenario: Produto atualizado com aviso de limites
- **WHEN** a origem retorna contas e movimentos íntegros, elegíveis para promoção, com aviso `CC_007` em `statusDetail` para cartões de crédito
- **THEN** a ausência de limite é mantida, os valores conhecidos anteriores não são apagados e a coleta pode confirmar apenas o conjunto efetivamente completo, sem afirmar que os limites foram atualizados

#### Scenario: Aviso e produto obrigatório incompleto
- **WHEN** há `CC_007`, mas contas, movimentos ou seu estado exigido para a promoção não são comprovadamente íntegros
- **THEN** a importação não declara sucesso completo nem atualiza os limites ou o horário de confirmação anterior

#### Scenario: Aviso de escopo não demonstrado
- **WHEN** `CC_007` identifica somente o produto de cartões, sem associar de maneira documentada o aviso a um ID de cartão
- **THEN** o sistema não atribui o aviso a uma conta específica nem divulga `message` ou `providerMessage` brutos

### Requirement: Resultado e cobertura verificáveis
A importação SHALL distinguir janela solicitada, término da paginação, extremos e contagens observados, cobertura conhecida ou desconhecida e falha técnica sanitizada. Sucesso SHALL significar somente coleta e gravação das páginas solicitadas, nunca histórico bancário integral, compra validada ou competência financeira.

#### Scenario: Janela vazia com fim de paginação
- **WHEN** todas as páginas foram processadas sem movimentos
- **THEN** o término da consulta é informado, mas a cobertura bancária anterior permanece desconhecida e nenhum mês sem dados é convertido em gasto zero

#### Scenario: Interrupção e contadores ausentes
- **WHEN** a coleta termina por timeout, autorização expirada ou cancelamento
- **THEN** o resultado indica falha sanitizada e cobertura incompleta ou desconhecida; contadores não calculáveis permanecem ausentes e o último sucesso não avança

### Requirement: Privacidade e teste isolado
A importação SHALL manter credenciais, payload bruto, descrições, valores individuais, identificadores e cursores fora de logs e resultados operacionais. Testes automatizados SHALL usar somente resposta simulada e banco local descartável autorizado, distinguindo fixtures sintéticas de evidência real.

#### Scenario: Falha externa com conteúdo sensível
- **WHEN** a origem responde com erro que contém dados privados ou credenciais
- **THEN** somente código interno permitido e informação operacional sanitizada são registrados, sem replicar o conteúdo externo

#### Scenario: Destino de teste não autorizado
- **WHEN** a configuração de banco de integração aponta para destino remoto, pessoal ou não aprovado
- **THEN** o teste recusa a conexão antes de acessar o banco e não tenta consultar a origem real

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
