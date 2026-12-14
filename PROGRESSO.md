# MOTORISTA APK — progresso até 14/12/2026

## Atualização 14/12/2026: beta pronto para testes (vale sobre as seções abaixo)

**Feito**
- Web: botões migrados e validados na `motorista_2` (`version-test`); falta levar para a `motorista`.
- API: login por CPF ou CNPJ (Motorista/Ajudante), `retorno_loja_confirmado`, código da loja, áudio, água de coco, posição no fim de rota. 91 testes aprovados.
- APK: canhoto com leitor e foto, entregas sem caixas, confirmação de retorno da loja, aviso da CNH, GPS automático, atualização periódica, mensagens de recusa. Sem check-in/check-out.
- Build Android de release: `comprove-motorista-beta.apk` (fora do git). Aponta para `http://192.168.1.28:5197`, só para teste na rede local.

**Ainda não validado:** APK em celular, login com motorista real e os eventos novos contra o `version-test`.

**Problemas conhecidos (vistos no emulador)**
- Cena 3D do login em branco.
- Botão "Deslize para acessar" abaixo da borda da tela (o popup abre arrastando para cima).
- Digitação no login não confirmada.

**Próximos passos**
1. Commits nos dois repositórios.
2. Testar o APK no celular: API com `--urls http://0.0.0.0:5197`, mesmo Wi-Fi.
   - Login por CPF e CNPJ; senha errada e função não permitida.
   - Turno offline (modo avião) e sincronização sem duplicar.
   - Retorno, entrega (alteração, código da loja, áudio), entrega sem caixas, canhoto, retorno da loja, recolhido, aviso da CNH, fim de rota, GPS com o app fechado.
   - Conferir na `logistica` e apagar os registros de teste.
3. Corrigir o que o teste apontar, incluindo os problemas acima.
4. Deploy da API na VM (a stack usa a branch `feature/deploy-portainer`; o trabalho está em `feature/api-motorista`) e publicar as rotas do APK.
5. Gerar o APK com a URL HTTPS definitiva.
6. Antes do Deploy no Bubble: conferir os itens temporários e levar a `motorista_2` para a `motorista`.
7. Depois: build iOS (precisa de CocoaPods, Apple ID no Xcode e iPhone por cabo).

---

# Histórico até 12/12/2026

Documento de continuidade: o que já foi decidido e feito, o estado atual e por onde seguir.

**Resumo:** a API está no ar no ambiente de teste (`version-test` do Bubble), atrás de um túnel da Cloudflare, e já é chamada pelo Bubble pelo API Connector. A migração dos botões da página `motorista` continua em andamento. Em paralelo, o APK avançou com os fluxos offline de retorno novo (B1) e confirmação de entrega (B3). As rotas do APK ainda não estão publicadas no túnel e esses dois fluxos ainda não foram validados em aparelho.

### Atualização 12/12/2026: avanço do APK em paralelo à migração web
- **Retorno novo (`retorno_registrado`):** o app permite buscar um cliente do pacote, preencher caixas, informar motivo de não coleta e capturar localização. Grava o evento na fila SQLite e tenta sincronizar; no modo demonstração ele permanece local e é identificado como não enviado.
- **Clientes de retorno no pacote:** a tabela `cliente_retorno` foi acrescentada ao schema SQLite do app e conectada ao pull e aos dados de demonstração.
- **Confirmação de entrega (`entrega_confirmada`):** saídas `S` não confirmadas são agrupadas por cliente. O app mostra a contagem esperada, coleta a contagem real por tipo de caixa, observações, localização e foto. `conferido` leva apenas os tipos cuja quantidade foi alterada.
- **Fotos da entrega:** a foto é copiada para armazenamento persistente do app, associada ao evento por UUID e guardada na fila com hash SHA-256. Na sincronização, o app envia primeiro para `POST /v1/arquivos`, grava a URL devolvida e então envia o evento com `foto_url`. O mesmo `arquivo_id` e URL são reutilizados em reenvios.
- **Proteção local das fotos:** os arquivos ficam no diretório privado Documents do app, mas não são criptografados pela chave SQLCipher do banco. Decidir/validar proteção em repouso antes de distribuir o APK.
- **Atualização local:** entregas aceitas/repetidas atualizam as saídas locais mesmo quando são confirmadas numa sincronização manual posterior. Eventos pendentes são identificados na lista para evitar novo envio do mesmo cliente.
- **Schema e documentação:** a fila de arquivos agora guarda `content_type` e `url_remota`; a migração SQLite acrescenta as colunas em bancos existentes. O schema SQLite e o DER foram atualizados.
- **Validação do app (12/12/2026):** `npm ci`, `npm run typecheck` e `npx expo export --platform android` passaram; o bundle Android foi gerado em `/private/tmp/motorista-android-export`. Depois, Android SDK, `adb` e AVD `Motorista_API36` foram instalados; o development build compilou, instalou e abriu, mas ainda não foi possível concluir o login de demonstração via interação no emulador. Expo Go pode validar UI e alguns fluxos locais com dados fictícios, mas não SQLCipher. A API pública ainda responde 404 às rotas do APK, incluindo login, pull, push e arquivos.
- **Backend APK (I3, sync e datas):** o rate limit de login particiona pelo `CF-Connecting-IP` válido, com fallback ao IP da conexão; eventos com o mesmo UUID agora são serializados mesmo quando chegam em requisições push concorrentes. A integração Bubble envia datas como Unix milliseconds e lê Unix ou ISO-8601. Build, suíte local e testes reais de GPS e `entrega_confirmada` contra a Data API passaram; ainda falta validar a fila no APK em aparelho. A API deve permanecer em instância única (I11): a Data API não torna atômicas a busca por `evento_id` e a criação, então não se pode prometer deduplicação entre múltiplas instâncias concorrentes.
- **Validação local (12/12/2026):** backend compilado com `dotnet test ... --no-restore`; suíte aprovada, 80/80 testes. Os casos do FakeBubble cobrem Unix milliseconds, reenvio após resposta perdida e retomada sem duplicar.
- **Data API real (`version-test`, 12/12/2026):** via `BubbleGpsSink`, inseridos 2 pontos identificados pelo lote `2835eb5a-3c07-4862-871a-5a779d68ee7f`; o reenvio permaneceu em 2 registros e os timestamps Unix milliseconds retornaram como ISO-8601 sem diferença de milissegundos. Também enviei `entrega_confirmada` para o cliente de teste em um recorte antigo, após confirmar que não havia saídas, canhotos ou pedidos; primeira aplicação e reenvio retornaram `Applied`, com um único registro e o horário Unix ms correto. Esses registros fake ficam no banco de teste até o APK estar 100%, conforme orientação. Limpar então os três `posiçãogeografica`: `1797110364971x831445952139001600`, `1797110364972x868073478950066700` e `1797110603365x234353732049888640`; lotes/eventos: `2835eb5a-3c07-4862-871a-5a779d68ee7f` (GPS) e `67f64ea8-f6d9-4619-8fb8-cd3df3f5f0ec` (`entrega_confirmada`).
- **Repositório do app:** `Motorista-APK-Front/` tem um `.git` próprio, na branch `main`, com estas alterações locais. O repositório raiz continua mostrando a pasta como não rastreada; ainda falta decidir se ela será integrada ou tratada como submódulo.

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
- **Retorno novo (B1):** formulário com seleção de cliente, quantidades, motivo opcional de não coleta e localização. Enfileira `retorno_registrado` com UUID e sincroniza pelo push já implementado.
- **Entrega (B3):** agrupa saídas pendentes por cliente, compara a contagem real com a esperada e envia apenas as diferenças em `conferido`; captura observações, localização e foto obrigatória no app.
- **Fila de fotos:** cópia persistente no aparelho, hash SHA-256, `arquivo_id` estável, upload via `/v1/arquivos` antes do evento e URL guardada para reenvios. A confirmação aceita/repetida atualiza a cópia local.
- O modo de demonstração mantém eventos e fotos localmente e mostra que não foram enviados.
- `npm run typecheck` e `npx expo export --platform android` passaram em 12/12/2026. Android SDK, `adb` e emulador foram instalados; AVD `Motorista_API36` (Android 36, Google APIs, ARM64) inicializa e aparece como `emulator-5554`. O development build compilou e foi instalado/aberto no AVD em 12/12/2026. A tela de login renderiza sem crash observado, mas a interação pelo teclado do emulador encerrou a Activity antes de concluir o login de demonstração; portanto, a persistência da fila SQLite/SQLCipher após reinício ainda não foi validada em aparelho.
- A pasta tem repositório Git próprio (`main`) e alterações locais. No repositório raiz continua não rastreada; decidir se será incorporada ou tratada como submódulo.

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
| B9 | Média | Arquivos no APK | Cliente já captura e enfileira a foto; publicar `/v1/arquivos`, validar upload e URL do armazenamento Bubble no APK e testar reenvio após falha |
| B10 | Média | Testes reais | Recolhimento, fim de rota, aviso da carteira, extrato e pull com escala completa |
| B11 | Baixa | Página `motorista` | Identificar 10 ações de plugin, 1 `DeleteListOfThings` e o papel do tipo `agenda` |
| B12 | Baixa | Multi-tenant | Organização, operação e filial fixas na configuração |

### 4.3 Infraestrutura e segurança
| # | Prioridade | Tema | O que falta |
|---|---|---|---|
| I2 | Alta | Logs e auditoria | Logs estruturados e id por requisição. Opcional: auditoria em SQLite na VM, com EF Core, antes do live |
| I3 | Alta | Limite de login | Código agora usa `CF-Connecting-IP` validado (com fallback ao IP da conexão); a API precisa continuar sem porta publicada e acessível externamente apenas pelo Cloudflare Tunnel |
| I4 | Alta | Revogação | Motorista desativado continua com acesso pelo APK por até 48h |
| I5 | Alta | CI | `.github/workflows/esteira-ci.yml` gerado, não commitado. Ajustar para .NET `10.0.x` e `motorista-service/MotoristaService.slnx` |
| I7 | Média | Health check | Verificar também o acesso ao Bubble |
| I8 | Média | Documentação | OpenAPI |
| I10 | Alta | Virada para o live | Ver 4.4 |
| I11 | Alta | Uma cópia só | Ledger de sync fica em memória e busca `evento_id` antes de criar no Bubble; manter uma única instância. Validar concorrência e retomada de fila no ambiente Bubble, pois a Data API não oferece transação/índice único para tornar busca+criação atômica |

### 4.4 Virada da página para o live
1. Todos os botões migrados e testados no `version-test`.
2. Levar ao live os campos da seção 2.6 e as regras de privacidade (M6). O deploy do Bubble leva **tudo** o que mudou no `version-test`: revisar antes.
3. Confirmar que a Data API do live está ligada para os mesmos tipos.
4. Na stack, criar `BUBBLE_USE_LIVE=true` e refazer o deploy. Para continuar testando depois, criar outra stack, com outro túnel e outra chave.
5. Repetir o teste sem gravação e acompanhar o primeiro motorista.

### 4.5 APK (trabalho em paralelo à migração web)
- Preencher `BUBBLE_HASH_SUFFIX` com o valor real (workflow `logar_encriptografado`; o mesmo sufixo serve para CPF e senha).
- Publicar no túnel as rotas do APK (login, pull, push, GPS, extrato e arquivos), depois de validar `CF-Connecting-IP` no ambiente de produção. Hoje elas continuam respondendo 404 publicamente.
- Validar a conversão de datas Bubble em Unix milliseconds na Data API e a retomada idempotente da fila após falha/resposta perdida; a API do APK mantém datas ISO-8601.
- Testar `retorno_registrado` e `entrega_confirmada` ponta a ponta em `version-test`, incluindo resposta recusada, reenvio e retomada da fila após falha de upload.
- Validar em aparelho com development build (SQLCipher), câmera e definir/verificar a proteção dos arquivos de foto locais.
- Implementar foto/leitura completa do canhoto (B7) e check-in/saída (B5); sincronização em segundo plano e distribuição (Play Store ou MDM) seguem posteriores.
- Resolver a integração do repositório Git aninhado e então versionar a pasta do app no repositório principal, se essa for a opção escolhida.

#### Plano de validação do APK: Expo Go e development build

| Etapa | O que validar | Limite / pré-requisito | Situação |
|---|---|---|---|
| Expo Go — demonstração local | Abertura, login demo, pacote fictício, navegação, retorno novo, evento na fila, bloqueio de duplicidade, GPS com permissão, tela de entrega, captura de foto, cópia local/hash e extrato demo. Reabrir o app e confirmar a persistência local. | Sem `EXPO_PUBLIC_API_URL`; usar apenas dados fictícios. O app aplica `PRAGMA key`, mas Expo Go não inclui SQLCipher: o banco fica sem criptografia. Não usar dados reais nem considerar isso validação de armazenamento protegido. | Pronto para iniciar com `npm run start:lan`; fluxo ainda não percorrido com sucesso. |
| Development build — armazenamento e dispositivo | Confirmar SQLCipher (`PRAGMA cipher_version`), criar retorno/entrega offline, encerrar e reabrir o app, confirmar UUID/status/foto na fila e validar permissões/câmera em Android. | Requer o APK próprio; Expo Go não substitui esta etapa. Fotos ficam no diretório privado, mas não criptografadas; definir proteção antes da distribuição. | APK instalado no AVD; login e fila ainda não validados. |
| Integração real — Bubble `version-test` | Login e pull com pacote real; push de retorno e entrega, Unix milliseconds, resposta recusada, reenvio com o mesmo UUID, resposta perdida, retomada da fila e upload de foto com URL estável. Confirmar ausência de duplicidade no Bubble. | `BUBBLE_HASH_SUFFIX` ainda é provisório e as rotas do APK (login, pull, push, GPS, extrato e arquivos) ainda retornam 404 pelo túnel. Publicar primeiro em `version-test`; manter os registros fake já listados acima até a validação completa do APK e apagá-los no encerramento. | Bloqueado pela publicação/configuração das rotas; não iniciar sincronização real antes disso. |
| Funcionalidades a implementar | B7 completo: vincular código/QR e foto do canhoto ao evento, enfileirar e sincronizar. B5: contrato/backend para check-in e saída com fotos. Executar B10 (recolhimento, fim de rota, aviso, extrato e pull completo) ponta a ponta. | A tela atual do canhoto só alerta o código lido e o botão apenas mostra aviso; check-in/saída são apenas demo e seus tipos não têm fluxo backend completo. | Pendente após estabilizar os fluxos já implementados. |

**Uso do Expo Go:** iniciar em `Motorista-APK-Front` com `npm run start:lan`, manter computador e aparelho na mesma rede Wi-Fi e abrir o QR no Expo Go. Deixar `EXPO_PUBLIC_API_URL` vazio para manter o modo demo. Expo Go é um ciclo rápido de UI e fila local fictícia, não um substituto do APK protegido nem da integração Bubble.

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
2. Continuar M2–M7 no Bubble conforme a tabela 4.1; o código do APK para B1 e B3 já avançou em paralelo.
3. Fazer build/testes do backend, validar datas Unix e reenvio idempotente contra `version-test`; então publicar as rotas do APK no túnel de teste e validar retorno e entrega com foto em aparelho.
4. **Migrar os botões simples (M4)** e fechar os testes reais (B10).
5. **Preparar o live:** I2, I5, I7 e a seção 4.4.
6. Completar canhoto, check-in/saída, development build e distribuição do APK (seção 4.5).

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
