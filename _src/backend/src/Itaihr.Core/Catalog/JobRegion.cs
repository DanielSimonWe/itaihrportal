using System.Text.RegularExpressions;

namespace Itaihr.Core.Catalog;

public static class JobRegion
{
    public const string Dach = "dach";
    public const string Europe = "europe";

    private static readonly HashSet<string> DachNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Deutschland", "Germany", "Österreich", "Oesterreich", "Austria", "Schweiz", "Switzerland", "DE", "AT", "CH"
    };

    private static readonly HashSet<string> EuropeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Belgien", "Belgium", "Bulgarien", "Bulgaria", "Dänemark", "Denmark", "Estland", "Estonia",
        "Finnland", "Finland", "Frankreich", "France", "Griechenland", "Greece", "Großbritannien",
        "United Kingdom", "UK", "Irland", "Ireland", "Italien", "Italy", "Litauen", "Lithuania",
        "Luxemburg", "Luxembourg", "Malta", "Niederlande", "Netherlands", "Polen", "Poland",
        "Portugal", "Rumänien", "Romania", "Schweden", "Sweden", "Slowenien", "Slovenia",
        "Spanien", "Spain", "Tschechien", "Czechia", "Czech Republic", "Ungarn", "Hungary",
        "Kroatien", "Croatia", "Slowakei", "Slovakia", "Lettland", "Latvia", "Zypern", "Cyprus",
        "Norwegen", "Norway", "Island", "Iceland", "Europa (Remote)", "Europe", "EU",
        "BE", "BG", "DK", "EE", "FI", "FR", "GR", "GB", "UK", "IE", "IT", "LT", "LU", "MT",
        "NL", "PL", "PT", "RO", "SE", "SI", "ES", "CZ", "HU", "HR", "SK", "LV", "CY", "NO", "IS"
    };

    public static string? Classify(string? country, string? location)
    {
        var text = $"{country} {location}".Trim();
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (ContainsAny(text, DachNames) || ContainsToken(text, "Berlin", "München", "Munich", "Hamburg", "Wien", "Vienna", "Zürich", "Zurich", "Köln", "Frankfurt"))
            return Dach;
        if (ContainsAny(text, EuropeNames) || ContainsToken(text, "London", "Amsterdam", "Paris", "Madrid", "Dublin", "Lisbon", "Lisboa"))
            return Europe;
        return null;
    }

    public static bool Matches(string agentRegion, string? jobRegion)
        => jobRegion is not null && jobRegion.Equals(agentRegion, StringComparison.OrdinalIgnoreCase);

    private static bool ContainsAny(string text, HashSet<string> names)
        => names.Any(name => Mentions(text, name));

    private static bool ContainsToken(string text, params string[] tokens)
        => tokens.Any(token => Mentions(text, token));

    private static bool Mentions(string text, string name)
    {
        var pattern = $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(name)}(?![\p{{L}}\p{{N}}])";
        return Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
