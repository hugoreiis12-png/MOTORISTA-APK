namespace MotoristaService.Core.Auth;

public static class CpfFormat
{
    private const int CpfLength = 11;

    public static string Normalize(string cpf) => new(cpf.Where(char.IsAsciiDigit).ToArray());

    public static bool IsValidLength(string digits) => digits.Length == CpfLength;

    // O hash do Bubble é calculado sobre o CPF com máscara.
    public static string Mask(string digits) => $"{digits[..3]}.{digits[3..6]}.{digits[6..9]}-{digits[9..]}";
}
