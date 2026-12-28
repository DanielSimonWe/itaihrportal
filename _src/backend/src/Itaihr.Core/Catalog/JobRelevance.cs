using System.Text.RegularExpressions;

namespace Itaihr.Core.Catalog;

public static class JobRelevance
{
    private static readonly Regex Hr = new(@"\b(hr|human resources|personalwesen|personalreferent\w*|people partner|hrbp|recruit\w*|talent|payroll|vergütung|benefits|people operations|chro)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex ItHr = new(@"\b(hris|hr-it|workday|successfactors|sap hcm|personio|people analytics|workforce planning|hr software)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex AiHr = new(@"\b(ai|ki|artificial intelligence|machine learning).{0,40}\b(hr|recruit\w*|talent|people)\b|\b(hr|recruit\w*|talent|people).{0,40}\b(ai|ki)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool IsRelevant(string? title, string? description, string? category)
    {
        var text = $"{title} {description} {category}";
        return Hr.IsMatch(text) || ItHr.IsMatch(text) || AiHr.IsMatch(text);
    }

    public static string GuessGroup(string? title, string? description, string? category)
    {
        var text = $"{title} {description} {category}";
        if (AiHr.IsMatch(text)) return "AI & HR";
        if (ItHr.IsMatch(text)) return "IT & HR";
        return "HR";
    }
}
