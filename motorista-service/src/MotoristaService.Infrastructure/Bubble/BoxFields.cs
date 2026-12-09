namespace MotoristaService.Infrastructure.Bubble;

// Código do tipo de caixa (tabela tipo_caixa do APK) -> campo no Bubble.
internal static class BoxFields
{
    public const string ShouldHave = "deveria_ter";
    public const string Registered = "lancado";
    public const string Arrived = "chegou";
    public const string Difference = "diferenca";

    public static IReadOnlyDictionary<string, string> CurrentAccount { get; } = new Dictionary<string, string>
    {
        ["bandeja"] = "Bandeja",
        ["caixotao"] = "Caixotão",
        ["maloqueira"] = "Maloqueira",
        ["pregados"] = "pregados",
        ["outros"] = "outros",
        ["agua_de_coco"] = "Água de coco",
        ["hb"] = "HB",
        ["ifco"] = "IFCO",
        ["isopor"] = "isopor",
        ["organico_laranja"] = "Orgânico laranja",
    };

    public static IReadOnlyDictionary<(string Box, string Measure), string> Divergence { get; } =
        new Dictionary<(string Box, string Measure), string>
        {
            [("bandeja", ShouldHave)] = "deveria ter bandeja",
            [("bandeja", Registered)] = "foi lançado bandeja",
            [("bandeja", Difference)] = "bandeja diferenca",
            [("caixotao", ShouldHave)] = "deveria ter caixotão",
            [("caixotao", Registered)] = "foi lançado caixotão",
            [("caixotao", Difference)] = "caixotão diferenca",
            [("maloqueira", ShouldHave)] = "deveria ter maloqueira",
            [("maloqueira", Registered)] = "foi lançado maloqueira",
            [("maloqueira", Difference)] = "maloqueira diferenca",
            [("pregados", ShouldHave)] = "pregado deveria ter",
            [("pregados", Registered)] = "pregado lançado",
            [("pregados", Difference)] = "pregado diferença",
            [("outros", Difference)] = "outros diferenca",
            [("agua_de_coco", ShouldHave)] = "Água de coco deveria ter",
            [("agua_de_coco", Arrived)] = "água de coco chegou",
            [("agua_de_coco", Difference)] = "diferença água de coco",
            [("legumes", ShouldHave)] = "legumes deveria chegar",
            [("legumes", Arrived)] = "legumes chegou",
            [("legumes", Difference)] = "legumes diferença",
        };
}
