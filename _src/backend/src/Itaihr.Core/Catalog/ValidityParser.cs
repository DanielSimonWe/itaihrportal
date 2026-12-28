using System.Globalization;
using System.Text.RegularExpressions;

namespace Itaihr.Core.Catalog;

/// <summary>Liest nur eindeutig gekennzeichnete Fristen. Ein Datum ohne solche Kennzeichnung wird nicht als Ablauf gewertet.</summary>
public static class ValidityParser
{
    private static readonly Regex Label = new(
        @"(?:bewerbungsfrist|bewerbungsschluss|bewerbungen\s+bis|gültig\s+bis|gueltig\s+bis|angebot\s+gültig\s+bis|application\s+deadline|apply\s+by|closing\s+date|valid\s+until|applications?\s+close(?:s|d)?(?:\s+on)?)\s*[:\-]?\s*",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly Regex Iso = new(@"\b(20\d{2})-(\d{2})-(\d{2})\b", RegexOptions.Compiled);
    private static readonly Regex Dotted = new(@"\b(\d{1,2})\.(\d{1,2})\.(20\d{2})\b", RegexOptions.Compiled);
    private static readonly Regex RangeEnd = new(@"[–\-]\s*(\d{1,2})\.(\d{1,2})\.(20\d{2})\b", RegexOptions.Compiled);
    private static readonly Regex SingleGerman = new(@"^\s*(\d{1,2})\.(\d{1,2})\.(20\d{2})\s*$", RegexOptions.Compiled);
    private static readonly Regex EventOn = new(@"Veranstaltung am (20\d{2}-\d{2}-\d{2})", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static DateOnly? FromText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        foreach (Match label in Label.Matches(text))
        {
            var tail = text[(label.Index + label.Length)..];
            if (tail.Length > 40) tail = tail[..40];
            var date = FirstDate(tail);
            if (date is not null) return date;
        }
        return null;
    }

    public static DateOnly? EventEnd(string? endsOn, string? published, string? description)
    {
        if (TryDay(endsOn, out var end)) return end;
        if (TryDay(published, out var day)) return day;
        var match = EventOn.Match(description ?? "");
        return match.Success && TryDay(match.Groups[1].Value, out var fromText) ? fromText : null;
    }

    /// <summary>Nur ein einzelnes Kurstermin-Datum. „jederzeit“, „mehrere Termine“ und Lernpfade ohne Enddatum bleiben offen.</summary>
    public static DateOnly? TrainingEnd(string? dateText)
    {
        if (string.IsNullOrWhiteSpace(dateText)) return null;
        var text = dateText.Trim();
        if (text.Contains("jederzeit", StringComparison.OrdinalIgnoreCase)
            || text.Contains("eigenen Tempo", StringComparison.OrdinalIgnoreCase)
            || text.Contains("mehrere", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("ab ", StringComparison.OrdinalIgnoreCase))
            return null;
        if (TryDay(text, out var iso)) return iso;
        var single = SingleGerman.Match(text);
        if (single.Success) return Day(single.Groups[3].Value, single.Groups[2].Value, single.Groups[1].Value);
        var ends = RangeEnd.Matches(text);
        if (ends.Count == 1 && text.Contains('–'))
        {
            var last = ends[0];
            return Day(last.Groups[3].Value, last.Groups[2].Value, last.Groups[1].Value);
        }
        return null;
    }

    public static bool ScheduledTraining(string? format)
    {
        if (string.IsNullOrWhiteSpace(format)) return false;
        var f = format.ToLowerInvariant();
        return f.Contains("präsenz") || f.Contains("prasenz") || f.Contains("seminar") || f.Contains("workshop") || f.Contains("webinar") || f.Contains("kurs");
    }

    private static DateOnly? FirstDate(string text)
    {
        var iso = Iso.Match(text);
        var dotted = Dotted.Match(text);
        if (iso.Success && (!dotted.Success || iso.Index < dotted.Index))
            return Day(iso.Groups[1].Value, iso.Groups[2].Value, iso.Groups[3].Value);
        if (dotted.Success)
            return Day(dotted.Groups[3].Value, dotted.Groups[2].Value, dotted.Groups[1].Value);
        return null;
    }

    private static bool TryDay(string? value, out DateOnly day)
    {
        day = default;
        return !string.IsNullOrWhiteSpace(value) && DateOnly.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out day) && day.Year is >= 2020 and <= 2100;
    }

    private static DateOnly? Day(string year, string month, string day)
        => DateOnly.TryParse($"{year}-{month.PadLeft(2, '0')}-{day.PadLeft(2, '0')}", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value)
           && value.Year is >= 2020 and <= 2100 ? value : null;
}
