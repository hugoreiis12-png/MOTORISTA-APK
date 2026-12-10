using System.Security.Cryptography;
using System.Text;

namespace MotoristaService.Infrastructure.Security;

// Mesmo hash do workflow logar_encriptografado: SHA-256 hex minúsculo de valor + sufixo fixo (segredo).
public sealed class BubbleHasher(string suffix)
{
    public string Hash(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value + suffix)));
}
