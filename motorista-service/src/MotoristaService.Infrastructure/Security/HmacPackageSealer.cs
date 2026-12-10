using System.Buffers.Text;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MotoristaService.Core.Offline;

namespace MotoristaService.Infrastructure.Security;

// Formato: base64url(gzip(json)) + "." + base64url(HMAC-SHA256). Assinado, não cifrado: só leva ids que o aparelho já recebeu.
public sealed class HmacPackageSealer(string secret) : IPackageSealer
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new ScopeConverter() } };

    // Chave derivada: uma assinatura de pacote nunca vale como JWT, nem o contrário.
    private readonly byte[] _key = HKDF.DeriveKey(
        HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(secret), HMACSHA256.HashSizeInBytes, info: "motorista/pacote-offline/v1"u8.ToArray());

    public string Seal(OfflinePackage package)
    {
        using var buffer = new MemoryStream();
        using (var gzip = new GZipStream(buffer, CompressionLevel.Optimal))
            JsonSerializer.Serialize(gzip, package, Json);

        var content = Base64Url.EncodeToString(buffer.ToArray());
        return $"{content}.{Sign(content)}";
    }

    // A assinatura é conferida antes de descompactar ou ler qualquer conteúdo.
    public OfflinePackage? Open(string? sealedPackage)
    {
        if (sealedPackage?.Split('.') is not [var content, var signature]
            || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Sign(content)), Encoding.UTF8.GetBytes(signature)))
            return null;

        using var gzip = new GZipStream(new MemoryStream(Base64Url.DecodeFromChars(content)), CompressionMode.Decompress);
        return JsonSerializer.Deserialize<OfflinePackage>(gzip, Json);
    }

    private string Sign(string content) => Base64Url.EncodeToString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(content)));

    // O System.Text.Json não instancia IReadOnlySet.
    private sealed class ScopeConverter : JsonConverter<IReadOnlySet<string>>
    {
        public override IReadOnlySet<string>? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            JsonSerializer.Deserialize<HashSet<string>>(ref reader, options);

        public override void Write(Utf8JsonWriter writer, IReadOnlySet<string> value, JsonSerializerOptions options) =>
            JsonSerializer.Serialize<IEnumerable<string>>(writer, value, options);
    }
}
