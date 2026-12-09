# Motorista Platform

## Arquitetura e planejamento da implantação incremental

> **Status:** arquitetura-base definida; planejamento da primeira
> entrega incremental\
> **Data de referência:** 07/12/2026\
> **Backend:** .NET / C#\
> **Banco oficial de negócio:** Bubble\
> **Persistência técnica:** PostgreSQL\
> **Aplicativo futuro:** offline-first, com SQLite local\
> **Clientes:** aplicação web e APK consumindo a mesma API

------------------------------------------------------------------------

## 1. Visão geral

O **Motorista Platform** é a evolução da experiência de motorista
atualmente implementada no Bubble para uma plataforma com backend
próprio, mantendo o Bubble como fonte oficial dos dados de negócio na
primeira fase.

A lógica que hoje está distribuída entre workflows da página
`motorista`, elementos reutilizáveis e alguns workflows backend será
gradualmente centralizada em uma API REST desenvolvida em **.NET / C#**.

A mesma API será consumida por:

-   **Web:** a página de motorista deixa de executar diretamente as
    principais escritas de negócio no Bubble e passa a chamar a API.
-   **APK:** futuro aplicativo móvel, preparado para operar offline e
    sincronizar eventos quando houver conectividade.

A implantação será incremental. Não haverá uma migração integral e
simultânea de toda a operação. Cada fluxo será analisado, implementado,
validado e transferido de forma controlada.

### Objetivos principais

1.  Centralizar regras de negócio e validações no servidor.
2.  Corrigir vulnerabilidades de autorização existentes no fluxo atual.
3.  Manter o Bubble como sistema oficial de negócio durante a primeira
    fase.
4.  Criar uma API única para web e APK.
5.  Preparar a arquitetura para múltiplas organizações, operações e
    filiais.
6.  Permitir que motoristas autorizados trabalhem em mais de uma
    operação.
7.  Preparar o aplicativo para operação offline, com sincronização
    idempotente.
8.  Reduzir a carga e o acoplamento dos workflows do Bubble.
9.  Preservar rastreabilidade, auditoria e capacidade de rollback por
    etapa.

------------------------------------------------------------------------

## 2. Diagnóstico do cenário atual

O levantamento inicial foi realizado a partir do export do app Bubble,
branch `version-test`, em 07/12/2026.

### 2.1 Distribuição atual da lógica

  Componente                      Workflows identificados
  ----------------------------- -------------------------
  Página `motorista`                                   59
  Reusable `LEITOR MOTORISTA`                          30
  `gpstraker`                                           5
  Rodapé                                                5

A maior parte da lógica de negócio está implementada em workflows
executados no navegador. Apenas três workflows backend participam dos
fluxos levantados.

A página também realiza escritas diretamente em aproximadamente nove
grupos de tabelas.

### 2.2 Riscos identificados

-   O acesso atual utiliza `motorista?cpf=<id do cadastro>` e não
    confirma adequadamente se o usuário autenticado é o proprietário do
    cadastro.
-   Validações e verificações de duplicidade realizadas somente no
    navegador podem ser contornadas.
-   Há workflows duplicados e popups muito semelhantes, incluindo fluxos
    de CEASA e Teresópolis.
-   O GPS gera um volume elevado de registros na tabela
    `posição_geográfica`.
-   Regras distribuídas dificultam manutenção, testes, auditoria e
    evolução para o APK offline.

### 2.3 Fluxos de negócio existentes

  -----------------------------------------------------------------------
  Fluxo                               Principais efeitos
  ----------------------------------- -----------------------------------
  Acesso e sessão                     Validação de permissões Logística,
                                      Logística Adm, Logística Ceasa e
                                      Administrador

  Rota do dia                         Criação de `rota_do_dia` e
                                      `conta_corrente`

  Retorno de caixa                    Criação de movimentos em
                                      `conta_corrente`, atualização de
                                      canhotos, GPS e avisos de CNH

  Confirmação de entrega              Atualização de `conta_corrente`,
                                      divergências, canhotos, GPS, áudio
                                      opcional e pedidos

  Conclusão/retorno do motorista      Divergências, movimentos de conta
                                      corrente, escala e posição

  Canhoto                             Atualização de
                                      `controle_de_canhotos`, fotos,
                                      erros de nota e notificações por
                                      e-mail

  Recolhimento de caixas              Atualização de `recolhimentos` e
                                      registro de motivos em
                                      `conta_corrente`

  Checklist                           Criação de `check_out1` e
                                      `jornadas`

  Fim de rota                         Atualização de `fim_de_rota` e
                                      posição

  Check-in/out em cliente             Criação de registros em
                                      `posição_geográfica`

  GPS                                 Registro periódico de posições

  Ônibus                              Registro de motorista, posições e
                                      checklist de ônibus

  Extrato e consultas                 Leitura de `conta_corrente`,
                                      `recolhimentos` e
                                      `pedidos_dos_clientes`

  Avisos                              Velocidade, caixa, recolhimento e
                                      CNH
  -----------------------------------------------------------------------

### 2.4 Entidades Bubble identificadas

O modelo atual inclui, entre outras:

-   `conta_corrente`
-   `posição_geográfica`
-   `controle_de_canhotos`
-   `divergencia_na_chegada`
-   `recolhimentos`
-   `rota_do_dia`
-   `escala`
-   `fim_de_rota`
-   `check_out1`
-   `jornadas`
-   `erro_nota`
-   `fotos_da_recepção_de_produtos`
-   `data_de_validade_da_carteira`
-   `cadastro_de_usuários`
-   `cadastro_de_rotas`
-   `cadastro_de_veículos`
-   `pedidos_dos_clientes`

A entidade `conta_corrente` é especialmente importante: concentra
movimentos relacionados a caixas, entregas e clientes. Seu modelo de
campos inclui tipos de caixas e produtos, rota, motorista, ajudante,
responsáveis, códigos de operação, distância, confirmações, fotos,
áudio, observações e datas operacionais.

> **Atenção:** a lista acima é um inventário inicial, não substitui o
> mapeamento completo dos tipos de dados e campos do Bubble. Nenhum
> schema definitivo deve ser criado por suposição.

------------------------------------------------------------------------

## 3. Decisões arquiteturais confirmadas

  -----------------------------------------------------------------------
  Tema                                Decisão
  ----------------------------------- -----------------------------------
  Fonte oficial dos dados de negócio  Bubble

  Backend                             Uma API compartilhada em .NET / C#

  Clientes                            Web e futuro APK

  Arquitetura inicial                 Modular Monolith

  Organização multi-tenant            Organização → Operações → Filiais

  Compartilhamento de motoristas      `shared`: um motorista pode atuar
                                      em mais de uma operação da mesma
                                      organização

  Banco PostgreSQL                    Persistência operacional e técnica,
                                      sem duplicar a fonte oficial de
                                      negócio

  Banco local do APK                  SQLite

  Integração com Bubble               Gateway centralizado no backend

  Migração                            Incremental, fluxo por fluxo

  Offline                             Eventos locais, sincronização
                                      posterior e validação no servidor
  -----------------------------------------------------------------------

### 3.1 Princípio fundamental de propriedade dos dados

Durante a primeira fase:

-   O **Bubble continua sendo a fonte oficial** das entidades e
    transações de negócio.
-   O **PostgreSQL não será uma cópia paralela** de `conta_corrente`,
    entregas, rotas ou outras entidades oficiais.
-   O PostgreSQL armazenará estado técnico necessário à operação
    confiável da API.
-   O SQLite do APK armazenará pacotes operacionais e eventos ainda não
    sincronizados.

Essa separação evita duas fontes concorrentes de verdade e reduz o risco
de divergência durante a migração.

------------------------------------------------------------------------

## 4. Arquitetura lógica

``` text
                 +-----------------------+
                 |       Bubble          |
                 | Fonte oficial negócio |
                 +-----------^-----------+
                             |
                      BubbleGateway
                             |
+-------------+     +--------+---------+     +-------------+
| Web         |---->|                    |<----| APK         |
| Browser     | API | Motorista Platform | API | Offline     |
+-------------+     | .NET / C#          |     | SQLite      |
                    |                    |     +-------------+
                    | Auth / Tenant      |
                    | Use Cases          |
                    | Domain Rules       |
                    | Sync / Workers     |
                    +---------+----------+
                              |
                    +---------v----------+
                    | PostgreSQL         |
                    | Estado técnico     |
                    | Idempotência       |
                    | Filas e auditoria  |
                    +--------------------+
```

A API é o único caminho de escrita para os fluxos migrados. A web e o
APK não devem implementar regras de negócio independentes.

### 4.1 Modular Monolith

A recomendação inicial é um **monólito modular**, com fronteiras
internas claras. Não há necessidade de dividir o produto em vários
microsserviços antes de existir uma necessidade operacional comprovada.

Módulos sugeridos:

1.  **Organization Management:** organizações, operações e filiais.
2.  **Identity & Access:** usuários, motoristas, vínculos, dispositivos
    e permissões.
3.  **Fleet & Logistics:** veículos, rotas, jornadas, entregas e
    recolhimentos.
4.  **Offline Synchronization:** pacotes, eventos, cursores e
    sincronização.
5.  **Integration & Audit:** integração Bubble, mapeamentos, jobs e
    auditoria.

A separação em projetos/pastas deve refletir responsabilidades de
domínio, não criar camadas artificiais sem função.

------------------------------------------------------------------------

## 5. Modelo multi-organização

A hierarquia aprovada é:

``` text
Organization
  └── Operation
        └── Branch
```

### 5.1 Organização

Representa a empresa ou tenant raiz.

Campos conceituais:

-   `id` --- UUID interno.
-   `bubble_id` --- identificador correspondente no Bubble.
-   `name`
-   `document`
-   `status`
-   `created_at`

### 5.2 Operação

Representa uma unidade de negócio ou operação, por exemplo distribuição
ou CEASA.

Campos conceituais:

-   `id`
-   `organization_id`
-   `name`
-   `code`
-   `status`
-   `settings` --- configurações operacionais em JSONB.

Exemplos de configurações:

-   `gps_tracking`
-   `offline_enabled`
-   `receipt_collection`
-   `box_return_enabled`
-   `max_offline_hours`

As configurações são interpretadas e validadas pelo backend. O APK não é
autoridade para habilitar permissões.

### 5.3 Filial

Representa uma unidade física dentro de uma operação.

Campos conceituais:

-   `id`
-   `organization_id`
-   `operation_id`
-   `name`
-   `code`
-   `address`
-   `status`

### 5.4 Motoristas compartilhados entre operações

O cadastro do motorista deve ser único dentro da organização. O
motorista não será duplicado apenas porque atua em operações diferentes.

Entidades conceituais:

**Driver** - `id` - `organization_id` - `user_id` - `bubble_id` -
`cpf_reference` - `name` - `status` - `created_at`

**DriverOperationMembership** - `id` - `organization_id` - `driver_id` -
`operation_id` - `role` - `status` - `valid_from` - `valid_until` -
`created_at`

**DriverBranchAssignment** - `id` - `organization_id` - `driver_id` -
`operation_id` - `branch_id` - `status` - `valid_from` - `valid_until`

O vínculo com a filial deve ser validado contra o vínculo ativo do
motorista com a operação correspondente.

O compartilhamento aprovado se aplica a operações da mesma organização.
Compartilhamento entre organizações diferentes não será permitido
automaticamente na primeira fase.

### 5.5 Autorização não é escala

É necessário distinguir:

-   **Membership/Assignment:** em quais operações e filiais o motorista
    está autorizado a atuar.
-   **RouteAssignment:** em qual rota o motorista está efetivamente
    escalado em determinado turno.

Um motorista pode estar autorizado em várias filiais, mas não deve
possuir escalas incompatíveis simultâneas. Substituições precisam
preservar histórico.

**Route** deve sempre pertencer a uma organização, operação e filial.

**RouteAssignment** deve registrar, no mínimo:

-   organização, operação e filial;
-   rota;
-   motorista e ajudante;
-   veículo;
-   data/hora de atribuição;
-   início e fim;
-   status;
-   histórico de substituições.

------------------------------------------------------------------------

## 6. Identidade, contexto e autorização

A autorização deve ser aplicada no servidor em toda operação protegida.

### 6.1 Contexto da requisição

Modelo conceitual em C#:

``` csharp
public sealed record TenantContext(
    Guid OrganizationId,
    Guid UserId,
    Guid? DriverId,
    Guid? OperationId,
    Guid? BranchId,
    Guid DeviceId,
    string Role
);
```

Fluxo de processamento:

``` text
Request
  → Authentication Middleware
  → TenantContext Resolver
  → Authorization Handler
  → Application Use Case
  → BubbleGateway / PostgreSQL técnico
```

O cliente pode solicitar a troca de operação ou filial, mas não pode
conceder autorização a si próprio.

Cabeçalhos como `X-Operation-Id` e `X-Branch-Id` são apenas contexto
solicitado. O backend deve conferir:

1.  Organização vinculada ao usuário.
2.  Membership ativo na operação.
3.  Autorização na filial.
4.  Permissão para a ação solicitada.
5.  Escala válida, quando o fluxo exigir.

### 6.2 JWT

Claims conceituais:

-   `sub`
-   `org`
-   `device`
-   `active_operation`
-   `active_branch`
-   `role`
-   `authz_version`

Evitar incluir no token uma lista extensa de vínculos e permissões. Deve
existir mecanismo para invalidar ou atualizar permissões revogadas, por
exemplo com `authz_version` ou consulta de autorização no servidor.

### 6.3 Papéis e permissões

Papéis iniciais sugeridos:

-   `platform_admin`
-   `organization_admin`
-   `operation_admin`
-   `branch_manager`
-   `dispatcher`
-   `driver`
-   `auditor`

Permissões exemplificativas:

-   `deliveries.read`
-   `deliveries.confirm`
-   `returns.create`
-   `receipts.collect`
-   `routes.read`
-   `routes.manage`
-   `drivers.manage`
-   `vehicles.manage`
-   `gps.read`
-   `reports.read`

O controle deve combinar papel, organização, operação, filial, recurso e
ação. Administração da plataforma deve ser separada da administração de
uma organização.

------------------------------------------------------------------------

## 7. Responsabilidade de cada banco

### 7.1 Bubble --- fonte oficial de negócio

Permanece como fonte oficial inicial para:

-   organizações, operações e filiais;
-   motoristas e cadastros;
-   veículos, rotas e escalas;
-   entregas e movimentos de conta corrente;
-   recolhimentos e canhotos;
-   registros operacionais de GPS;
-   demais entidades de negócio já existentes.

### 7.2 PostgreSQL --- estado técnico e operacional

Armazenará informações necessárias para confiabilidade, integração,
sincronização e auditoria técnica.

Tabelas iniciais sugeridas:

  -----------------------------------------------------------------------
  Tabela                              Responsabilidade
  ----------------------------------- -----------------------------------
  `device_registry`                   Cadastro técnico dos dispositivos

  `device_sessions`                   Sessões e estado de autenticação do
                                      dispositivo

  `idempotency_records`               Proteção contra requisições
                                      duplicadas

  `sync_events`                       Recepção e processamento de eventos

  `sync_event_attempts`               Histórico de tentativas

  `sync_cursors`                      Controle de sincronização

  `sync_packages`                     Registro de pacotes offline
                                      emitidos

  `integration_jobs`                  Jobs pendentes com sistemas
                                      externos

  `bubble_record_mappings`            Mapeamento entre IDs internos e
                                      registros Bubble

  `file_upload_registry`              Controle de uploads e referências a
                                      arquivos

  `technical_audit_logs`              Auditoria técnica
  -----------------------------------------------------------------------

Todas as tabelas técnicas pertencentes a um tenant devem carregar
`organization_id`. Índices devem começar pelo escopo organizacional
quando isso fizer sentido para os padrões de consulta.

### 7.3 SQLite --- persistência local do APK

O SQLite armazenará:

-   pacote do turno;
-   contexto de organização, operação e filial;
-   rota e dados necessários à execução offline;
-   fila de eventos pendentes;
-   metadados de arquivos;
-   cursores e estado de sincronização.

O banco local não transforma o dispositivo em fonte oficial. O servidor
revalida permissões e regras ao receber os eventos.

------------------------------------------------------------------------

## 8. Integração com o Bubble

Toda comunicação com a Data API do Bubble deve ser centralizada em um
componente `BubbleGateway`.

Nenhum controller ou tela deve chamar diretamente a Data API para
executar regras de negócio.

### 8.1 Fluxo de uma confirmação de entrega

1.  API recebe a solicitação.
2.  Autentica usuário e dispositivo.
3.  Resolve o contexto de organização, operação e filial.
4.  Valida motorista, rota e permissões.
5.  Registra a solicitação/idempotência no PostgreSQL.
6.  Executa as regras de domínio.
7.  Persiste a alteração no Bubble por meio do `BubbleGateway`.
8.  Confirma o resultado e atualiza o estado técnico.
9.  Retorna o resultado à web ou ao APK.

O evento só deve ser considerado aplicado após confirmação da operação
no Bubble.

### 8.2 Falhas e recuperação

Bubble e PostgreSQL não compartilham uma transação distribuída.
Portanto:

-   não presumir atomicidade entre os dois bancos;
-   registrar estado e etapas do processamento;
-   manter jobs pendentes quando o Bubble estiver indisponível;
-   implementar retries controlados e observáveis;
-   tornar as operações recuperáveis;
-   tratar escritas parciais explicitamente;
-   evitar repetir uma escrita de negócio sem idempotência.

Para fluxos com múltiplas escritas no Bubble, deve existir estratégia de
recuperação que identifique quais etapas foram concluídas e quais ainda
precisam ser executadas.

### 8.3 Mapeamento de registros

Uma tabela técnica `bubble_record_mappings` pode relacionar:

-   `organization_id`
-   `entity_type`
-   `internal_id`
-   `bubble_record_id`
-   `synchronized_at`
-   `status`

O mapeamento não altera a autoridade do Bubble sobre os dados de
negócio.

------------------------------------------------------------------------

## 9. API REST

A API será versionada, inicialmente sob `/v1`.

### 9.1 Endpoints de contexto e consulta

-   `GET /v1/me`
-   `GET /v1/me/operations`
-   `GET /v1/me/branches`
-   `POST /v1/context/switch`
-   `GET /v1/operations/{id}`
-   `GET /v1/operations/{id}/branches`
-   `GET /v1/operations/{id}/drivers`
-   `GET /v1/drivers/{id}/memberships`
-   `GET /v1/branches/{id}/routes`

### 9.2 Endpoints administrativos

-   `POST /v1/drivers/{id}/memberships`
-   `PATCH /v1/drivers/{id}/memberships/{membershipId}`
-   `POST /v1/routes/{id}/assignments`

Esses endpoints exigem permissões administrativas. Um motorista comum
não pode alterar os próprios vínculos ou escalas.

### 9.3 Endpoints operacionais

A API deverá contemplar os fluxos existentes, com contratos específicos,
incluindo:

-   login e sessão;
-   retorno de caixa;
-   confirmação de entrega;
-   conclusão de rota;
-   coleta de canhoto;
-   recolhimentos;
-   checklist;
-   fim de rota;
-   GPS;
-   extrato e consultas;
-   upload de arquivos.

A definição final de rotas, DTOs e contratos deve ocorrer depois do
mapeamento dos workflows e dos tipos de dados reais do Bubble.

------------------------------------------------------------------------

## 10. Aplicativo offline-first

O APK será desenvolvido depois que a web estiver operando pelos fluxos
iniciais da API. A tecnologia do aplicativo permanece em aberto: React
Native/Expo ou Flutter.

### 10.1 Preparação do turno

O aplicativo solicita à API um pacote de turno contendo os dados
necessários à execução offline.

O pacote deve identificar:

-   `package_id`
-   `organization_id`
-   `operation_id`
-   `branch_id`
-   `driver_id`
-   `device_id`
-   `route_id`
-   `package_version`
-   `generated_at`
-   `expires_at`
-   `status`

### 10.2 Eventos locais

Cada evento deve conter, no mínimo:

-   UUID gerado no dispositivo;
-   organização, operação e filial;
-   motorista, dispositivo e pacote;
-   rota;
-   tipo de evento;
-   payload;
-   `occurred_at`;
-   sequência local;
-   status de sincronização.

Eventos representam fatos ocorridos, não simples sobrescritas de estado.

### 10.3 Sincronização

Endpoints conceituais:

-   `GET /v1/sync/pull?desde=<cursor>`
-   `POST /v1/sync/push`

Regras:

1.  Arquivos devem ser enviados antes dos eventos que os referenciam.
2.  GPS deve ser enviado em lotes separados.
3.  Eventos podem ser enviados em lotes de até 50, inicialmente.
4.  Cada evento deve possuir identificador idempotente.
5.  O servidor revalida permissões e contexto.
6.  Eventos rejeitados devem ter motivo claro e ser apresentados ao
    motorista.
7.  Eventos de turnos ou operações diferentes não podem ser misturados.
8.  O pacote offline não concede autorização indefinida.

Deve existir política explícita para revogação de acesso enquanto o
motorista está offline. O servidor deve decidir como tratar eventos
produzidos por um pacote cujo vínculo foi revogado antes da
sincronização.

### 10.4 Horários

-   `occurred_at`: horário local em que o fato ocorreu, preservando
    informação de fuso quando disponível.
-   `received_at`: horário registrado pelo servidor no recebimento.

O horário do dispositivo não deve ser tratado como relógio confiável
para auditoria. Diferenças de relógio devem ser monitoradas.

------------------------------------------------------------------------

## 11. Arquivos, câmera, áudio e GPS

### 11.1 Arquivos

A câmera e o gravador nativo podem gerar arquivos localmente. O
aplicativo deve comprimir imagens quando adequado, armazenar
temporariamente e fazer upload com controle de estado.

Endpoint conceitual:

-   `POST /v1/arquivos`

O backend registra o upload e associa o arquivo ao evento ou entidade de
negócio. A estratégia definitiva de armazenamento físico deve ser
definida em decisão arquitetural própria; não se deve presumir que o
Bubble ou o PostgreSQL armazenará diretamente todos os binários.

### 11.2 GPS

O serviço Android de localização em segundo plano deve:

-   coletar posições conforme política configurada;
-   persistir localmente quando offline;
-   agrupar registros em lotes;
-   aplicar retries;
-   evitar chamadas excessivas;
-   manter separação entre telemetria e eventos transacionais.

O GPS possui alto volume e deve ser dimensionado separadamente dos
eventos de entrega e caixa. Frequência, retenção, compressão, limites de
lote e política de envio precisam ser definidos com dados reais de uso.

### 11.3 QR, notificações e integrações

-   QR: leitura nativa e envio do identificador para a API.
-   Alertas: notificações locais no APK, com regras autorizadas pelo
    servidor.
-   SES: envio pelo backend após validação e processamento.
-   Workflows backend existentes: devem ser inventariados e chamados
    pelo servidor quando necessário, evitando duplicar regras.

------------------------------------------------------------------------

## 12. Invariantes de domínio

As seguintes regras devem ser protegidas por testes e validações no
servidor:

  -----------------------------------------------------------------------
  Código                              Invariante
  ----------------------------------- -----------------------------------
  DOM-001                             Toda operação pertence a uma
                                      organização

  DOM-002                             Toda filial pertence a uma operação

  DOM-003                             O cadastro do motorista é único por
                                      organização

  DOM-004                             Um motorista pode possuir vários
                                      vínculos operacionais

  DOM-005                             Um vínculo operacional pode
                                      autorizar atuação em várias filiais

  DOM-006                             Toda rota pertence a uma operação e
                                      filial

  DOM-007                             O motorista só executa rotas para
                                      as quais está autorizado e escalado

  DOM-008                             Escalas incompatíveis não podem se
                                      sobrepor

  DOM-009                             Eventos offline preservam o
                                      contexto original

  DOM-010                             Toda escrita protegida contra
                                      duplicidade

  DOM-011                             Dados entre organizações permanecem
                                      isolados

  DOM-012                             Alterações de vínculos geram
                                      auditoria
  -----------------------------------------------------------------------

A atribuição de escala exige controle de concorrência. Duas requisições
simultâneas não podem concluir que o mesmo motorista está livre e criar
escalas incompatíveis. Um lock técnico no PostgreSQL pode serializar a
operação, embora a escala oficial continue no Bubble durante a primeira
fase.

------------------------------------------------------------------------

## 13. Segurança e proteção de dados

Requisitos mínimos para a primeira entrega:

-   autenticação no servidor;
-   autorização por organização, operação, filial e ação;
-   validação de propriedade do cadastro, eliminando a confiança em
    CPF/ID enviado pela URL;
-   proteção contra IDOR e acesso horizontal;
-   segredo da Data API do Bubble somente no backend;
-   HTTPS obrigatório;
-   armazenamento seguro de tokens no aplicativo;
-   controle de sessão e dispositivo;
-   idempotência para escritas;
-   auditoria de ações críticas;
-   rate limiting e limites de payload;
-   validação de uploads e tipos de arquivo;
-   logs sem exposição de tokens, credenciais ou dados pessoais
    desnecessários;
-   política de expiração e revogação de sessões;
-   isolamento de dados entre organizações.

A autorização deve ser negada por padrão. IDs recebidos do cliente nunca
devem ser tratados como prova de permissão.

------------------------------------------------------------------------

## 14. Planejamento da implantação incremental

### 14.1 Estratégia

A migração seguirá o princípio:

**inventariar → especificar → implementar → testar → operar em paralelo
quando seguro → cortar o fluxo → monitorar → avançar.**

A página web será migrada primeiro para consumir a API. O APK será
iniciado depois que os principais fluxos web estiverem estáveis.

Não migrar todos os workflows de uma só vez. Cada etapa precisa ter
critérios objetivos de aceite e um procedimento de rollback.

### 14.2 Fase 0 --- preparação e descoberta

**Objetivo:** transformar o levantamento inicial em especificação
verificável.

Atividades:

1.  Congelar uma referência do estado atual do Bubble e guardar o export
    utilizado.
2.  Catalogar os 59 workflows da página e os workflows dos reusables.
3.  Identificar entradas, condições, ações, campos escritos e efeitos
    colaterais de cada workflow.
4.  Mapear os três workflows backend e suas dependências.
5.  Levantar todos os tipos de dados Bubble envolvidos, com campos,
    tipos, referências e regras.
6.  Identificar workflows duplicados e diferenças entre CEASA e
    Teresópolis.
7.  Identificar chamadas externas, SES, API Gateway, uploads, áudio e
    GPS.
8.  Registrar volume aproximado por fluxo, especialmente GPS e
    `conta_corrente`.
9.  Definir como obter dados de teste sem afetar a operação real.
10. Definir métricas e procedimento de rollback.

**Entregáveis:**

-   inventário de workflows;
-   mapa de entidades e campos Bubble;
-   diagrama dos fluxos atuais;
-   matriz de permissões;
-   catálogo de integrações;
-   riscos e dependências;
-   critérios de aceite da primeira entrega.

**Gate de saída:** nenhum fluxo escolhido para implementação pode
depender de regras ou efeitos colaterais ainda desconhecidos.

### 14.3 Fase 1 --- fundação técnica da API

**Objetivo:** criar a base segura e observável, sem ainda transferir
todos os fluxos.

Atividades:

1.  Criar solução .NET com separação modular.
2.  Configurar ambientes e gestão de segredos.
3.  Configurar PostgreSQL técnico, migrations e backups.
4.  Implementar logs estruturados, correlação de requisição e health
    checks.
5.  Implementar autenticação e resolução de `TenantContext`.
6.  Criar autorização por organização/operação/filial.
7.  Implementar `BubbleGateway` e tratamento uniforme de erros.
8.  Implementar `BubbleRecordMapping`, quando necessário.
9.  Implementar idempotência.
10. Implementar auditoria técnica.
11. Criar testes unitários, integração e contrato.
12. Documentar API com OpenAPI/Swagger.

**Entregáveis:**

-   API inicial executável;
-   pipeline de deploy;
-   conexão segura com Bubble;
-   PostgreSQL técnico;
-   autenticação e autorização básicas;
-   observabilidade;
-   documentação de contratos.

**Gate de saída:** API implantada em ambiente de teste, com
autenticação, autorização, health checks, logs e integração Bubble
validados.

### 14.4 Fase 2 --- primeiro fluxo vertical na web

**Objetivo:** migrar um fluxo de negócio de ponta a ponta e comprovar o
padrão técnico.

A escolha do primeiro fluxo deve considerar:

-   frequência de uso;
-   impacto operacional;
-   quantidade de entidades alteradas;
-   dependências externas;
-   facilidade de teste;
-   risco de rollback.

Uma boa estratégia é começar por um fluxo transacional de escopo
controlado, como **checklist/jornada** ou **retorno de caixa**, depois
de confirmar no inventário qual deles possui menos dependências e menor
risco. A decisão final deve ser baseada no mapeamento real, não apenas
nessa recomendação inicial.

Passos:

1.  Documentar o comportamento atual e os resultados esperados.
2.  Definir DTOs, validações e regras de domínio.
3.  Implementar o caso de uso em C#.
4.  Implementar persistência técnica e idempotência.
5.  Integrar as escritas necessárias ao Bubble.
6.  Criar testes de sucesso, falha, repetição e concorrência.
7.  Criar endpoint versionado.
8.  Alterar a interface web para chamar a API.
9.  Desativar somente os workflows de escrita substituídos, após
    validação.
10. Monitorar erros, latência e divergências.

**Gate de saída:** fluxo validado em ambiente controlado e produção
gradual, sem duplicidade ou perda de registros, com rollback testado.

### 14.5 Fase 3 --- expansão dos fluxos web

Ordem inicial sugerida, sujeita ao inventário e às dependências:

1.  retorno de caixa;
2.  confirmação de entrega;
3.  canhoto e ocorrências;
4.  recolhimentos;
5.  checklist e jornada;
6.  fim de rota;
7.  check-in/out e GPS;
8.  consultas e extratos.

A ordem pode mudar após o mapeamento. Fluxos que compartilham entidades
ou efeitos colaterais devem ser agrupados para evitar que a web tenha
dois caminhos de escrita concorrentes para a mesma regra.

Para cada fluxo:

-   especificação;
-   implementação;
-   testes;
-   migração da interface;
-   retirada controlada dos workflows antigos;
-   monitoramento;
-   registro da decisão e resultado.

### 14.6 Fase 4 --- preparação do offline

**Objetivo:** preparar a API para sincronização antes de iniciar o
aplicativo completo.

Atividades:

1.  Definir contratos de pacote de turno.
2.  Definir schema SQLite.
3.  Definir tipos e versionamento de eventos.
4.  Implementar `sync_packages`, `sync_events` e `sync_cursors`.
5.  Implementar `pull` e `push`.
6.  Implementar idempotência por evento.
7.  Implementar controle de sequência e dependências.
8.  Definir tratamento de eventos rejeitados.
9.  Definir expiração e revogação de pacotes.
10. Definir upload antecipado de arquivos.
11. Separar pipeline de GPS.
12. Simular conectividade intermitente e sincronização repetida.

**Gate de saída:** sincronização validada por testes automatizados,
inclusive perda de conexão, reenvio, eventos fora de ordem, arquivo
ausente, pacote expirado e permissão revogada.

### 14.7 Fase 5 --- APK

**Objetivo:** disponibilizar o aplicativo offline-first consumindo a
mesma API.

Atividades:

1.  Escolher React Native/Expo ou Flutter por meio de uma decisão
    arquitetural (ADR).
2.  Implementar autenticação e armazenamento seguro.
3.  Implementar seleção de operação/filial autorizada.
4.  Implementar download do pacote do turno.
5.  Implementar SQLite e fila de eventos.
6.  Implementar câmera, QR e áudio.
7.  Implementar GPS em segundo plano, respeitando as restrições do
    Android.
8.  Implementar sincronização e interface de conflitos/rejeições.
9.  Testar em aparelhos e condições reais de rede.
10. Definir distribuição: Play Store ou instalação gerenciada.

### 14.8 Fase 6 --- otimização e evolução da fonte de dados

Depois de estabilizar os fluxos e medir volume, latência, custos e
limites do Bubble:

-   revisar gargalos da Data API;
-   otimizar lotes e workers;
-   revisar retenção de GPS;
-   definir políticas de cache;
-   avaliar quais domínios poderiam futuramente migrar para PostgreSQL
    como fonte oficial;
-   planejar qualquer mudança de ownership por domínio, com estratégia
    de migração e reconciliação.

Essa fase não deve ser antecipada sem métricas e decisão explícita. A
arquitetura deve permitir evolução, mas a primeira entrega preserva o
Bubble como fonte oficial.

------------------------------------------------------------------------

## 15. Critérios de aceite por fluxo

Um fluxo só pode ser considerado migrado quando cumprir todos os itens
aplicáveis:

-   [ ] Comportamento atual documentado.
-   [ ] Entidades e campos Bubble mapeados.
-   [ ] Regras executadas no backend.
-   [ ] Autorização verificada no servidor.
-   [ ] Idempotência implementada.
-   [ ] Tratamento de falhas e retries definido.
-   [ ] Testes de sucesso e falha concluídos.
-   [ ] Teste de duplicidade concluído.
-   [ ] Logs e auditoria disponíveis.
-   [ ] Interface web consumindo a API.
-   [ ] Workflow antigo de escrita desativado de forma controlada.
-   [ ] Monitoramento pós-deploy concluído.
-   [ ] Procedimento de rollback documentado e testado.

------------------------------------------------------------------------

## 16. Testes e qualidade

### Testes unitários

-   regras de domínio;
-   autorização;
-   validações;
-   transições de status;
-   idempotência;
-   expiração de pacotes.

### Testes de integração

-   `BubbleGateway`;
-   PostgreSQL;
-   migrations;
-   filas e workers;
-   uploads;
-   integração com serviços externos.

### Testes de contrato

-   DTOs e endpoints;
-   formatos de resposta;
-   erros padronizados;
-   compatibilidade da web e do APK.

### Testes de segurança

-   acesso cruzado entre organizações;
-   acesso a outra operação ou filial;
-   motorista sem membership;
-   vínculo expirado;
-   sessão revogada;
-   manipulação de IDs;
-   repetição de requisição;
-   payload adulterado;
-   upload inválido.

### Testes de resiliência

-   Bubble indisponível;
-   timeout;
-   falha parcial;
-   repetição de evento;
-   eventos fora de ordem;
-   perda de conexão durante upload;
-   concorrência na atribuição de escala.

------------------------------------------------------------------------

## 17. Observabilidade e operação

Métricas mínimas:

-   requisições por endpoint;
-   latência p50/p95/p99;
-   taxa de erro;
-   chamadas e erros da Data API Bubble;
-   tamanho e idade da fila de integração;
-   quantidade de retries;
-   eventos recebidos, aplicados e rejeitados;
-   duplicidades bloqueadas;
-   falhas de upload;
-   volume de GPS por dispositivo/operação;
-   tempo entre ocorrência e sincronização;
-   falhas de autenticação e autorização.

Cada requisição deve ter identificador de correlação. Logs devem
registrar IDs técnicos necessários à investigação, sem incluir
credenciais ou dados pessoais desnecessários.

------------------------------------------------------------------------

## 18. Rollback e convivência temporária

A migração será feita por fluxo. Para cada fluxo, deve existir uma
chave/configuração de ativação controlada.

Regras importantes:

1.  Não manter dois caminhos de escrita ativos para o mesmo evento sem
    uma estratégia explícita de deduplicação.
2.  O rollback deve restaurar a interface/workflow anterior sem apagar
    dados já confirmados.
3.  Eventos já aplicados no Bubble não devem ser reaplicados
    automaticamente.
4.  Jobs pendentes devem ser preservados e reconciliados antes de
    retomar o processamento.
5.  Toda mudança de roteamento deve ser registrada.
6.  O rollback deve ser ensaiado em ambiente de teste antes do corte.

A convivência entre Bubble e API é uma etapa de migração, não uma
arquitetura final com duas implementações concorrentes de regras.

------------------------------------------------------------------------

## 19. ADRs --- decisões arquiteturais

Manter registros curtos de decisão (Architecture Decision Records):

  -----------------------------------------------------------------------
  ADR                                 Decisão
  ----------------------------------- -----------------------------------
  ADR-001                             Bubble como fonte oficial dos dados
                                      de negócio na primeira fase

  ADR-002                             Backend único em .NET / C#

  ADR-003                             Modular Monolith com fronteiras de
                                      domínio

  ADR-004                             Multi-tenancy: Organização →
                                      Operações → Filiais

  ADR-005                             Motoristas compartilhados entre
                                      operações da mesma organização

  ADR-006                             Autorização por organização,
                                      operação, filial e ação

  ADR-007                             PostgreSQL para persistência
                                      técnica/operacional

  ADR-008                             SQLite para persistência local do
                                      APK

  ADR-009                             Processamento centralizado de
                                      eventos e integração Bubble

  ADR-010                             API única para web e APK

  ADR-011                             Estratégia de sincronização offline
                                      e idempotência

  ADR-012                             Tecnologia do APK --- pendente

  ADR-013                             Política de autenticação do
                                      motorista --- pendente

  ADR-014                             Limite de operação offline ---
                                      pendente

  ADR-015                             Distribuição do APK --- pendente
  -----------------------------------------------------------------------

Cada ADR deve conter contexto, decisão, alternativas consideradas,
consequências e data.

------------------------------------------------------------------------

## 20. Primeiros passos práticos --- plano de início

A primeira execução do planejamento deve priorizar descoberta e redução
de risco, antes de abrir uma grande frente de desenvolvimento.

### Semana inicial --- atividades propostas

#### Passo 1 --- consolidar os artefatos Bubble

Reunir:

-   export completo utilizado no levantamento;
-   lista de Data Types;
-   campos e tipos de cada Data Type;
-   workflows da página `motorista`;
-   workflows dos reusables;
-   workflows backend relacionados;
-   configurações de API e integrações, sem expor segredos;
-   exemplos anonimizados de registros para testes.

#### Passo 2 --- criar a matriz de rastreabilidade

Para cada workflow, registrar:

  Campo               Descrição
  ------------------- ------------------------------------
  ID/nome             Identificador do workflow
  Origem              Página, reusable ou backend
  Gatilho             Clique, condição, agendamento etc.
  Entrada             Dados recebidos
  Validações          Regras e condições
  Leituras            Data Types consultados
  Escritas            Data Types e campos alterados
  Efeitos externos    SES, API Gateway, upload etc.
  Dependências        Outros workflows ou ações
  Frequência/volume   Estimativa operacional
  Risco               Impacto em caso de falha
  Fluxo candidato     Etapa de migração

#### Passo 3 --- escolher o primeiro fluxo

Pontuar os candidatos por:

-   criticidade operacional;
-   complexidade;
-   quantidade de escritas;
-   número de dependências;
-   facilidade de reproduzir em teste;
-   possibilidade de rollback;
-   frequência de uso.

Não escolher automaticamente o fluxo mais simples se ele não validar os
componentes centrais da arquitetura. O primeiro fluxo deve ser pequeno o
suficiente para controlar o risco e representativo o suficiente para
validar autenticação, autorização, BubbleGateway, idempotência,
auditoria e tratamento de falhas.

#### Passo 4 --- fechar o contrato do primeiro caso de uso

Antes de codificar, documentar:

-   endpoint;
-   request/response;
-   regras de negócio;
-   permissões;
-   registros Bubble lidos e escritos;
-   sequência de operações;
-   comportamento em falhas;
-   chave idempotente;
-   eventos de auditoria;
-   critérios de aceite;
-   plano de rollback.

#### Passo 5 --- preparar o repositório e ambiente

-   criar solução .NET;
-   estabelecer convenções de código e branches;
-   configurar CI;
-   configurar ambientes de desenvolvimento e homologação;
-   provisionar PostgreSQL técnico;
-   configurar segredos fora do repositório;
-   configurar observabilidade;
-   documentar deploy e rollback.

### Resultado esperado do planejamento inicial

Ao concluir esses passos, a equipe deve ter:

1.  inventário confiável do Bubble;
2.  mapa de entidades e relacionamentos;
3.  fluxo inicial escolhido com justificativa;
4.  contrato de API aprovado;
5.  critérios de teste e aceite;
6.  estrutura .NET e PostgreSQL preparada;
7.  integração Bubble testada em ambiente seguro;
8.  plano de implantação e rollback do primeiro fluxo.

------------------------------------------------------------------------

## 21. Pendências que precisam de decisão

As decisões abaixo permanecem abertas e devem ser tratadas no momento
adequado:

  -----------------------------------------------------------------------
  Tema                    Pergunta a resolver     Quando
  ----------------------- ----------------------- -----------------------
  Tecnologia do APK       React Native/Expo ou    Antes da fase do APK
                          Flutter?                

  Autenticação            CPF/senha, código por   Fundação de identidade
                          dispositivo ou outro    
                          fluxo?                  

  Offline                 Quantas horas/dias o    Desenho da
                          pacote pode permanecer  sincronização
                          válido?                 

  Revogação offline       Como tratar eventos     Desenho da
                          produzidos após         sincronização
                          revogação de vínculo?   

  Distribuição            Play Store ou           Antes do piloto
                          instalação gerenciada?  

  GPS                     Frequência, retenção,   Antes da migração do
                          lote e política de      GPS
                          envio?                  

  Arquivos                Onde armazenar os       Antes da migração de
                          binários e como         câmera/áudio
                          controlar retenção?     

  Multi-organização       Como provisionar e      Mapeamento de dados
                          mapear organizações     
                          existentes no Bubble?   

  Escala                  Como reconciliar        Antes do fluxo de
                          concorrência e          escala
                          histórico no Bubble?    
  -----------------------------------------------------------------------

------------------------------------------------------------------------

## 22. Riscos prioritários

  -----------------------------------------------------------------------
  Risco                               Mitigação
  ----------------------------------- -----------------------------------
  Acesso indevido por identificador   Autenticação e autorização no
  na URL                              backend; não confiar em CPF/ID do
                                      cliente

  Escritas duplicadas                 Idempotência persistida e testes de
                                      repetição

  Falha parcial entre PostgreSQL e    Jobs recuperáveis, estados
  Bubble                              explícitos e reconciliação

  Regras escondidas em workflows      Inventário e rastreabilidade antes
                                      da migração

  Carga excessiva de GPS              Pipeline separado, lotes, métricas
                                      e política de retenção

  Divergência entre web e APK         API única e regras exclusivamente
                                      no servidor

  Permissões revogadas durante        Expiração de pacote e validação no
  período offline                     recebimento

  Escalas concorrentes                Serialização técnica e validação
                                      final no Bubble

  Vazamento entre organizações        TenantContext obrigatório,
                                      autorização e testes de isolamento

  Rollback incompleto                 Procedimento por fluxo e ensaio
                                      antes do corte
  -----------------------------------------------------------------------

------------------------------------------------------------------------

## 23. Definição de pronto da primeira entrega incremental

A primeira entrega não precisa conter todo o Motorista Platform. Ela
deve provar, em um fluxo real e controlado, que a arquitetura funciona
de ponta a ponta.

A primeira entrega estará pronta quando:

-   a web consumir um endpoint da nova API;
-   a API autenticar e autorizar a operação;
-   o contexto organizacional for validado;
-   as regras do fluxo estiverem no backend;
-   a escrita oficial ocorrer no Bubble;
-   o PostgreSQL registrar idempotência e estado técnico;
-   falhas puderem ser rastreadas e recuperadas;
-   não houver duplicidade em reenvios;
-   houver testes automatizados;
-   houver métricas e logs;
-   o rollback estiver documentado e testado.

**A prioridade inicial é provar o caminho completo com segurança, não
construir antecipadamente toda a plataforma.**

------------------------------------------------------------------------

## 24. Princípios que não devem ser violados

1.  Bubble permanece como fonte oficial de negócio na primeira fase.
2.  Web e APK utilizam a mesma API.
3.  Regras de negócio e autorização ficam no backend.
4.  O cliente nunca define sua própria organização, operação ou
    permissão.
5.  PostgreSQL técnico não se torna uma cópia concorrente do Bubble.
6.  Toda escrita crítica deve ser idempotente.
7.  Eventos offline preservam o contexto em que foram produzidos.
8.  Toda migração é feita por fluxo, com critérios de aceite e rollback.
9.  O isolamento entre organizações é obrigatório desde a fundação.
10. Decisões futuras de mudança de banco devem ser baseadas em métricas
    e ADRs.

------------------------------------------------------------------------

*Documento-base de arquitetura e planejamento. Deve ser atualizado
conforme o inventário real do Bubble, os contratos da API, os testes e
as decisões arquiteturais forem aprovados.*
