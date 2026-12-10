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
| Foco atual | Fechar regras de negócio do backend e validar o app Android com a API |
| APK | React Native com Expo e expo-sqlite; primeira integração implementada em `motorista-service-front/Motorista-APK-Front` |
| Login | CPF e senha da base do Bubble, só para a permissão `Logística básico` |
| Offline | No máximo 48h. Depois disso a API recusa (`409 pacote_expirado`) e o app mostra erro |
| Bancos | Só Bubble e SQLite. **Sem Postgres**: o passo 8 do guia foi descartado |
| Idempotência | Sem ledger persistente no servidor. Cada criação no Bubble leva `evento_id`, e a fila do APK (SQLite) só libera o evento após confirmação |
| Fotos e áudio | No Bubble, por enquanto |
| Extrato | Mesmas regras da página `motorista` |
| Forma de trabalho | O código é escrito direto no projeto; commit e push são feitos por você |

## 2. O que foi feito

### 2.1 Modelo de dados para o SQLite do APK (`motorista-service/docs/der/`)
- `schema-sqlite.sql`: 29 tabelas e 49 FKs, validado. Tem:
  - tabelas locais do app: `pacote_dados`, `sync_estado`, `evento_pendente`, `arquivo_pendente`, `ponto_gps`;
  - catálogos: `tipo_caixa` (11) e `checklist_item` (28);
  - cópias das tabelas do Bubble.
- `DER-motorista.mmd`: diagrama Mermaid (`erDiagram`), que pode ser importado no draw.io pelo menu Arranjar → Inserir → Mermaid.
- `DER-motorista.md`: o que a página grava no Bubble, o mapeamento entre os dois bancos, as decisões e as pendências.
- `apendice-campos.md`: campos de cada tipo do Bubble, conferidos no swagger e no design exportado.

### 2.2 App `motorista-service-front/Motorista-APK-Front` (React Native/Expo)
- O protótipo Vite foi migrado para React Native com Expo, preservando a proposta visual mobile.
- Implementados login, pull/push com fila SQLite, GPS em lotes e extrato, com armazenamento local criptografado por SQLCipher e chave no SecureStore.
- A validação de integração ficou limitada aos contratos atuais da API. B3, B7 e B9 ainda limitam os fluxos correspondentes; a sincronização é manual e o app precisa de development build/APK para validar SQLCipher.
- `npm run typecheck` e `npx expo export --platform android` concluíram com sucesso. `expo install --check` não pôde ser executado por bloqueio de permissões/rede no ambiente.

As escritas da página `motorista` no Bubble foram confirmadas pelo design exportado do editor:
- conta corrente: cria e altera;
- divergencia na chegada: cria;
- posição geografica: cria;
- fim de rota: `encerrado`;
- RECOLHIMENTOS: `recolhido`;
- controle de assinaturas (o "canhoto"): `entregue`;
- pedidos dos clientes: `url_entrega`;
- validade carteira: avisos 1 e 2.

### 2.3 Backend `motorista-service` (.NET 10, arquitetura hexagonal)
- `MotoristaService.Core` não faz IO. Tem os serviços e as portas.
- `MotoristaService.Infrastructure` tem os adaptadores para Bubble e memória.
- `MotoristaService.Api` usa minimal APIs com JWT HS256.

Primeira entrega, que você escreveu e eu corrigi (17 erros de compilação resolvidos): **`POST /v1/sync/push`**.
- Os eventos têm UUID gerado no aparelho e um ledger de idempotência (`recebido`, `aplicado` e `recusado`), hoje só em memória, como atalho.
- A ordem dos eventos é preservada: um evento `pendente` bloqueia os seguintes.
- Cada lote tem no máximo 50 eventos.
- As respostas usam `aceito`, `repetido`, `recusado` e `pendente`.
- Nesse ponto ficou com 17 testes verdes.
- **Clientes do retorno (B2):** o pull entrega `cliente_retorno` com todos os clientes da conta, como o popup da página: permissão `Cliente` e mesmo `Created By` do cadastro do motorista. No `version-test` são 3.831 para uma conta e 280 para a outra. A rota do dia saiu do pull e do SQLite: a página não a usa mais (o `PageLoaded` que a criava está desativado no test e no live).
- **Registro de retorno (B1):** o evento `retorno_registrado` cria a conta corrente `E` e faz as baixas do botão "Registrar": posição com placa, canhotos do dia e a última saída `S` em aberto. Recusa a mais de 2 km do cliente, se a loja já lançou (`L`) ou se o cadastro está sem função. Testado no `version-test` em 10/12/2026, com motorista sem escala e cliente sem movimento: criou o `E` e a posição, e o reenvio não duplicou. Baixa de `S` e de canhotos, ajudante e rota só passaram com Bubble simulado.

### 2.4 Guia das features novas: `motorista-service/docs/implementacao/PASSO-A-PASSO.md`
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

Compila sem avisos e tem **80 testes verdes**. As mudanças de B1 a B7 ainda não foram commitadas.

### 3.1 Rotas
"Testado no Bubble real" quer dizer no `version-test`, em 10/12/2026. O resto só passou nos testes automáticos, com um Bubble simulado.

| Rota | O que faz | Testado no Bubble real |
|---|---|---|
| `POST /v1/auth/login` | CPF e senha, JWT de 48h | Sim |
| `GET /v1/sync/pull` | Pacote do turno, assinado | Sim, com motorista sem escala |
| `POST /v1/sync/push` | 11 tipos de evento, até 50 por lote | Só `divergencia_registrada`, com reenvio após reinício (não duplicou) |
| `POST /v1/web/eventos` | Gravações da página, uma por clique, com a chave `X-Api-Key` | Não |
| `POST /v1/gps/pontos` | Até 500 pontos por lote | Sim, com reenvio após reinício (não duplicou) |
| `GET /v1/extrato` | Coletados em 16h e movimentos de 7 dias | Não |
| `POST /v1/arquivos` | Fotos e áudio, até 10 MB | Não: falta criar o tipo no Bubble |
| `GET /health` | Só diz que a API está no ar, não verifica o Bubble | — |

### 3.2 Como funciona (e onde o guia está errado)
- **Login:** `Cpf` é cifrado no Bubble. A busca é por `doc` = SHA-256(CPF com máscara + sufixo), e a senha usa o mesmo hash. O sufixo é segredo: `Bubble:HashSuffix`.
- **Criações:** divergência, checklist do ônibus, GPS e arquivos gravam `evento_id` e consultam por ele antes de criar. `identificação unica` não serve de chave: a página `logistica` a usa para ligar a divergência à conta corrente.
- **Pacote offline:** o servidor não guarda pacotes. O pull devolve `pacote` (conteúdo + HMAC, chave derivada de `Auth:SigningKey`), e push e GPS o enviam de volta. Trocar a `Auth:SigningKey` invalida os pacotes em uso.
- **Dia da operação:** vira às 16h, como na página. O pull traz a escala como motorista ou ajudante, desde a véspera, e as saídas dos clientes com canhoto, mesmo lançadas para outro motorista.
- **Entrega (`entrega_confirmada`):** é por cliente. Payload: `cliente_id`, `latitude`, `longitude`, `foto_url` (obrigatória se houver saída `S` em aberto), `conferido` (caixas contadas diferente) e `observacoes`. Confirma as saídas do dia, os canhotos e a foto dos pedidos. Se a contagem mudou, grava a divergência e ajusta a última saída.
- **Rota apagada:** uma escala que aponta para rota excluída não derruba mais o pull.
- **Extrato:** regras do grupo `extrato_motorista`. Não aplica o filtro `Created By`, que depende da sessão do navegador.
- **Canhoto (`canhoto_fotografado`):** payload `foto_url` e `controle_assinatura_id`, ou `nota` e `cnpj_emissor`. Grava a foto em `url da autenticação` e marca `assinado`. Nota não encontrada vira um `erro nota` e o evento volta aceito com o aviso `nota_nao_encontrada`.
- **Página web:** o API Connector do Bubble chama `/v1/web/eventos` com a chave `Web:ApiKey`, sem login nem pacote. A API confere no Bubble se o motorista está ativo e pode alterar o registro. Passo a passo em `motorista-service/docs/web/API-CONNECTOR.md`.
- **Fotos:** ficam onde a página já grava: entrega em `URL FOTO` (conta corrente) e `url_entrega` (pedido); canhoto em `url da autenticação`. A página envia a foto ao Bubble e manda só a URL para a API.
- **Arquivos (`/v1/arquivos`):** fica para a fase do APK. Hoje depende do tipo `arquivo_motorista`, que não será criado agora.
- **Testes automáticos:** rodam no ambiente `Testing`, que não carrega os user-secrets. Assim nunca chamam o Bubble real.

### 3.3 Alterações feitas no Bubble (só no `version-test`)
- `evento_id` (texto) em `divergencia na chegada`, `lista_de_check_list_bus`, `posição geografica` e `conta corrente`.
- `registrado_em` (data) em `posição geografica`.

## 4. Pendências

### 4.1 Backend: regras de negócio
Comparação entre os eventos da API e o que as páginas gravam hoje (design de 08/12/2026).

| # | Prioridade | Tema | O que falta |
|---|---|---|---|
| B1 | Alta | Retorno de caixa | A API grava como `admin_user_comprover_test`. Para as telas enxergarem o retorno, ela preenche `cnpj da empresa que lançou` com o CNPJ da conta, como pede a regra de privacidade. Conferido no "Extrato por período" da `logistica` em 10/12/2026. Buscas que filtram por `Created By` (22 de 174 na `logistica`) continuam sem mostrar. Falta também testar com escala, `S` em aberto e canhotos |
| B2 | Média | Clientes do retorno | Funciona no `version-test`: 3.831 clientes. O pull levou 22,7 s com 48 leituras seguidas; falta reduzir |
| B3 | Média | Entrega | Testada no `version-test` em 10/12/2026: saída, divergência, canhoto entregue, foto no pedido e reenvio sem duplicar. Falta o endereço `Check`. A regra `FOOD`, em que a página transfere a saída para o cliente `BATATAZS`, foi adiada |
| B4 | Média | Divergência | Gravada junto com a entrega, com `Reclamante` e `passo anterior`. A privacidade do tipo só mostra registros a quem os criou, então as telas não veem os criados pela API |
| B5 | — | Check-in e check-out no cliente | Descartado: nenhum botão da página abre esse popup. A confirmação do retorno lançado pela loja (`L`) também está fora: 7 registros, o último de setembro de 2024 |
| B6 | — | GPS | Feito: grava a placa da última escala. Só testado com Bubble simulado |
| B7 | Alta | Leitor de canhotos (`LEITOR MOTORISTA`) | Testado no `version-test` em 10/12/2026: foto no canhoto, nota não encontrada e reenvio sem duplicar. Faltam os e-mails de erro de nota. A privacidade de `erro nota` só mostra registros a quem os criou: ajustar antes de migrar o botão |
| B8 | Adiado | Ônibus | Fora do escopo por enquanto: checklist, início e fim de viagem, e dados de ônibus no pull |
| B9 | Baixa | Arquivos no APK | Adiado para a fase do APK, junto com a câmera (Expo): enviar a foto do aparelho e gravar nos mesmos campos da página |
| B10 | Média | Testes no Bubble real | Pull com escala, eventos que alteram registros, checklist, upload e extrato |
| B11 | Baixa | Página `motorista` | Identificar 10 ações de plugin, 1 `DeleteListOfThings` e o papel do tipo `agenda` |
| B12 | Baixa | Multi-tenant | Organização, operação e filial são fixas na configuração. Pode esperar enquanto houver uma só operação |

### 4.2 Infraestrutura e segurança

| # | Prioridade | Tema | O que falta |
|---|---|---|---|
| I1 | Alta | Deploy | Stack do Portainer na VM interna, com Cloudflare Tunnel próprio. Passo a passo em `motorista-service/deploy/PUBLICAR.md`. Um clone limpo compila e passa nos testes; a imagem Docker ainda não foi construída. Falta enviar o código ao GitHub, criar o túnel e subir a stack |
| I2 | Alta | Logs e auditoria | Logs estruturados, id por requisição, métricas e tratamento de erro não previsto |
| I3 | Alta | Limite de login | É por IP de conexão. Atrás de um proxy, todos dividiriam as mesmas 10 tentativas por minuto |
| I4 | Alta | Revogação | Motorista desativado continua com acesso por até 48h |
| I5 | Alta | CI | `.github/workflows/esteira-ci.yml` foi gerado, mas ainda não commitado. Precisa de dois ajustes: .NET `10.0.x` (está `8.0.x`) e o caminho `motorista-service/MotoristaService.slnx` nos comandos `dotnet` |
| I6 | — | CORS | Não é necessário: quem chama a API é o servidor do Bubble, pelo API Connector |
| I7 | Média | Health check | Verificar também o acesso ao Bubble |
| I8 | Média | Documentação da API | OpenAPI |
| I9 | Média | Rollback | Chave de ativação por fluxo e procedimento testado |
| I10 | Média | Live | Levar os campos da seção 3.3 e o tipo `arquivo_motorista` ao live antes de usar `Bubble:UseLiveVersion=true` |

### 4.3 Dependem da operação
- **Função dos motoristas:** no `version-test`, 214 dos 425 cadastros `Logística básico` estão sem `função`. Como na página, eles não conseguem registrar retorno.
- **Cadastros:** no export de 07/12/2026, 4 motoristas tinham documento repetido e 2 tinham senha sem hash. Eles não conseguem entrar até a correção.
- **Credencial exposta:** os workflows `login` e `login_nativo` do Bubble guardam um e-mail e uma senha como dado de exemplo. Trocar a senha, se ainda valer, e apagar o exemplo.
- **Distribuição do APK:** Play Store ou MDM.

### 4.4 Ajustes no README da plataforma
- O README põe um worker .NET lendo a fila offline (X-Boost). Essa fila fica no SQLite do celular, onde o servidor não alcança: quem monta os lotes é o APK.
- A integração inicial do APK já existe; permanecem pendentes as regras listadas em B1–B8, validação em aparelho físico, sincronização em segundo plano e distribuição. O README ainda precisa refletir essas decisões e limites.

## 5. Próximos passos
1. **Corrigir o CI (I5)**, para validar cada mudança daqui em diante.
2. **Testar o retorno (B1)** com escala, `S` em aberto e canhotos. Entrega e foto do canhoto já foram testadas.
3. **Ligar a página web à API:** a rota está pronta; falta publicar a API em HTTPS (I1) e configurar o API Connector. Fechar também os testes reais (B10). Precisa de uma escala de teste no `version-test`, com rota, veículo e conta corrente.
4. **Completar as demais regras:** e-mails e privacidade de B4 e B7.
5. **Preparar para produção:** I2, I3, I4 e I7.
6. **Publicar em ambiente de teste (I1):** VM interna com Cloudflare Tunnel. Vem antes do passo 3.
7. **Migrar um fluxo da página web para a API**, com rollback (I9). É o que o README exige para a primeira entrega (seção 23).
8. **Validar o app em aparelho/emulador com a API**, gerar development build com SQLCipher e concluir os contratos B1–B8 antes de ampliar os fluxos.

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
| `Web:ApiKey` | Chave da página no API Connector, com pelo menos 32 caracteres (segredo). Sem ela, `/v1/web/eventos` recusa tudo |

- Segredos ficam só em user-secrets ou variáveis de ambiente, nunca no `appsettings.json`.
- O `nuget.config` local existe porque a máquina não tinha nenhuma fonte NuGet configurada.
- Por padrão a API usa o `version-test` do Bubble (`Bubble:UseLiveVersion=false`).
