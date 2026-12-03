# Design

## Context

Ver [proposal.md](proposal.md) para o diagnóstico e [delta spec](specs/api-access-boundary/spec.md) para o contrato. `FinoraCors` usa uma política base de origens exatas e métodos `GET`/`POST`/`PATCH`; `FinoraCorsPolicyProvider` seleciona outra política apenas para os dois POSTs de sincronização que usam `Idempotency-Key`. O `UseCors` único roda antes da autenticação. `InvestmentsController` já oferece `PUT`/`DELETE /api/investments/{id}`, mas esses métodos não constam da política; o preflight local retorna 204 com `Access-Control-Allow-Methods: GET,POST,PATCH` mesmo quando o método solicitado é `DELETE`.

## Goals / Non-Goals

**Goals:**

- Tornar executáveis, por origem configurada, os métodos existentes de edição/exclusão da carteira no navegador sem ampliar a política geral.
- Manter um único ponto CORS no pipeline e a separação da exceção da chave de sincronização.
- Garantir testes que identifiquem uma resposta OPTIONS 204 sem o método solicitado como **falha** de preflight, em vez de confundi-la com sucesso.

**Non-Goals:**

- Alterar endpoints, DTOs, regras de propriedade, persistência, UX, `PUT` da decisão de recorrência ou métodos CORS de rotas não relacionadas.
- Repetir uma exclusão real para testar a correção; credenciais e dados existentes não são fixtures.

## Decisions

1. **Política de carteira selecionada por rota e método.** Criar uma política nomeada com as mesmas origens e cabeçalhos base, permitindo `GET`, `POST`, `PATCH`, `PUT`, `DELETE` somente quando o método efetivo é `PUT`/`DELETE` em `/api/investments/{id}`, ou o OPTIONS solicita exatamente um desses métodos nessa rota. Para os demais métodos/rotas, manter a política base; a seleção de sync permanece prioritária e sem mudança. Comparar segmentos completos para impedir que `/api/investments`, `/api/investments/{id}/extra` ou prefixos semelhantes ganhem a exceção; não interpretar o ID como titular e deixar a validação de ID ao controller. **Alternativa rejeitada:** acrescentar `PUT`/`DELETE` globalmente à base — concederia métodos também em rotas não relacionadas sem necessidade para esta correção.
2. **Sem exceção de cabeçalhos para investimentos.** A política da carteira usa somente `Authorization` e `Content-Type`; `Idempotency-Key` permanece exclusivo dos dois POSTs de sincronização. OPTIONS não exige Bearer; requisições efetivas continuam autenticadas e limitadas. **Alternativa rejeitada:** `AllowAnyMethod`/`AllowAnyHeader` — perde a delimitação explícita do contrato.
3. **Prova de CORS sem alterar posições.** Ampliar `CorsContractTests` com OPTIONS `PUT`/`DELETE`, combinações de origem/rota/cabeçalho negadas, resposta efetiva com `Origin` e Bearer ausente (401 + CORS sem executar escrita), preservação da política base e da sincronização. Se uma prova de sucesso autenticado for necessária, usar exclusivamente fixture sintética com PostgreSQL descartável e confirmação isolada; não enviar `PUT`/`DELETE` à API do usuário durante o planejamento ou a validação automática. **Alternativa rejeitada:** testar com o registro visível na captura — poderia modificar ou excluir dados reais.

## Risks / Trade-offs

- [Preflight 204 pode ocultar método ausente] → asserir explicitamente o método em `Access-Control-Allow-Methods` e os cabeçalhos concedidos.
- [Rota parecida pode herdar permissão de escrita] → testar caminho sem ID, segmento extra e prefixo textual próximo; manter a seleção de método exata.
- [Mudança de política pode afetar sincronização] → regressão do header `Idempotency-Key` nas duas rotas atuais e ausência desse header na carteira.
- [Alterar arquivos enquanto API/frontend estão em uso] → não reiniciar nem interromper processos preexistentes sem coordenação; provas automatizadas isoladas e sessão operacional separada se o titular autorizar.
- [TDD ainda descreve apenas `GET`/`POST`/`PATCH`] → preparar revisão limitada ao contrato CORS e rastrear FNR-011/FNR-029 no backlog; submeter os artefatos e a revisão canônica à aprovação aplicável antes do código. PRD RF10/RF11 já cobrem edição/exclusão.

## Migration Plan

Sem migration de dados. Após revisão e implementação autorizada na feature branch, validar testes/build e delta spec; implantar somente via PR e checks aplicáveis, mantendo o gate de publicação do projeto. Reversão, se necessária, é feita por nova mudança/PR de código, não por desfazer dados. A API atualmente em execução não passa a usar a nova política até reinício coordenado; não reiniciar o serviço do usuário automaticamente.
