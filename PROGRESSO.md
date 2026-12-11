# MOTORISTA APK — progresso até 11/12/2026

Documento de continuidade: o que já foi decidido e feito, o estado atual e por onde seguir.

**Resumo:** a API está no ar no ambiente de teste (`version-test` do Bubble), atrás de um túnel da Cloudflare, e já é chamada pelo Bubble pelo API Connector. Entrega e foto do canhoto foram testadas no Bubble real. A próxima etapa é **migrar os botões da página `motorista`**, um por vez, começando pelo retorno de caixa. Depois vem a virada para o live e, em seguida, o APK.

### Atualização 11/12/2026
- **Build:** a árvore de trabalho voltou a ser igual ao `HEAD` em `PayloadReader.cs` (o método `HttpsUrl` tinha sido removido, mas ainda era usado em `DeliveryRequest.cs` e `ReceiptRequest.cs`) e em `AuthRegistration.cs` (a edição não commitada removia o esquema `X-Api-Key` da rota web e a checagem de tamanho mínimo das chaves). Compila e os 80 testes passam.
- **Rota web no `version-test`** (API local em modo `Bubble`, pelo contrato de `docs/web/API-CONNECTOR.md`): sem chave ou com chave errada, 401; `clique_id` curto, 400 `clique_sem_id`; motorista inexistente, 200 `recusado` / `motorista_nao_autorizado`; cliente fora do pacote, 200 `recusado` / `fora_do_pacote`. Nenhum desses casos grava nada.
- **Ainda não testado:** o caminho `aceito` e `repetido` (idempotência). Exige um cliente com saída `S` do dia para o motorista de teste, e a gravação altera a saída existente.
- **Responsável (B1 e M6):** a API já grava os campos explícitos `quem lançou` (retorno), `quem coletou` (canhoto), `Reclamante` (divergência) e `motorista` (posição, conta corrente, escala). A decisão é que buscas da logística e regras de privacidade passem a usar esses campos, e não `Created By`. A mudança é no Bubble e ainda não foi feita.

### Atualização 11/12/2026 (noite): M1 montado no Bubble, teste real pendente
Trabalho feito no editor do Bubble, app `comprover`, **só no `version-test`** (nunca "Implantar"/Deploy, nunca a base live). Nada foi enviado à API ainda pelo botão migrado.

**Plugin "Motorista API" (API Connector), chamada `enviar_evento`**
- POST `https://motorista-apk.comproveplat.com/v1/web/eventos`, cabeçalho `X-Api-Key` (a chave fica só no plugin; não está neste repositório).
- Corpo JSON salvo e conferido depois de dois recarregamentos: `clique_id`, `motorista_id`, `tipo`, `ocorrido_em`, `payload` (parâmetros dinâmicos, "Private" desmarcado nos cinco).
- Retornos declarados: `status`, `motivo`, `mensagem` (texto).
- **Inicializada** com valores de teste (`clique_id` fixo, `motorista_id` `1x2`, `tipo` inválido `inicializacao_teste`, `payload` `{}`). A API respondeu 200 `recusado` / `tipo_desconhecido`, sem gravar. Esses valores continuam no plugin e são inofensivos: os valores do passo os sobrescrevem. Uma chamada de inicialização feita com o corpo quebrado pode ou não ter chegado à API (não dá para saber pelo Bubble).
- Aprendizado: uma chamada de plugin só aparece como ação no workflow depois de inicializada com sucesso (HTTP 2xx). O texto "ocorreu em", "carga útil" e "o que eles" nas telas do editor é tradução automática do Chrome para `ocorrido_em` e `payload`; os parâmetros estão corretos.

**Botão migrado (M1)**
- Botão `Button Registrar Retorno2.2` (`bTbad1`, texto "Registrador"/"Registrar") no popup `Popup Retorno motorista ceasa` (`bTbaH1`).
- Workflow original "This element is clicked" **desativado, não apagado**. Cópia ativa: **"Registrar via API (cópia)"** (id do item `bXqjA0`; URL `…tab=Workflow&type=page&version=test&wf_item=bXqjA0`).
- Na cópia: Passo 1 "Mostrar espera" e Passo 2 **"Motorista API - enviar_evento"** (`wf_item=bXqmK0`), seguidos ainda pelos **8 passos antigos de gravação** (posição geográfica, lista de controle de assinaturas, conta corrente motorista e ajudante, alterações em conta atual, etc.). **Eles ainda não foram removidos**: o clique grava pela API e pelo caminho antigo ao mesmo tempo, só no `version-test`. A remoção está planejada para depois da validação.
- Campos do passo 2 (todos conferidos na tela):
  - `clique_id`: `"` + data/hora atual em ISO estendido simplificado + `"` (ex.: `2026-12-11T20:28:06.305Z`).
  - `motorista_id`: `"` + ID exclusivo do `cpf` do cabeçalho2 do `Grupo2` + `"` (mesma expressão do original; o `Grupo2` foi escolhido por ter os estados `cpf` e `Estado de`).
  - `tipo`: `"retorno_registrado"`.
  - `ocorrido_em`: `"` + data/hora atual ISO + `"`.
  - `payload`: `{"cliente_id":"<ID único do valor da SearchBox nome saida cliente1.3>","caixas":{"bandeja":<Input Quantidade de bandeja1.2>,"maloqueira":<Quantidade de Maloqueira1.2>,"caixotao":<Input Quantidade de caixotão1.2>,"isopor":<Input Quantidade de outros1.2>},"motivo_nao_coleta":"","latitude":<coordenada do gpstraker, split por "," item 1>,"longitude":<… item 2>}` (números sem aspas). "Caixa pq" na tela é `maloqueira` no payload. Existem elementos homônimos no popup de Teresópolis (`bUkRg`); foram escolhidos os do popup Ceasa (`bTbaZ1` bandeja, `bTbac1` maloqueira, `bTbaT1` caixotão, `bTbaW1` outros). Só bandeja e maloqueira foram confirmados por id no export; caixotão e isopor ainda precisam ser conferidos.
- **Desvio do contrato:** o contrato (`docs/web/API-CONNECTOR.md`) pede `clique_id` com 20 caracteres aleatórios em estado personalizado. O Bubble não tem aleatório nativo; por decisão do usuário foi usada só a data/hora com milissegundos. Como o evento na API é identificado por `web:{motorista}:{clique_id}`, basta ser único por clique.
- **Risco conhecido:** campo de quantidade vazio gera JSON inválido (`"bandeja":,`) e a API responde 400. Se aparecer no teste, usar valor padrão 0 (M5 já prevê inputs com valor inicial 0).

**Correção do botão "Registrar Retorno de Caixa" (`bTkIa`)**
- Ele ficou solto na raiz da página, largura total, depois de uma seleção por clique no canvas. No live ele fica dentro do `Grupo XZ`, logo após `Ícone atalho Registrar Retorno`. Foi arrastado de volta para essa posição pela árvore de elementos. As propriedades do botão eram idênticas às do live; só a posição na hierarquia diferia. No preview ele passou de 1690 px para 450 px de largura. A altura medida no preview é 108 px; **falta o usuário confirmar se é igual à do live**.

**Teste real do M1 (pendente)**
- Preview logado como `Hugo Teste` no `version-test` (`/version-test/motorista?cpf=…&estado=Rio de Janeiro`). Valores combinados: código `CL000500`, cliente `SUPER PAX - GUADALUPE` (`_id 1683231804045x727989008936468500`), Caixotão 1, Caixa pq 1, Isopor 1, Bandeja 1, sem "Não foi possível coletar".
- **Bloqueio:** a página recusa o clique por regra existente de distância ("A distância entre você e o cliente é maior que o permitido!"): motorista em Teresópolis, cliente em Guadalupe (~88 km). Solução: simular a localização no Chrome (DevTools → Sensors → Location → latitude `-22.8410941`, longitude `-43.3688786`), recarregar a página e refazer o preenchimento. A latitude/longitude gravada será a simulada (só teste).
- Registros de teste a limpar depois (o `cleanup-ledger.txt` da sessão ficou fora do repositório, em área temporária): escala `1796998246961x170474503028104300` e saída `S` aberta `1796998623802x180684675455080600`, criadas na base de teste para o cliente CL000500. O teste deve gerar também registros novos (conta corrente `E`, posição geográfica, etc.), que também devem ser apagados.
- Depois de validar: conferir a resposta (`status`, `motivo`), tratar as respostas conforme `API-CONNECTOR.md` seção 4 (ainda não implementado no workflow), remover os 8 passos antigos da cópia mantendo as ações de interface (Mostrar espera, estados, Hide, reset de inputs), desativar o evento "Do when condition is true" (`condição para action`) e só então passar ao M2.

**Para retomar em outro ambiente**
1. Abrir o editor: `https://scheduled.bubble.io/page?id=comprover&name=motorista&tab=Workflow&type=page&version=test&wf_item=bXqjA0` (Design: `…tab=Design&type=page&version=test`, com `&elements=<id>` para selecionar um elemento).
2. Viewport do editor usado: ~1568×653. Na caixa "Adicionar" dos campos dinâmicos, o botão aparece à esquerda da linha com o cursor; clicar nele e depois na caixa de busca do menu (a busca usa nomes internos em inglês, ex.: `Current date`). Para digitar texto estático depois de um chip: Escape, clicar no fim do campo, `ctrl+End`, digitar. `setValue` por JavaScript no CodeMirror do plugin **não** persiste no Bubble; digitação de teclado persiste.
3. Os scripts auxiliares do bridge (`find-by-name.mjs`, `flow-paths.mjs`, etc.) estavam em uma pasta temporária da sessão e **não** estão neste repositório. O token do bridge e a chave da API não são guardados aqui.
4. Fora do Bubble: a stack `motorista` no Portainer continua apontando para o `version-test`. É possível testar sem a VM rodando a API local (`dotnet run` com user-secrets) e, para a página, um túnel temporário; ver conversa de 11/12 e a seção 4.5.

**Pendências de segurança que continuam abertas**
- Rotacionar `WEB_API_KEY` (apareceu no chat). O valor fixo de teste "BATATAZS" no workflow `bTLLC0` da `motorista` deve ser removido antes de produção. Uma listagem de campos de plugins feita durante a sessão exibiu na saída da ferramenta um client secret do Google sem relação com o projeto: recomenda-se rotacioná-lo.

**Estado do repositório**
- Branch `feature/deploy-portainer`. Alterações commitadas junto com este texto: `smoke-test.ps1` (mostra a resposta da API quando a checagem da chave falha e lê o corpo do erro). Um comentário solto em `BubbleDataApiClient.cs` ficou fora do commit.
- `motorista-service-front/` tem `.git` próprios aninhados (um em `motorista-service-front/` e outro em `Motorista-APK-Front/`); por isso a pasta continua fora deste commit. Decidir antes: remover os `.git` aninhados ou tratá-la como submódulo.

## 1. O projeto

Sistema de rotas e caixas dos motoristas da Comprover. Hoje ele é a página `motorista` do Bubble (e `motorista_onibus` para os ônibus). O objetivo é um **micro-serviço .NET** que atenda a página web e um **APK offline**, com o mesmo fluxo de backend.

### Fontes de requisito
- `motorista-service/README_Motorista_Platform_atualizado.md`: "Motorista Platform". API única em .NET/C#, Bubble como banco oficial, APK com SQLite, sem PostgreSQL (seção 25).
- Doc "Arquitetura — Micro-serviço Motorista + App offline" (Claude Docs, rev 17, de 07/12/2026): pacote de dados offline, fila de eventos com UUID, `/v1/sync/pull` e `/v1/sync/push`.

### Decisões tomadas
| Tema | Decisão |
|---|---|
| Backend | Um micro-serviço .NET para a página web do Bubble e para o APK, com o mesmo fluxo |
| Escopo | Página `motorista` e APK. A página `logistica` fica fora do backend por enquanto |
| Fase atual | Página web. O APK e a câmera (Expo) vêm depois |
| Página web | Chama a API pelo API Connector do Bubble, com chave secreta no cabeçalho `X-Api-Key`. Sem login próprio e sem pacote offline |
| APK | React Native com Expo e expo-sqlite, em `motorista-service-front/Motorista-APK-Front` |
| Login do APK | CPF e senha da base do Bubble, só para a permissão `Logística básico` |
| Offline | No máximo 48h. Depois disso a API recusa (`409 pacote_expirado`) |
| Bancos | Só Bubble e SQLite. **Sem Postgres** |
| ORM | **Sem Entity Framework**: o Bubble só oferece a Data API (HTTP) e o SQLite fica no celular. Um ORM no APK (Drizzle) pode ser avaliado na fase do APK |
| Idempotência | Sem ledger persistente no servidor. Cada criação no Bubble leva `evento_id`, e a página e o APK reenviam com o mesmo identificador |
| Fotos | Ficam onde a página já grava: entrega em `URL FOTO` (conta corrente) e `url_entrega` (pedido); canhoto em `url da autenticação`. Sem tipo novo `arquivo_motorista` |
| Publicação | VM interna (Debian), stack no Portainer, túnel próprio do `cloudflared` |
| Adiados | Fluxos de ônibus (B8) e regra `FOOD` → `BATATAZS` da entrega |
| Forma de trabalho | O código é escrito direto no projeto; commit e push são feitos por você |

## 2. O que foi feito

### 2.1 Modelo de dados para o SQLite do APK (`motorista-service/docs/der/`)
- `schema-sqlite.sql`: 29 tabelas e 49 FKs, validado. Tabelas locais do app (`pacote_dados`, `sync_estado`, `evento_pendente`, `arquivo_pendente`, `ponto_gps`), catálogos (`tipo_caixa` e `checklist_item`) e cópias das tabelas do Bubble.
- `DER-motorista.mmd`: diagrama Mermaid, importável no draw.io (Arranjar → Inserir → Mermaid).
- `DER-motorista.md` e `apendice-campos.md`: o que a página grava no Bubble, o mapeamento entre os bancos e os campos de cada tipo.

### 2.2 App `motorista-service-front/Motorista-APK-Front` (React Native/Expo)
- Login, pull/push com fila SQLite, GPS em lotes e extrato, com SQLCipher e chave no SecureStore.
- Entregas listadas por cliente. Entregas com caixas ficam desativadas até a câmera existir.
- `npm run typecheck` e `npx expo export --platform android` passaram. Falta validar em aparelho, com development build.
- **Ainda não está no Git** (pasta fora do commit).

### 2.3 Backend `motorista-service` (.NET 10, arquitetura hexagonal)
- `Core` sem IO, com serviços e portas. `Infrastructure` com adaptadores para Bubble e memória. `Api` com minimal APIs, JWT HS256 para o APK e chave para a página.
- **Retorno de caixa (B1):** cria a conta corrente `E` com o CNPJ da empresa (para a privacidade do Bubble mostrar o registro), a posição com placa, marca os canhotos do dia e confirma a última saída `S`. Recusa a mais de 2 km do cliente, com lançamento pendente da loja (`L`) ou com cadastro sem função.
- **Entrega (B3):** por cliente. Confirma as saídas do dia, grava a foto, marca os canhotos, coloca a foto nos pedidos e, se a contagem mudou, cria a divergência e ajusta a saída.
- **Foto do canhoto (B7):** pelo item da lista ou por nota + CNPJ do emissor. Nota não encontrada vira `erro nota`, com o aviso `nota_nao_encontrada`.
- **Pull:** escala como motorista ou ajudante desde a véspera, clientes do retorno da mesma conta e saídas dos clientes com canhoto.
- **GPS:** grava a placa da última escala.
- **Página web:** rota `POST /v1/web/eventos`. A API confere no Bubble se o motorista existe, está ativo e pode alterar o registro citado. Responde sempre 200 com `status`, `motivo` e `mensagem` pronta em pt-BR. Clique duplo e reenvio não duplicam.
- Dependência vulnerável (`Microsoft.Bcl.Cryptography`) fixada na versão corrigida.

### 2.4 Testes no Bubble real (`version-test`, 10/12/2026)
| Fluxo | Resultado |
|---|---|
| Retorno (B1) | `E` com CNPJ e posição criados, reenvio sem duplicar. Apareceu no "Extrato por período" da `logistica`. Registro apagado depois |
| Entrega (B3) | Sem foto: recusada. Com foto e contagem diferente: saída confirmada e ajustada, divergência criada, canhoto entregue, foto no pedido. Reenvio sem duplicar |
| Foto do canhoto (B7) | Canhoto assinado com foto, posição e quem coletou. Nota inexistente gerou `erro nota`. Reenvios sem duplicar |
| Pull | Funcionou para motorista com escala, em cerca de 24 s |

Cada gravação leva de 3 a 5 segundos. Os 8 registros do teste de entrega e canhoto foram apagados.

### 2.5 Publicação (I1)
- `motorista-service/Dockerfile`, `deploy/docker-compose.yml`, `deploy/env.exemplo` e `deploy/PUBLICAR.md`.
- Stack `motorista` no Portainer (método Repository, branch `feature/deploy-portainer`), com dois containers: `api` (com health check) e `cloudflared`.
- Túnel `motorista-apk`, endereço **`https://motorista-apk.comproveplat.com`**, rota para `http://api:8080`.
- Publicados só `/health` e `/v1/web/eventos`. As rotas do APK respondem 404 pela internet.
- Conferido pela internet: health 200, sem chave 401, rotas do APK 404, e chave + acesso ao Bubble funcionando.
- O domínio principal `comproveplat.com` pertence a outro túnel e continua respondendo pelo serviço antigo.
- `BUBBLE_HASH_SUFFIX` está com valor provisório: só o login do APK usa.

### 2.6 Bubble (`version-test`)
- Campos novos: `evento_id` (texto) em `divergencia na chegada`, `lista_de_check_list_bus`, `posição geografica` e `conta corrente`; `registrado_em` (data) em `posição geografica`.
- `função = Motorista` no cadastro MOTORISTA - BASE DE TESTE.
- **API Connector:** API `Motorista API`, chave em `X-Api-Key`, chamada `enviar_evento` (Action, POST) inicializada.

## 3. Estado atual do código

Compila sem avisos e tem **80 testes verdes**.

| Rota | O que faz | Publicada | Testada no Bubble real |
|---|---|---|---|
| `POST /v1/web/eventos` | Gravações da página, uma por clique, com `X-Api-Key` | Sim | Retorno, entrega e canhoto (pelo código); chamada pelo túnel com motorista inexistente |
| `GET /health` | Diz que a API está no ar; não verifica o Bubble | Sim | — |
| `POST /v1/auth/login` | CPF e senha, JWT de 48h | Não | Sim |
| `GET /v1/sync/pull` | Pacote do turno, assinado | Não | Sim |
| `POST /v1/sync/push` | Eventos do APK, até 50 por lote | Não | Parcial |
| `POST /v1/gps/pontos` | Até 500 pontos por lote | Não | Sim |
| `GET /v1/extrato` | Coletados em 16h e movimentos de 7 dias | Não | Não |
| `POST /v1/arquivos` | Fotos e áudio | Não | Não: adiado para o APK |

Tipos aceitos pela página: `retorno_registrado`, `entrega_confirmada`, `canhoto_fotografado`, `recolhimento_feito`, `rota_encerrada` e `aviso_carteira_lido`. Contrato em `motorista-service/docs/web/API-CONNECTOR.md`.

## 4. O que precisa ser feito

### 4.1 Migrar os botões da página `motorista` (em andamento)
Método para cada botão: copiar o workflow, desativar o original sem apagar, trocar as gravações pela chamada `enviar_evento` e testar no `version-test`. Para voltar atrás, reativar o original e desativar a cópia. **Nunca deixar os dois ativos.**

| # | Botão | Situação |
|---|---|---|
| M1 | Retorno: "Registrar" do **Popup Retorno motorista ceasa** | **Em andamento.** Passo `enviar_evento` montado na cópia; teste real bloqueado pela regra de distância (ver "Atualização 11/12/2026 (noite)"). Desativar também o evento "Do when condition is true" (`condição para action`), que cria retorno pelo alerta de lançamento duplicado. O popup de Teresópolis não é aberto por nenhum workflow ativo: fica como está |
| M2 | Entrega ("Confirme Suas Entregas") | A fazer. Mostrar "enviando" durante a chamada |
| M3 | Foto do canhoto (`LEITOR MOTORISTA`) | A fazer. Antes: ajustar a privacidade de `erro nota` (M6). A página continua mandando o e-mail quando receber `nota_nao_encontrada` |
| M4 | Recolhido, fim de rota e aviso da carteira | A fazer. No fim de rota, manter a ação que cria a posição |
| M5 | Mensagem e espera | Texto na página com `mensagem_api`; inputs de caixas com valor inicial 0; botão bloqueado sem GPS |
| M6 | Privacidade no Bubble | `erro nota` e `divergencia na chegada` só aparecem para quem criou. Liberar quando o `Creator` de `quem coletou` (erro nota) ou de `Reclamante` (divergência) for o usuário atual |
| M7 | Campo "outros" | A página antiga grava em `outros diferenca`; a API grava em `outros`. Confirmar qual campo as telas da logística leem |

### 4.2 Backend: regras e testes
| # | Prioridade | Tema | O que falta |
|---|---|---|---|
| B1 | Alta | Retorno | Testar com escala, `S` em aberto e canhotos. Buscas da `logistica` que filtram por `Created By` (22 de 174) não mostram registros da API |
| B2 | Média | Clientes do retorno | Pull com 48 leituras seguidas (cerca de 24 s); reduzir |
| B3 | Média | Entrega | Endereço `Check`. Regra `FOOD` adiada |
| B4 | Média | Divergência | Depende da privacidade (M6) |
| B7 | Média | Canhoto | E-mails de erro de nota ficam na página (M3) |
| B8 | Adiado | Ônibus | Checklist, início e fim de viagem e dados no pull |
| B9 | Baixa | Arquivos no APK | Fase do APK, junto com a câmera |
| B10 | Média | Testes reais | Recolhimento, fim de rota, aviso da carteira, extrato e pull com escala completa |
| B11 | Baixa | Página `motorista` | Identificar 10 ações de plugin, 1 `DeleteListOfThings` e o papel do tipo `agenda` |
| B12 | Baixa | Multi-tenant | Organização, operação e filial fixas na configuração |

### 4.3 Infraestrutura e segurança
| # | Prioridade | Tema | O que falta |
|---|---|---|---|
| I2 | Alta | Logs e auditoria | Logs estruturados e id por requisição. Opcional: auditoria em SQLite na VM, com EF Core, antes do live |
| I3 | Alta | Limite de login | É por IP. Atrás do túnel, todos chegam com o mesmo IP. Corrigir antes de publicar as rotas do APK |
| I4 | Alta | Revogação | Motorista desativado continua com acesso pelo APK por até 48h |
| I5 | Alta | CI | `.github/workflows/esteira-ci.yml` gerado, não commitado. Ajustar para .NET `10.0.x` e `motorista-service/MotoristaService.slnx` |
| I7 | Média | Health check | Verificar também o acesso ao Bubble |
| I8 | Média | Documentação | OpenAPI |
| I10 | Alta | Virada para o live | Ver 4.4 |
| I11 | Média | Uma cópia só | A proteção contra clique duplo fica na memória do processo: não escalar a API para mais de um container |

### 4.4 Virada da página para o live
1. Todos os botões migrados e testados no `version-test`.
2. Levar ao live os campos da seção 2.6 e as regras de privacidade (M6). O deploy do Bubble leva **tudo** o que mudou no `version-test`: revisar antes.
3. Confirmar que a Data API do live está ligada para os mesmos tipos.
4. Na stack, criar `BUBBLE_USE_LIVE=true` e refazer o deploy. Para continuar testando depois, criar outra stack, com outro túnel e outra chave.
5. Repetir o teste sem gravação e acompanhar o primeiro motorista.

### 4.5 Fase do APK (depois da página)
- Preencher `BUBBLE_HASH_SUFFIX` com o valor real (workflow `logar_encriptografado`; o mesmo sufixo serve para CPF e senha).
- Corrigir I3 e publicar no túnel as rotas do APK (login, pull, push, GPS, extrato).
- Câmera com Expo e envio de fotos (B9).
- Validar em aparelho com development build (SQLCipher); sincronização em segundo plano; distribuição (Play Store ou MDM).
- Commitar a pasta do app.

### 4.6 Dependem da operação
- **Repositório público:** o GitHub `MOTORISTA-APK` estava público. Torná-lo privado e configurar um token só de leitura no Portainer.
- **Credencial exposta:** os workflows `login` e `login_nativo` do Bubble guardam um e-mail e uma senha como dado de exemplo. Trocar a senha, se ainda valer, e apagar o exemplo.
- **Função dos motoristas:** no `version-test`, 214 dos 425 cadastros `Logística básico` estão sem `função` e não conseguem registrar retorno.
- **Cadastros:** 4 motoristas com documento repetido e 2 com senha sem hash (export de 07/12/2026).
- **Arquivos soltos na raiz:** `Captura de tela 2026-12-10 150540.png` e `assets` ficaram fora do commit. Há um `.git` vazio dentro de `motorista-service`: rodar o Git sempre da raiz.

### 4.7 Ajustes no README da plataforma
- O README põe um worker .NET lendo a fila offline (X-Boost). Essa fila fica no SQLite do celular: quem monta os lotes é o APK.
- Atualizar com as decisões da seção 1 (página via API Connector, sem Postgres, sem EF).

## 5. Próximos passos
1. **Concluir M1** (retorno no popup ceasa) e testar com o MOTORISTA - BASE DE TESTE num cliente com saída `S` do dia.
2. **Ajustar a privacidade (M6)** e migrar canhoto (M3) e entrega (M2).
3. **Migrar os botões simples (M4)** e fechar os testes reais (B10).
4. **Preparar o live:** I2, I5, I7 e a seção 4.4.
5. **Fase do APK** (seção 4.5).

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

Esse comando gera uma chave nova: rode só na primeira vez. Sem mais nada, a API usa dados em memória e todo login falha. Para usar o Bubble, configure também em user-secrets:

| Chave | Valor |
|---|---|
| `Integrations:Mode` | `Bubble` |
| `Bubble:AppUrl` | `https://comprover.bubbleapps.io` |
| `Bubble:ApiToken` | Token da Data API (segredo) |
| `Bubble:HashSuffix` | Sufixo fixo do workflow `logar_encriptografado` (segredo) |
| `Web:ApiKey` | Chave da página, com pelo menos 32 caracteres (segredo) |

- Segredos ficam só em user-secrets ou variáveis de ambiente, nunca no `appsettings.json` nem no Git.
- Por padrão a API usa o `version-test` do Bubble (`Bubble:UseLiveVersion=false`).
- Publicação: `motorista-service/deploy/PUBLICAR.md`. Página no Bubble: `motorista-service/docs/web/API-CONNECTOR.md`.
