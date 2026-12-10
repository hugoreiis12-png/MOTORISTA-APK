namespace MotoristaService.Infrastructure.Bubble;

// Nomes dos tipos na Data API do Bubble (os mesmos do swagger).
internal static class BubbleTypes
{
    public const string Partner = "cadastrodeparceiroseusuários";
    public const string Route = "cadastroderotas";
    public const string Vehicle = "cadastrodeveículos";
    public const string Product = "cadastrodeprodutosvenda";
    public const string Schedule = "escala";
    public const string RouteEnd = "fimderota";
    public const string DailyRoute = "rotadodiadocadastrodeparceiroseusuario";
    public const string CurrentAccount = "contacorrente";
    public const string ArrivalDivergence = "divergencianachegada";
    public const string Pickup = "recolhimentos";
    public const string Signature = "controledeassinaturas";
    public const string CustomerOrder = "pedidosdosclientes";
    public const string LicenseValidity = "datadevalidadedacarteirademotorista";
    public const string BusChecklistItem = "lista_de_check_list_bus";
    public const string Position = "posiçãogeografica";
    public const string DriverFile = "arquivo_motorista";

    // Campo texto criado para a API em divergencia na chegada, lista_de_check_list_bus e posição geografica.
    // Não usar "identificação unica": ela guarda o id da conta corrente e a página logistica filtra por ela.
    public const string EventIdField = "evento_id";
}
