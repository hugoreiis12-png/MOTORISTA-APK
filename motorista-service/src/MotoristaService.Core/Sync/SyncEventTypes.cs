// Core domain da aplicação, responsável por representar os tipos de eventos de sincronização
namespace MotoristaService.Core.Sync;

public static class SyncEventTypes
{
    public const string CashBoxReturn = "retorno_caixa";
    public const string StoreReturnConfirmed = "retorno_loja_confirmado";
    public const string ReturnRegistered = "retorno_registrado";
    public const string DeliveryConfirmed = "entrega_confirmada";
    public const string ArrivalDivergence = "divergencia_registrada";
    public const string PickupDone = "recolhimento_feito";
    public const string ReceiptDelivered = "canhoto_entregue";
    public const string ReceiptPhotographed = "canhoto_fotografado";
    public const string RouteClosed = "rota_encerrada";
    public const string OrderDeliveryPhoto = "foto_entrega_pedido";
    public const string LicenseNoticeRead = "aviso_carteira_lido";
    public const string BusChecklist = "checklist_onibus";
    public const string VehicleInspection = "vistoria_registrada";

    public static IReadOnlySet<string> Supported { get; } = new HashSet<string>
    {
        CashBoxReturn,
        StoreReturnConfirmed,
        ReturnRegistered,
        DeliveryConfirmed,
        ArrivalDivergence,
        PickupDone,
        ReceiptDelivered,
        ReceiptPhotographed,
        RouteClosed,
        OrderDeliveryPhoto,
        LicenseNoticeRead,
        BusChecklist,
        VehicleInspection,
    };
}
