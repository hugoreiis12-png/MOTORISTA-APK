using System.Text.Json;
using MotoristaService.Core.Auth;
using MotoristaService.Infrastructure.Security;

namespace MotoristaService.Infrastructure.Bubble;

// Busca o usuário no cadastro de parceiros pelo CPF ou pelo id. Mais de um resultado conta como não encontrado.
public sealed class BubbleCredentialDirectory(BubbleDataApiClient client, BubbleHasher hasher) : ICredentialDirectory
{
    private const int MaxMatches = 2;

    // Sem este filtro, clientes e produtores do mesmo cadastro entrariam como motorista.
    private const string DriverPermission = "Logística básico";

    // "Cpf" é cifrado no Bubble; a busca é pelo hash em "doc", como na página de login (com máscara e, se não achar, só dígitos).
    public async Task<CredentialLookup> FindByDocumentAsync(string documentDigits, CancellationToken cancellationToken)
    {
        CredentialLookup result = new CredentialNotFound();
        foreach (var text in CpfFormat.HashCandidates(documentDigits))
        {
            result = await FindAsync(BubbleConstraint.EqualTo("doc", hasher.Hash(text)), cancellationToken);
            if (result is not CredentialNotFound)
                return result;
        }
        return result;
    }

    public Task<CredentialLookup> FindByIdAsync(string bubbleUserId, CancellationToken cancellationToken) =>
        FindAsync(BubbleConstraint.EqualTo("_id", bubbleUserId), cancellationToken);

    private async Task<CredentialLookup> FindAsync(BubbleConstraint identity, CancellationToken cancellationToken)
    {
        BubbleConstraint[] constraints = [identity, BubbleConstraint.EqualTo("permissão", DriverPermission)];
        var matches = await client.SearchAllAsync(BubbleTypes.Partner, constraints, MaxMatches, cancellationToken);
        if (matches is null)
            return new CredentialUnavailable("bubble_indisponivel");

        return matches.Count == 1 ? new CredentialFound(ToCredential(matches[0])) : new CredentialNotFound();
    }

    private static UserCredential ToCredential(JsonElement partner) => new(
        partner.GetProperty("_id").GetString()!,
        Text(partner, "Nome"),
        Text(partner, "senha"),
        partner.TryGetProperty("ativo", out var active) && active.ValueKind == JsonValueKind.True,
        Text(partner, "função"),
        Text(partner, "unidade"),
        Text(partner, "Região"));

    private static string Text(JsonElement partner, string field) =>
        partner.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
}
