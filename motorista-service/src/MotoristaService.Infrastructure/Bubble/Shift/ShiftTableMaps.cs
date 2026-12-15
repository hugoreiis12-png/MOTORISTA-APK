namespace MotoristaService.Infrastructure.Bubble.Shift;

// Tabela do SQLite do APK e, para cada coluna, o campo correspondente no Bubble.
internal sealed record ShiftTableMap(string Table, IReadOnlyDictionary<string, string> Columns);

internal static class ShiftTableMaps
{
    private const string Id = "_id";

    public static ShiftTableMap Partner { get; } = new("parceiro", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["codigo"] = "código", ["nome"] = "Nome", ["funcao"] = "função", ["tipo"] = "tipo",
        ["ativo"] = "ativo", ["regiao"] = "Região", ["rota_setor"] = "rota/setor",
        ["posicao_na_rota"] = "posição na rota", ["telefone"] = "telefone", ["foto"] = "foto",
    });

    public static ShiftTableMap Product { get; } = new("produto", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["codigo"] = "código", ["produto"] = "produto", ["unidade"] = "unidade", ["ean"] = "EAN",
    });

    // Check-out do veículo: é nele que a vistoria de avarias grava as fotos.
    public static ShiftTableMap Checkout { get; } = new("check_out", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["motorista_id"] = "Motorista", ["ajudante_id"] = "Ajudante", ["rota_id"] = "rota",
        ["veiculo_id"] = "veículo", ["data_de_saida"] = "data de saida", ["liberado"] = "liberado?", ["verificado"] = "verificado?",
    });

    public static ShiftTableMap Route { get; } = new("rota", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["nome"] = "nome da rota/setor", ["regiao"] = "região", ["posicao"] = "posição",
        ["hora_ideal_de_saida"] = "hora ideal de saida", ["hora_teto"] = "HORA TETO",
    });

    public static ShiftTableMap Vehicle { get; } = new("veiculo", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["placa"] = "Placa", ["modelo"] = "modelo", ["tipo_bau"] = "Tipo Baú",
    });

    public static ShiftTableMap RouteEnd { get; } = new("fim_de_rota", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["motorista_id"] = "motorista", ["ajudante_id"] = "ajudante", ["rota_id"] = "rota",
        ["veiculo_id"] = "veículo", ["data_de_saida"] = "data de saída",
        ["data_e_hora_de_encerramento"] = "data e hora de encerramento", ["encerrado"] = "encerrado",
        ["verificado"] = "verificado",
    });

    public static ShiftTableMap Schedule { get; } = new("escala", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["motorista_id"] = "Motorista", ["ajudante_id"] = "ajudante", ["rota_id"] = "rota",
        ["veiculo_id"] = "veículo", ["fim_de_rota_id"] = "fim de rota referente", ["data_de_saida"] = "data de saída",
        ["motorista_dobra"] = "motorista dobra?", ["ajudante_dobra"] = "ajudante dobra",
    });

    public static ShiftTableMap CurrentAccount { get; } = new("conta_corrente", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["rota_id"] = "rota", ["motorista_id"] = "motorista", ["ajudante_id"] = "ajudante",
        ["cliente_id"] = "cliente/produtor", ["codigo_de_operacao"] = "código de operação",
        ["data_e_hora_de_entrega"] = "data e hora de entrega", ["hora_de_descarga"] = "hora de descarga",
        ["confirmacao_do_motorista"] = "confirmação do motorista", ["confirmacao_de_retorno"] = "confirmação de retorno",
        ["observacoes_e_placa"] = "Observações e placa", ["bubble_criado_em"] = "Created Date",
    });

    public static ShiftTableMap Pickup { get; } = new("recolhimento", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["data"] = "data", ["endereco_texto"] = "ENDEREÇO", ["fornecedor"] = "FORNECEDOR",
        ["telefone_do_fornecedor"] = "TELEFONE DO FORNECEDOR", ["objeto"] = "OBJETO", ["motorista_id"] = "MOTORISTA",
        ["rota_id"] = "ROTA", ["veiculo_id"] = "veiculo", ["recolhido"] = "recolhido",
        ["motivo_da_nao_colheta"] = "motivo da não colheta",
    });

    public static ShiftTableMap Signature { get; } = new("controle_assinatura", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["numero_do_documento"] = "numero do documento", ["nota"] = "nota",
        ["cliente_id"] = "CLIENTE/FORNECEDOR", ["rota_id"] = "rota", ["data_de_entrega"] = "DATA DE ENTREGA",
        ["roteirizacao_do_dia"] = "roteirização do dia", ["entregue"] = "entregue", ["assinado"] = "assinado",
        ["cancelado"] = "Cancelado",
    });

    public static ShiftTableMap CustomerOrder { get; } = new("pedido_cliente", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["numero_pedido"] = "numero pedido", ["cliente_id"] = "cliente", ["produto_id"] = "produto",
        ["rota_id"] = "rota", ["data_de_entrega"] = "data de entrega", ["cxs"] = "cxs",
        ["quantidade_em_unidades"] = "quantidade em unidades", ["url_entrega"] = "url_entrega",
    });

    public static ShiftTableMap LicenseValidity { get; } = new("validade_carteira", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["motorista_id"] = "motorista", ["data_de_validade"] = "data de validade",
        ["data_de_aviso_1"] = "data de aviso 1", ["data_aviso_2"] = "data aviso 2",
        ["aviso_1_ok"] = "aviso 1 ok?", ["aviso_2_ok"] = "aviso 2 ok?",
    });
}
