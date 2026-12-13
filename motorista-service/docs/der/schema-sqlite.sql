-- MOTORISTA: esquema SQLite do APK (projeção relacional do modelo Bubble).
-- Origem: design exportado do editor do app comprover (version-test) + swagger ao vivo, 09/12/2026.
-- Escopo: tipos que as páginas "motorista" e "motorista_onibus" leem ou escrevem (ver DER-motorista.md).
-- Convenções:
--   * bubble_id = _id do Bubble. Tabelas locais usam TEXT (UUID).
--   * Booleanos = INTEGER 0/1. Datas = TEXT ISO 8601. Números do Bubble = REAL.
--   * *_id = referência tipada no design do Bubble (guarda o _id do alvo).
--   * FK declarada quando o alvo vem no pacote do turno. Referências de auditoria
--     (quem lançou, quem alterou, criado por...) ficam sem FK: o alvo pode não estar no aparelho.
--   * A sincronização insere pais antes de filhos (parceiro, rota, veiculo antes do resto).
-- Ativar FKs em cada conexão: PRAGMA foreign_keys = ON;

PRAGMA foreign_keys = ON;

-- ===== Local (existe só no APK) =====

CREATE TABLE IF NOT EXISTS pacote_dados (
  id TEXT PRIMARY KEY,                       -- id do pacote (gerado pelo servidor)
  organization_id TEXT NOT NULL,
  operation_id TEXT NOT NULL,
  branch_id TEXT NOT NULL,
  driver_id TEXT NOT NULL,
  device_id TEXT NOT NULL,
  route_id TEXT,
  package_version INTEGER NOT NULL,
  pacote_assinado TEXT NOT NULL,             -- campo "pacote" do pull; devolvido sem alteração a cada envio
  generated_at TEXT NOT NULL,
  expires_at TEXT NOT NULL,                  -- generated_at + 48h (regra do servidor)
  status TEXT NOT NULL CHECK (status IN ('ativo', 'expirado', 'revogado'))
);

CREATE TABLE IF NOT EXISTS sync_estado (
  id INTEGER PRIMARY KEY CHECK (id = 1),     -- linha única
  pacote_id TEXT REFERENCES pacote_dados (id),
  cursor_sync TEXT,                          -- cursor do último pull
  ultimo_evento_confirmado_id TEXT,
  atualizado_em TEXT
);

CREATE TABLE IF NOT EXISTS evento_pendente (
  id TEXT PRIMARY KEY,                       -- UUID gerado no aparelho (idempotência)
  pacote_id TEXT NOT NULL REFERENCES pacote_dados (id),
  tipo TEXT NOT NULL,                        -- ex.: retorno_caixa
  sequencia INTEGER NOT NULL,                -- ordem local de envio
  ocorrido_em TEXT NOT NULL,                 -- relógio do aparelho (não confiável para auditoria)
  payload TEXT NOT NULL CHECK (json_valid (payload)),
  status TEXT NOT NULL CHECK (status IN ('pendente', 'enviado', 'aceito', 'repetido', 'recusado')),
  tentativas INTEGER NOT NULL DEFAULT 0,
  motivo TEXT,                               -- motivo de recusa, mostrado ao motorista
  criado_em TEXT NOT NULL,
  UNIQUE (pacote_id, sequencia)
);

CREATE TABLE IF NOT EXISTS arquivo_pendente (
  id TEXT PRIMARY KEY,
  evento_id TEXT REFERENCES evento_pendente (id),
  tipo TEXT NOT NULL CHECK (tipo IN ('foto', 'audio', 'assinatura')),
  content_type TEXT NOT NULL DEFAULT 'image/jpeg',
  caminho_local TEXT NOT NULL,
  hash_sha256 TEXT NOT NULL,
  status TEXT NOT NULL CHECK (status IN ('pendente', 'enviado', 'erro')),
  arquivo_remoto_id TEXT,                    -- id devolvido pelo POST /v1/arquivos
  url_remota TEXT,                            -- URL incluída no payload antes do push associado
  criado_em TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS ponto_gps (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  pacote_id TEXT NOT NULL REFERENCES pacote_dados (id),
  latitude REAL NOT NULL,
  longitude REAL NOT NULL,
  velocidade REAL,
  ocorrido_em TEXT NOT NULL,
  lote_id TEXT,                              -- gravado antes do envio; o reenvio usa o mesmo lote
  status TEXT NOT NULL CHECK (status IN ('pendente', 'enviado'))
);

CREATE INDEX IF NOT EXISTS ix_ponto_gps_status ON ponto_gps (status);

-- ===== Catálogos (no Bubble são colunas boolean/number, não tabelas) =====

CREATE TABLE IF NOT EXISTS tipo_caixa (
  codigo TEXT PRIMARY KEY,
  descricao TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS checklist_item (
  codigo TEXT PRIMARY KEY,
  descricao TEXT NOT NULL
);

-- ===== Cadastros: cópia do Bubble, somente leitura no APK =====

CREATE TABLE IF NOT EXISTS endereco (
  bubble_id TEXT PRIMARY KEY,                -- GeographicAddress (tipo nativo do Bubble)
  descricao TEXT,                            -- SUPOSIÇÃO: campos do GeographicAddress não aparecem no swagger
  latitude REAL,                             -- SUPOSIÇÃO
  longitude REAL                             -- SUPOSIÇÃO
);

CREATE TABLE IF NOT EXISTS parceiro (
  bubble_id TEXT PRIMARY KEY,                -- cadastro de parceiros e usuários
  codigo TEXT,                               -- código
  nome TEXT,                                 -- Nome
  funcao TEXT,                               -- função
  tipo TEXT,                                 -- tipo (option set)
  ativo INTEGER CHECK (ativo IN (0, 1)),     -- ativo
  admin INTEGER CHECK (admin IN (0, 1)),     -- admin
  ceasa INTEGER CHECK (ceasa IN (0, 1)),     -- ceasa
  regiao TEXT,                               -- Região
  regiao_texto TEXT,                         -- região texto
  rota_setor TEXT,                           -- rota/setor
  rota_alternativa TEXT,                     -- rota alternativa
  posicao_na_rota REAL,                      -- posição na rota
  endereco_id TEXT REFERENCES endereco (bubble_id), -- endereço (GeographicAddress)
  cpf TEXT,                                  -- Cpf (PII)
  telefone TEXT,                             -- telefone (PII)
  telefone_de_emergencia TEXT,               -- telefone de emergencia (PII)
  email TEXT,                                -- email (PII)
  foto TEXT,                                 -- foto
  bubble_criado_em TEXT,                     -- Created Date
  bubble_modificado_em TEXT                  -- Modified Date
  -- EXCLUÍDOS do APK: senha, senha provisoria, digital, documento encriptografado, doc, permissão.
);

CREATE TABLE IF NOT EXISTS produto (
  bubble_id TEXT PRIMARY KEY,                -- cadastro de produtos venda
  codigo TEXT,                               -- código
  produto TEXT,                              -- produto
  produto_real TEXT,                         -- produto real
  setor TEXT,                                -- setor
  linha TEXT,                                -- linha
  classificacao TEXT,                        -- classificação
  unidade TEXT,                              -- unidade (option set)
  tipo TEXT,                                 -- tipo (option set)
  categoria TEXT,                            -- Categoria (option set)
  capacidade REAL,                           -- capacidade
  minimo_de_venda REAL,                      -- minimo de venda
  unidades_em_unidade_minima_de_venda REAL,  -- unidades em unidade minima de venda
  quantidade_na_caixa_tipo_maloqueira REAL,  -- quantidade na caixa tipo maloqueira
  ordem REAL,                                -- ORDEM
  ean TEXT,                                  -- EAN
  foto TEXT                                  -- foto
);

CREATE TABLE IF NOT EXISTS rota (
  bubble_id TEXT PRIMARY KEY,                -- cadastro de rotas
  nome TEXT,                                 -- nome da rota/setor
  regiao TEXT,                               -- região (option set Região)
  posicao REAL,                              -- posição
  quantidade REAL,                           -- quantidade
  hora_ideal_de_saida REAL,                  -- hora ideal de saida
  hora_teto REAL,                            -- HORA TETO
  diaria REAL,                               -- diaria
  custo_estimado REAL,                       -- custo estimado
  data_rota_padrao TEXT,                     -- data rota padrão
  telefone TEXT                              -- Telefone (PII)
);

CREATE TABLE IF NOT EXISTS veiculo (
  bubble_id TEXT PRIMARY KEY,                -- cadastro de veículos
  placa TEXT,                                -- Placa
  marca TEXT,                                -- Marca (option set)
  modelo TEXT,                               -- modelo
  modulo TEXT,                               -- modulo
  cor TEXT,                                  -- cor
  ano_de_fabricacao TEXT,                    -- Ano de fabricação
  capacidade_de_carga REAL,                  -- capacidade de carga
  cubagem_litros REAL,                       -- cubagem litros
  empresa_ou_produtor_id TEXT,               -- empresa ou produtor (-> parceiro; sem FK)
  id_rastreador TEXT,                        -- id rastreador
  matricula_sap TEXT,                        -- matricula SAP
  preventiva_a_cada_kms REAL,                -- preventiva a cada kms
  tipo_bau TEXT,                             -- Tipo Baú
  status TEXT,                               -- Status (option set)
  tipo_de_movimentacao TEXT,                 -- tipo de movimentação (option set)
  rota_id TEXT REFERENCES rota (bubble_id)   -- rota
);

-- ===== Clientes do popup de retorno (todos os da conta, como na página) =====

CREATE TABLE IF NOT EXISTS cliente_retorno (
  cliente_id TEXT PRIMARY KEY,               -- cadastro de parceiros e usuários (sem FK: nem todos vêm em parceiro)
  codigo TEXT,                               -- código
  nome TEXT,                                 -- Nome
  latitude REAL,                             -- endereço (lat), para o limite de 2 km
  longitude REAL                             -- endereço (lng)
);

-- ===== Escala, fim de rota, check-out =====

CREATE TABLE IF NOT EXISTS fim_de_rota (
  bubble_id TEXT PRIMARY KEY,                -- fim de rota
  motorista_id TEXT REFERENCES parceiro (bubble_id), -- motorista
  ajudante_id TEXT REFERENCES parceiro (bubble_id),  -- ajudante
  rota_id TEXT REFERENCES rota (bubble_id),          -- rota
  veiculo_id TEXT REFERENCES veiculo (bubble_id),    -- veículo
  data_de_saida TEXT,                        -- data de saída
  data_e_hora_de_encerramento TEXT,          -- data e hora de encerramento (escrito pela página)
  encerrado INTEGER CHECK (encerrado IN (0, 1)),     -- encerrado (escrito pela página)
  verificado INTEGER CHECK (verificado IN (0, 1))
);

CREATE TABLE IF NOT EXISTS escala (
  bubble_id TEXT PRIMARY KEY,                -- escala
  motorista_id TEXT REFERENCES parceiro (bubble_id), -- Motorista
  ajudante_id TEXT REFERENCES parceiro (bubble_id),  -- ajudante
  rota_id TEXT REFERENCES rota (bubble_id),          -- rota
  veiculo_id TEXT REFERENCES veiculo (bubble_id),    -- veículo
  fim_de_rota_id TEXT REFERENCES fim_de_rota (bubble_id), -- fim de rota referente
  data_de_saida TEXT,                        -- data de saída
  motorista_dobra INTEGER CHECK (motorista_dobra IN (0, 1)), -- motorista dobra?
  ajudante_dobra INTEGER CHECK (ajudante_dobra IN (0, 1)),   -- ajudante dobra
  criado_por_id TEXT                         -- criado por (-> parceiro; auditoria, sem FK)
);

CREATE TABLE IF NOT EXISTS check_out (
  bubble_id TEXT PRIMARY KEY,                -- check out
  motorista_id TEXT REFERENCES parceiro (bubble_id), -- Motorista
  ajudante_id TEXT REFERENCES parceiro (bubble_id),  -- Ajudante
  rota_id TEXT REFERENCES rota (bubble_id),          -- rota
  veiculo_id TEXT REFERENCES veiculo (bubble_id),    -- veículo
  km_de_saida REAL,                          -- km de saída
  numero_do_trava TEXT,                      -- número do trava
  numero_do_lacre TEXT,                      -- numero do lacre
  numero_do_carrinho REAL,                   -- numero do carrinho
  data_de_saida TEXT,                        -- data de saida
  chegada TEXT,                              -- chegada
  pontos_do_motorista REAL,                  -- pontos do motorista
  ano_do_documento TEXT,                     -- ano do documento
  observacoes_admi TEXT,                     -- Observações admi
  observacoes_veiculo TEXT,                  -- Observações Veículo
  liberado INTEGER CHECK (liberado IN (0, 1)),   -- liberado?
  verificado INTEGER CHECK (verificado IN (0, 1)) -- verificado?
  -- Os 28 itens de checklist (booleanos) ficam em check_out_item, não em colunas.
);

CREATE TABLE IF NOT EXISTS check_out_item (
  check_out_id TEXT NOT NULL REFERENCES check_out (bubble_id),
  item_codigo TEXT NOT NULL REFERENCES checklist_item (codigo),
  conforme INTEGER NOT NULL CHECK (conforme IN (0, 1)),  -- valor do booleano do Bubble
  PRIMARY KEY (check_out_id, item_codigo)
);

CREATE TABLE IF NOT EXISTS validade_carteira (
  bubble_id TEXT PRIMARY KEY,                -- data de validade da carteira de motorista
  motorista_id TEXT REFERENCES parceiro (bubble_id), -- motorista
  data_de_validade TEXT,                     -- data de validade
  data_de_aviso_1 TEXT,                      -- data de aviso 1
  data_aviso_2 TEXT,                         -- data aviso 2
  aviso_1_ok INTEGER CHECK (aviso_1_ok IN (0, 1)), -- aviso 1 ok? (escrito pela página)
  aviso_2_ok INTEGER CHECK (aviso_2_ok IN (0, 1))  -- aviso 2 ok? (escrito pela página)
);

-- ===== Pedidos =====

CREATE TABLE IF NOT EXISTS pedido_cliente (
  bubble_id TEXT PRIMARY KEY,                -- pedidos dos clientes (60 campos; subconjunto do APK)
  numero_pedido TEXT,                        -- numero pedido
  numero_de_pedido_sap TEXT,                 -- numero de pedido SAP
  codigo_externo TEXT,                       -- codigo externo
  cliente_id TEXT REFERENCES parceiro (bubble_id), -- cliente
  produto_id TEXT REFERENCES produto (bubble_id),  -- produto
  rota_id TEXT REFERENCES rota (bubble_id),        -- rota
  dia TEXT,                                  -- dia
  data_de_entrega TEXT,                      -- data de entrega
  periodo REAL,                              -- periodo
  volume REAL,                               -- volume
  cxs REAL,                                  -- cxs
  quantidade_em_unidades REAL,               -- quantidade em unidades
  quantidade_atendido REAL,                  -- quantidade atendido
  preco REAL,                                -- preço
  total_linha REAL,                          -- total linha
  separado INTEGER CHECK (separado IN (0, 1)),       -- separado
  carregado INTEGER CHECK (carregado IN (0, 1)),     -- carregado
  conferido INTEGER CHECK (conferido IN (0, 1)),     -- conferido
  rota_concluida INTEGER CHECK (rota_concluida IN (0, 1)), -- rota concluida
  url_entrega TEXT,                          -- url_entrega (escrito pela página)
  data_e_hora_de_cancelamento TEXT           -- data e hora de cancelamento
);

-- ===== Operação: conta corrente (movimento de caixas e entregas) =====

CREATE TABLE IF NOT EXISTS conta_corrente (
  bubble_id TEXT PRIMARY KEY,                -- conta corrente (criada e alterada pela página)
  rota_id TEXT REFERENCES rota (bubble_id),          -- rota
  motorista_id TEXT REFERENCES parceiro (bubble_id), -- motorista
  ajudante_id TEXT REFERENCES parceiro (bubble_id),  -- ajudante
  cliente_id TEXT REFERENCES parceiro (bubble_id),   -- cliente/produtor (chave interna "responsável")
  responsavel_cl_id TEXT,                    -- responsável c/l (-> parceiro; sem FK)
  endereco_check_id TEXT REFERENCES endereco (bubble_id), -- Check (GeographicAddress)
  regiao TEXT,                               -- região (option set)
  expedicao TEXT,                            -- expedição (option set)
  codigo_de_operacao TEXT,                   -- código de operação
  distancia REAL,                            -- distância (o Bubble tem também "distancia": unificados)
  hora_de_descarga TEXT,                     -- hora de descarga
  data_e_hora_de_entrega TEXT,               -- data e hora de entrega
  lacre TEXT,                                -- lacre
  motivo_da_nao_coleta TEXT,                 -- motivo da não coleta
  observacoes_de_recepcao_da_loja TEXT,      -- observações de recepção da loja
  observacoes_e_placa TEXT,                  -- Observações e placa
  recebido_por_id TEXT,                      -- recebido por (-> parceiro; sem FK)
  feito_por_telefone TEXT,                   -- feito por telefone (PII)
  quem_lancou_id TEXT,                       -- quem lançou (-> parceiro; auditoria, sem FK)
  quem_lancou_colaborador_id TEXT,           -- quem lançou colaborador (-> COLABORADORES; sem FK)
  cnpj_da_empresa_que_lancou TEXT,           -- cnpj da empresa que lançou
  quem_alterou_id TEXT,                      -- Quem alterou? (-> parceiro; auditoria, sem FK)
  confirmacao_de_retorno INTEGER CHECK (confirmacao_de_retorno IN (0, 1)),
  confirmacao_do_motorista INTEGER CHECK (confirmacao_do_motorista IN (0, 1)),
  confirmacao_responsavel_da_loja INTEGER CHECK (confirmacao_responsavel_da_loja IN (0, 1)),
  liberado INTEGER CHECK (liberado IN (0, 1)),          -- Liberado
  alteracao INTEGER CHECK (alteracao IN (0, 1)),        -- Alteração
  calcular_motorista INTEGER CHECK (calcular_motorista IN (0, 1)),
  calcular_ajudante INTEGER CHECK (calcular_ajudante IN (0, 1)),
  ceasa INTEGER CHECK (ceasa IN (0, 1)),
  audio TEXT,                                -- audio (arquivo)
  foto TEXT,                                 -- foto (imagem)
  url_foto TEXT,                             -- URL FOTO
  foto_de_recepcao_da_loja TEXT,             -- foto de recepção da loja
  bubble_criado_em TEXT,                     -- Created Date (data operacional do movimento)
  bubble_modificado_em TEXT                  -- Modified Date
  -- EXCLUÍDOS do APK: token e permissão da conta (sensíveis), cpf (PII; use motorista_id).
);

CREATE TABLE IF NOT EXISTS conta_corrente_caixa (
  conta_corrente_id TEXT NOT NULL REFERENCES conta_corrente (bubble_id),
  tipo_caixa_codigo TEXT NOT NULL REFERENCES tipo_caixa (codigo),
  quantidade REAL NOT NULL,                  -- valor da coluna do tipo de caixa no Bubble
  PRIMARY KEY (conta_corrente_id, tipo_caixa_codigo)
);

CREATE TABLE IF NOT EXISTS divergencia_chegada (
  bubble_id TEXT PRIMARY KEY,                -- divergencia na chegada (criada pela página)
  identificacao_unica TEXT,                  -- identificação unica
  cliente_id TEXT REFERENCES parceiro (bubble_id),  -- cliente/produtor
  ajudante_id TEXT REFERENCES parceiro (bubble_id), -- ajudante
  responsavel_id TEXT,                       -- responsável (-> parceiro; sem FK)
  reclamante_id TEXT,                        -- Reclamante (-> parceiro; sem FK)
  passo_anterior TEXT,                       -- passo anterior
  bubble_criado_em TEXT
);

-- Uma linha por tipo de caixa. Nem todo tipo tem as 4 medidas: campos ausentes ficam NULL.
--   deveria_ter  <- "deveria ter X" / "X deveria ter" / "legumes deveria chegar"
--   lancado      <- "foi lançado X" (bandeja, caixotão, maloqueira) / "pregado lançado"
--   chegou       <- "X chegou" (água de coco, legumes)
--   diferenca    <- "X diferença" / "X diferenca"
CREATE TABLE IF NOT EXISTS divergencia_caixa (
  divergencia_id TEXT NOT NULL REFERENCES divergencia_chegada (bubble_id),
  tipo_caixa_codigo TEXT NOT NULL REFERENCES tipo_caixa (codigo),
  deveria_ter REAL,
  lancado REAL,
  chegou REAL,
  diferenca REAL,
  PRIMARY KEY (divergencia_id, tipo_caixa_codigo)
);

-- ===== Recolhimento =====

CREATE TABLE IF NOT EXISTS recolhimento (
  bubble_id TEXT PRIMARY KEY,                -- RECOLHIMENTOS (página altera "recolhido")
  data TEXT,                                 -- data
  endereco_texto TEXT,                       -- ENDEREÇO (texto)
  fornecedor TEXT,                           -- FORNECEDOR
  telefone_do_fornecedor TEXT,               -- TELEFONE DO FORNECEDOR (PII)
  objeto TEXT,                               -- OBJETO
  motorista_id TEXT REFERENCES parceiro (bubble_id), -- MOTORISTA
  rota_id TEXT REFERENCES rota (bubble_id),          -- ROTA
  veiculo_id TEXT REFERENCES veiculo (bubble_id),    -- veiculo
  motivo_da_nao_colheta TEXT,                -- motivo da não colheta (grafia do Bubble)
  recolhido INTEGER CHECK (recolhido IN (0, 1)),
  comunicado INTEGER CHECK (comunicado IN (0, 1))
  -- lista de emails fica no servidor (comunicação ao fornecedor é do backend).
);

-- ===== Canhoto: "controle de assinaturas" (interno controle_de_canhotos; swagger controledeassinaturas) =====

CREATE TABLE IF NOT EXISTS controle_assinatura (
  bubble_id TEXT PRIMARY KEY,                -- controle de assinaturas (página altera "entregue")
  numero_do_documento TEXT,                  -- numero do documento
  nota TEXT,                                 -- nota
  numero_pedido_sap TEXT,                    -- numero pedido SAP
  numero_do_pedido_do_cliente TEXT,          -- numero do pedido do cliente
  codigo_do_cliente TEXT,                    -- codigo do cliente
  cliente_id TEXT REFERENCES parceiro (bubble_id),   -- CLIENTE/FORNECEDOR
  rota_id TEXT REFERENCES rota (bubble_id),          -- rota
  veiculo_do_dia_id TEXT REFERENCES veiculo (bubble_id), -- veículo do dia
  responsavel_id TEXT,                       -- responsável (-> parceiro; sem FK)
  quem_coletou_id TEXT,                      -- quem coletou (-> parceiro; sem FK)
  assinatura_retirada_por_id TEXT,           -- assinatura retirada por: (-> parceiro; sem FK)
  regiao_do_cliente TEXT,                    -- REGIÃO DO CLIENTE (option set)
  data_de_entrega TEXT,                      -- DATA DE ENTREGA
  data_e_hora_da_coleta TEXT,                -- data e hora da coleta
  posicao TEXT,                              -- posição (texto no Bubble)
  id_do_aparelho TEXT,                       -- id do aparelho
  motivo_da_nao_colheta TEXT,                -- motivo da não colheta?
  url_da_autenticacao TEXT,                  -- url da autenticação
  roteirizacao_do_dia REAL,                  -- roteirização do dia (ordem na rota)
  entregue INTEGER CHECK (entregue IN (0, 1)),       -- entregue (escrito pela página)
  assinado INTEGER CHECK (assinado IN (0, 1)),       -- assinado
  impresso INTEGER CHECK (impresso IN (0, 1)),       -- impresso
  cancelado INTEGER CHECK (cancelado IN (0, 1)),     -- Cancelado
  rejeitado INTEGER CHECK (rejeitado IN (0, 1)),     -- Rejeitado
  doc_fechado INTEGER CHECK (doc_fechado IN (0, 1))  -- Doc_fechado
  -- EXCLUÍDOS do APK: chave, encriptografia, data de expiração do token (segredos);
  -- valor, boleto referente, cobrança, vencimento (financeiro).
);

-- ===== GPS e posição (a página cria; alto volume) =====

CREATE TABLE IF NOT EXISTS posicao_geografica (
  bubble_id TEXT PRIMARY KEY,                -- posição geografica
  codig_de_operacao TEXT,                    -- códig de operação (grafia do Bubble)
  cliente_id TEXT REFERENCES parceiro (bubble_id), -- cliente
  pessoa_id TEXT REFERENCES parceiro (bubble_id),  -- pessoa
  placa TEXT,                                -- placa
  latitude TEXT,                             -- latitude (string no Bubble: converter para REAL no sync)
  longetude TEXT,                            -- longetude (grafia do Bubble; string: converter)
  endereco_id TEXT REFERENCES endereco (bubble_id), -- posição (GeographicAddress)
  tipo TEXT,                                 -- tipo
  velocidade_atual REAL,                     -- velocidade atual
  ligado REAL,                               -- ligado (number no Bubble; semântica a confirmar)
  bubble_criado_em TEXT
);

CREATE INDEX IF NOT EXISTS ix_posicao_geografica_criado ON posicao_geografica (bubble_criado_em);

-- ===== Checklist de ônibus (página motorista_onibus) =====

CREATE TABLE IF NOT EXISTS check_list_bus (
  bubble_id TEXT PRIMARY KEY,                -- check_list_bus
  data TEXT,                                 -- data
  escala_onibus_id TEXT,                     -- escala referente (-> escala onibus; não modelado, sem FK)
  feito INTEGER CHECK (feito IN (0, 1)),     -- feito
  motorista_id TEXT REFERENCES parceiro (bubble_id) -- motorista
  -- "lista de check list" é o inverso de lista_check_list_bus.check_list_bus_id: não duplicado.
);

CREATE TABLE IF NOT EXISTS lista_check_list_bus (
  bubble_id TEXT PRIMARY KEY,                -- lista_de_check_list_bus (criada pela página)
  onibus_id TEXT REFERENCES veiculo (bubble_id),            -- onibus
  check_list_bus_id TEXT REFERENCES check_list_bus (bubble_id), -- chek list referente bus
  oleo_verificado INTEGER CHECK (oleo_verificado IN (0, 1)),       -- óleo verificado
  agua_verificado INTEGER CHECK (agua_verificado IN (0, 1)),       -- agua verificado
  parte_eletrica_verificado INTEGER CHECK (parte_eletrica_verificado IN (0, 1)), -- parte elétrica verificado
  pneu_verificado INTEGER CHECK (pneu_verificado IN (0, 1)),       -- Pneu verificado
  visual_geral INTEGER CHECK (visual_geral IN (0, 1))              -- visual geral
);

CREATE TABLE IF NOT EXISTS lista_check_list_bus_foto (
  lista_check_list_bus_id TEXT NOT NULL REFERENCES lista_check_list_bus (bubble_id),
  foto_url TEXT NOT NULL,                    -- fotos (lista)
  PRIMARY KEY (lista_check_list_bus_id, foto_url)
);

-- ===== Sementes dos catálogos =====

INSERT OR IGNORE INTO tipo_caixa (codigo, descricao) VALUES
  ('bandeja', 'Bandeja'),
  ('caixotao', 'Caixotão'),
  ('maloqueira', 'Maloqueira'),
  ('pregados', 'Pregados'),
  ('outros', 'Outros'),
  ('agua_de_coco', 'Água de coco'),
  ('hb', 'HB'),
  ('ifco', 'IFCO'),
  ('isopor', 'Isopor'),
  ('organico_laranja', 'Orgânico laranja'),
  ('legumes', 'Legumes (só em divergência)');

INSERT OR IGNORE INTO checklist_item (codigo, descricao) VALUES
  ('alavanca_de_forca', 'Alavanca de força'),
  ('carregador', 'carregador'),
  ('carrinho', 'carrinho'),
  ('celular', 'celular'),
  ('chave_de_rodas', 'Chave de rodas'),
  ('chaves_da_loja', 'chaves da loja'),
  ('condicoes_do_carregador', 'condições do carregador'),
  ('condicoes_do_celular', 'condições do celular'),
  ('condicoes_do_estepe', 'condições do estepe'),
  ('documento_do_veiculo', 'Documento do veículo'),
  ('estepe', 'estepe'),
  ('extintor', 'extintor'),
  ('folha_de_ponto_do_ajudante', 'folha de ponto do ajudante'),
  ('lacre', 'lacre'),
  ('limpeza_da_cabine', 'limpeza da cabine'),
  ('macaco', 'Macaco'),
  ('molas_dianteiras', 'Molas dianteiras'),
  ('molas_traseiras', 'Molas trazeiras'),
  ('notas_fiscais', 'notas fiscais'),
  ('parte_eletrica', 'parte elétrica'),
  ('pasta', 'pasta'),
  ('pneus_dianteiros', 'Pneus Dianteiros'),
  ('pneus_traseiros', 'Pneus trazeiros'),
  ('portaria', 'portaria'),
  ('romaneio_de_entrega', 'Romaneio de entrega'),
  ('tacografo', 'tacógrafo'),
  ('trava_palet', 'trava palet'),
  ('triangulo', 'triângulo');
