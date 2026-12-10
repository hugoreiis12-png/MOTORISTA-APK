# MOTORISTA APK — progresso até 09/12/2026

Documento de continuidade: o que já foi decidido e feito, o estado atual do código e por onde seguir.

## 1. O projeto

Sistema de rotas e caixas dos motoristas da Comprover. Hoje ele é a página `motorista` do Bubble (e `motorista_onibus` para os ônibus). O objetivo é um **micro-serviço .NET** que atenda a página web e um **APK offline**.

### Fontes de requisito
- `motorista-service/README_Motorista_Platform_atualizado.md`: "Motorista Platform". API única em .NET/C#, Bubble como banco oficial, APK com SQLite, sem PostgreSQL (seção 25).
- Doc "Arquitetura — Micro-serviço Motorista + App offline" (Claude Docs, rev 17, de 07/12/2026): pacote de dados offline, fila de eventos com UUID, `/v1/sync/pull` e `/v1/sync/push`.

### Decisões tomadas
| Tema | Decisão |
|---|---|
| Backend | Um micro-serviço .NET para a página web do Bubble e para o APK |
| Foco atual | 100% no backend |
| APK | React Native com expo-sqlite, integrado depois |
| Login | SSO reaproveitando a base de usuários do Bubble |
| Offline | No máximo 48h. Depois disso a API recusa (`409 pacote_expirado`) e o app mostra erro |
| Bancos | Só Bubble e SQLite. **Sem Postgres**: o passo 8 do guia foi descartado |
| Idempotência | Sem ledger persistente no servidor. Cada criação no Bubble leva `evento_id`, e a fila do APK (SQLite) só libera o evento após confirmação |
| Fotos e áudio | No Bubble, por enquanto |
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

## 3. Estado atual do código

Compila sem avisos e tem **41 testes verdes**. Passos 1 a 6 do guia aplicados, com login, pull, push, GPS, arquivos e extrato ligados no `Program.cs`.

Diferenças em relação ao guia (o guia está errado nestes pontos):
- **Login:** `Cpf` é cifrado no Bubble. A busca é por `doc` = SHA-256(CPF com máscara + sufixo), e a senha usa o mesmo hash. O sufixo é segredo: `Bubble:HashSuffix`. Só entra quem tem a permissão `Logística básico`.
- **Criações:** divergência, checklist do ônibus e GPS gravam `evento_id` e consultam por ele antes de criar. `identificação unica` não serve de chave: guarda o id da conta corrente e a página `logistica` filtra por ela.
- **Conta corrente no pull:** a janela começa às 16h da véspera, como na página.
- **Pacote offline:** o servidor não guarda pacotes. O pull devolve `pacote` (conteúdo + HMAC, chave derivada de `Auth:SigningKey`), e push e GPS enviam `pacote` no lugar de `pacote_id`. Trocar a `Auth:SigningKey` invalida os pacotes em uso.
- **Campos criados no `version-test` (09/12/2026):** `evento_id` em `divergencia na chegada`, `lista_de_check_list_bus` e `posição geografica`; `registrado_em` em `posição geografica`. **Ainda não estão no live.**
- **Extrato (`GET /v1/extrato`):** mesmas regras do grupo `extrato_motorista` da página: caixas coletadas nas últimas 16h e movimentos dos últimos 7 dias. Não aplica o filtro `Created By`, que depende da sessão do navegador.
- **Arquivos (`POST /v1/arquivos`):** vão para o Bubble, um registro `arquivo_motorista` por arquivo. O adaptador em disco do passo 7 não foi usado.
- **Não aplicados:** passo 8 (Postgres, descartado) e os testes do passo 10.

## 4. Pendências e decisões em aberto

| # | Tema | O que falta |
|---|---|---|
| 1 | Deploy dos campos novos | Levar `evento_id` e `registrado_em` ao live antes de usar `Bubble:UseLiveVersion=true` |
| 2 | Testes reais restantes | Validados no `version-test` em 10/12/2026: login, pull sem escala, divergência e GPS com reenvio após reinício da API (não duplicou). Faltam um pull com escala, os eventos que alteram registros (entrega, retorno, canhoto etc.) e o checklist do ônibus |
| 3 | Cadastros do login | 4 motoristas com documento repetido e 2 com senha fora do formato de hash não conseguem entrar |
| 4 | Tipo `arquivo_motorista` no Bubble | Criar com `evento_id` (texto), `arquivo` (file) e `motorista` (cadastro de parceiros e usuários), exposto na Data API. Sem ele, o upload responde 503 no modo Bubble |
| 5 | Multi-tenant | Guids de organização, operação e filial fixos na configuração |
| 6 | Design da página `motorista` | 10 ações de plugin, 1 `DeleteListOfThings` e o papel do tipo `agenda` |
| 7 | Distribuição do APK | Play Store ou MDM |

## 5. Próximos passos sugeridos
1. Testar um pull com escala, os eventos que alteram registros e o checklist contra o `version-test`.
2. Criar o tipo `arquivo_motorista` e testar o upload e o extrato.
3. Fazer a página web gravar pela API e, depois, começar o APK.

## 6. Como rodar
```powershell
cd motorista-service
dotnet user-secrets --project src/MotoristaService.Api set "Auth:SigningKey" "<chave com 32+ bytes>"
dotnet build
dotnet test
dotnet run --project src/MotoristaService.Api
```
- Segredos ficam só em user-secrets ou variáveis de ambiente: `Auth:SigningKey`, `Bubble:ApiToken`, `Bubble:HashSuffix`.
- O `nuget.config` local existe porque a máquina não tinha nenhuma fonte NuGet configurada.
- Por padrão a API escreve na versão `version-test` do Bubble (`Bubble:UseLiveVersion=false`).
