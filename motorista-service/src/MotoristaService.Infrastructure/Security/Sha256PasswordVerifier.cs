using System.Security.Cryptography;
using System.Text;
using MotoristaService.Core.Auth;

namespace MotoristaService.Infrastructure.Security;

// Compara com o hash legado do Bubble em tempo constante. Senha guardada sem hash nunca confere.
public sealed class Sha256PasswordVerifier(BubbleHasher hasher) : IPasswordVerifier
{
    public bool Verify(string password, string storedHash) =>
        CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(hasher.Hash(password)),
            Encoding.UTF8.GetBytes(storedHash.Trim().ToLowerInvariant()));
}
