namespace Itaihr.Core.Services;

public static class Pricing
{
    public static readonly Dictionary<string, (string De, string En, decimal? Price, int Areas, string Kind)> Packages = new()
    {
        ["basis"] = ("Basis-Eintrag", "Basic listing", 0, 0, "free"),
        ["premium_1"] = ("Premium-Eintrag – 1 Bereich", "Premium listing – 1 section", 99, 1, "premium"),
        ["premium_2"] = ("Premium-Eintrag – 2 Bereiche", "Premium listing – 2 sections", 179, 2, "premium"),
        ["premium_3"] = ("Premium-Eintrag – 3 Bereiche", "Premium listing – 3 sections", 249, 3, "premium"),
        ["premium_4"] = ("Premium-Eintrag – 4 Bereiche", "Premium listing – 4 sections", 329, 4, "premium"),
        ["premium_all"] = ("Premium-Eintrag – Alle 6 Bereiche", "Premium listing – All 6 sections", 399, 6, "premium"),
        ["newsletter"] = ("Newsletter-Sponsoring", "Newsletter sponsoring", null, 0, "request")
    };

    public static readonly HashSet<string> Areas = ["jobs", "schulungen", "dienstleister", "it", "ai", "events"];
    public const int MinMonths = 3;
    public const decimal VatRate = 0.19m;

    private static readonly HashSet<string> Eu =
    [
        "AT","BE","BG","CY","CZ","DK","EE","ES","FI","FR","GR","HR","HU","IE","IT","LT","LU","LV","MT","NL","PL","PT","RO","SE","SI","SK"
    ];

    public static (decimal Rate, string Note) VatFor(string? country, string? vatId)
    {
        var c = (country ?? "DE").Trim().ToUpperInvariant();
        if (c.Length > 2) c = c[..2];
        var v = (vatId ?? "").Replace(" ", "").ToUpperInvariant();
        if (c is "DE" or "") return (VatRate, "");
        if (Eu.Contains(c) && System.Text.RegularExpressions.Regex.IsMatch(v, "^[A-Z]{2}[0-9A-Z]{8,12}$"))
            return (0, "Steuerschuldnerschaft des Leistungsempfängers (Reverse Charge, § 13b UStG / Art. 196 MwSt-Richtlinie)");
        if (Eu.Contains(c)) return (VatRate, "");
        return (0, "Nicht im Inland steuerbare Leistung (§ 3a Abs. 2 UStG)");
    }

    public static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
