namespace MotoristaService.Core.Auth;

public static class CpfFormat
{
    private const int CpfLength = 11;

    public static string Normalize(string cpf) => new(cpf.Where(char.IsAsciiDigit).ToArray());

    public static bool IsValidLength(string digits) => digits.Length == CpfLength;

    // O Bubble pode guardar com ou sem máscara: a busca tenta as duas formas.
    public static IReadOnlyList<string> Variants(string digits) =>
        IsValidLength(digits)
            ? [digits, $"{digits[..3]}.{digits[3..6]}.{digits[6..9]}-{digits[9..]}"]
            : [digits];
}
