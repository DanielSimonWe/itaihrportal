using System.Globalization;
using System.Text;
using Itaihr.Core.Domain;

namespace Itaihr.Core.Services;

public static class InvoicePdf
{
    public static byte[] Render(Invoice invoice, Order order, Payment payment, ProviderProfile profile, AppUser user, bool english)
    {
        var culture = english ? CultureInfo.GetCultureInfo("en-GB") : CultureInfo.GetCultureInfo("de-DE");
        string Money(decimal v) => v.ToString("C", culture);
        var title = english ? "Invoice" : "Rechnung";
        var lines = new List<string>
        {
            "ITAIHR · IT & AI Service for HR",
            "softwarenaut GmbH",
            "Max-Planck-Straße 4, 85609 Dornach bei München",
            "USt-IdNr. DE285741262 · Amtsgericht München HRB 201712",
            "",
            $"{title} {invoice.Number}",
            $"{(english ? "Date" : "Datum")}: {invoice.Date:yyyy-MM-dd}",
            $"{(english ? "Due" : "Fällig")}: {invoice.Due:yyyy-MM-dd}",
            "",
            profile.CompanyName,
            profile.ContactName,
            user.Email,
            string.IsNullOrWhiteSpace(profile.VatId) ? "" : ((english ? "VAT ID: " : "USt-IdNr.: ") + profile.VatId),
            "",
            $"{(english ? "Service" : "Leistung")}: {order.PackageId} · {order.Months} {(english ? "months" : "Monate")}",
            $"{(english ? "Net" : "Netto")}: {Money(invoice.Net)}",
            $"{(english ? "VAT" : "USt")} {invoice.VatRate:P0}: {Money(invoice.Vat)}",
            $"{(english ? "Total" : "Betrag")}: {Money(invoice.Gross)}",
            "",
            $"{(english ? "Payment method" : "Zahlungsart")}: {payment.Method}",
            $"{(english ? "Reference" : "Verwendungszweck")}: {payment.Reference}",
            payment.Status == PaymentStatus.Paid
                ? (english ? "Amount received." : "Betrag dankend erhalten.")
                : (english ? "Payment outstanding." : "Zahlung noch offen."),
            "",
            english
                ? "This PDF is a technical invoice draft. Binding invoice wording follows legal review."
                : "Dieses PDF ist ein technischer Rechnungsentwurf. Verbindliche Pflichtangaben folgen nach rechtlicher Prüfung."
        };
        return SimplePdf(lines.Where(x => x is not null).Select(x => x ?? "").ToList());
    }

    private static byte[] SimplePdf(List<string> lines)
    {
        var content = new StringBuilder();
        content.AppendLine("BT /F1 11 Tf 50 780 Td 14 TL");
        foreach (var line in lines)
        {
            content.Append('(').Append(Escape(line)).AppendLine(") '");
        }
        content.AppendLine("ET");
        var stream = content.ToString();
        var objects = new[]
        {
            "1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj\n",
            "2 0 obj << /Type /Pages /Kids [3 0 R] /Count 1 >> endobj\n",
            "3 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >> endobj\n",
            $"4 0 obj << /Length {Encoding.ASCII.GetByteCount(stream)} >> stream\n{stream}endstream endobj\n",
            "5 0 obj << /Type /Font /Subtype /Type1 /BaseFont /Helvetica >> endobj\n"
        };
        var sb = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int> { 0 };
        foreach (var obj in objects)
        {
            offsets.Add(Encoding.ASCII.GetByteCount(sb.ToString()));
            sb.Append(obj);
        }
        var xref = Encoding.ASCII.GetByteCount(sb.ToString());
        sb.Append($"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n");
        for (var i = 1; i < offsets.Count; i++)
            sb.Append($"{offsets[i]:D10} 00000 n \n");
        sb.Append($"trailer << /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF");
        return Encoding.ASCII.GetBytes(sb.ToString());
    }

    private static string Escape(string value)
        => value.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)").Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("Ä", "Ae").Replace("Ö", "Oe").Replace("Ü", "Ue").Replace("ß", "ss");
}
