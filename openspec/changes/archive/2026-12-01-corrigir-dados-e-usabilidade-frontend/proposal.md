# Proposal

## Why

O fluxo atual deixa a identificação do cartão vazia, apresenta códigos conhecidos de motivo como desconhecidos e mantém uma mensagem de login para quem já entrou; os relatos de seleção de categoria e atualização presa pedem reprodução e diagnóstico antes de qualquer correção persistente. A interface também pode ser mais legível e aceitar digitação monetária brasileira sem alterar os contratos financeiros aprovados.

## What Changes

- Completar de modo conservador a identificação opcional do cartão no caminho Pluggy → DTO → importação → `CardAccount` → `GET /api/cards` → telas; atualizar cartões existentes somente em importação normal confirmada, sem inventar nome/final ou fazer mutação em lote. A disponibilidade real desses campos na origem permanece hipótese, sem consulta nesta proposta.
- Reproduzir com respostas controladas a divergência entre categoria persistida e seleção nativa, preservar ID nulo e associação já salva, corrigir a seleção e testar releitura/PATCH sem escrita implícita.
- Corrigir os rótulos dos 14 motivos já emitidos por `TransactionsController.MapReason`; manter rótulo seguro para código realmente desconhecido, sem exibir payload externo.
- Expor estado pendente/tempo de acompanhamento e ação segura de reler status sem novo POST; investigar executor/broker e delimitar a correção operacional à FNR-040, sem prometer retomada hospedada nesta entrega.
- Reduzir a tabela às informações essenciais com detalhes expansíveis por movimento; manter edição, observações, metadados e decisões de recorrência disponíveis com teclado e em telas estreitas.
- Tornar a visão descritiva mais compacta conforme protótipo e `docs/DESING.md`, sem gráficos/totais de gastos ou dados demonstrativos; corrigir a home para sessão autenticada.
- Aceitar entradas monetárias com vírgula brasileira na carteira e no simulador, sem arredondamento/coerção ambígua, convertendo textualmente para strings HTTP invariáveis de duas casas. O backend mantém seu contrato estrito; a taxa e o prazo preservam suas regras vigentes.
- Sequenciar em incrementos pequenos: (1) frontend sem mudança de contrato (categoria, motivos, home, valores e apresentação); (2) identificação do cartão no backend + testes de integração e apresentação; (3) experiência de atualização pendente e diagnóstico operacional, dependente dos gates FNR-040 para qualquer recuperação do executor. Cada incremento requer revisão/aceite antes de implementar.

## Capabilities

### New Capabilities

Nenhuma; as capacidades existentes já delimitam esses comportamentos.

### Modified Capabilities

- `transaction-import`: importar e atualizar nome/final opcionais do cartão somente quando disponíveis, sem tocar identidade/anotações.
- `web-card-connection`: identificar cartão com dados disponíveis e orientar acompanhamento/recuperação de atualização pendente sem novo aceite.
- `web-card-movement-list`: manter seleção igual à categoria confirmada, rotular motivos contratados e apresentar edição/metadados em detalhes acessíveis.
- `web-card-movement-overview`: hierarquia compacta para contagens e cobertura com linguagem voltada à tarefa.
- `web-application-shell`: home coerente com sessão válida e navegação protegida existente.
- `investment-portfolio`: aceitar entrada monetária localizada na UI preservando precisão e API canônica.
- `investment-simulation`: aceitar entrada monetária localizada no formulário, preservando limites, projeção e contrato canônico.

## Impact

PRD `docs/PRD.md` RF01/03/04/06/08/09/10/12/14/15/16, RNF-05/06/07; TDD `docs/TDD.md` DT-41/42/43/44/50–53/58/59/62; backlog FNR-012/015/017/019–023/029/030, com dependência operacional FNR-040 e validação final FNR-028. Reutilizar `refinar-frontend-prototipo` (PR #63 ainda sem merge declarado no backlog), specs consolidadas e `docs/DESING.md`/protótipo HTML localizado no caminho fornecido; conferir o estado da branch antes de aplicar. Afeta leitor/promoção Pluggy, testes backend e componentes/testes Angular, sem alterar endpoints, contrato monetário da API, schema/migrations ou dados nesta etapa. Não consultar Pluggy real, banco pessoal ou hospedagem; o planejamento não executa sincronização, commit, deploy ou migration. Aprovação documental desta proposta e artefatos é nova e está pendente, sem herdar aceite de mudanças anteriores.
