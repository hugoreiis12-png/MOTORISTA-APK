using System.Text.Json;
using MotoristaService.Core.Auth;

namespace MotoristaService.Infrastructure.Bubble;

// Busca o usuário no cadastro de parceiros pelo CPF. Mais de um resultado conta como não encontrado.
public sealed class BubbleCredentialDirectory(BubbleDataApiClient client) : ICredentialDirectory
{
    private const int MaxMatches = 2;

    public async Task<CredentialLookup> FindByCpfAsync(string cpfDigits, CancellationToken cancellationToken)
    {
        var constraint = BubbleConstraint.In("Cpf", CpfFormat.Variants(cpfDigits).ToList());
        var matches = await client.SearchAllAsync(BubbleTypes.Partner, [constraint], MaxMatches, cancellationToken);
        if (matches is null)
            return new CredentialUnavailable("bubble_indisponivel");

        return matches.Count == 1 ? new CredentialFound(ToCredential(matches[0])) : new CredentialNotFound();
    }

    private static UserCredential ToCredential(JsonElement partner) => new(
        partner.GetProperty("_id").GetString()!,
        Text(partner, "Nome"),
        Text(partner, "senha"),
        partner.TryGetProperty("ativo", out var active) && active.ValueKind == JsonValueKind.True);

    private static string Text(JsonElement partner, string field) =>
        partner.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
}
