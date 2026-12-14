using System.Text;

namespace MotoristaService.Core.Auth;

// Um acesso (ex.: matriz, RDU) é um APK de uma unidade: só entra quem tem a unidade e uma das regiões dele.
public sealed record AccessPoint(string Code, string Unit, IReadOnlySet<string> RegionIds)
{
    public bool Admits(UserCredential credential) =>
        SameText(credential.Unit, Unit) && RegionIds.Contains(credential.RegionId);

    // "unidade" é texto livre no Comprove: compara sem diferenciar maiúsculas e espaços nas pontas.
    private static bool SameText(string left, string right) =>
        string.Equals(left.Trim().Normalize(NormalizationForm.FormC), right.Trim().Normalize(NormalizationForm.FormC),
            StringComparison.OrdinalIgnoreCase);
}

public sealed class AccessCatalog(IEnumerable<AccessPoint> points)
{
    private readonly Dictionary<string, AccessPoint> _byCode =
        points.ToDictionary(point => point.Code.Trim(), StringComparer.OrdinalIgnoreCase);

    public AccessPoint? Find(string? code) =>
        string.IsNullOrWhiteSpace(code) ? null : _byCode.GetValueOrDefault(code.Trim());
}
