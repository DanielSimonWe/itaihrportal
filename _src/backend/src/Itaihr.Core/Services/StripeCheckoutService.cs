using Itaihr.Core.Domain;
using Stripe;
using Stripe.Checkout;
using Stripe.Tax;

namespace Itaihr.Core.Services;

public sealed class StripeCheckoutService
{
    private readonly AppOptions _options;
    private readonly StripeClient? _client;
    private readonly string _integrationIdentifier;

    public StripeCheckoutService(AppOptions options)
    {
        _options = options;
        _client = options.StripeCheckoutEnabled ? new StripeClient(options.StripeSecretKey) : null;
        _integrationIdentifier = "itaihr_hosted_" + RandomLetters(8);
    }

    public bool Enabled => _options.StripeCheckoutEnabled;
    public bool WebhookReady => Enabled && !string.IsNullOrWhiteSpace(_options.StripeWebhookSecret);
    public string Mode => _options.StripeLiveReady ? "live" : Enabled ? "sandbox" : "disabled";

    public async Task<(string SessionId, string CheckoutUrl)> CreateCheckoutAsync(
        Guid paymentId,
        string reference,
        string description,
        decimal gross,
        decimal net,
        string lang,
        string customerEmail,
        string successUrl,
        string cancelUrl,
        CancellationToken ct = default)
    {
        EnsureEnabled();
        var automaticTax = await CanCollectAutomaticTaxAsync(ct);
        var amount = automaticTax ? net : gross;
        var unitAmount = (long)Math.Round(Pricing.Money(amount) * 100m, MidpointRounding.AwayFromZero);
        var priceData = new SessionLineItemPriceDataOptions
        {
            Currency = "eur",
            UnitAmount = unitAmount,
            ProductData = new SessionLineItemPriceDataProductDataOptions
            {
                Name = description,
                TaxCode = string.IsNullOrWhiteSpace(_options.StripeTaxCode) ? null : _options.StripeTaxCode
            }
        };
        if (automaticTax) priceData.TaxBehavior = "exclusive";

        var session = await new SessionService(_client).CreateAsync(new SessionCreateOptions
        {
            Mode = "payment",
            SuccessUrl = successUrl,
            CancelUrl = cancelUrl,
            ClientReferenceId = paymentId.ToString(),
            CustomerEmail = customerEmail,
            CustomerCreation = "always",
            Locale = lang.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? "en" : "de",
            IntegrationIdentifier = _integrationIdentifier,
            InvoiceCreation = new SessionInvoiceCreationOptions { Enabled = true },
            TaxIdCollection = new SessionTaxIdCollectionOptions { Enabled = true },
            AutomaticTax = new SessionAutomaticTaxOptions { Enabled = automaticTax },
            ExcludedPaymentMethodTypes = ["wechat_pay", "bancontact", "mb_way", "satispay", "eps"],
            Metadata = new Dictionary<string, string>
            {
                ["payment_id"] = paymentId.ToString(),
                ["reference"] = reference
            },
            LineItems =
            [
                new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = priceData
                }
            ]
        }, cancellationToken: ct);

        if (string.IsNullOrWhiteSpace(session.Id) || string.IsNullOrWhiteSpace(session.Url))
            throw new InvalidOperationException("Stripe-Checkout ohne ID oder URL.");
        return (session.Id, session.Url);
    }

    public async Task<Session> GetSessionAsync(string sessionId, CancellationToken ct = default)
    {
        EnsureEnabled();
        return await new SessionService(_client).GetAsync(sessionId, cancellationToken: ct);
    }

    public Event ConstructEvent(string json, string signature)
    {
        if (!WebhookReady)
            throw new InvalidOperationException("Stripe-Webhook ist nicht konfiguriert.");
        return EventUtility.ConstructEvent(json, signature, _options.StripeWebhookSecret, throwOnApiVersionMismatch: false);
    }

    public async Task<bool> HasActiveTaxRegistrationAsync(CancellationToken ct = default)
    {
        if (!Enabled) return false;
        var list = await new RegistrationService(_client).ListAsync(new RegistrationListOptions { Limit = 20, Status = "active" }, cancellationToken: ct);
        return list.Data.Count > 0;
    }

    private async Task<bool> CanCollectAutomaticTaxAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.StripeTaxCode)) return false;
        try
        {
            return await HasActiveTaxRegistrationAsync(ct);
        }
        catch (StripeException)
        {
            return false;
        }
    }

    private void EnsureEnabled()
    {
        if (!Enabled || _client is null)
            throw new InvalidOperationException("Stripe ist nicht freigeschaltet.");
    }

    private static string RandomLetters(int length)
    {
        const string alphabet = "abcdefghijklmnopqrstuvwxyz";
        return string.Create(length, alphabet, (span, letters) =>
        {
            for (var i = 0; i < span.Length; i++)
                span[i] = letters[Random.Shared.Next(letters.Length)];
        });
    }
}
