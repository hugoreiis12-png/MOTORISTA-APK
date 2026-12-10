# Página `motorista` chamando a API

A página continua lendo os dados direto do Bubble. Só as **gravações** passam pela API, uma por clique.

## 1. Configurar o API Connector (uma vez, no `version-test`)

Pré-requisito: API publicada em HTTPS, com `Integrations:Mode=Bubble` e `Web:ApiKey` configurados. O Bubble não alcança `localhost`.

1. **Plugins → API Connector → Add another API**. Nome: `Motorista API`.
2. **Authentication:** `Private key in header`. **Key name:** `X-Api-Key`. **Key value:** a chave de `Web:ApiKey`. Nunca coloque a chave num parâmetro comum: ele chega ao navegador.
3. **Add another call**. Nome: `enviar_evento`. **Use as:** `Action`. **Data type:** `JSON`.
4. **POST** `https://ENDERECO-DA-API/v1/web/eventos`
5. **Body type:** `JSON`. **Body:**

```json
{
  "clique_id": <clique_id>,
  "motorista_id": <motorista_id>,
  "tipo": <tipo>,
  "ocorrido_em": <ocorrido_em>,
  "payload": <payload>
}
```

6. Desmarque **Private** nos cinco parâmetros. Na inicialização, use valores de teste: ela executa uma gravação de verdade.

## 2. Preencher em cada workflow

| Parâmetro | Valor |
|---|---|
| `clique_id` | Texto aleatório de 20 caracteres, entre aspas. Gere um novo a cada clique e guarde num custom state |
| `motorista_id` | `unique id` do cadastro do motorista logado, entre aspas |
| `tipo` | Um dos tipos da seção 3, entre aspas |
| `ocorrido_em` | Data e hora do clique em ISO 8601 com fuso (ex.: `"2026-12-10T14:36:00-03:00"`). Guarde no mesmo custom state |
| `payload` | Objeto JSON da seção 3 |

Textos digitados pelo motorista precisam de `:formatted as JSON-safe`, que já inclui as aspas.

## 3. Tipos e payloads

| Botão da página | `tipo` | `payload` |
|---|---|---|
| Registrar retorno de caixa | `retorno_registrado` | `{"cliente_id":"…","caixas":{"bandeja":1,"maloqueira":0,"caixotao":0,"isopor":0},"motivo_nao_coleta":"","latitude":-22.2,"longitude":-42.7}` |
| Confirmar entrega | `entrega_confirmada` | `{"cliente_id":"…","foto_url":"…","conferido":{"bandeja":8},"observacoes":"","latitude":-22.2,"longitude":-42.7}` |
| Registrar canhoto | `canhoto_fotografado` | `{"foto_url":"…","controle_assinatura_id":"","nota":"012355","cnpj_emissor":"…","latitude":-22.2,"longitude":-42.7}` |
| Recolhido | `recolhimento_feito` | `{"recolhimento_id":"…","recolhido":true}` |
| Fim de rota | `rota_encerrada` | `{"fim_de_rota_id":"…"}` |
| Aviso da carteira | `aviso_carteira_lido` | `{"validade_carteira_id":"…","aviso":1}` |

- `foto_url`: URL da foto já enviada ao Bubble. Aceita o formato `//…` da câmera. Espere o envio terminar antes de chamar a API.
- `conferido`: quantidades contadas, só quando o motorista altera. Caixas: `bandeja`, `caixotao`, `maloqueira`, `outros`, `isopor`. Sem alteração, envie `{}`.
- Canhoto: informe o id do item da lista, ou `nota` e `cnpj_emissor`.

## 4. Tratar a resposta

```json
{ "status": "recusado", "motivo": "longe_do_cliente", "mensagem": "Você está a mais de 2 km do cliente." }
```

| `status` | O que a página faz |
|---|---|
| `aceito` ou `repetido` | Mostra `mensagem` e fecha o popup. Pode vir com aviso, como `nota_nao_encontrada` |
| `recusado` | Mostra `mensagem`. Para tentar de novo, gera **outro** `clique_id` |
| `pendente` | Mostra `mensagem` e reenvia com o **mesmo** `clique_id`, `ocorrido_em` e `payload` |

Sem resposta ou com erro de rede, trate como `pendente`. Erro 400 é corpo mal montado; 401 é chave errada.

## 5. Migrar um botão por vez

1. Duplique o workflow do botão e desative o original, sem apagar.
2. Na cópia, troque as ações que criam ou alteram dados pela chamada `enviar_evento`.
3. Teste no `version-test`. Para voltar atrás, reative o original e desative a cópia.

Nunca deixe os dois ativos: o registro sairia duplicado.

## Limites atuais

- A chave identifica a página, não o motorista. A API confere se o `motorista_id` existe, está ativo e pode alterar o registro, mas confia na página sobre quem está logado.
- O GPS periódico continua gravado pela própria página.
- `rota_encerrada` não grava a posição que o botão grava hoje. Ao migrar esse botão, mantenha a ação que cria a posição.
