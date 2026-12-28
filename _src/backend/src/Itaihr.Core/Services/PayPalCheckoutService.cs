using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Itaihr.Core.Services;

public sealed class PayPalCheckoutService(HttpClient http, AppOptions options)
{
    private string? _token;
    private DateTimeOffset _tokenExpires;

    public bool Enabled => options.PayPalCheckoutEnabled;

    public async Task<(string OrderId, string ApproveUrl)> CreateOrderAsync(
        Guid paymentId, string reference, string description, decimal amount, string lang, string returnUrl, CancellationToken ct = default)
    {
        EnsureEnabled();
        var body = new
        {
            intent = "CAPTURE",
            purchase_units = new[]
            {
                new
                {
                    reference_id = paymentId.ToString(),
                    custom_id = paymentId.ToString(),
                    invoice_id = reference,
                    description = description.Length > 127 ? description[..127] : description,
                    amount = new { currency_code = "EUR", value = Pricing.Money(amount).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) }
                }
            },
            payment_source = new
            {
                paypal = new
                {
                    experience_context = new
                    {
                        brand_name = "ITAIHR",
                        locale = lang.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en-GB" : "de-DE",
                        user_action = "PAY_NOW",
                        shipping_preference = "NO_SHIPPING",
                        return_url = returnUrl,
                        cancel_url = returnUrl + (returnUrl.Contains('?') ? "&" : "?") + "abbruch=1"
                    }
                }
            }
        };
        var json = await SendAsync(HttpMethod.Post, "/v2/checkout/orders", body, $"itaihr-{paymentId}", ct);
        var id = json.GetProperty("id").GetString() ?? throw new InvalidOperationException("PayPal-Order ohne ID.");
        var url = json.GetProperty("links").EnumerateArray()
            .Select(x => (Rel: x.GetProperty("rel").GetString(), Href: x.GetProperty("href").GetString()))
            .FirstOrDefault(x => x.Rel is "payer-action" or "approve").Href
            ?? throw new InvalidOperationException("PayPal-Freigabelink fehlt.");
        return (id, url);
    }

    public async Task<(bool Paid, string? CaptureId, string Status, decimal? Amount, string? Currency)> GetAndCaptureAsync(string payPalOrderId, CancellationToken ct = default)
    {
        EnsureEnabled();
        var json = await SendAsync(HttpMethod.Get, $"/v2/checkout/orders/{payPalOrderId}", null, null, ct);
        var status = json.GetProperty("status").GetString() ?? "";
        if (status == "APPROVED")
            json = await SendAsync(HttpMethod.Post, $"/v2/checkout/orders/{payPalOrderId}/capture", new { }, $"cap-{payPalOrderId}", ct);
        status = json.GetProperty("status").GetString() ?? status;
        string? capture = null;
        decimal? amount = null;
        string? currency = null;
        try
        {
            var cap = json.GetProperty("purchase_units")[0].GetProperty("payments").GetProperty("captures")[0];
            capture = cap.GetProperty("id").GetString();
            var money = cap.GetProperty("amount");
            currency = money.GetProperty("currency_code").GetString();
            if (decimal.TryParse(money.GetProperty("value").GetString(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var value))
                amount = value;
        }
        catch (KeyNotFoundException) { }
        catch (InvalidOperationException) { }
        return (status == "COMPLETED", capture, status, amount, currency);
    }

    public async Task<bool> VerifyWebhookAsync(IReadOnlyDictionary<string, string> headers, JsonElement webhookEvent, CancellationToken ct = default)
    {
        if (!Enabled || string.IsNullOrWhiteSpace(options.PayPalWebhookId)) return false;
        var body = new
        {
            auth_algo = Header(headers, "PAYPAL-AUTH-ALGO"),
            cert_url = Header(headers, "PAYPAL-CERT-URL"),
            transmission_id = Header(headers, "PAYPAL-TRANSMISSION-ID"),
            transmission_sig = Header(headers, "PAYPAL-TRANSMISSION-SIG"),
            transmission_time = Header(headers, "PAYPAL-TRANSMISSION-TIME"),
            webhook_id = options.PayPalWebhookId,
            webhook_event = webhookEvent
        };
        try
        {
            var json = await SendAsync(HttpMethod.Post, "/v1/notifications/verify-webhook-signature", body, null, ct);
            return json.GetProperty("verification_status").GetString() == "SUCCESS";
        }
        catch
        {
            return false;
        }
    }

    private void EnsureEnabled()
    {
        if (!Enabled)
            throw new InvalidOperationException("PayPal ist nicht freigeschaltet.");
        if (options.PayPalEnv.Equals("live", StringComparison.OrdinalIgnoreCase) && !options.PayPalLiveReady)
            throw new InvalidOperationException("Live-Zahlungen sind nicht freigegeben.");
    }

    private async Task<JsonElement> SendAsync(HttpMethod method, string path, object? body, string? requestId, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(method, options.PayPalApiBase + path);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(ct));
        if (!string.IsNullOrWhiteSpace(requestId))
            req.Headers.TryAddWithoutValidation("PayPal-Request-Id", requestId);
        if (body is not null)
            req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        using var res = await http.SendAsync(req, ct);
        var text = await res.Content.ReadAsStringAsync(ct);
        if (!res.IsSuccessStatusCode)
            throw new InvalidOperationException("PayPal-Anfrage fehlgeschlagen.");
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text);
        return doc.RootElement.Clone();
    }

    private async Task<string> TokenAsync(CancellationToken ct)
    {
        if (_token is not null && _tokenExpires > DateTimeOffset.UtcNow.AddMinutes(1))
            return _token;
        using var req = new HttpRequestMessage(HttpMethod.Post, options.PayPalApiBase + "/v1/oauth2/token");
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.PayPalClientId}:{options.PayPalSecret}"));
        req.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);
        req.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "client_credentials" });
        using var res = await http.SendAsync(req, ct);
        res.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
        _token = doc.RootElement.GetProperty("access_token").GetString();
        var expires = doc.RootElement.TryGetProperty("expires_in", out var exp) ? exp.GetInt32() : 3000;
        _tokenExpires = DateTimeOffset.UtcNow.AddSeconds(expires);
        return _token ?? throw new InvalidOperationException("PayPal-Token fehlt.");
    }

    private static string? Header(IReadOnlyDictionary<string, string> headers, string name)
        => headers.TryGetValue(name, out var value) ? value : headers.FirstOrDefault(x => x.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
}
