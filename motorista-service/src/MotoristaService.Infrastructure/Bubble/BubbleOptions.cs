namespace MotoristaService.Infrastructure.Bubble;

// UseLiveVersion = false aponta para version-test: escrever no live é deploy de dados reais.
public sealed record BubbleOptions(Uri AppUrl, string ApiToken, bool UseLiveVersion)
{
    public Uri ApiRoot =>
        new($"{AppUrl.ToString().TrimEnd('/')}/{(UseLiveVersion ? "" : "version-test/")}api/1.1/");
}
