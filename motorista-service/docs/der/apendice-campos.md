# Apêndice — campos Bubble por tabela (inventário bruto)

Gerado a partir do schema **ao vivo** do app comprover (version-test), em 09/12/2026, via `bubble-bridge discover`. Coluna sugerida = snake_case gerado automaticamente. A **fonte** dos nomes finais é `schema-sqlite.sql`, que pode diferir desta coluna (ex.: `*_ref` para referências presumidas, `bubble_id` para `_id`).

## parceiro  ←  Bubble `cadastrodeparceiroseusuários` (77 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| admin | boolean | admin | INTEGER (0/1) |  |
| agenda de tratamentos  | lista de string | agenda_de_tratamentos | tabela filha | tabela de ligação |
| Agenda | lista de string | agenda | tabela filha | tabela de ligação |
| ativo | boolean | ativo | INTEGER (0/1) |  |
| autorizado a aprovar | boolean | autorizado_a_aprovar | INTEGER (0/1) |  |
| autorizado bonificação | boolean | autorizado_bonificacao | INTEGER (0/1) |  |
| autorizado recepção de veículos | boolean | autorizado_recepcao_de_veiculos | INTEGER (0/1) |  |
| boleto | boolean | boleto | INTEGER (0/1) |  |
| código | string | codigo | TEXT |  |
| categorias | lista de unknown | categorias | tabela filha | tabela de ligação |
| ceasa | boolean | ceasa | INTEGER (0/1) |  |
| centro de distribuição | string | centro_de_distribuicao | TEXT |  |
| CHECK IN | lista de string | check_in | tabela filha | tabela de ligação |
| CHEKC OUT | lista de string | chekc_out | tabela filha | tabela de ligação |
| compromissos | lista de string | compromissos | tabela filha | tabela de ligação |
| conta corrente | lista de string | conta_corrente | tabela filha | tabela de ligação |
| Cpf | string | cpf | TEXT | dado pessoal (PII) |
| criado por | string | criado_por | TEXT |  |
| descrição | string | descricao | TEXT |  |
| dia rota alternativo | string | dia_rota_alternativo | TEXT |  |
| dias de pedido | lista de unknown | dias_de_pedido | tabela filha | tabela de ligação |
| digital | string | digital | TEXT | EXCLUIR do APK (sensível) |
| doc_enc | string | doc_enc | TEXT |  |
| doc_hmac | string | doc_hmac | TEXT |  |
| doc | string | doc | TEXT | EXCLUIR do APK (sensível) |
| documento encriptografado | string | documento_encriptografado | TEXT | EXCLUIR do APK (sensível) |
| e-mail para cobrança | string | e_mail_para_cobranca | TEXT | dado pessoal (PII) |
| email | string | email | TEXT | dado pessoal (PII) |
| emite nota | boolean | emite_nota | INTEGER (0/1) |  |
| endereço | string | endereco | TEXT |  |
| endereço atualizado | boolean | endereco_atualizado | INTEGER (0/1) |  |
| ENTREGA PRESENCIAL | boolean | entrega_presencial | INTEGER (0/1) |  |
| escala1 | string | escala1 | TEXT |  |
| foto | string | foto | TEXT |  |
| função | string | funcao | TEXT |  |
| GLN | string | gln | TEXT |  |
| id_paripassu | string | id_paripassu | TEXT |  |
| Imprimir relatorio de rastreabilidade | boolean | imprimir_relatorio_de_rastreabilidade | INTEGER (0/1) |  |
| inscrição estadual | string | inscricao_estadual | TEXT |  |
| liberado suporte | boolean | liberado_suporte | INTEGER (0/1) |  |
| lista de e-mail | lista de string | lista_de_e_mail | tabela filha | dado pessoal (PII); tabela de ligação |
| lista de rotas | lista de string | lista_de_rotas | tabela filha | tabela de ligação |
| Nome | string | nome | TEXT |  |
| nota | number | nota | REAL |  |
| ordem alternantiva | number | ordem_alternantiva | REAL |  |
| pedidos dos clientes | lista de string | pedidos_dos_clientes | tabela filha | tabela de ligação |
| pedidos | lista de string | pedidos | tabela filha | tabela de ligação |
| periodicidade de boleto | string | periodicidade_de_boleto | TEXT |  |
| permissão | unknown | permissao | TEXT | EXCLUIR do APK (sensível) |
| posição na rota | number | posicao_na_rota | REAL |  |
| produtos compra | lista de string | produtos_compra | tabela filha | tabela de ligação |
| produtos que pode comprar | lista de string | produtos_que_pode_comprar | tabela filha | tabela de ligação |
| produtos venda | lista de string | produtos_venda | tabela filha | tabela de ligação |
| promotores | lista de string | promotores | tabela filha | tabela de ligação |
| rede | string | rede | TEXT |  |
| Região | string | regiao | TEXT |  |
| região texto | string | regiao_texto | TEXT |  |
| responsável | string | responsavel | TEXT |  |
| rota alternativa | string | rota_alternativa | TEXT |  |
| rota/setor | string | rota_setor | TEXT |  |
| ROTINA COLABORADOR COMERCIAL | lista de string | rotina_colaborador_comercial | tabela filha | tabela de ligação |
| rotinas c | lista de string | rotinas_c | tabela filha | tabela de ligação |
| senha | string | senha | TEXT | EXCLUIR do APK (sensível) |
| senha provisoria | string | senha_provisoria | TEXT | EXCLUIR do APK (sensível) |
| telefone atualizado | boolean | telefone_atualizado | INTEGER (0/1) | dado pessoal (PII) |
| telefone de emergencia | string | telefone_de_emergencia | TEXT | dado pessoal (PII) |
| telefone pra cobrança | string | telefone_pra_cobranca | TEXT | dado pessoal (PII) |
| telefone | string | telefone | TEXT | dado pessoal (PII) |
| tipo de embalado | unknown | tipo_de_embalado | TEXT |  |
| tipo | unknown | tipo | TEXT |  |
| todo os itens em unidade | boolean | todo_os_itens_em_unidade | INTEGER (0/1) |  |
| unidade | string | unidade | TEXT |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## rota  ←  Bubble `cadastroderotas` (15 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| custo estimado | number | custo_estimado | REAL |  |
| data rota padrão | date | data_rota_padrao | TEXT (ISO 8601) |  |
| diaria | number | diaria | REAL |  |
| hora ideal de saida | number | hora_ideal_de_saida | REAL |  |
| HORA TETO | number | hora_teto | REAL |  |
| nome da rota/setor | string | nome_da_rota_setor | TEXT |  |
| posição | number | posicao | REAL |  |
| quantidade | number | quantidade | REAL |  |
| região | string | regiao | TEXT |  |
| Telefone | string | telefone | TEXT | dado pessoal (PII) |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## veiculo  ←  Bubble `cadastrodeveículos` (21 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| Ano de fabricação | date | ano_de_fabricacao | TEXT (ISO 8601) |  |
| capacidade de carga  | number | capacidade_de_carga | REAL |  |
| cor | string | cor | TEXT |  |
| cubagem litros | number | cubagem_litros | REAL |  |
| empresa ou produtor | string | empresa_ou_produtor | TEXT |  |
| id rastreador | string | id_rastreador | TEXT |  |
| Marca | unknown | marca | TEXT |  |
| matricula SAP | string | matricula_sap | TEXT |  |
| modelo | string | modelo | TEXT |  |
| modulo | string | modulo | TEXT |  |
| Placa | string | placa | TEXT |  |
| preventiva a cada kms | number | preventiva_a_cada_kms | REAL |  |
| rota | string | rota | TEXT |  |
| Status | unknown | status | TEXT |  |
| Tipo Baú | string | tipo_bau | TEXT |  |
| tipo de movimentação | unknown | tipo_de_movimentacao | TEXT |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## produto  ←  Bubble `cadastrodeprodutosvenda` (26 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| código | string | codigo | TEXT |  |
| capacidade | number | capacidade | REAL |  |
| Categoria | unknown | categoria | TEXT |  |
| classificação | string | classificacao | TEXT |  |
| codigo secundario | string | codigo_secundario | TEXT |  |
| EAN | string | ean | TEXT |  |
| foto | string | foto | TEXT |  |
| item de ligação | string | item_de_ligacao | TEXT |  |
| linha | string | linha | TEXT |  |
| minimo de venda | number | minimo_de_venda | REAL |  |
| modelo de caixa | string | modelo_de_caixa | TEXT |  |
| ORDEM | number | ordem | REAL |  |
| posição | number | posicao | REAL |  |
| produto real | string | produto_real | TEXT |  |
| produto | string | produto | TEXT |  |
| quantidade na caixa tipo maloqueira | number | quantidade_na_caixa_tipo_maloqueira | REAL |  |
| setor | string | setor | TEXT |  |
| tempo | number | tempo | REAL |  |
| tipo | unknown | tipo | TEXT |  |
| unidades em unidade minima de venda | number | unidades_em_unidade_minima_de_venda | REAL |  |
| unidade | unknown | unidade | TEXT |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## dia_rota  ←  Bubble `rotadodia` (7 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| dia | string | dia | TEXT |  |
| rotas | lista de string | rotas | tabela filha | tabela de ligação |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## rota_do_dia  ←  Bubble `rotadodiadocadastrodeparceiroseusuario` (7 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| clientes | lista de string | clientes | tabela filha | tabela de ligação |
| pessoa | string | pessoa | TEXT |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## escala  ←  Bubble `escala` (14 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| ajudante | string | ajudante | TEXT |  |
| ajudante dobra | boolean | ajudante_dobra | INTEGER (0/1) |  |
| criado por | string | criado_por | TEXT |  |
| data de saída | date | data_de_saida | TEXT (ISO 8601) |  |
| fim de rota referente | string | fim_de_rota_referente | TEXT |  |
| Motorista | string | motorista | TEXT |  |
| motorista dobra? | boolean | motorista_dobra | INTEGER (0/1) |  |
| rota | string | rota | TEXT |  |
| veículo | string | veiculo | TEXT |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## fim_de_rota  ←  Bubble `fimderota` (13 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| ajudante | string | ajudante | TEXT |  |
| data de saída | date | data_de_saida | TEXT (ISO 8601) |  |
| data e hora de encerramento | date | data_e_hora_de_encerramento | TEXT (ISO 8601) |  |
| encerrado | boolean | encerrado | INTEGER (0/1) |  |
| motorista | string | motorista | TEXT |  |
| rota | string | rota | TEXT |  |
| veículo | string | veiculo | TEXT |  |
| verificado | boolean | verificado | INTEGER (0/1) |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## check_out  ←  Bubble `checkout` (49 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| Ajudante | string | ajudante | TEXT |  |
| Alavanca de força | boolean | alavanca_de_forca | INTEGER (0/1) |  |
| ano do documento | string | ano_do_documento | TEXT |  |
| carregador | boolean | carregador | INTEGER (0/1) |  |
| carrinho | boolean | carrinho | INTEGER (0/1) |  |
| celular | boolean | celular | INTEGER (0/1) |  |
| Chave de rodas | boolean | chave_de_rodas | INTEGER (0/1) |  |
| chaves da loja | boolean | chaves_da_loja | INTEGER (0/1) |  |
| chegada | date | chegada | TEXT (ISO 8601) |  |
| condições do carregador | boolean | condicoes_do_carregador | INTEGER (0/1) |  |
| condições do celular | boolean | condicoes_do_celular | INTEGER (0/1) |  |
| condições do estepe | boolean | condicoes_do_estepe | INTEGER (0/1) |  |
| data de saida | date | data_de_saida | TEXT (ISO 8601) |  |
| Documento do veículo | boolean | documento_do_veiculo | INTEGER (0/1) |  |
| estepe | boolean | estepe | INTEGER (0/1) |  |
| extintor | boolean | extintor | INTEGER (0/1) |  |
| folha de ponto do ajudante | boolean | folha_de_ponto_do_ajudante | INTEGER (0/1) |  |
| km de saída | number | km_de_saida | REAL |  |
| lacre | boolean | lacre | INTEGER (0/1) |  |
| liberado? | boolean | liberado | INTEGER (0/1) |  |
| limpeza da cabine | boolean | limpeza_da_cabine | INTEGER (0/1) |  |
| Macaco | boolean | macaco | INTEGER (0/1) |  |
| Molas dianteiras | boolean | molas_dianteiras | INTEGER (0/1) |  |
| Molas trazeiras | boolean | molas_trazeiras | INTEGER (0/1) |  |
| Motorista | string | motorista | TEXT |  |
| número do trava | string | numero_do_trava | TEXT |  |
| notas fiscais | boolean | notas_fiscais | INTEGER (0/1) |  |
| numero do carrinho | number | numero_do_carrinho | REAL |  |
| numero do lacre | string | numero_do_lacre | TEXT |  |
| Observações admi | string | observacoes_admi | TEXT |  |
| Observações Veículo | string | observacoes_veiculo | TEXT |  |
| parte elétrica | boolean | parte_eletrica | INTEGER (0/1) |  |
| pasta | boolean | pasta | INTEGER (0/1) |  |
| Pneus Dianteiros | boolean | pneus_dianteiros | INTEGER (0/1) |  |
| Pneus trazeiros | boolean | pneus_trazeiros | INTEGER (0/1) |  |
| pontos do motorista | number | pontos_do_motorista | REAL |  |
| portaria | boolean | portaria | INTEGER (0/1) |  |
| Romaneio de entrega | boolean | romaneio_de_entrega | INTEGER (0/1) |  |
| rota | string | rota | TEXT |  |
| tacógrafo | boolean | tacografo | INTEGER (0/1) |  |
| trava palet | boolean | trava_palet | INTEGER (0/1) |  |
| triângulo | boolean | triangulo | INTEGER (0/1) |  |
| veículo | string | veiculo | TEXT |  |
| verificado? | boolean | verificado | INTEGER (0/1) |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## jornada  ←  Bubble `jornadas` (8 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| colaborador | string | colaborador | TEXT |  |
| fim de jornada | date | fim_de_jornada | TEXT (ISO 8601) |  |
| inicio de jornada | date | inicio_de_jornada | TEXT (ISO 8601) |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## validade_carteira  ←  Bubble `datadevalidadedacarteirademotorista` (11 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| aviso 1 ok? | boolean | aviso_1_ok | INTEGER (0/1) |  |
| aviso 2 ok? | boolean | aviso_2_ok | INTEGER (0/1) |  |
| data aviso 2 | date | data_aviso_2 | TEXT (ISO 8601) |  |
| data de aviso 1 | date | data_de_aviso_1 | TEXT (ISO 8601) |  |
| data de validade | date | data_de_validade | TEXT (ISO 8601) |  |
| motorista | string | motorista | TEXT |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## pedido_cliente  ←  Bubble `pedidosdosclientes` (60 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| alterado por | string | alterado_por | TEXT |  |
| volume | number | volume | REAL |  |
| CALCULADO | boolean | calculado | INTEGER (0/1) |  |
| calcular valor minimo | boolean | calcular_valor_minimo | INTEGER (0/1) |  |
| carregado | boolean | carregado | INTEGER (0/1) |  |
| carregado por | string | carregado_por | TEXT |  |
| Categoria | unknown | categoria | TEXT |  |
| cliente | string | cliente | TEXT |  |
| codigo externo | string | codigo_externo | TEXT |  |
| conferido | boolean | conferido | INTEGER (0/1) |  |
| conferido por: | string | conferido_por | TEXT |  |
| criado por | string | criado_por | TEXT |  |
| cxs | number | cxs | REAL |  |
| data alterada por | string | data_alterada_por | TEXT |  |
| data de entrega | date | data_de_entrega | TEXT (ISO 8601) |  |
| data e hora de cancelamento | date | data_e_hora_de_cancelamento | TEXT (ISO 8601) |  |
| dia | string | dia | TEXT |  |
| edição | number | edicao | REAL |  |
| em separação | boolean | em_separacao | INTEGER (0/1) |  |
| erro encontrado | number | erro_encontrado | REAL |  |
| hora de separação | date | hora_de_separacao | TEXT (ISO 8601) |  |
| importado? | boolean | importado | INTEGER (0/1) |  |
| importado por | string | importado_por | TEXT |  |
| lote food | string | lote_food | TEXT |  |
| numero de pedido SAP | string | numero_de_pedido_sap | TEXT |  |
| numero pedido | string | numero_pedido | TEXT |  |
| pedido | boolean | pedido | INTEGER (0/1) |  |
| pedido rio | boolean | pedido_rio | INTEGER (0/1) |  |
| periodo | number | periodo | REAL |  |
| portal | boolean | portal | INTEGER (0/1) |  |
| preço | number | preco | REAL |  |
| produto | string | produto | TEXT |  |
| produto real | string | produto_real | TEXT |  |
| quantidade em unidades | number | quantidade_em_unidades | REAL |  |
| quantidade nao mecher | number | quantidade_nao_mecher | REAL |  |
| quantidade atendido | number | quantidade_atendido | REAL |  |
| quarentena | boolean | quarentena | INTEGER (0/1) |  |
| rede | string | rede | TEXT |  |
| REGIÃO TEXTO | string | regiao_texto | TEXT |  |
| responsável | string | responsavel | TEXT |  |
| revisado? | boolean | revisado | INTEGER (0/1) |  |
| rota concluida a que horas | date | rota_concluida_a_que_horas | TEXT (ISO 8601) |  |
| rota concluida | boolean | rota_concluida | INTEGER (0/1) |  |
| rota | string | rota | TEXT |  |
| segunda corrigida | boolean | segunda_corrigida | INTEGER (0/1) |  |
| separado | boolean | separado | INTEGER (0/1) |  |
| separado por galpão | string | separado_por_galpao | TEXT |  |
| separado por quem | string | separado_por_quem | TEXT |  |
| separar mesmo assim | boolean | separar_mesmo_assim | INTEGER (0/1) |  |
| sincronizado | boolean | sincronizado | INTEGER (0/1) |  |
| total linha | number | total_linha | REAL |  |
| tratado | boolean | tratado | INTEGER (0/1) |  |
| url_entrega | string | url_entrega | TEXT |  |
| via portal | boolean | via_portal | INTEGER (0/1) |  |
| via whatsapp | boolean | via_whatsapp | INTEGER (0/1) |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## conta_corrente  ←  Bubble `contacorrente` (53 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| Água de coco | number | agua_de_coco | REAL | pivô por tipo de caixa |
| ajudante | string | ajudante | TEXT |  |
| Alteração | boolean | alteracao | INTEGER (0/1) |  |
| audio | string | audio | TEXT |  |
| Bandeja | number | bandeja | REAL | pivô por tipo de caixa |
| código de operação | string | codigo_de_operacao | TEXT |  |
| Caixotão | number | caixotao | REAL | pivô por tipo de caixa |
| calcular ajudante | boolean | calcular_ajudante | INTEGER (0/1) |  |
| calcular motorista | boolean | calcular_motorista | INTEGER (0/1) |  |
| ceasa | boolean | ceasa | INTEGER (0/1) |  |
| Check | string | check | TEXT |  |
| cnpj da empresa que lançou | string | cnpj_da_empresa_que_lancou | TEXT |  |
| confirmação de retorno | boolean | confirmacao_de_retorno | INTEGER (0/1) |  |
| confirmação responsável da loja | boolean | confirmacao_responsavel_da_loja | INTEGER (0/1) |  |
| confirmação do motorista | boolean | confirmacao_do_motorista | INTEGER (0/1) |  |
| cpf | string | cpf | TEXT | dado pessoal (PII) |
| data e hora de entrega | date | data_e_hora_de_entrega | TEXT (ISO 8601) |  |
| distância | number | distancia | REAL |  |
| distancia | number | distancia | REAL |  |
| expedição | string | expedicao | TEXT |  |
| feito por telefone | string | feito_por_telefone | TEXT | dado pessoal (PII) |
| foto de recepção da loja | string | foto_de_recepcao_da_loja | TEXT |  |
| foto | string | foto | TEXT |  |
| HB | number | hb | REAL | pivô por tipo de caixa |
| hora de descarga | date | hora_de_descarga | TEXT (ISO 8601) |  |
| IFCO | number | ifco | REAL | pivô por tipo de caixa |
| isopor | number | isopor | REAL | pivô por tipo de caixa |
| lacre | string | lacre | TEXT |  |
| Liberado | boolean | liberado | INTEGER (0/1) |  |
| Maloqueira | number | maloqueira | REAL | pivô por tipo de caixa |
| motivo da não coleta | string | motivo_da_nao_coleta | TEXT |  |
| motorista | string | motorista | TEXT |  |
| observações de recepção da loja | string | observacoes_de_recepcao_da_loja | TEXT |  |
| Observações e placa | string | observacoes_e_placa | TEXT |  |
| Orgânico laranja | number | organico_laranja | REAL | pivô por tipo de caixa |
| outros | number | outros | REAL | pivô por tipo de caixa |
| permissão da conta | unknown | permissao_da_conta | TEXT | EXCLUIR do APK (sensível) |
| pregados | number | pregados | REAL | pivô por tipo de caixa |
| Quem alterou? | string | quem_alterou | TEXT |  |
| quem lançou colaborador | string | quem_lancou_colaborador | TEXT |  |
| quem lançou | string | quem_lancou | TEXT |  |
| recebido por | string | recebido_por | TEXT |  |
| região | string | regiao | TEXT |  |
| responsável c/l | string | responsavel_c_l | TEXT |  |
| cliente/produtor | string | cliente_produtor | TEXT |  |
| rota | string | rota | TEXT |  |
| token | string | token | TEXT | EXCLUIR do APK (sensível) |
| URL FOTO | string | url_foto | TEXT |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## divergencia_chegada  ←  Bubble `divergencianachegada` (30 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| água de coco chegou | number | agua_de_coco_chegou | REAL | pivô por tipo de caixa |
| Água de coco deveria ter | number | agua_de_coco_deveria_ter | REAL | pivô por tipo de caixa |
| ajudante | string | ajudante | TEXT |  |
| bandeja diferenca | number | bandeja_diferenca | REAL | pivô por tipo de caixa |
| caixotão diferenca | number | caixotao_diferenca | REAL | pivô por tipo de caixa |
| cliente/produtor | string | cliente_produtor | TEXT |  |
| deveria ter bandeja | number | deveria_ter_bandeja | REAL | pivô por tipo de caixa |
| deveria ter caixotão | number | deveria_ter_caixotao | REAL | pivô por tipo de caixa |
| deveria ter maloqueira | number | deveria_ter_maloqueira | REAL | pivô por tipo de caixa |
| diferença água de coco | number | diferenca_agua_de_coco | REAL | pivô por tipo de caixa |
| foi lançado bandeja | number | foi_lancado_bandeja | REAL | pivô por tipo de caixa |
| foi lançado caixotão | number | foi_lancado_caixotao | REAL | pivô por tipo de caixa |
| foi lançado maloqueira | number | foi_lancado_maloqueira | REAL | pivô por tipo de caixa |
| identificação unica | string | identificacao_unica | TEXT |  |
| legumes chegou | number | legumes_chegou | REAL | pivô por tipo de caixa |
| legumes deveria chegar | number | legumes_deveria_chegar | REAL | pivô por tipo de caixa |
| legumes diferença | number | legumes_diferenca | REAL | pivô por tipo de caixa |
| maloqueira diferenca | number | maloqueira_diferenca | REAL | pivô por tipo de caixa |
| responsável | string | responsavel | TEXT |  |
| outros diferenca | number | outros_diferenca | REAL | pivô por tipo de caixa |
| passo anterior | string | passo_anterior | TEXT |  |
| pregado deveria ter | number | pregado_deveria_ter | REAL | pivô por tipo de caixa |
| pregado diferença | number | pregado_diferenca | REAL | pivô por tipo de caixa |
| pregado lançado | number | pregado_lancado | REAL | pivô por tipo de caixa |
| Reclamante | string | reclamante | TEXT |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## recolhimento  ←  Bubble `recolhimentos` (17 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| comunicado | boolean | comunicado | INTEGER (0/1) |  |
| data | date | data | TEXT (ISO 8601) |  |
| ENDEREÇO | string | endereco | TEXT |  |
| FORNECEDOR | string | fornecedor | TEXT |  |
| lista de emails | lista de string | lista_de_emails | tabela filha | dado pessoal (PII); tabela de ligação |
| motivo da não colheta | string | motivo_da_nao_colheta | TEXT |  |
| MOTORISTA | string | motorista | TEXT |  |
| OBJETO | string | objeto | TEXT |  |
| recolhido | boolean | recolhido | INTEGER (0/1) |  |
| ROTA | string | rota | TEXT |  |
| TELEFONE DO FORNECEDOR | string | telefone_do_fornecedor | TEXT | dado pessoal (PII) |
| veiculo | string | veiculo | TEXT |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## erro_nota  ←  Bubble `erronota` (12 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| cnpj do emissor | string | cnpj_do_emissor | TEXT |  |
| feito? | boolean | feito | INTEGER (0/1) |  |
| ip | string | ip | TEXT | dado pessoal (PII) |
| numero da nota | string | numero_da_nota | TEXT |  |
| posição | string | posicao | TEXT |  |
| quem coletou | string | quem_coletou | TEXT |  |
| url | string | url | TEXT |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## foto_canhoto  ←  Bubble `foto_canhoto_entrega` (8 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| id | string | id | TEXT |  |
| imagem | string | imagem | TEXT |  |
| telefone | string | telefone | TEXT | dado pessoal (PII) |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## foto_checkin_checkout  ←  Bubble `fotos_checkin_checkout` (9 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| checkout referente | string | checkout_referente | TEXT |  |
| chekin referente | string | chekin_referente | TEXT |  |
| foto | string | foto | TEXT |  |
| nome da foto | string | nome_da_foto | TEXT |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## posicao_geografica  ←  Bubble `posiçãogeografica` (15 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| códig de operação | string | codig_de_operacao | TEXT |  |
| cliente | string | cliente | TEXT |  |
| latitude | string | latitude | TEXT |  |
| ligado | number | ligado | REAL |  |
| longetude | string | longetude | TEXT |  |
| pessoa | string | pessoa | TEXT |  |
| placa | string | placa | TEXT |  |
| posição | string | posicao | TEXT |  |
| tipo | string | tipo | TEXT |  |
| velocidade atual | number | velocidade_atual | REAL |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## lista_email  ←  Bubble `listadee-mails` (12 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| autorizado insumo | boolean | autorizado_insumo | INTEGER (0/1) |  |
| autorizado materia prima | boolean | autorizado_materia_prima | INTEGER (0/1) |  |
| e-mail | string | e_mail | TEXT | dado pessoal (PII) |
| empresa | string | empresa | TEXT |  |
| lista de cnpj | lista de string | lista_de_cnpj | tabela filha | tabela de ligação |
| pessoa | string | pessoa | TEXT |  |
| setor | string | setor | TEXT |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## check_list_bus  ←  Bubble `check_list_bus` (10 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| data | date | data | TEXT (ISO 8601) |  |
| escala referente | string | escala_referente | TEXT |  |
| feito | boolean | feito | INTEGER (0/1) |  |
| lista de check list | string | lista_de_check_list | TEXT |  |
| motorista | string | motorista | TEXT |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |

## lista_check_list_bus  ←  Bubble `lista_de_check_list_bus` (13 campos)

| Campo Bubble | Tipo Bubble | Coluna sugerida | Tipo SQLite | Tratamento |
|---|---|---|---|---|
| óleo verificado | boolean | oleo_verificado | INTEGER (0/1) |  |
| agua verificado | boolean | agua_verificado | INTEGER (0/1) |  |
| chek list referente bus | string | chek_list_referente_bus | TEXT |  |
| fotos | lista de string | fotos | tabela filha | tabela de ligação |
| onibus | string | onibus | TEXT |  |
| parte elétrica verificado | boolean | parte_eletrica_verificado | INTEGER (0/1) |  |
| Pneu verificado | boolean | pneu_verificado | INTEGER (0/1) |  |
| visual geral | boolean | visual_geral | INTEGER (0/1) |  |
| Created Date | date | bubble_criado_em | TEXT (ISO 8601) |  |
| Modified Date | date | bubble_modificado_em | TEXT (ISO 8601) |  |
| Created By | string | bubble_criado_por | TEXT |  |
| _id | string | bubble_id | TEXT |  |
| Slug | string | slug | TEXT | descartar |



## controle_assinatura  ←  Bubble `controledeassinaturas` (51 campos)

| Campo Bubble | Tipo Bubble |
|---|---|
| assinatura retirada por: | string |
| boleto referente | string |
| codigo do cliente | string |
| Cancelado | boolean |
| cancelado fora do prazo | string |
| cancelado sap | string |
| chave | string |
| CLIENTE/FORNECEDOR | string |
| cnpj da empresa que lançou | string |
| cnpj do emissor | string |
| cobrança | boolean |
| data de atualização SAP | date |
| data de cancelamento | date |
| DATA DE ENTREGA | date |
| data de expiração do token | date |
| data e hora da coleta | date |
| datalog | string |
| encriptografia | string |
| entregue | boolean |
| id do aparelho | string |
| numero pedido SAP | string |
| identificação autentique | string |
| impresso | boolean |
| motivo da não colheta? | string |
| nota | string |
| numero do documento | string |
| numero do pedido do cliente | string |
| Doc_fechado | boolean |
| posição | string |
| quem coletou | string |
| assinado | boolean |
| rede | string |
| REGIÃO DO CLIENTE | string |
| Rejeitado | boolean |
| Rejeitado por: | string |
| responsável | string |
| RESPONSAVEL 2 | string |
| rota | string |
| roteirização alterada | boolean |
| roteirização do dia | number |
| sincronizado | boolean |
| url da autenticação | string |
| valor | number |
| veículo do dia | string |
| vencimento | date |
| via whatsapp | boolean |
| Created Date | date |
| Modified Date | date |
| Created By | string |
| _id | string |
| Slug | string |

## Fora do escopo (09/12/2026)

Estas seções continuam acima só como inventário. Não estão no DDL porque nenhuma página de motorista usa os tipos: `rotadodia`, `jornadas`, `erronota`, `foto_canhoto_entrega`, `fotos_checkin_checkout`, `listadee-mails`.
