# web-card-movement-list Specification

## Purpose

Permitir ao titular consultar e organizar na interface os próprios movimentos persistidos, com filtros, paginação e cobertura claros, sem confundir dados incompletos com gasto financeiro calculado.

## Requirements

### Requirement: Lista descritiva protegida de movimentos
A interface SHALL listar movimentos da sessão válida com descrição disponível, valor e moeda individuais, data original explicitada, data técnica quando houver, natureza/motivo e situação separados, categoria, observação e metadados de parcelamento disponíveis. SHALL identificar como ausentes os campos não informados sem inventar compra, efetivação ou competência.

#### Scenario: Movimentos conhecidos e ambíguos
- **WHEN** a API retorna movimentos com naturezas identificadas, desconhecidas, status pendente e parcelas informadas
- **THEN** a lista mostra os valores individuais e metadados fornecidos, preserva os desconhecidos e não promove movimento pendente a efetivado nem trata parcela prevista como cobrança observada

#### Scenario: Datas e campos ausentes
- **WHEN** há data original textual mas data técnica indeterminável, ou há campos opcionais e metadados de parcelas ausentes
- **THEN** a tela explicita que o filtro usa data técnica, mantém a data original como fornecida quando apresentável e identifica ausências sem preencher dia, parcela, competência ou valor com zero

### Requirement: Filtros combináveis, contagem e paginação
A interface SHALL permitir busca literal por descrição e filtros combináveis de cartão, categoria, situação e intervalo de dia técnico, com início inclusivo e fim exclusivo; SHALL oferecer navegação paginada e exibir a contagem do conjunto filtrado da API, distinta do número de itens na página. SHALL não inferir presença ou ausência de histórico bancário pela página corrente.

#### Scenario: Interseção e troca de página
- **WHEN** o titular aplica simultaneamente filtros válidos e navega para outra página
- **THEN** a lista envia esses mesmos filtros em cada consulta, exibe a página na ordenação da API e informa `filteredCount` do conjunto completo filtrado, sem soma de valores

#### Scenario: Filtros novos e página anterior
- **WHEN** o titular altera busca, categoria, situação, cartão ou intervalo após estar em página posterior
- **THEN** a consulta volta à primeira página do novo filtro e não reaproveita a contagem da seleção anterior

#### Scenario: Intervalo inválido e busca literal
- **WHEN** o intervalo informado é inválido, o fim não é posterior ao início, ou a busca contém `%` e `_`
- **THEN** a interface impede intervalo inválido com orientação textual; para busca válida, preserva os caracteres literalmente para a API, sem ampliar localmente o filtro

#### Scenario: Página vazia fora do intervalo disponível
- **WHEN** a API retorna itens vazios em uma página solicitada com `filteredCount` positivo
- **THEN** a tela distingue essa página vazia da inexistência de movimentos no conjunto filtrado e oferece navegação de retorno

### Requirement: Cobertura separada de contagem e de gasto
A lista SHALL apresentar o último sucesso e a janela confirmada quando disponíveis, além do estado da execução mais recente em separado, identificando `CompleteForRequestedWindow` somente como cobertura da janela solicitada. SHALL diferenciar ausência de importação, consulta vazia e falha recente, sem converter desconhecido em zero ou em histórico integral.

#### Scenario: Falha recente após sucesso anterior
- **GIVEN** há uma importação confirmada e uma execução posterior falhou
- **WHEN** o titular abre a lista
- **THEN** vê o sucesso anterior, a cobertura da janela conhecida e a falha posterior separadamente, sem declaração de nova importação completa

#### Scenario: Nenhum registro no filtro com cobertura ausente
- **WHEN** a página responde com `filteredCount` zero e sem sucesso ou janela confirmada
- **THEN** a interface informa que não há movimentos persistidos no filtro e que a cobertura é desconhecida, sem anunciar gasto zero ou ausência de movimentos na origem

### Requirement: Criação e seleção de categorias pessoais
A interface SHALL listar opções do catálogo próprias da sessão, permitir criar categoria pessoal pelo nome e aplicá-la a movimento existente sem recarregar a aplicação. SHALL representar “Sem categoria” pela opção virtual de ID nulo e SHALL diferenciar conflito de nome de falha operacional sem apresentar uma criação não confirmada como concluída.

#### Scenario: Categoria pessoal criada e aplicada
- **WHEN** o titular cria categoria com nome válido e a API confirma sua criação
- **THEN** a nova opção aparece no seletor sem reload e pode ser aplicada a um movimento próprio, refletindo a associação apenas após confirmação da edição

#### Scenario: Categoria virtual e nomes conflitantes
- **WHEN** o titular escolhe “Sem categoria” ou tenta criar um nome equivalente a um existente/reservado
- **THEN** o primeiro caso remove somente a associação por ID nulo após confirmação; no segundo, a interface informa conflito sem fabricar ou duplicar opção

### Requirement: Edição parcial de categoria e observação
A interface SHALL permitir editar ou limpar categoria e observação de movimento próprio, preservando o campo não editado; SHALL respeitar observação em texto simples com no máximo 500 caracteres e atualizar lista e filtros/contagens somente conforme estado persistido confirmado. Falha SHALL não transformar edição otimista em confirmação.

#### Scenario: Salvar somente categoria ou observação
- **GIVEN** um movimento possui categoria e observação
- **WHEN** o titular altera apenas um campo e a API confirma a edição
- **THEN** o outro permanece como antes, o campo alterado aparece na lista e uma consulta posterior ao filtro reflete o estado confirmado

#### Scenario: Limpar observação sem alterar categoria
- **WHEN** o titular limpa a observação e a API confirma a alteração
- **THEN** a observação deixa de aparecer e a categoria permanece inalterada

#### Scenario: Validação ou escrita recusada
- **WHEN** a observação ultrapassa 500 caracteres, o nome da categoria é inválido, ou a API responde erro de validação, propriedade ou conflito
- **THEN** o titular recebe orientação sanitizada e a tela não anuncia uma alteração como salva nem exibe dados de outro titular

#### Scenario: Reimportação mantém anotação
- **GIVEN** uma categoria e uma observação foram confirmadas para um movimento
- **WHEN** uma nova importação atualiza fatos de origem e o titular consulta a lista novamente
- **THEN** a interface apresenta os fatos atuais e a anotação preservada retornada pela API, sem recalcular ou substituir a organização pessoal

### Requirement: Leitura segura, estados e recuperação
A lista SHALL exigir sessão válida, rejeitar respostas tardias de outra geração de sessão e distinguir carregamento, ausência, filtro vazio, falha de rede, falta de permissão e indisponibilidade com mensagens em português. Consultar, filtrar, paginar, reler ou editar anotações SHALL não iniciar sincronização, nem criar sessão ou expor corpo bruto de falha.

#### Scenario: Sessão encerrada com consulta pendente
- **WHEN** a sessão termina durante consulta, criação de categoria ou edição de anotação
- **THEN** a interface remove dados privados, não aplica resposta tardia e exige novo login para acesso à lista

#### Scenario: Falha transitória e recuperação
- **WHEN** a consulta falha por rede ou indisponibilidade e mais tarde volta a responder
- **THEN** a tela explica a falha, oferece repetição apenas da leitura e mostra os novos dados sem POST de sincronização

#### Scenario: Negativa e resposta não reconhecida
- **WHEN** a API responde 403, 400 ou uma resposta de sucesso incompatível com o contrato
- **THEN** a interface apresenta respectivamente falta de permissão, orientação sobre filtros ou erro seguro de resposta, sem ecoar payload externo ou classificá-los como credencial inválida

### Requirement: Apresentação acessível sem agregado monetário
A lista SHALL ser operável por teclado em telas pequenas e grandes, identificar controles e estados por texto e foco visível e apresentar somente valores monetários de cada movimento. SHALL NOT calcular ou renderizar total, subtotal, média, série ou gráfico monetário, inclusive sob rótulo parcial ou informativo.

#### Scenario: Uso com teclado e largura reduzida
- **WHEN** o titular percorre filtros, páginas, criação e edição usando teclado em celular ou desktop
- **THEN** cada controle e feedback é alcançável e identificável sem depender de cor ou perder dados essenciais por corte

#### Scenario: Valores mistos e cobertura parcial
- **WHEN** a lista contém valores de sinais/moedas distintos e cobertura parcial ou desconhecida
- **THEN** mostra cada valor com sua moeda e a limitação de cobertura, sem produzir ou apresentar qualquer valor derivado da combinação de movimentos

### Requirement: Baixar CSV da seleção aplicada
A lista protegida SHALL oferecer uma ação de exportação que solicite o CSV da API com exatamente os filtros válidos aplicados à consulta, sem página ou tamanho de página. SHALL identificar a seleção exportada, indicar progresso/erros com texto acessível e iniciar o download somente após resposta válida da sessão atual.

#### Scenario: Filtro aplicado e página posterior
- **WHEN** o titular está na terceira página com um filtro aplicado, enquanto o rascunho de filtros contém alterações ainda não aplicadas, e solicita exportação
- **THEN** a interface envia somente os filtros aplicados, sem `page`/`pageSize`, e baixa o arquivo do conjunto completo correspondente, não o rascunho nem apenas a página visível

#### Scenario: Seleção vazia e limites de cobertura
- **WHEN** a seleção válida não contém movimentos ou a cobertura conhecida corresponde só à janela solicitada
- **THEN** a exportação permite obter o CSV com cabeçalho e a interface não anuncia ausência de histórico na origem nem completude bancária integral

#### Scenario: Sessão termina durante a exportação
- **WHEN** o titular encerra a sessão, ela expira ou é substituída enquanto a resposta do CSV está pendente
- **THEN** a interface cancela ou descarta a resposta antiga, não inicia download e não mantém dados privados de outra geração de sessão

#### Scenario: Erro de rede, permissão ou conteúdo incompatível
- **WHEN** o pedido falha, recebe 401/403 ou retorna sucesso sem um CSV reconhecível
- **THEN** a interface não cria arquivo e apresenta mensagem sanitizada com orientação apropriada, sem exibir corpo bruto, sem consultar provedor e sem disparar sincronização

#### Scenario: Teclado e novo pedido
- **WHEN** o titular aciona a ação com teclado ou repete o pedido após uma falha
- **THEN** o controle e o estado ficam identificáveis por texto e foco, e cada tentativa emite somente o GET protegido da exportação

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
