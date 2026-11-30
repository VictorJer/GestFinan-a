# MQ-P01 — triagem remota dos digests RabbitMQ

## Parecer do gate

**Não recomendo aprovar o digest Alpine candidato para os ensaios locais.** No Docker Scout, ele tem 1 achado crítico, 4 altos e 2 médios; quatro achados altos e o crítico têm versão corretiva publicada, mas não incorporada no digest examinado. Além disso, o Dockerfile oficial da variante Alpine declara que ela não é oficialmente suportada pela equipe RabbitMQ. O Trivy e o Scout divergem na severidade e cobertura; portanto, os resultados não formam um atestado de segurança.

O digest Ubuntu realmente configurado também continua sem liberação: o Scout voltou a atribuir 6 críticos e 34 altos ao `golang/stdlib 1.22.2` no binário `/usr/sbin/gosu`. O Trivy não identificou arquivos de linguagem Go e não reproduziu esses achados. Manter a configuração existente não equivale a aceitar ou resolver esse risco.

**Estado na conclusão da triagem remota:** não houve início de container, teste de compatibilidade, alteração do Compose, operação Neon ou mudança hospedada. Na sequência, o titular aprovou um ensaio local limitado, cujo resultado está registrado abaixo. As tarefas locais 2.1–2.4 continuam sem conclusão.

**Decisões do titular:** em 29/11/2026, pelo seletor do harness, o digest Alpine candidato foi rejeitado. O digest Ubuntu configurado permaneceu sem alteração e sem liberação de segurança. Em 30/11/2026, após a triagem remota registrada abaixo, o titular autorizou pelo harness o uso local sintético do digest Ubuntu `4.4.1-management` `sha256:bb7063462df99b69afdc435746c053e036816ca5a53937f8f2e095d3e0be9951`, reconhecendo os 4 críticos/30 altos do Scout em `/usr/sbin/gosu` e a divergência do Trivy. A autorização exige armazenamento realmente descartável, sem reutilizar `mq-p01-data`; não declara a imagem livre de vulnerabilidades nem valida Little Lemur, produção ou hospedagem. O ensaio autorizado foi executado em 30/11/2026 e está descrito abaixo; as tarefas locais permanecem sem conclusão.

## Escopo e método

Em 29/11/2026, foram consultados os manifests públicos e escaneados somente `linux/amd64`, por referência imutável. O Compose atual fixa `rabbitmq:4.3.8-management` em `sha256:2df9f514f59d7c16f142e8320bbeb61f278fde1430fbad3a7a4f4b0b677f2dc6`. A tag Ubuntu agora resolve para `sha256:13df65d9867e732c75512ee8173ef42a9dc6c2cc3827c532139f6d45db97e932`; ela foi escaneada separadamente e não foi confundida com o digest configurado. A candidata é `rabbitmq:4.3.8-management-alpine`, `sha256:fef1f4c6e68022f7e65dfa44a1f454af01119b145ead61c73f301206685f4d41`.

- **Trivy 0.76.2**, SHA-256 do executável `DD07ADF881A72B54D1A922191D62FA939938DF2155BE85A727DA93B67B24E617`. Scans de imagem usaram `--image-src remote`, `--platform linux/amd64`, `--scanners vuln`, `--pkg-types os,library`, `--list-all-pkgs`, sem filtros de severidade/achado, e a mesma base local sem atualização durante os scans. `UpdatedAt=2026-11-29T19:07:16.832978601Z`, `NextUpdate=2026-11-30T19:07:16.8329783Z`; SHA-256 de `trivy.db` (1.844.162.560 bytes): `C9293B768E100DD37A502A49150C4B4A80EB3C2B3010EF3FE040B03E9241FDA5`. SHA-256 da cópia de metadata preservada: `55C595D71352025F4FC43AAA08B3415DAD7DD246BD658B816C4BA3C46915FFD2`.
- **Docker Scout 1.26.0**, executado com `registry://` e `--platform linux/amd64`, sem filtro de severidade ou exceção explícita. A própria CLI informou que 1.30.0 está disponível; a comparação manteve a versão instalada, igual à usada na triagem anterior. O serviço não expõe no relatório a data exata da base de advisories. Os logs indicam que a candidata foi baixada/indexada e que o digest Ubuntu configurado reutilizou um SBOM indexado. Nenhum container foi criado ou iniciado.
- A linha `Number of language-specific files num=0` apareceu nos três scans Trivy das imagens RabbitMQ 4.3.8. No scan 4.4.1 foi identificado um arquivo Go, `usr/bin/pebble`, mas não o `gosu` que o Scout reportou. Os resultados são limitados aos pacotes/arquivos reconhecidos; não cobrem por análise de arquivos o RabbitMQ/Erlang compilado nem reconciliam o binário `gosu`. O CLI Rust `rabbitmqadmin` foi examinado separadamente pelo SPDX de release.

Os resultados abaixo são achados por pacote/reportados pelo respectivo scanner, não contagens deduplicadas de CVEs entre pacotes.

| Artefato imutável | Pacotes Trivy | Trivy crítico / alto / médio / baixo | Pacotes indexados pelo Scout | Scout crítico / alto / médio / baixo |
|---|---:|---:|---:|---:|
| Ubuntu configurado `sha256:2df9f514…` | 97 | **0 / 0 / 30 / 5** | 143 | **6 / 34 / 54 / 5** |
| Tag Ubuntu atual `sha256:13df65d9…` | 97 | **0 / 0 / 30 / 5** | 143 | **6 / 34 / 54 / 5** |
| Alpine candidata `sha256:fef1f4c6…` | 30 | **0 / 0 / 7 / 4** | 41 | **1 / 4 / 2 / 0** |
| Ubuntu `4.4.1-management` `sha256:bb706346…` | 103 | **0 / 0 / 58 / 5** | 140 | **4 / 30 / 27 / 1** (+1 sem severidade) |

## Achados relevantes

### Alpine candidata

O Scout associou os achados seguintes aos pacotes da imagem:

| Severidade Scout | Advisory | Pacote/versão detectada | Correção indicada pelo Scout |
|---|---|---|---|
| Crítica | `CVE-2026-4738` | `zlib 1.3.2-r1` | `1.4-r0` |
| Alta | `CVE-2026-107496`, `CVE-2026-88823`, `CVE-2026-95691`, `CVE-2026-95692` | `openssl 3.5.9-r0` | `3.5.9-r1` |
| Média | `CVE-2026-88822` | `openssl 3.5.9-r0` | `3.5.9-r1` |
| Média | `CVE-2025-60876` | `busybox 1.37.0-r30` | não indicada |

O Trivy reportou os advisories de OpenSSL em severidade média/baixa e o de zlib como médio; não reportou o achado BusyBox do Scout. A diferença não foi reconciliada por VEX ou análise de alcançabilidade. Portanto, não se deve interpretar os zeros crítico/alto do Trivy como encerramento dos quatro altos e do crítico do Scout.

### Ubuntu configurado e tag atual

Os dois digests Ubuntu produziram os mesmos achados de imagem nas duas ferramentas. O Scout atribuiu 40 achados altos/críticos ao `golang/stdlib 1.22.2`, localizado em `/usr/sbin/gosu`: 6 críticos e 34 altos. Os seis críticos são `CVE-2025-68121`, `CVE-2026-56857`, `CVE-2024-24790`, `CVE-2026-39821`, `CVE-2026-78663` e `CVE-2025-22871`, os mesmos seis registrados na comparação anterior. Os 34 altos e os demais achados constam no SARIF preservado. A identificação de versão não prova que cada caminho vulnerável seja alcançável por `gosu`; também não foi produzida análise VEX. O Trivy reconheceu `gosu` como pacote do sistema, mas não encontrou arquivos Go e não reproduziu as CVEs.

### Ubuntu 4.4.1 candidata

A página oficial lista `4.4.1-management` entre as tags publicadas e aponta para o Dockerfile da [variante Management](https://github.com/docker-library/rabbitmq/blob/4ad287295317ea1d9a577396fa28466a1bbf3430/4.4/ubuntu/management/Dockerfile). O digest AMD64 atual é `sha256:bb7063462df99b69afdc435746c053e036816ca5a53937f8f2e095d3e0be9951`. A imagem traz RabbitMQ 4.4.1, Erlang/OTP 29.1.3 e Ubuntu 26.04, conforme o [Dockerfile-base](https://github.com/docker-library/rabbitmq/blob/29381dd4c4f87ee2a6193570eee2f7d0f221d495/4.4/ubuntu/Dockerfile); isso é uma mudança de versão em relação ao Compose e não comprova compatibilidade com MassTransit.

O Scout indexou 140 pacotes e reportou 4 críticos, 30 altos, 27 médios, 1 baixo e 1 sem severidade. Os 34 altos/críticos estão em `golang/stdlib 1.25.0` no `/usr/sbin/gosu`; adicionalmente, há 1 médio em `golang/stdlib 1.27.3` no `/usr/bin/pebble` e 1 advisory sem severidade em `github.com/gorilla/websocket 1.5.3`, também no `pebble`. O Trivy indexou 92 pacotes Ubuntu e 11 pacotes Go associados a `pebble`, com 58 achados médios e 5 baixos; identificou `CVE-2026-97054` no stdlib `1.27.3`. Não reportou altos/críticos e não detectou o stdlib `1.25.0` do `gosu`; essa divergência não fecha os achados do Scout.

### `rabbitmqadmin` da variante Management

O Dockerfile oficial da variante Management fixa `rabbitmqadmin` v2.35.0. O SPDX da release upstream foi reanalisado com a mesma base Trivy: 249 pacotes Cargo identificados pelo scanner, 4 achados em `rustls 0.23.43` (2 médios e 2 baixos), com versões corretivas `0.23.45`/`0.23.46`. Não foi provada alcançabilidade nem a seleção de features do binário. O SPDX baixado da release tem SHA-256 `267B6EECCAB1188A63BACA1FA150CC332066A10287C4DACF1EAF2A247C2162CB`; o arquivo preservado no checkout tem finais de linha CRLF, mas seu conteúdo normalizado foi comparado e coincide com a release. O painel/CLI não é usado pelo teste de compatibilidade documentado, que se comunica por AMQP; isso reduz a relevância funcional, mas não elimina o componente do artefato Management.

### Necessidade da 4.4.1 e representação do alvo hospedado

Consulta documental remota às páginas oficiais CloudAMQP, RabbitMQ e MassTransit em 30/11/2026:

- A [página do plano Little Lemur](https://www.cloudamqp.com/plans.html) o descreve como broker RabbitMQ compartilhado e publica quotas/limites, mas não informa a versão do servidor nem permite escolhê-la.
- A documentação CloudAMQP [RabbitMQ: Versions](https://www.cloudamqp.com/docs/cloudamqp-versions/) declara que o recurso de administrar versões está disponível em instâncias dedicadas. O [guia de criação](https://www.cloudamqp.com/docs/rabbitmq-server/) descreve a seleção de versão na configuração de clusters dedicados. Nenhuma dessas páginas confirma a versão efetivamente usada pelo Little Lemur.
- A página oficial [RabbitMQ Release Information](https://www.rabbitmq.com/release-information) registra a 4.4.1 como lançada em 16/11/2026, com suporte comunitário até 31/07/2027; a 4.3.8 tem suporte comunitário até 31/01/2027. Isso justifica considerar a 4.4.1 como versão atual para triagem, mas não a torna necessária nem representativa do alvo CloudAMQP.
- A referência do projeto fixa MassTransit 8.5.12; `docs/AMBIENTE.md` registra RabbitMQ.Client 7.2.2. A [documentação MassTransit do transporte RabbitMQ](https://masstransit.io/documentation/configuration/transports/rabbitmq) descreve AMQP/RabbitMQ, TLS para CloudAMQP, publisher confirms e topologia durável; a documentação oficial do [cliente RabbitMQ .NET](https://www.rabbitmq.com/client-libraries/dotnet-api-guide) descreve o protocolo AMQP 0-9-1. Isso orienta os requisitos do ensaio, mas não comprova a versão do Little Lemur nem substitui uma prova com o serviço hospedado. O índice documental consultado não forneceu uma matriz de servidor específica para MassTransit 8.5.12.
- O [guia RabbitMQ 4.4 de upgrade](https://www.rabbitmq.com/docs/upgrade) lista a atualização 4.3.x → 4.4.x como caminho suportado de upgrade rolling, condicionado aos pré-requisitos do guia. O ensaio planejado é um broker local novo e isolado, não uma atualização rolling; esse fato não comprova compatibilidade hospedada nem migração de dados.

**Conclusão de representatividade:** a 4.4.1 foi selecionada para triagem por ser a versão estável mais recente, não porque CloudAMQP a use. Ela não é requisito para testar localmente contratos sintéticos AMQP genéricos e não pode ser apresentada como réplica do Little Lemur. O alvo hospedado permanece desconhecido; a tarefa 2.1 deve registrar essa limitação e qualquer resultado local não fecha o gate de compatibilidade real da FNR-040.

### Alcance dos achados Scout na 4.4.1

O SARIF preservado associa os **4 críticos e 30 altos** exclusivamente a `golang/stdlib@1.25.0`, no executável auxiliar `/usr/sbin/gosu`. O Dockerfile oficial usa `gosu rabbitmq` no entrypoint, quando o container inicia como root, para trocar para o usuário `rabbitmq` e executar o entrypoint; o `exec` substitui o processo auxiliar. O uso observado não é o processo Erlang do broker nem uma superfície AMQP. As descrições dos advisories cobrem funções da biblioteca Go, mas a presença da versão no binário não prova que cada função vulnerável esteja alcançável por esse fluxo curto de troca de usuário.

Os quatro críticos reportados pelo Scout são:

| CVE | Superfície descrita no advisory | Correção indicada pelo Scout | Aplicabilidade observável ao digest Linux |
|---|---|---|---|
| `CVE-2025-68121` | `crypto/tls`: retomada de sessão pode aceitar indevidamente uma configuração de CAs mutada entre handshakes | Go `1.25.7` | Não há evidência de que `gosu` faça handshakes TLS ou use essa configuração. |
| `CVE-2026-39821` | normalização IDNA: aceitação incorreta de rótulos Punycode que decodificam para ASCII | Go `1.25.13` | Não há evidência de processamento de hostname por esse fluxo de `gosu`. |
| `CVE-2026-56857` | `os.Root.Mkdir/MkdirAll` pode seguir junctions fora da raiz **no Windows** | Go `1.26.9` | Específico de Windows; não aplicável ao artefato `linux/amd64` examinado. |
| `CVE-2026-78663` | servidor HTTP/2 pode devolver crédito de fluxo duas vezes, permitindo DoS sob condições descritas | Go `1.26.9` | `gosu` não é o servidor HTTP/2 do broker; não há evidência dessa API no fluxo observado. |

Os **30 altos** também pertencem ao Go stdlib atribuído a `gosu`; os resumos de superfície e as versões corretivas que o Scout indicou são:

| Superfície/família descrita | CVEs altos associados |
|---|---|
| Certificados, `crypto/tls`, X.509, ECH e resolução DNS | `CVE-2025-58187`, `CVE-2025-58188`, `CVE-2026-32280`, `CVE-2026-32281`, `CVE-2026-32283`, `CVE-2026-33811`, `CVE-2026-56862`, `CVE-2026-97031` |
| HTTP, HTTP/2 e parsing de URL | `CVE-2025-61726`, `CVE-2026-25679`, `CVE-2026-33814`, `CVE-2026-56853`, `CVE-2026-56866`, `CVE-2026-78659`, `CVE-2026-78660`, `CVE-2026-78667`, `CVE-2026-78669`, `CVE-2026-94439`, `CVE-2026-97032` |
| Parsers de PEM, e-mail/MIME, estruturas, XML e multipart | `CVE-2025-61723`, `CVE-2025-61725`, `CVE-2025-61729`, `CVE-2026-33818`, `CVE-2026-39820`, `CVE-2026-42499`, `CVE-2026-42504`, `CVE-2026-56859`, `CVE-2026-94440` |
| Caminho de arquivos e comportamento de rede específico de plataforma | `CVE-2026-39822` (symlink em `os.Root`, Unix), `CVE-2026-39836` (panic de `Dial`/`LookupPort`, Windows) |

Correções altas indicadas pelo Scout por versão Go (cada CVE continua sendo um achado independente):

| Versão corretiva indicada | CVEs |
|---|---|
| `1.25.2` | `CVE-2025-58188`, `CVE-2025-61723`, `CVE-2025-61725` |
| `1.25.3` | `CVE-2025-58187` |
| `1.25.5` | `CVE-2025-61729` |
| `1.25.6` | `CVE-2025-61726` |
| `1.25.8` | `CVE-2026-25679` |
| `1.25.9` | `CVE-2026-32280`, `CVE-2026-32281`, `CVE-2026-32283` |
| `1.25.10` | `CVE-2026-33811`, `CVE-2026-33814`, `CVE-2026-39820`, `CVE-2026-39836`, `CVE-2026-42499` |
| `1.25.11` | `CVE-2026-42504` |
| `1.25.12` | `CVE-2026-39822` |
| `1.25.13` | `CVE-2026-33818`, `CVE-2026-56853`, `CVE-2026-56859`, `CVE-2026-56862` |
| `1.26.9` | `CVE-2026-56866`, `CVE-2026-78659`, `CVE-2026-78660`, `CVE-2026-78667`, `CVE-2026-78669`, `CVE-2026-94439`, `CVE-2026-94440`, `CVE-2026-97031`, `CVE-2026-97032` |

Esse mapeamento informa o componente, a função descrita e a correção do advisory; não é prova de exploitabilidade nem de ausência de código vulnerável. Em particular, a lista cruza falhas de DoS em parsers/HTTP/TLS com um helper de inicialização que não aparenta consumir requisições AMQP ou HTTP. Não foi feita análise de alcançabilidade do binário nem produzido VEX; o risco residual permanece não resolvido, mas seu vínculo com a superfície do broker é indireto e incerto.

O Scout atribui ainda um médio de Go stdlib `1.27.3` (`CVE-2026-97054`) e um advisory sem severidade de `github.com/gorilla/websocket@1.5.3` ao auxiliar `/usr/bin/pebble`. O Trivy também reportou `CVE-2026-97054` em `pebble`, mas não reconheceu o Go stdlib `1.25.0` de `gosu`. O papel operacional de `pebble` no container não foi estabelecido por esta triagem. Esses achados auxiliares não devem ser confundidos com RabbitMQ/Erlang ou com o grupo de 34 achados de `gosu`.

### Armazenamento e escopo de qualquer ensaio futuro

A [documentação RabbitMQ 4.4 de classic queues](https://www.rabbitmq.com/docs/classic-queues) informa que arquivos novos do shared message store usam `.sqs`; um diretório que contenha esses arquivos não pode ser usado por RabbitMQ 4.3 ou anterior. O guia também não oferece suporte oficial geral a downgrades. Isso não impede um broker 4.4.1 iniciado vazio, mas torna inadequado reutilizar seu diretório de dados como rollback ou armazenamento de 4.3.x. O Compose atual monta o volume persistente `mq-p01-data`; ele **não pode** ser reutilizado para esta prova. O smoke de 30/11 usou projeto separado, `tmpfs`, dados sintéticos e binds loopback, conforme registrado abaixo. A afirmação de que nenhum container foi iniciado aplica-se à triagem remota de imagem, não ao smoke posterior.

**Limites preservados:** a aprovação anterior de risco cobriu somente o digest RabbitMQ 4.3.8 e o ensaio isolado expressamente registrado em `docs/AMBIENTE.md`; não é transferida à 4.4.1. A decisão anterior de rejeitar Alpine também permanece. A aceitação de uma imagem para ensaio local não a declararia livre de vulnerabilidades e não autorizaria CloudAMQP, Neon, produção, deploy ou alteração do digest configurado.

## Suporte, cobertura e riscos residuais

- O [Dockerfile-base Alpine da imagem oficial](https://github.com/docker-library/rabbitmq/blob/93e0fef931816db854bcad37c83934b9c3d7d30b/4.3/alpine/Dockerfile) contém o aviso: “Alpine Linux is not officially supported by the RabbitMQ team — use at your own risk!”. A imagem continua publicada como imagem oficial mantida pela comunidade Docker; isso não equivale a suporte oficial da equipe RabbitMQ à variante Alpine.
- Os scans cobriram somente AMD64 e inventários detectados. Não provam compatibilidade operacional, comportamento de persistência, TLS, topologia, confirmações, roteamento, recuperação, nem segurança integral do broker. A diferença de severidade entre Trivy e Scout permanece material.
- `compose.mq-p01.yaml` ainda referencia o digest Ubuntu antigo e monta o volume nomeado persistente `mq-p01-data`. Ele não é uma composição descartável pronta para reutilização; não foi alterado nem iniciado.
- O limite CloudAMQP de 28 dias, as filas não vazias, o gate de retenção, compatibilidade hospedada e FNR-026 continuam fora desta análise e inalterados. Nenhum serviço hospedado ou Neon foi acessado.

## Execução local descartável — 30/11/2026

- O Docker Engine estava disponível (`29.9.1`, Linux/x86_64). A imagem RabbitMQ foi obtida e inspecionada para `linux/amd64`; o image ID e o repo digest corresponderam exatamente a `rabbitmq:4.4.1-management@sha256:bb7063462df99b69afdc435746c053e036816ca5a53937f8f2e095d3e0be9951`.
- O projeto Compose exclusivo usou PostgreSQL 18 `sha256:2ea8630df176ad090ec92136dee850397c5af8781e4bcf2e4162593691c61bbc`, credenciais sintéticas, sem `.env.mq-p01`, binds `127.0.0.1:56061` (PostgreSQL), `127.0.0.1:56062` (AMQP) e `127.0.0.1:55672` (Management), e `tmpfs` em `/var/lib/postgresql` e `/var/lib/rabbitmq`. `stat` confirmou `tmpfs` nos dois diretórios; os healthchecks ficaram saudáveis, `rabbitmq-diagnostics -q ping` passou e `pg_isready` confirmou prontidão.
- **Smoke: aprovado**, limitado a inicialização, mounts descartáveis, saúde e prontidão local. Não prova compatibilidade hospedada, retenção, recovery, publisher confirms, TLS ou todos os critérios FNR-040.
- **Reprodução do baseline `a1fe6372784ef22357ad56cb372cb4d7e43fb2eb` (HEAD publicado do PR #57):** `RabbitMqApiFlowPersistsBeforeAckAndRecoversSameRunAcrossRestart` falhou na assertion de `PostgreSqlRabbitMqSyncRunIntegrationTests.cs:190`: `retryAcceptance` esperava `Accepted` e recebeu `TooManyRequests` (HTTP 429), após 58,891 s. O TRX temporário confirmou o método, a mensagem da assertion e a stack; foi removido após a análise. O arquivo de teste e a política de cooldown eram idênticos entre esse SHA e o HEAD do PR.
- **Causa confirmada no código e pela regressão:** a política padrão mantém `ConnectionUpdatePolicy.MinimumRequestInterval` em cinco minutos. O teste cria uma nova intenção com chave distinta antes desse prazo; `SyncRunAcceptanceStore` retorna `MinimumIntervalActive` e `ConnectionSyncController` mapeia esse estado para 429/`SYNC_RUN_MINIMUM_INTERVAL_ACTIVE`. O host sintético não tinha sobrescrito a política. Não há evidência de falha do broker nessa resposta.
- **Correção local:** `CreateApiConfiguration` define intervalo de um segundo somente na configuração dos hosts sintéticos desta integração. A política de produção e as assertions (`Accepted`, estado da run, ack, retry e recovery) permanecem intactas. A cobertura separada `OnEntryCooldownReturns429AndNextAllowedAtWithoutCreatingRunOrOutbox` mantém o contrato de cinco minutos.
- **Regressão após build do código alterado:** `dotnet build backend/Finora.slnx --no-restore` passou com 0 avisos/erros; a seleção PostgreSQL da CI passou **257/257**, incluindo a cobertura HTTP do cooldown; a classe RabbitMQ/PostgreSQL passou **1/1** em 1m27s. A execução usou Docker 29.9.1 Linux/x86_64, RabbitMQ 4.4.1-management `sha256:bb7063462df99b69afdc435746c053e036816ca5a53937f8f2e095d3e0be9951` e PostgreSQL 18 `sha256:2ea8630df176ad090ec92136dee850397c5af8781e4bcf2e4162593691c61bbc`; ambos saudáveis, dados sintéticos, `tmpfs` verificado e binds loopback `127.0.0.1:56061/56062`. `docker compose down` terminou com zero containers, redes e volumes do projeto. Uma invocação inicial `--no-build` ainda executou o assembly antigo e falhou igual ao baseline; após reconstruir, a regressão acima foi repetida com o assembly atualizado e passou.
- **Limites:** os três checks remotos do PR passaram no SHA anterior porque `backend-postgres` exclui explicitamente `PostgreSqlRabbitMqSyncRunIntegrationTests`, `backend-no-postgres` exclui classes PostgreSQL/RabbitMQ e `frontend` não executa esses testes. Como a correção ainda não foi enviada, os checks remotos continuam associados ao SHA antigo. O teste local não comprova versão/compatibilidade CloudAMQP, retenção de 28 dias, TLS hospedado nem todos os critérios FNR-040; as tarefas FNR-040 1.3 e 2.1–2.4 continuam abertas.
- A stack temporária foi removida e a imagem RabbitMQ permanece apenas no cache local. Não foram acessados nem alterados `mq-p01-data`, containers antigos, Neon, CloudAMQP, Pluggy ou dados reais.

## Relação das pendências com o PR #57

Consulta em 30/11/2026: o PR continua aberto no head `a1fe6372784ef22357ad56cb372cb4d7e43fb2eb`; `backend-no-postgres`, `backend-postgres` e `frontend` estão `SUCCESS`, mas `reviewDecision` permanece `REVIEW_REQUIRED`. A branch protection exige aprovação independente; este é o bloqueio GitHub atual, distinto das tarefas OpenSpec.

- **FNR-026 2.3/2.4 (Neon, recuperação e schema pré-merge):** permanecem gates para qualquer operação persistente/migration dependente. O diff atual não contém migration nem alteração de schema e não foi executado contra Neon; portanto, esses passos não são dependência técnica deste PR. Se um PR posterior precisar do schema, a instrução de aplicar e verificar a migration antes daquele merge continua obrigatória.
- **FNR-026 3.2/4.1–4.4/5.2 (gates reais e validação hospedada):** continuam sem conclusão e bloqueiam habilitar/publicar e declarar hospedagem validada, não o merge isolado do preflight/workflow fail-closed. O workflow de deploy exige `FNR_026_RENDER_DEPLOY_GATE=verified`; a consulta atual não encontrou variáveis ou secrets configurados, então o job `deploy` não é habilitado. Nenhuma configuração ou deploy foi feito.
- **FNR-040 1.3 e 2.1–2.4:** continuam gates para afirmar compatibilidade/retenção/recovery e habilitar sincronização hospedada. Este PR não introduz implementação produtiva de broker/recovery; a aceitação hospedada permanece indisponível. Assim, as tarefas não são dependências de merge das mudanças de planejamento/evidência enquanto essa limitação permanecer explícita.
- **Bloqueios para encaminhar a correção:** a branch local contém a alteração validada, mas o PR ainda aponta ao SHA antigo. A correção precisa de autorização Git aplicável para commit/push; depois do último push, os checks devem ser observados novamente e a review independente deve ocorrer sobre esse head. Não fazer bypass, alterar proteção ou mesclar enquanto a aprovação exigida faltar.

## Recomendação e próximo gate

**Parecer técnico:** considero razoável autorizar a 4.4.1 somente para ensaio local sintético, se o titular aceitar explicitamente este risco residual limitado: os achados críticos/altos do Scout estão em helper Go usado para troca de usuário, não foram provados alcançáveis por esse uso e o Trivy não os reproduziu; ao mesmo tempo, não há análise de alcançabilidade/VEX e os achados continuam abertos. Essa autorização não atestaria a segurança da imagem nem sua representatividade do Little Lemur. A 4.4.1 não é necessária para representar o alvo hospedado ainda desconhecido.

O titular autorizou o uso restrito do digest imutável `sha256:bb7063462df99b69afdc435746c053e036816ca5a53937f8f2e095d3e0be9951` para ensaios sintéticos locais; o smoke descartável e a classe integrada após a correção de cooldown passaram nos limites descritos acima. Isso não conclui as tarefas FNR-040 2.1–2.4 nem a tarefa 1.3. Não reutilizar `mq-p01-data`, trocar o digest do Compose persistente, acessar CloudAMQP/Neon, fazer deploy ou declarar encerrado o gate de compatibilidade hospedada. A autorização não se transfere ao digest Alpine rejeitado, ao Ubuntu 4.3.8 configurado para novos ensaios, nem a produção.

## Artefatos preservados

Os JSON Trivy/SARIF completos e metadata estão neste diretório; logs da execução também foram preservados localmente.

| Arquivo | SHA-256 |
|---|---|
| `ubuntu-configured-trivy.json` | `37F76B4B1E39BAC34DE5DDDE5928915FAF247114DF63B88285A5347D6136DCE8` |
| `ubuntu-configured-scout.sarif.json` | `DAFBBA3BF666DD401C33158D99B770ACDD5B0C4D90558E0881379047325BE7E9` |
| `ubuntu-trivy.json` | `E9E9F578C4F712A4611A4E7E9A6F09D398759FD042F0BB96799FBC83944F5D3D` |
| `ubuntu-scout.sarif.json` | `DAFBBA3BF666DD401C33158D99B770ACDD5B0C4D90558E0881379047325BE7E9` |
| `alpine-trivy.json` | `67DF72E10190B5BEE7E2B829AFE6DF69E05F76D4F506FFBE94AC0D882EF10A06` |
| `alpine-scout.sarif.json` | `453457BCEC724DE682B395533167F9E0A63A49A47D0B8D1522C95F760F22C9B6` |
| `ubuntu-441-trivy.json` | `1B257503F15679923EDD40018757EDC56BF2B55E62649ADE7660A20D758FB132` |
| `ubuntu-441-scout.sarif.json` | `77708362FCCB9095DAE9559197C2C7D10465DE51829C74B28DC0F47F7813586B` |
| `rabbitmqadmin-trivy.json` | `F3B9632625271D775D793B8FCE59CB69F6CE140EF7C0AF69BCBDED557A89ABE0` |
| `trivy-db-metadata.json` | `55C595D71352025F4FC43AAA08B3415DAD7DD246BD658B816C4BA3C46915FFD2` |
