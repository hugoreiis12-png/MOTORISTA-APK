# MOTORISTA APK — progresso até 10/12/2026

Documento de continuidade: o que já foi decidido e feito, o estado atual do código e por onde seguir.

**Resumo:** a base técnica do backend funciona e foi parcialmente validada no Bubble de test. O backend **não está fechado**: faltam regras de negócio que as páginas executam hoje (seção 4.1) e quase toda a infraestrutura de produção (seção 4.2).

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
| Login | CPF e senha da base do Bubble, só para a permissão `Logística básico` |
| Offline | No máximo 48h. Depois disso a API recusa (`409 pacote_expirado`) e o app mostra erro |
| Bancos | Só Bubble e SQLite. **Sem Postgres**: o passo 8 do guia foi descartado |
| Idempotência | Sem ledger persistente no servidor. Cada criação no Bubble leva `evento_id`, e a fila do APK (SQLite) só libera o evento após confirmação |
| Fotos e áudio | No Bubble, por enquanto |
| Extrato | Mesmas regras da página `motorista` |
| Forma de trabalho | O código é escrito direto no projeto; commit e push são feitos por você |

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
- `MotoristaService.Infrastructure` tem os adaptadores para Bubble e memória.
- `MotoristaService.Api` usa minimal APIs com JWT HS256.

Primeira entrega, que você escreveu e eu corrigi (17 erros de compilação resolvidos): **`POST /v1/sync/push`**.
- Os eventos têm UUID gerado no aparelho e um ledger de idempotência (`recebido`, `aplicado` e `recusado`), hoje só em memória, como atalho.
- A ordem dos eventos é preservada: um evento `pendente` bloqueia os seguintes.
- Cada lote tem no máximo 50 eventos.
- As respostas usam `aceito`, `repetido`, `recusado` e `pendente`.
- Nesse ponto ficou com 17 testes verdes.

### 2.3 Guia das features novas: `motorista-service/docs/implementacao/PASSO-A-PASSO.md`
**Histórico: não seguir mais como referência.** O código do projeto já diverge do guia (seção 3). Os passos eram:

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

Compila sem avisos e tem **41 testes verdes**. Commit `92589ce`, na branch `feature/api-motorista`, já enviada ao GitHub.

### 3.1 Rotas
"Testado no Bubble real" quer dizer no `version-test`, em 10/12/2026. O resto só passou nos testes automáticos, com um Bubble simulado.

| Rota | O que faz | Testado no Bubble real |
|---|---|---|
| `POST /v1/auth/login` | CPF e senha, JWT de 48h | Sim |
| `GET /v1/sync/pull` | Pacote do turno, assinado | Sim, com motorista sem escala |
| `POST /v1/sync/push` | 9 tipos de evento, até 50 por lote | Só `divergencia_registrada`, com reenvio após reinício (não duplicou) |
| `POST /v1/gps/pontos` | Até 500 pontos por lote | Sim, com reenvio após reinício (não duplicou) |
| `GET /v1/extrato` | Coletados em 16h e movimentos de 7 dias | Não |
| `POST /v1/arquivos` | Fotos e áudio, até 10 MB | Não: falta criar o tipo no Bubble |
| `GET /health` | Só diz que a API está no ar, não verifica o Bubble | — |

### 3.2 Como funciona (e onde o guia está errado)
- **Login:** `Cpf` é cifrado no Bubble. A busca é por `doc` = SHA-256(CPF com máscara + sufixo), e a senha usa o mesmo hash. O sufixo é segredo: `Bubble:HashSuffix`.
- **Criações:** divergência, checklist do ônibus, GPS e arquivos gravam `evento_id` e consultam por ele antes de criar. `identificação unica` não serve de chave: a página `logistica` a usa para ligar a divergência à conta corrente.
- **Pacote offline:** o servidor não guarda pacotes. O pull devolve `pacote` (conteúdo + HMAC, chave derivada de `Auth:SigningKey`), e push e GPS o enviam de volta. Trocar a `Auth:SigningKey` invalida os pacotes em uso.
- **Conta corrente no pull:** a janela começa às 16h da véspera, como na página.
- **Rota apagada:** uma escala que aponta para rota excluída não derruba mais o pull.
- **Extrato:** regras do grupo `extrato_motorista`. Não aplica o filtro `Created By`, que depende da sessão do navegador.
- **Arquivos:** um registro `arquivo_motorista` por arquivo. A URL é pública para quem tiver o link.
- **Testes automáticos:** rodam no ambiente `Testing`, que não carrega os user-secrets. Assim nunca chamam o Bubble real.

### 3.3 Alterações feitas no Bubble (só no `version-test`)
- `evento_id` (texto) em `divergencia na chegada`, `lista_de_check_list_bus` e `posição geografica`.
- `registrado_em` (data) em `posição geografica`.

## 4. Pendências

### 4.1 Backend: regras de negócio
Comparação entre os eventos da API e o que as páginas gravam hoje (design de 08/12/2026).

| # | Prioridade | Tema | O que falta |
|---|---|---|---|
| B1 | Alta | Retorno de caixa | A página **cria** uma conta corrente `E` (cliente, rota, caixas, motivo da não coleta, ajudante etc.). A API só altera uma existente, então não registra coleta nova |
| B2 | Alta | Rota do dia | É criada pelo workflow `rota_do_dia_do_motorista`, disparado ao abrir a página. Só com o APK, pode não existir na hora do pull |
| B3 | Alta | Entrega | Faltam a marca `Alteração`, a confirmação da loja e o endereço (`Check`) |
| B4 | Média | Divergência | Faltam `Reclamante` e `passo anterior` |
| B5 | Média | Check-in e check-out no cliente | Não existem na API (posição com cliente e tipo `C`/`S`) |
| B6 | Média | GPS | Não grava a placa |
| B7 | Média | Leitor de canhotos (`LEITOR MOTORISTA`) | Mapear e implementar coleta, fotos, erro de nota e e-mails |
| B8 | Média | Ônibus | Marcar o checklist como feito, início e fim de viagem, e dados de ônibus no pull |
| B9 | Média | Arquivos | Criar no `version-test` o tipo `arquivo_motorista`: `evento_id` (texto), `arquivo` (file) e `motorista` (cadastro de parceiros e usuários), exposto na Data API. Sem ele o upload responde 503 |
| B10 | Média | Testes no Bubble real | Pull com escala, eventos que alteram registros, checklist, upload e extrato |
| B11 | Baixa | Página `motorista` | Identificar 10 ações de plugin, 1 `DeleteListOfThings` e o papel do tipo `agenda` |
| B12 | Baixa | Multi-tenant | Organização, operação e filial são fixas na configuração. Pode esperar enquanto houver uma só operação |

### 4.2 Infraestrutura e segurança

| # | Prioridade | Tema | O que falta |
|---|---|---|---|
| I1 | Alta | Deploy | Dockerfile, HTTPS, segredos no servidor e ambiente de teste publicado. Hoje a API só roda no Mac |
| I2 | Alta | Logs e auditoria | Logs estruturados, id por requisição, métricas e tratamento de erro não previsto |
| I3 | Alta | Limite de login | É por IP de conexão. Atrás de um proxy, todos dividiriam as mesmas 10 tentativas por minuto |
| I4 | Alta | Revogação | Motorista desativado continua com acesso por até 48h |
| I5 | Alta | CI | `.github/workflows/esteira-ci.yml` foi gerado, mas ainda não commitado. Precisa de dois ajustes: .NET `10.0.x` (está `8.0.x`) e o caminho `motorista-service/MotoristaService.slnx` nos comandos `dotnet` |
| I6 | Média | CORS | Liberar o domínio do Bubble para a página web chamar a API |
| I7 | Média | Health check | Verificar também o acesso ao Bubble |
| I8 | Média | Documentação da API | OpenAPI |
| I9 | Média | Rollback | Chave de ativação por fluxo e procedimento testado |
| I10 | Média | Live | Levar os campos da seção 3.3 e o tipo `arquivo_motorista` ao live antes de usar `Bubble:UseLiveVersion=true` |

### 4.3 Dependem da operação
- **Cadastros:** no export de 07/12/2026, 4 motoristas tinham documento repetido e 2 tinham senha sem hash. Eles não conseguem entrar até a correção.
- **Credencial exposta:** os workflows `login` e `login_nativo` do Bubble guardam um e-mail e uma senha como dado de exemplo. Trocar a senha, se ainda valer, e apagar o exemplo.
- **Distribuição do APK:** Play Store ou MDM.

### 4.4 Ajustes no README da plataforma
- O README põe um worker .NET lendo a fila offline (X-Boost). Essa fila fica no SQLite do celular, onde o servidor não alcança: quem monta os lotes é o APK.
- Login, limite offline, tecnologia do APK e armazenamento de arquivos já foram decididos e ainda constam como pendentes.

## 5. Próximos passos
1. **Corrigir o CI (I5)**, para validar cada mudança daqui em diante.
2. **Completar as regras principais:** B1, B2 e B3.
3. **Fechar arquivos e testes reais:** B9 e B10. Precisa de uma escala de teste no `version-test`, com rota, veículo e conta corrente.
4. **Completar as demais regras:** B4 a B8.
5. **Preparar para produção:** I2, I3, I4, I6 e I7.
6. **Publicar em ambiente de teste (I1).** A VPS que já roda o serviço de exportação é uma opção.
7. **Migrar um fluxo da página web para a API**, com rollback (I9). É o que o README exige para a primeira entrega (seção 23).
8. **Começar o APK** em React Native com expo-sqlite, seguindo as regras da fila em `docs/der/DER-motorista.md`.

## 6. Como rodar
Testes, a partir da raiz do repositório:
```zsh
dotnet test motorista-service/MotoristaService.slnx
```

API local, em `http://localhost:5199`:
```zsh
cd motorista-service/src/MotoristaService.Api
dotnet user-secrets set "Auth:SigningKey" "$(openssl rand -base64 48)"
dotnet run --launch-profile http
```

Esse comando gera uma chave nova: rode só na primeira vez. Sem mais nada, a API usa dados em memória e todo login falha.

Para usar o Bubble, configure também em user-secrets:

| Chave | Valor |
|---|---|
| `Integrations:Mode` | `Bubble` |
| `Bubble:AppUrl` | `https://comprover.bubbleapps.io` |
| `Bubble:ApiToken` | Token da Data API (segredo) |
| `Bubble:HashSuffix` | Sufixo fixo do workflow `logar_encriptografado` (segredo) |

- Segredos ficam só em user-secrets ou variáveis de ambiente, nunca no `appsettings.json`.
- O `nuget.config` local existe porque a máquina não tinha nenhuma fonte NuGet configurada.
- Por padrão a API usa o `version-test` do Bubble (`Bubble:UseLiveVersion=false`).
