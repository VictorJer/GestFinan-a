# Spec Delta

## ADDED Requirements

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
