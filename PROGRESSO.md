# MOTORISTA APK — progresso até 09/12/2026

Documento de continuidade: o que já foi decidido e feito, o estado atual do código e por onde seguir.

## 1. O projeto

Sistema de rotas e caixas dos motoristas da Comprover. Hoje ele é a página `motorista` do Bubble (e `motorista_onibus` para os ônibus). O objetivo é um **micro-serviço .NET** que atenda a página web e um **APK offline**.

### Fontes de requisito
- `motorista-service/README.md`: "Motorista Platform", de 07/12/2026. API única em .NET/C#, PostgreSQL técnico, Bubble como banco oficial, APK com SQLite.
- Doc "Arquitetura — Micro-serviço Motorista + App offline" (Claude Docs, rev 17, de 07/12/2026): pacote de dados offline, fila de eventos com UUID, `/v1/sync/pull` e `/v1/sync/push`.

### Decisões tomadas
| Tema | Decisão |
|---|---|
| Backend | Um micro-serviço .NET para a página web do Bubble e para o APK |
| Foco atual | 100% no backend |
| APK | React Native com expo-sqlite, integrado depois |
| Login | SSO reaproveitando a base de usuários do Bubble |
| Offline | No máximo 48h. Depois disso a API recusa (`409 pacote_expirado`) e o app mostra erro |
| Fotos e áudio | **Em aberto** (hoje há um adaptador provisório em disco) |
| Forma de trabalho | O código é entregue e você o digita à mão no projeto |

## 2. O que foi feito

### 2.1 Modelo de dados para o SQLite do APK (`motorista-service/docs/der/`)
- `schema-sqlite.sql`: 30 tabelas e 52 FKs, validado. Tem:
  - tabelas locais do app: `pacote_dados`, `sync_estado`, `evento_pendente`, `arquivo_pendente`, `ponto_gps`;
  - catálogos: `tipo_caixa` (11) e `checklist_item` (28);
  - cópias das tabelas do Bubble.
- `DER-motorista.mmd`: diagrama Mermaid (`erDiagram`), que pode ser importado no draw.io pelo menu Arranjar → Inserir → Mermaid.
- `DER-motorista.md`: o que a página grava no Bubble, o mapeamento entre os dois bancos, as decisões e as pendências.
- `apendice-campos.md`: campos de cada tipo do Bubble, conferidos no swagger e no design exportado.

As escritas da página `motorista` no Bubble foram confirmadas pelo design exportado do editor:
- conta corrente: cria e altera;
- divergencia na chegada: cria;
- posição geografica: cria;
- fim de rota: `encerrado`;
- RECOLHIMENTOS: `recolhido`;
- controle de assinaturas (o "canhoto"): `entregue`;
- pedidos dos clientes: `url_entrega`;
- validade carteira: avisos 1 e 2.

### 2.2 Backend `motorista-service` (.NET 10, arquitetura hexagonal)
- `MotoristaService.Core` não faz IO. Tem os serviços e as portas.
- `MotoristaService.Infrastructure` tem os adaptadores para Bubble, Postgres, memória e disco.
- `MotoristaService.Api` usa minimal APIs com JWT HS256.

Primeira entrega, que você escreveu e eu corrigi (17 erros de compilação resolvidos): **`POST /v1/sync/push`**.
- Os eventos têm UUID gerado no aparelho e um ledger de idempotência (`recebido`, `aplicado` e `recusado`).
- A ordem dos eventos é preservada: um evento `pendente` bloqueia os seguintes.
- Cada lote tem no máximo 50 eventos.
- As respostas usam `aceito`, `repetido`, `recusado` e `pendente`.
- Nesse ponto ficou com 17 testes verdes.

### 2.3 Guia das features novas: `motorista-service/docs/implementacao/PASSO-A-PASSO.md`
O código foi implementado e verificado numa cópia: cada passo compila sozinho e o final tem **66 testes verdes**. Os passos:

| Passo | Feature |
|---|---|
| 1 | Preparação: `BubbleUserId` no token, escopo do pacote (o motorista só altera registros que recebeu), `PackageGate`, `ApiErrors` |
| 2 | 8 tipos de evento novos: `entrega_confirmada`, `divergencia_registrada`, `recolhimento_feito`, `canhoto_entregue`, `rota_encerrada`, `foto_entrega_pedido`, `aviso_carteira_lido`, `checklist_onibus` |
| 3 | Adaptador real do Bubble (Data API: criar, alterar, buscar paginado e gravar em lote) e tradução de cada evento |
| 4 | `GET /v1/sync/pull`: turno do dia (fuso de São Paulo) já no formato das tabelas do SQLite; pacote de 48h |
| 5 | `POST /v1/gps/pontos`: lote idempotente, gravado no Bubble com `/bulk` |
| 6 | `POST /v1/auth/login`: CPF e senha do cadastro de parceiros, JWT de 48h, limite de 10 tentativas/min por IP |
| 7 | `POST /v1/arquivos`: fotos e áudio, idempotente por `arquivo_id` (disco local, **provisório**) |
| 8 | Postgres (Npgsql, sem ORM): ledger e pacotes, mais `db/schema.sql` |
| 9 | Composição: `Persistence:Mode` e `Integrations:Mode` (o padrão `InMemory` roda sem Bubble e sem banco) |
| 10 | Testes |

## 3. Estado atual do código (no momento deste commit)

**Você está no meio da digitação do guia. O projeto ainda não compila**: os 2 erros são de `ShiftSnapshot` e `IShiftDataSource`, que ainda estão vazios.

Arquivos ainda vazios (0 bytes):
- `Core/Pull/IShiftDataSource.cs`, `ShiftCalendar.cs` e `ShiftSnapshot.cs`
- `Api/Auth/LoginService.cs`
- `Api/Http/ApiErrors.cs`
- `Infrastructure/Bubble/BubbleOptions.cs`, `PayloadReader.cs` e `Shift/ShiftTableMaps.cs`

Arquivos em lugar diferente do guia. Eles compilam, mas quebram a regra do hexágono (regra de negócio no Core, IO nos adaptadores):

| Hoje | Lugar no guia |
|---|---|
| `Api/GPS/GpdBatch.cs`, `GpsResult.cs`, `GpsService.cs`, `IGpsSink.cs` | `Core/Gps/` (e o arquivo se chama `GpsBatch.cs`) |
| `Api/GPS/BubbleGpsSink.cs` | `Infrastructure/Bubble/` |
| `Api/GPS/GpsEndpoint.cs` | `Api/Gps/GpsEndpoints.cs` |
| `Api/Auth/AuthPorts.cs`, `CpfFormat.cs`, `LoginService.cs` | `Core/Auth/` |
| `Api/Auth/BubbleCredentialDirectory.cs` | `Infrastructure/Bubble/` |

Ainda faltam: os passos 5 a 10 (parte do 5 e do 6 já foi começada) e os testes novos.

## 4. Pendências e decisões em aberto

| # | Tema | O que falta |
|---|---|---|
| 1 | `GET /v1/extrato` | Definir o conteúdo: saldo de caixas por cliente, histórico do motorista, período |
| 2 | Formato da senha no Bubble | Confirmar se é SHA-256 hex sem sal (é o que o `Sha256PasswordVerifier` assume) |
| 3 | Login por CPF | Confirmar se o campo `Cpf` do cadastro de parceiros é o identificador |
| 4 | Armazenamento de fotos e áudio | Escolher S3, Azure Blob ou upload do Bubble e escrever o adaptador de `IFileStore` |
| 5 | Postgres | Só foi compilado. Falta testar contra um banco real (o Docker da máquina estava parado) |
| 6 | Duplicação em criações | `divergencia_registrada` e `checklist_onibus` fazem POST: se a resposta se perder, o reenvio duplica. Possível mitigação: buscar por `identificação unica` antes |
| 7 | Filtro de data da conta corrente | Hoje usa `Created Date` do dia. Confirmar se a conta corrente é criada no dia da rota |
| 8 | Multi-tenant | Guids de organização, operação e filial fixos na configuração; o Bubble não tem esse conceito |
| 9 | Itens não resolvidos no design | 10 ações de plugin e 1 `DeleteListOfThings` da página `motorista`; o papel do tipo `agenda` |
| 10 | Distribuição do APK | Play Store ou MDM |

## 5. Próximos passos sugeridos
1. Terminar a digitação do guia (passos 4 a 10), mover os arquivos para os lugares da seção 3 e chegar a `dotnet test` com 66 verdes.
2. Responder as pendências 2 e 3 (senha e CPF) e testar o login contra o `version-test` do Bubble.
3. Subir um Postgres local, rodar `db/schema.sql` e fazer um push de ponta a ponta com `Persistence:Mode=Postgres`.
4. Definir o extrato e o armazenamento de arquivos.
5. Fazer a página web do Bubble gravar pela API e, depois disso, começar o APK (React Native com expo-sqlite) sobre o contrato `/v1/sync/*`.

## 6. Como rodar
```powershell
cd motorista-service
dotnet user-secrets --project src/MotoristaService.Api set "Auth:SigningKey" "<chave com 32+ bytes>"
dotnet build
dotnet test
dotnet run --project src/MotoristaService.Api
```
- Segredos ficam só em user-secrets ou variáveis de ambiente: `Auth:SigningKey`, `Bubble:ApiToken`, `ConnectionStrings:Motorista`.
- O `nuget.config` local existe porque a máquina não tinha nenhuma fonte NuGet configurada.
- Por padrão a API escreve na versão `version-test` do Bubble (`Bubble:UseLiveVersion=false`).
