namespace MotoristaService.Infrastructure.Bubble;

// Nomes dos tipos na Data API do Bubble (os mesmos do swagger).
internal static class BubbleTypes
{
    public const string User = "user";
    public const string Partner = "cadastrodeparceiroseusuários";
    public const string Route = "cadastroderotas";
    public const string Vehicle = "cadastrodeveículos";
    public const string Product = "cadastrodeprodutosvenda";
    public const string Schedule = "escala";
    public const string RouteEnd = "fimderota";
    public const string CurrentAccount = "contacorrente";
    // A privacidade do Bubble libera o registro criado pela API para quem tem o mesmo CNPJ.
    public const string CompanyDocumentField = "cnpj da empresa que lançou";
    public const string ArrivalDivergence = "divergencianachegada";
    public const string Pickup = "recolhimentos";
    public const string Signature = "controledeassinaturas";
    public const string InvoiceError = "erronota";
    public const string CustomerOrder = "pedidosdosclientes";
    public const string LicenseValidity = "datadevalidadedacarteirademotorista";
    public const string BusChecklistItem = "lista_de_check_list_bus";
    public const string Position = "posiçãogeografica";
    public const string Checkout = "checkout";
    public const string InspectionPhoto = "fotos_checkin_checkout";

    public const string CreatorField = "Created By";
    public const string CustomerPermission = "Cliente";

    // Campo texto criado para a API em divergencia na chegada, lista_de_check_list_bus, posição geografica e conta corrente.
    // Não usar "identificação unica": ela guarda o id da conta corrente e a página logistica filtra por ela.
    public const string EventIdField = "evento_id";
}
