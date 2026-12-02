# Proposal

## Why

O modelo já comporta limites opcionais por cartão, mas a importação não lê `creditData`, e a API/UI descartam esses valores. O titular precisa ver somente os limites efetivamente informados, inclusive zero, com proveniência temporal honesta quando a origem deixar de fornecê-los.

## What Changes

- Capturar `creditData.creditLimit` e `creditData.availableCreditLimit` das contas `CREDIT/CREDIT_CARD` da Pluggy na importação, sem deduzir um do outro nem usar saldo ou movimentos para calculá-los.
- Persistir cada valor com sua moeda, última confirmação e identidade da coleta independentes; se um campo faltar após mudança de `currencyCode`, preservar o valor conhecido **na moeda em que foi confirmado**, sem reapresentá-lo sob a nova moeda ou avançar sua data. Valor zero recebido é conhecido, não ausência; valor legado sem moeda/coleta comprovável não é exibido até nova confirmação.
- Tratar avisos de limites como `CC_007` como indisponibilidade parcial, sem transformar o aviso em erro total por si só, nem declarar sucesso de importação quando a coleta exigida estiver incompleta; não atribuir um aviso de produto a um cartão específico sem vínculo documentado.
- Estender a allowlist de `GET /api/cards` e a visão autenticada para mostrar limite total e disponível por cartão, cada um com sua moeda e última confirmação; preservar sinal de valores negativos, exatamente quatro casas mesmo em moedas de casas usuais diferentes, ausência explícita e nenhum arredondamento silencioso. Não impor `availableCreditLimit <= creditLimit`.
- Mostrar por cartão “Percentual do limite comprometido”, calculado exclusivamente como `((limite total - limite disponível) / limite total) × 100` quando ambos os valores foram confirmados **na mesma coleta**, na mesma moeda, e o total é positivo. Identificar a data da confirmação e que o resultado deriva dos limites informados; caso contrário, apresentar “Percentual indisponível” sem ocultar limites conhecidos.
- Exibir barra visual acessível com preenchimento limitado a 0–100%, mas preservar o resultado calculado e explicar resultados negativos ou acima de 100%; o arredondamento e as bordas serão explícitos. **Somente essa diferença entre limites é autorizada**: não calcular limites faltantes, somar movimentos ou chamar o percentual de gasto/fatura.
- Testar respostas sintéticas completas, parciais, com zero, negativos, avisos, mudanças de moeda com um ou ambos os limites omitidos, percentuais 0/50/100, insuficiência de dados e valores fora de 0–100, além de preservação temporal, rollback, isolamento e apresentação. **BREAKING para consumidores estritos de `GET /api/cards`**: novos campos opcionais no JSON; os campos anteriores e a rota permanecem.

## Capabilities

### New Capabilities

Nenhuma; a mudança amplia capabilities existentes.

### Modified Capabilities

- `transaction-import`: incorporar limites opcionais e avisos sem relaxar os critérios de promoção íntegra.
- `financial-data-persistence`: preservar limites independentes com confirmação temporal e identidade da coleta por campo, sem reescrever valores legados como novos.
- `card-movement-query`: incluir dados do próprio cartão e o percentual autorizado quando comprovado na leitura protegida, sem agregado de movimentos.
- `web-card-connection`: exibir limites e sua idade por cartão, inclusive zero e ausência, e o percentual com barra acessível ou indisponibilidade.

## Impact

- Rastreabilidade: PRD RF01/RF08/RF09 e §8 (limite somente se confiável), com **revisão de conteúdo pendente** para o novo percentual por limites; TDD §§10–13, DT-15/DT-40/DT-41 e backlog FNR-012 (importação), FNR-015 (GET), FNR-021 (UI), sem declarar essas entregas reabertas ou concluídas. Nova mudança incremental proposta para revisão, não uma nova tarefa FNR já atribuída.
- Código futuro: DTOs Pluggy de item/contas, snapshot e promotor de importação, `CardAccount`, EF/reader, `CardsController`, parser e tela Angular, testes correlatos. `CardAccount.AvailableCreditLimit`/`TotalCreditLimit` e colunas `numeric(19,4)` nullable **já existem**; não propor migration para os montantes. Uma migration aditiva para **seis colunas: timestamp, moeda e identidade de coleta por limite** é prevista, sujeita à revisão do desenho e validação administrativa antes de integrar código dependente; registros legados ficam sem procedência comprovável, sem backfill fictício.
- Fontes oficiais: [Accounts](https://docs.pluggy.ai/en/reference/account/accounts-retrieve) (`creditData` e `currencyCode`) e [Warnings & Status Codes](https://docs.pluggy.ai/en/docs/connections/warnings-status-codes) (`CC_007`, `statusDetail`). Fora do escopo: consulta real à Pluggy, **deduzir um limite faltante por subtração**, faturas, totais de movimentos, execução de migration ou deploy nesta etapa. Nome/final ausentes e recuperação de `SyncRun` pendente são problemas separados, não resolvidos por esta mudança.
