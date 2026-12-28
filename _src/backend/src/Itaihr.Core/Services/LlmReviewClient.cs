using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Itaihr.Core.Data;
using Itaihr.Core.Domain;
using Microsoft.Extensions.Logging;

namespace Itaihr.Core.Services;

public sealed class LlmReviewClient(AppOptions options, HttpClient http, AppDbContext db, ILogger<LlmReviewClient> log)
{
    public bool Enabled => options.LlmEnabled;

    public async Task<string?> ReviewCatalogAsync(CatalogEntry entry, CancellationToken ct = default)
    {
        var result = await CompleteAsync("review-jobs",
            "Prüfe nur öffentliche Katalogfelder. Keine personenbezogenen Daten. Antworte mit ok oder unsicher plus kurzem Grund.",
            $"Titel: {entry.Title}\nHerausgeber: {entry.Publisher}\nQuelle: {entry.SourceUrl}\nBeschreibung: {entry.DescriptionDe}",
            ct);
        return result.Text;
    }

    public async Task<LlmResult> CompleteAsync(string agent, string system, string user, CancellationToken ct = default)
    {
        if (!Enabled) return new LlmResult(null, 0, 0, 0, false);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.LlmTimeoutSeconds, 5, 60)));
        var payload = new
        {
            model = options.LlmModel,
            temperature = 0,
            messages = new object[]
            {
                new { role = "system", content = system },
                new { role = "user", content = user }
            }
        };
        using var req = new HttpRequestMessage(HttpMethod.Post, options.LlmBaseUrl!.TrimEnd('/') + "/chat/completions");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.LlmApiKey);
        req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        try
        {
            using var res = await http.SendAsync(req, cts.Token);
            var json = await res.Content.ReadAsStringAsync(cts.Token);
            if (!res.IsSuccessStatusCode)
            {
                log.LogWarning("LLM-Aufruf fehlgeschlagen: {Status}", (int)res.StatusCode);
                await RecordAsync(agent, 0, 0, false, $"HTTP {(int)res.StatusCode}", ct);
                return new LlmResult("unsicher: LLM nicht erreichbar", 0, 0, 0, false);
            }

            using var doc = JsonDocument.Parse(json);
            var text = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
            var input = ReadUsage(doc.RootElement, "prompt_tokens");
            var output = ReadUsage(doc.RootElement, "completion_tokens");
            var cost = EstimateEur(input, output);
            await RecordAsync(agent, input, output, true, null, ct, cost);
            return new LlmResult(text, input, output, cost, true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "LLM-Aufruf abgebrochen.");
            await RecordAsync(agent, 0, 0, false, "Zeitüberschreitung", ct);
            return new LlmResult("unsicher: LLM-Zeitüberschreitung", 0, 0, 0, false);
        }
    }

    public async Task<LlmResult> DiscoverAsync(string agent, string query, CancellationToken ct = default)
    {
        if (!Enabled) return new LlmResult(null, 0, 0, 0, false);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.LlmTimeoutSeconds + 20, 10, 90)));
        var payload = new
        {
            model = options.LlmModel,
            tools = new object[] { new { type = "web_search" } },
            input = query
        };
        using var req = new HttpRequestMessage(HttpMethod.Post, options.LlmBaseUrl!.TrimEnd('/') + "/responses");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.LlmApiKey);
        req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        try
        {
            using var res = await http.SendAsync(req, cts.Token);
            var json = await res.Content.ReadAsStringAsync(cts.Token);
            if (!res.IsSuccessStatusCode)
            {
                log.LogWarning("LLM-Websuche fehlgeschlagen: {Status}", (int)res.StatusCode);
                await RecordAsync(agent, 0, 0, false, $"HTTP {(int)res.StatusCode}", ct);
                return new LlmResult(null, 0, 0, 0, false);
            }

            using var doc = JsonDocument.Parse(json);
            var text = ExtractResponseText(doc.RootElement) ?? json;
            var input = ReadUsage(doc.RootElement, "input_tokens");
            var output = ReadUsage(doc.RootElement, "output_tokens");
            var cost = EstimateEur(input, output);
            await RecordAsync(agent, input, output, true, null, ct, cost);
            return new LlmResult(text, input, output, cost, true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "LLM-Websuche abgebrochen.");
            await RecordAsync(agent, 0, 0, false, "Zeitüberschreitung", ct);
            return new LlmResult(null, 0, 0, 0, false);
        }
    }

    public static decimal EstimateEur(int inputTokens, int outputTokens)
    {
        const decimal usdPerEur = 0.92m;
        var usd = inputTokens / 1_000_000m * 0.15m + outputTokens / 1_000_000m * 0.60m;
        return Math.Round(usd * usdPerEur, 6);
    }

    private async Task RecordAsync(string agent, int input, int output, bool ok, string? error, CancellationToken ct, decimal cost = 0)
    {
        db.LlmUsages.Add(new LlmUsage
        {
            Agent = agent,
            Model = options.LlmModel ?? "",
            InputTokens = input,
            OutputTokens = output,
            EstimatedCostEur = cost,
            Ok = ok,
            Error = error
        });
        await db.SaveChangesAsync(ct);
    }

    private static int ReadUsage(JsonElement root, string name)
    {
        if (root.TryGetProperty("usage", out var usage) && usage.TryGetProperty(name, out var value) && value.TryGetInt32(out var n))
            return n;
        return 0;
    }

    private static string? ExtractResponseText(JsonElement root)
    {
        if (root.TryGetProperty("output_text", out var direct) && direct.ValueKind == JsonValueKind.String)
            return direct.GetString();
        if (!root.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array) return null;
        var parts = new List<string>();
        foreach (var item in output.EnumerateArray())
        {
            if (!item.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array) continue;
            foreach (var block in content.EnumerateArray())
            {
                if (block.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                    parts.Add(text.GetString() ?? "");
            }
        }
        return parts.Count == 0 ? null : string.Join("\n", parts);
    }
}

public sealed record LlmResult(string? Text, int InputTokens, int OutputTokens, decimal EstimatedCostEur, bool Ok);
