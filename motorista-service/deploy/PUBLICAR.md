# Publicar pelo Portainer com Cloudflare Tunnel

```
Bubble (API Connector) → HTTPS → Cloudflare → túnel → cloudflared → API :8080
```

A stack tem dois containers: a API e um `cloudflared` só dela. Nenhuma porta da VM é aberta, e os túneis que já existem no servidor não são alterados.

## Antes de começar

- O código desta versão precisa estar no GitHub: o Portainer baixa e constrói a partir de lá.
- O ambiente no Portainer precisa ser **Docker Standalone**. No Swarm, o Portainer não constrói a imagem.
- Saída liberada na VM: porta 7844 (TCP e UDP) para a Cloudflare, e 443 para o Bubble, o GitHub, o NuGet e os registros de imagens.

## 1. Criar o túnel na Cloudflare

1. Em **Zero Trust → Networks → Tunnels**, crie um túnel **novo**, do tipo **Cloudflared**, chamado `motorista-api-teste`. Os nomes do menu podem variar.
2. Copie só o **token** do comando exibido. Não rode o comando: ele mexe no serviço dos túneis atuais.
3. Em **Public hostname**, escolha um subdomínio novo. Em **Service**, use `HTTP` e `api:8080`. Em **Path**:

```
^/(v1/web/eventos|health)$
```

O **Path** publica só o que a página usa. As rotas do APK ficam fora da internet até a fase do APK. O limite de login (I3) usa o `CF-Connecting-IP` fornecido pelo Cloudflare; mantenha a API sem `ports` publicados e acessível somente pelo `cloudflared`, para que clientes não possam forjar esse cabeçalho.

## 2. Criar a stack no Portainer

Em **Stacks → Add stack**:

| Campo | Valor |
|---|---|
| Name | `motorista` |
| Build method | **Repository** |
| Repository URL | `https://github.com/hugoreiis12-png/MOTORISTA-APK` |
| Repository reference | `refs/heads/NOME-DA-BRANCH` |
| Compose path | `motorista-service/deploy/docker-compose.yml` |
| Authentication | Só se o repositório for privado: usuário e token do GitHub com leitura de **Contents** |

Em **Environment variables**, adicione as seis, sem aspas:

| Nome | Valor |
|---|---|
| `BUBBLE_APP_URL` | `https://comprover.bubbleapps.io` |
| `BUBBLE_API_TOKEN` | Token da Data API do Bubble |
| `BUBBLE_HASH_SUFFIX` | Sufixo do workflow `logar_encriptografado`. Só o login do APK usa |
| `AUTH_SIGNING_KEY` | Chave nova: `openssl rand -hex 32` |
| `WEB_API_KEY` | Outra chave nova: `openssl rand -hex 32`. É a mesma do API Connector |
| `TUNNEL_TOKEN` | Token copiado no passo 1 |

Clique em **Deploy the stack**. A primeira vez demora alguns minutos, porque baixa as imagens e compila.

## 3. Conferir

No Portainer, `api` deve aparecer como **healthy** e `cloudflared` como **running**. Em qualquer terminal com bash:

```bash
URL=https://motorista-api-teste.SEU-DOMINIO
curl -i $URL/health                      # 200 {"status":"ok"}
curl -i -X POST $URL/v1/web/eventos      # 401: sem a chave ninguém entra
curl -i $URL/v1/sync/pull                # 404: rota do APK não publicada
```

Teste da chave e do acesso ao Bubble, **sem gravar nada** (o motorista `1x2` não existe):

```bash
read -rs -p "WEB_API_KEY: " KEY; echo
curl -s -X POST $URL/v1/web/eventos -H "X-Api-Key: $KEY" -H 'Content-Type: application/json' \
  -d '{"clique_id":"teste-de-publicacao-01","motorista_id":"1x2","tipo":"recolhimento_feito","ocorrido_em":"2026-12-10T12:00:00-03:00","payload":{}}'
```

| Resposta | Significado |
|---|---|
| `motorista_nao_autorizado` | Tudo certo: a API consultou o Bubble |
| `bubble_indisponivel` | `BUBBLE_API_TOKEN` ou `BUBBLE_APP_URL` errado, ou a VM sem saída para o Bubble |
| Erro 401 | `WEB_API_KEY` diferente da configurada |

Depois, siga `docs/web/API-CONNECTOR.md` para configurar o Bubble.

## Operação

- **Atualizar:** na stack, **Pull and redeploy**. Se o código novo não entrar, apague a imagem `motorista-api` e repita.
- **Voltar atrás:** aponte **Repository reference** para a branch ou tag anterior e refaça o deploy.
- **Logs:** ícone de logs de cada container.
- **Trocar a chave da página:** mude `WEB_API_KEY` na stack, refaça o deploy e atualize o API Connector.
- **Rode uma única cópia da API.** A proteção contra clique duplo fica na memória do processo.
- **`api` reiniciando:** veja os logs. Chave com menos de 32 caracteres impede a partida.
- **403 só quando o Bubble chama:** veja **Security → Events** na Cloudflare. Não coloque tela de login (Cloudflare Access) nesse endereço.
- **Base usada:** `version-test`, enquanto `BUBBLE_USE_LIVE` não for `true`.

## Passar para o live

Só depois de testar cada botão migrado no `version-test`:

1. No editor do Bubble, confira se a Data API do live está ligada para os mesmos tipos do `version-test`.
2. Leve ao live os campos `evento_id` e `registrado_em` e as regras de privacidade. O deploy do Bubble leva **tudo** o que mudou no `version-test`: revise antes.
3. Na stack, crie `BUBBLE_USE_LIVE` com o valor `true` e refaça o deploy.
4. Repita o teste sem gravação da seção 3 e acompanhe o primeiro motorista.

A mesma API não atende as duas bases. Para continuar testando depois da virada, use outra stack, com outro túnel e outra chave.

## Sem Portainer

Na pasta `deploy` da VM: `cp env.exemplo .env && chmod 600 .env`, preencha o `.env` e rode `docker compose up -d --build`.
