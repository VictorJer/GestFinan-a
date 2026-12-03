# Tasks

## 1. Gate documental e autorização

- [x] 1.1 Após aprovação destes artefatos OpenSpec, preparar uma nova revisão de `docs/TDD.md` §13 que registre o opt-in loopback-only e reafirme o automático como padrão; conferir rastreabilidade e histórico e apresentar o diff para aprovação explícita antes de código. Revisão 0.66/DT-63 preparada, rastreada ao OpenSpec e aprovada explicitamente pelo titular no harness antes do código; testes locais de diff/documentação concluídos.
- [x] 1.2 Registrar em `docs/BACKLOG.md`, sem criar novo ID funcional, que o suporte de validação é uma mudança e PR separados; conferir dependências/links e obter aprovação explícita do diff antes de código. Revisão 0.126 registrada com a sequência de PR, rastreabilidade e links conferidos; aprovada explicitamente pelo titular no harness antes do código.

## 2. Resolução do modo e fluxo de autenticação

- [x] 2.1 Resolver `syncMode=manual-only` somente para um valor único e exato nos hosts loopback permitidos; testar hosts, valor ausente, inválido/duplicado e host externo, confirmando que todos os casos não elegíveis preservam `on-entry`. Helper isolado e testes de 15 casos implementados; `npm test -- --include src/app/auth/manual-only-sync-mode.spec.ts --watch=false` passou 15/15.
- [x] 2.2 Preservar somente o opt-in validado ao redirecionar uma rota protegida para login e ao concluir autenticação; testar o fluxo direto e o redirecionamento, comprovando que parâmetros arbitrários não chegam a `/area`. A guarda e o login reconstroem destinos allowlist; dois cenários com `RouterTestingHarness` validam redirecionamento e login direto. Suíte focal de dois arquivos passou 31/31.

## 3. Supressão por sessão e interface

- [x] 3.1 Supressão volátil vinculada à geração antes de `on-entry`; testes do coordenador confirmam persistência no mesmo login, limpeza na geração seguinte, GETs intactos, POST manual com chave de idempotência e acompanhamento da mesma execução por GET. Suíte focal: 41/41.
- [x] 3.2 Aviso `role="status"`/`aria-live="polite"` exibido somente para o opt-in validado; testes de componente e rota confirmam GETs, ausência de `on-entry`, ação manual disponível e POST manual único. Suíte focal: 41/41.
- [x] 3.3 Regressão cobre entrada com e sem opt-in, login padrão, uma avaliação por geração e navegação sem duplicação; blocos novos/alterados têm comentários curtos em português. Suíte focal: 41/41.

## 4. Validação da mudança

- [x] 4.1 Suíte frontend completa passou 28/28 arquivos e 361/361 testes; `npm run build` terminou com aviso não bloqueante de bundle inicial 507,72 kB (orçamento 500 kB, excedido em 7,72 kB); Prettier passou nos arquivos de implementação/teste e neste arquivo; `openspec validate sync-manual-local-validation --strict` passou. O check amplo sinalizou estilo Markdown nos documentos TDD/BACKLOG/spec aprovados; foram preservados sem reformatar em massa. Fixtures são somente evidência sintética, não de sincronização externa.
- [x] 4.2 `git diff --check` passou; as alterações estão limitadas a documentação de rastreabilidade, frontend, testes e OpenSpec, sem mudanças em API/backend, persistência, broker ou configuração hospedada. O titular aceitou a implementação local. Commits `1dc091d` (implementação/testes) e `054ed46` (documentos/specs) foram enviados; PR #65 está aberto contra `main`. Na consulta ao head inicial `054ed46`, os três checks estavam em andamento, sem review/decisão; esta atualização documental cria novo head e requer nova consulta. A validação operacional real continua pendente: não houve autenticação nem sincronização financeira, merge ou deploy.

## Workflow follow-up

- Depois do gate de implementação e autorização operacional aplicável, usar o modo somente em loopback para a validação real já delimitada: autenticar sem expor credenciais, emitir no máximo um POST manual e registrar evidência sanitizada. Não combinar com `on-entry`; se a sincronização ou os campos estiverem indisponíveis, registrar a limitação sem inventar valores.
- Retomar separadamente o encerramento de `limites-opcionais-cartao`; a validação deste modo não implica sincronização real concluída, aceite, commit, push, PR, merge ou publicação.
