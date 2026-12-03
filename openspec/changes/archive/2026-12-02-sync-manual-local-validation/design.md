# Design

## Context

Ver [proposal.md](proposal.md) e a delta [web-card-connection](specs/web-card-connection/spec.md). Hoje `AuthenticatedAreaPage.ngOnInit()` carrega cartões e estado da conexão e sempre chama `evaluateOnEntry()`. `SyncIntentCoordinator` já mantém intenções automática/manual separadas e as associa à geração autenticada. A guarda atual redireciona para `/login` sem URL de retorno, e o login conclui em `/area`; por isso, o modo escolhido na URL precisa atravessar explicitamente esses dois passos. Os testes Angular atuais esperam um POST `on-entry` na montagem padrão.

## Goals / Non-Goals

**Goals:**

- Resolver o opt-in antes de qualquer intenção e limitar sua eficácia a loopback e ao valor único exato `syncMode=manual-only`.
- Tornar a supressão coerente durante toda a geração autenticada, inclusive em reentradas SPA, sem mudar os GETs nem o fluxo manual.
- Preservar somente o parâmetro permitido pelo redirecionamento de autenticação e mostrar um aviso acessível enquanto o modo estiver ativo.
- Manter o caminho sem opt-in idêntico ao comportamento automático vigente.

**Non-Goals:**

- Alterar regras/rotas do backend, intervalo de sincronização, autenticação, CORS, chaves idempotentes ou estado persistido.
- Persistir o modo em storage, adicioná-lo à configuração hospedada ou permitir desativação de `on-entry` fora do loopback.
- Executar uma sincronização real durante os testes desta mudança ou provar disponibilidade da Pluggy/API por fixtures.

## Decisions

1. **Opt-in estrito pelo host e pela query.** Interpretar o host do próprio navegador, sem resolver DNS, aceitando apenas `localhost`, `127.0.0.1` e o literal IPv6 de loopback `::1` (normalizado conforme a representação do navegador). O modo exige exatamente um valor `manual-only`; ausência, repetição, valor diferente ou host externo mantêm o caminho automático. A query é uma preferência local da navegação e nunca é acrescentada a chamadas HTTP da API. A lista literal evita confiar em nomes remotos que apenas resolvam para endereços locais.

2. **Propagação mínima no fluxo de login.** Se uma rota protegida é aberta sem sessão, a guarda transfere ao login somente o parâmetro validado em loopback. Após login válido, o destino `/area` conserva somente esse opt-in; todos os demais parâmetros são descartados. O mesmo reconhecimento é aplicado quando `/login` é aberto diretamente. Alternativas de guardar a URL completa, transportar query arbitrária ou manter um toggle persistente foram rejeitadas para não propagar estado não relacionado nem ampliar a superfície do modo.

3. **Supressão vinculada à geração autenticada.** A página resolve o modo antes de iniciar qualquer POST. No modo local, registra no coordenador uma supressão em memória para a geração atual e não chama a intenção automática. O coordenador mantém essa decisão ao sair e reabrir `/area`; ao mudar ou encerrar a geração, limpa-a junto das referências voláteis existentes. A intenção manual continua usando sua rota, chave própria, bloqueios e acompanhamento atuais. Não usar `sessionStorage`/`localStorage`: a flag não deve sobreviver como configuração independente de um novo login.

4. **Aviso visível e teste de regressão.** A área mostra uma mensagem curta e acessível apenas quando o modo local foi efetivamente validado, explicando que a atualização só começará pelo botão manual. Testes de rota/coordenador cobrem os hosts e valores válidos/inválidos, propagação permitida no login, ausência do POST automático, disponibilidade do POST manual, reentrada, troca de geração e o fluxo automático padrão. Os testes permanecem sintéticos; a validação de uma intenção real é operação separada, com autorização e evidências sanitizadas.

5. **Rastreabilidade documental sem reabrir o produto.** Antes do código, preparar para aprovação uma revisão própria de TDD §13 que registre a exceção de validação loopback e reafirme o automático como padrão, além de atualizar o BACKLOG para rastrear esta mudança de suporte sem novo ID funcional. Não alterar o PRD, a política do servidor nem o aceite histórico de TDD 0.66; as novas revisões documentais não herdam automaticamente aquela aprovação.

## Risks / Trade-offs

- [Um host remoto poderia ser confundido com loopback] → Comparar somente os hosts literais permitidos no navegador; não usar resolução DNS, sufixos ou cabeçalhos encaminhados.
- [O parâmetro poderia transportar estado indesejado pelo login] → Recriar a URL de destino com apenas o parâmetro validado; nunca copiar a query ou URL completa.
- [A navegação poderia reativar `on-entry` após a primeira entrada manual-only] → Manter a supressão em memória no coordenador e vinculá-la à geração de sessão; testar retorno à área e limpeza em nova geração.
- [Uma regressão poderia suprimir a atualização automática padrão] → Cobrir explicitamente ausência, valor inválido, host não local e fluxo normal com a expectativa de um único POST `on-entry`.

## Migration Plan

Não há migration de dados nem mudança de API. Primeiro, revisar/aprovar os artefatos OpenSpec e as revisões TDD/Backlog próprias; somente então implementar e validar em branch/PR separados da entrega de limites. Após aprovação e validações locais, iniciar a API/UI apenas em loopback, autenticar sem compartilhar credenciais e emitir no máximo uma intenção manual. Rollback consiste em remover o opt-in e a supressão local, preservando o comportamento automático padrão; nenhuma operação de banco/broker é necessária.
