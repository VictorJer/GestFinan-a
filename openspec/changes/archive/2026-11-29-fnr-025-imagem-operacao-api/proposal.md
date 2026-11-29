# Proposal

## Why

A API funciona localmente, mas ainda não possui imagem de produção nem um procedimento verificável para inicialização, encerramento e configuração fora do ambiente de desenvolvimento. A FNR-025 prepara essa unidade de implantação antes das mudanças separadas de hospedagem da API (FNR-026), frontend (FNR-027) e validação hospedada (FNR-028).

## What Changes

- Preparar imagem Linux reproduzível da `Finora.Api`, com build de produção, runtime separado, porta HTTP configurável, execução sem privilégios de root e conteúdo mínimo necessário à API.
- Definir verificação de liveness pela rota existente `GET /health`, sem convertê-la em prova de banco, broker ou provedor.
- Documentar e comprovar localmente configuração externa, início/encerramento do processo, retomada de execução interrompida com dependências de teste e operação de chaves JWT/Identity sem incluir segredos na imagem ou no repositório.
- Registrar as limitações da prova local e as pendências MQ/hospedagem; não alterar os contratos HTTP financeiros, nem disparar migrations ou sincronização no startup.

## Capabilities

### New Capabilities

- `api-container-runtime`: execução da API em imagem de produção com liveness, configuração externa e comportamento seguro em reinício/encerramento.

### Modified Capabilities

Nenhuma: os contratos existentes de `api-diagnostics`, `authenticated-sessions`, `api-access-boundary` e `sync-execution` devem permanecer intactos.

## Impact

- Futuro `backend/Dockerfile`, contexto e exclusões de build, testes de empacotamento/operação e instruções operacionais em `docs/AMBIENTE.md`; eventual ajuste mínimo de hospedagem da API somente se necessário para honrar o contrato da imagem.
- Rastreabilidade: BACKLOG FNR-025 (dependências FNR-003/011/013), PRD RNF-01/03/04/09/10 e TDD §§2/5/9/12/14/16/17/20; FNR-024 já fornece checks de CI, mas não valida a imagem.
- Fora do escopo: configurar/publicar Render, Neon, broker hospedado ou Cloudflare; migrations no destino, required checks/deploy automático, mudança de versão de dependências e aceite de MQ-P01–04 ou FNR-020/021-M-03.
- O Git local em `main` contém o merge `010e353` do PR #55/FNR-031, enquanto BACKLOG 0.115/TDD 0.52 ainda o descrevem como aberto; reconciliar essa divergência factual em revisão documental própria antes de tratá-lo como gate de publicação, sem inferir checks, review ou deploy.
