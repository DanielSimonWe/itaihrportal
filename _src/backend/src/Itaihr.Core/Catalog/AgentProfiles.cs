using System.Text.Json;
using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Itaihr.Core.Catalog;

public static class AgentProfiles
{
    public static readonly string[] Keys = ["search-dach", "search-europe", "review-jobs", "cleanup"];

    public static string Name(string key) => key switch
    {
        "search-dach" => "Suche DACH",
        "search-europe" => "Suche Europa",
        "review-jobs" => "Prüfung",
        "cleanup" => "Aufräumen",
        _ => key
    };

    public static string DefaultInstructions(string key) => key switch
    {
        "search-dach" => """
            Finde aktuelle öffentliche Karriereseiten von Arbeitgebern mit HR-, HR-IT- oder AI-HR-Stellen in Deutschland, Österreich und der Schweiz.
            Du darfst Jobportale und Nachrichten nur nutzen, um Arbeitgeber zu entdecken.
            Gib ausschließlich echte Arbeitgeber und deren eigene Karriere- oder Bewerbungs-URLs zurück, keine Portal-Stellen-URLs.
            Antworte als JSON-Liste mit Feldern employer, career_url, found_via.
            Erfinde keine Arbeitgeber und keine URLs.
            """,
        "search-europe" => """
            Finde aktuelle öffentliche Karriereseiten von Arbeitgebern mit HR-, HR-IT- oder AI-HR-Stellen in Europa ohne Deutschland, Österreich und die Schweiz.
            Du darfst Jobportale und Nachrichten nur nutzen, um Arbeitgeber zu entdecken.
            Gib ausschließlich echte Arbeitgeber und deren eigene Karriere- oder Bewerbungs-URLs zurück, keine Portal-Stellen-URLs.
            Antworte als JSON-Liste mit Feldern employer, career_url, found_via.
            Erfinde keine Arbeitgeber und keine URLs.
            """,
        "cleanup" => """
            Prüfe, ob Katalogeinträge noch aktuell sind.
            Ein Eintrag ist abgelaufen, wenn sein Gültigkeitsdatum, der Bewerbungsschluss oder das Ende der Veranstaltung vorbei ist.
            Ein Link gilt erst als tot, wenn er zweimal hintereinander mit 404 oder 410 antwortet.
            Zeitüberschreitungen, Sperren und Serverfehler sind kein Beweis für einen toten Link.
            Archiviere abgelaufene und tote Einträge. Lösche nichts.
            """,
        _ => JobReviewAgent.DefaultSkill
    };

    public static string DefaultConfig(string key) => key switch
    {
        "review-jobs" => """{"sampleFloor":20,"sampleThreshold":70}""",
        "cleanup" => """{"checkLinks":true,"linkBatch":80,"failuresBeforeArchive":2,"jobMaxAgeDays":45}""",
        _ => """{"discover":true}"""
    };

    public static async Task EnsureAllAsync(AppDbContext db, CancellationToken ct = default)
    {
        foreach (var key in Keys)
        {
            var row = await db.AgentSkills.FindAsync([key], ct);
            if (row is not null)
            {
                if (string.IsNullOrWhiteSpace(row.Instructions) || key == "cleanup" && row.Instructions == JobReviewAgent.DefaultSkill)
                    row.Instructions = DefaultInstructions(key);
                if (string.IsNullOrWhiteSpace(row.ConfigJson) || row.ConfigJson == "{}" || key == "cleanup" && row.ConfigJson.Contains("discover", StringComparison.Ordinal))
                    row.ConfigJson = DefaultConfig(key);
                continue;
            }
            db.AgentSkills.Add(new AgentSkill
            {
                Key = key,
                Instructions = DefaultInstructions(key),
                Enabled = true,
                ConfigJson = DefaultConfig(key)
            });
        }
        await db.SaveChangesAsync(ct);
    }

    public static bool Flag(string? json, string name, bool fallback)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            if (doc.RootElement.TryGetProperty(name, out var value))
            {
                if (value.ValueKind is JsonValueKind.True or JsonValueKind.False) return value.GetBoolean();
                if (value.ValueKind == JsonValueKind.String) return value.GetString() is "1" or "true" or "True";
            }
        }
        catch (JsonException) { }
        return fallback;
    }

    public static int Number(string? json, string name, int fallback)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            if (doc.RootElement.TryGetProperty(name, out var value) && value.TryGetInt32(out var n)) return n;
        }
        catch (JsonException) { }
        return fallback;
    }
}
