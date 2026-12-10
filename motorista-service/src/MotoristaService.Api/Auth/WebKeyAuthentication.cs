using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace MotoristaService.Api.Auth;

public sealed class WebKeyOptions : AuthenticationSchemeOptions
{
    public string? ApiKey { get; set; }
}

// Chave do API Connector do Bubble. Identifica a página, não o motorista. Sem chave configurada, ninguém entra.
public sealed class WebKeyAuthentication(IOptionsMonitor<WebKeyOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<WebKeyOptions>(options, logger, encoder)
{
    public const string SchemeName = "WebKey";
    public const string HeaderName = "X-Api-Key";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var sent))
            return Task.FromResult(AuthenticateResult.NoResult());

        if (string.IsNullOrEmpty(Options.ApiKey) || !CryptographicOperations.FixedTimeEquals(Hash(sent.ToString()), Hash(Options.ApiKey)))
            return Task.FromResult(AuthenticateResult.Fail("Chave inválida."));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
