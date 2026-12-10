# DER — modelo relacional do motorista (SQLite do APK)

**Status:** rascunho para revisão · **Data:** 09/12/2026 · **Fontes:** design exportado do editor do Bubble (app `comprover`, version-test) e swagger ao vivo, via `bubble-bridge` em modo `read-only`.

## Arquivos

| Arquivo | Conteúdo |
|---|---|
| `schema-sqlite.sql` | DDL do SQLite (fonte da verdade dos nomes e tipos). |
| `DER-motorista.mmd` | Diagrama Mermaid gerado do próprio DDL. Para importar no draw.io. |
| `apendice-campos.md` | Inventário bruto dos campos de cada tipo, vindo do swagger. |

## O que as páginas fazem hoje (do design do editor)

**Página `motorista`:** 58 workflows.

| Tipo Bubble (exibição) | Escrita pela página | Campos escritos |
|---|---|---|
| conta corrente | cria (5×), altera (15×), altera em lista (5×, mais 1× de URL FOTO com alvo por expressão) | caixas (Bandeja, Caixotão, Maloqueira, outros, Água de coco, isopor), motorista, ajudante, cliente/produtor, rota, código de operação, confirmação do motorista, confirmação de retorno, confirmação responsável da loja, Alteração, data e hora de entrega, hora de descarga, distância, Check, foto, audio, URL FOTO, Observações e placa |
| divergencia na chegada | cria (3×) | — |
| posição geografica | cria (9×) | — |
| fim de rota | altera (2×) | encerrado, data e hora de encerramento |
| RECOLHIMENTOS | altera (1×) | recolhido |
| controle de assinaturas (canhoto) | altera em lista (4×) | entregue |
| pedidos dos clientes | altera em lista (1×) | url_entrega |
| data de validade da carteira de motorista | altera (4×) | aviso 1 ok?, aviso 2 ok? |
| backend `rota_do_dia_do_motorista` | desativado | O `PageLoaded` que o agendava está desativado no test e no live. Fora do APK. |

Só leitura: cadastro de parceiros e usuários, escala, check out, agenda.
Também há uma ação `DeleteListOfThings` cujo alvo é um elemento da página (não dá para resolver estaticamente) e 10 ações de plugins.

**Página `motorista_onibus`:** 17 workflows. Cria `lista_de_check_list_bus` e `posição geografica`; lê `escala onibus`, `rota onibus` e `check_list_bus`.

## Mapeamento Bubble → SQLite

| Tipo Bubble (exibição · swagger) | Tabela(s) SQLite | Tratamento |
|---|---|---|
| cadastro de parceiros e usuários · `cadastrodeparceiroseusuários` | `parceiro` | Excluídos: senha, senha provisoria, digital, documento encriptografado, doc, permissão. |
| cadastro de rotas · `cadastroderotas` | `rota` | Cópia. |
| cadastro de veículos · `cadastrodeveículos` | `veiculo` | Cópia. |
| cadastro de produtos venda · `cadastrodeprodutosvenda` | `produto` | Cópia (alvo de `pedido_cliente.produto_id`). |
| cadastro de parceiros e usuários (permissão `Cliente`) | `cliente_retorno` | Todos os clientes da conta, só com código, nome e coordenadas. Sem FK para `parceiro`. |
| escala · fim de rota · check out | `escala`, `fim_de_rota`, `check_out`, `check_out_item` | 28 booleanos de checklist viram linhas. |
| data de validade da carteira de motorista | `validade_carteira` | Cópia. |
| pedidos dos clientes · `pedidosdosclientes` | `pedido_cliente` | Subconjunto dos 60 campos. |
| conta corrente · `contacorrente` | `conta_corrente`, `conta_corrente_caixa` | 10 colunas de caixa viram linhas. Excluídos: token, permissão da conta, cpf. |
| divergencia na chegada · `divergencianachegada` | `divergencia_chegada`, `divergencia_caixa` | Colunas por caixa viram linhas. |
| RECOLHIMENTOS · `recolhimentos` | `recolhimento` | Lista de e-mails fica no servidor. |
| controle de assinaturas · `controledeassinaturas` | `controle_assinatura` | Excluídos: chave, encriptografia, expiração do token, valor, boleto, cobrança, vencimento. |
| posição geografica · `posiçãogeografica` | `posicao_geografica` | latitude/longetude são texto no Bubble: converter. |
| check_list_bus · lista_de_check_list_bus | `check_list_bus`, `lista_check_list_bus`, `lista_check_list_bus_foto` | Fotos viram ligação. |
| GeographicAddress (nativo) | `endereco` | Campos desconhecidos. |

Locais do APK: `pacote_dados`, `sync_estado`, `evento_pendente`, `arquivo_pendente`, `ponto_gps`. Catálogos: `tipo_caixa`, `checklist_item`.

**Removidos da versão anterior** (nenhuma página de motorista usa): `rotadodia`, `jornadas`, `erronota`, `foto_canhoto_entrega`, `fotos_checkin_checkout`, `listadee-mails`.

## Decisões de modelagem

- **Chave:** `bubble_id` (`_id` do Bubble). Locais usam UUID.
- **Referências viram FK.** O design mostra que motorista, ajudante, cliente, rota e veículo são referências tipadas (ex.: chave `motorista_custom_cadastro_de_usu_rios`). O swagger as rotulava como texto.
- **Sem FK nas referências de auditoria** (quem lançou, quem alterou, criado por, recebido por, responsável): o parceiro pode não estar no pacote do aparelho.
- **Ordem de carga:** com `PRAGMA foreign_keys = ON`, a sincronização grava `parceiro`, `rota`, `veiculo`, `produto` e `endereco` antes das demais tabelas.
- **Colunas por tipo de caixa** viram linhas em tabela pivô.
- **Dados sensíveis:** senhas, tokens, chaves, permissões e dados financeiros não vão ao aparelho. CPF, telefones e e-mails vão, então o banco local deve ser criptografado (SQLCipher), o que ainda não está implementado.

## Regras da fila de envio (idempotência)

O servidor não guarda ledger persistente. A garantia depende de o APK seguir estas regras:

1. O `id` do evento é gerado uma vez, ao gravar em `evento_pendente`, e nunca muda no reenvio.
2. Um lote por vez, na ordem de `sequencia`. O próximo só sai depois da resposta ou do timeout do anterior.
3. O evento sai da fila só com `aceito`, `repetido` ou `recusado`. Com `pendente`, erro de rede ou timeout, continua na fila.
4. Ao abrir o app, todo evento em `enviado` volta para `pendente`: a resposta pode ter se perdido.
5. No GPS, `ponto_gps.lote_id` é gravado antes do envio. O reenvio usa o mesmo lote com os mesmos pontos.
6. O `pacote` assinado do pull fica em `pacote_dados.pacote_assinado` e vai em todo push e lote de GPS. Cada evento usa o pacote em que foi criado, mesmo depois de um pull novo. Não apagar um pacote com evento ou ponto pendente.

## Observações sobre o Bubble

- O campo exibido como **isopor** em conta corrente tem chave interna `jfc_legumes_number`. Não há "legumes" em conta corrente.
- "fotos da recepção de produtos", citado no documento de arquitetura, é o tipo exibido como **banco de fotos**.
- "controle de canhotos" (interno) é exibido como **controle de assinaturas**.
- A chave interna `responsável` de conta corrente é exibida como **cliente/produtor**.

## Pendências

1. **Campos de `GeographicAddress`:** não aparecem no swagger nem nos tipos do design. `endereco` tem campos suposicionais.
2. **Ações de plugin** (10 na página `motorista`): não identificadas. Podem gravar fora do banco do Bubble.
3. **`DeleteListOfThings`:** o alvo é um elemento da página. Precisa de leitura manual no editor.
4. **`agenda`:** a página lê, mas o papel no fluxo do motorista não está claro. Fora do DDL por enquanto.

## Validação feita

- **DDL no SQLite 3.49.1** (Python `sqlite3`): 29 tabelas, 49 FKs sem problema, `integrity_check` ok, 28 itens de checklist, 11 tipos de caixa, FK inválida recusada, JSON inválido recusado.
- **Mermaid 11:** o parser aceita `DER-motorista.mmd`. Um arquivo com erro de propósito foi recusado.
- **Não validado:** a renderização no draw.io.

## Como importar no draw.io

1. Abra o draw.io (app.diagrams.net).
2. Menu **Arrange > Insert > Advanced > Mermaid**. Se o caminho mudar na sua versão, procure "Mermaid" em Insert/Advanced.
3. Cole o conteúdo inteiro de `DER-motorista.mmd`.

Linha contínua: FK que faz parte da chave primária (tabelas de ligação). Linha pontilhada: FK comum.
