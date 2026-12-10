using MotoristaService.Core.Sync;

namespace MotoristaService.Api.Web;

// Texto pronto para a página mostrar ao motorista.
public static class WebEventMessages
{
    private static readonly IReadOnlyDictionary<string, string> ByReason = new Dictionary<string, string>
    {
        ["payload_invalido"] = "Há dados faltando ou inválidos. Confira e tente de novo.",
        ["fora_do_pacote"] = "Este cliente ou registro não faz parte do seu acesso.",
        ["funcao_nao_definida"] = "Seu cadastro está sem função (Motorista ou Ajudante). Procure a logística.",
        ["longe_do_cliente"] = "Você está a mais de 2 km do cliente.",
        ["retorno_lancado_pela_loja"] = "A loja já lançou um retorno para este cliente. Procure a logística.",
        ["conta_sem_cnpj"] = "A conta da empresa está sem CNPJ. Procure a logística.",
        ["foto_obrigatoria"] = "A foto é obrigatória para esta entrega.",
        ["nota_nao_encontrada"] = "Foto recebida, mas a nota não foi encontrada. A logística vai conferir.",
        ["baixa_parcial"] = "Registrado, mas parte da baixa falhou. Avise a logística e não lance de novo.",
        [SyncRejectionReasons.DriverNotAllowed] = "Motorista não encontrado ou inativo. Procure a logística.",
    };

    public static string For(SyncEventResult result) =>
        result.Reason is { } reason && ByReason.TryGetValue(reason, out var message) ? message : result.Status switch
        {
            SyncEventStatus.Accepted or SyncEventStatus.Duplicate => "Registrado com sucesso.",
            SyncEventStatus.Pending => "Não foi possível gravar agora. Tente novamente.",
            _ => "O registro foi recusado. Procure a logística.",
        };
}
