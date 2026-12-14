namespace MotoristaService.Core.Auth;

// Documento do login: CPF (11 dígitos) ou CNPJ (14).
public static class CpfFormat
{
    private const int CpfLength = 11;
    private const int CnpjLength = 14;

    public static string Normalize(string document) => new(document.Where(char.IsAsciiDigit).ToArray());

    public static bool IsValidLength(string digits) => digits.Length is CpfLength or CnpjLength;

    // O hash do Bubble é calculado sobre o documento como foi digitado no cadastro: com máscara (o usual) ou só dígitos.
    public static IReadOnlyList<string> HashCandidates(string digits) => digits.Length == CpfLength
        ? [$"{digits[..3]}.{digits[3..6]}.{digits[6..9]}-{digits[9..]}", digits]
        : [$"{digits[..2]}.{digits[2..5]}.{digits[5..8]}/{digits[8..12]}-{digits[12..]}", digits];
}
