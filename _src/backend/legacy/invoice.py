"""Rechnungs-PDF (DE/EN) mit Pflichtangaben nach § 14 UStG und GiroCode."""
import io, datetime as dt
from reportlab.lib.pagesizes import A4
from reportlab.lib.units import mm
from reportlab.lib import colors
from reportlab.pdfgen import canvas
from reportlab.lib.utils import ImageReader
import config as C, payments as P

RED = colors.HexColor("#a8322d")

def eur(x, en=False):
    s = f"{P.money(x):,.2f}"
    return ("€" + s) if en else (s.replace(",", "X").replace(".", ",").replace("X", ".") + " €")

def d(s, en=False):
    if not s: return ""
    y, m, dd = s[:10].split("-"); return f"{dd}/{m}/{y}" if en else f"{dd}.{m}.{y}"

def render(inv, order, pay, lang="de"):
    en = lang == "en"
    T = (lambda de, e: e if en else de)
    buf = io.BytesIO(); c = canvas.Canvas(buf, pagesize=A4); W, H = A4
    c.setTitle(f"{T('Rechnung', 'Invoice')} {inv['number']}"); c.setAuthor(C.SELLER["name"])
    # Kopf
    c.setFillColor(colors.black); c.setFont("Helvetica-Bold", 20); c.drawString(20*mm, H-25*mm, "IT | AI | HR")
    c.setFont("Helvetica", 8.5); c.setFillColor(colors.HexColor("#333333"))
    c.drawString(20*mm, H-31*mm, T("IT & AI Service for HR · ein Angebot der softwarenaut GmbH", "IT & AI Service for HR · a service of softwarenaut GmbH"))
    c.drawRightString(W-20*mm, H-22*mm, C.SELLER["name"]); c.drawRightString(W-20*mm, H-26*mm, C.SELLER["street"])
    c.drawRightString(W-20*mm, H-30*mm, C.SELLER["city"]); c.drawRightString(W-20*mm, H-34*mm, C.SELLER["email"] + " · " + C.SELLER["phone"])
    # Empfänger
    c.setFont("Helvetica", 7); c.drawString(20*mm, H-50*mm, f"{C.SELLER['name']} · {C.SELLER['street']} · {C.SELLER['city']}")
    c.setFillColor(colors.black); c.setFont("Helvetica", 10.5); y = H-57*mm
    for line in [order["company"], order["contact"]] + [l for l in (order.get("address") or "").splitlines() if l.strip()][:4]:
        c.drawString(20*mm, y, line[:70]); y -= 5*mm
    if order.get("vatid"): c.drawString(20*mm, y, T("USt-IdNr.: ", "VAT ID: ") + order["vatid"]); y -= 5*mm
    # Meta
    meta = [(T("Rechnungsnummer", "Invoice number"), inv["number"]), (T("Rechnungsdatum", "Invoice date"), d(inv["date"], en)),
            (T("Leistungszeitraum", "Service period"), f"{d(inv['period_from'], en)} – {d(inv['period_to'], en)}"),
            (T("Bestellnummer", "Order number"), str(order["id"])), (T("Kundennummer", "Customer number"), f"K-{order['provider_id']:05d}")]
    my = H-57*mm
    for k, v in meta:
        c.setFont("Helvetica", 9); c.setFillColor(colors.HexColor("#4d4d4d")); c.drawString(120*mm, my, k)
        c.setFont("Helvetica-Bold", 9); c.setFillColor(colors.black); c.drawRightString(W-20*mm, my, v); my -= 5*mm
    # Titel
    y = min(y, my) - 12*mm
    c.setFillColor(RED); c.setFont("Helvetica-Bold", 16); c.drawString(20*mm, y, T("Rechnung", "Invoice") + " " + inv["number"]); y -= 10*mm
    # Tabelle
    c.setFillColor(colors.black); c.setFont("Helvetica-Bold", 9)
    c.drawString(20*mm, y, T("Pos.", "Item")); c.drawString(32*mm, y, T("Leistung", "Service")); c.drawRightString(140*mm, y, T("Menge", "Qty"))
    c.drawRightString(165*mm, y, T("Einzelpreis", "Unit price")); c.drawRightString(W-20*mm, y, T("Gesamt", "Total"))
    y -= 2.5*mm; c.setLineWidth(.8); c.line(20*mm, y, W-20*mm, y); y -= 6*mm
    c.setFont("Helvetica", 9.5)
    c.drawString(20*mm, y, "1"); c.drawString(32*mm, y, order["package_name"][:60])
    c.drawRightString(140*mm, y, f"{order['months']} {T('Monate', 'months')}"); c.drawRightString(165*mm, y, eur(order["unit_price"], en)); c.drawRightString(W-20*mm, y, eur(inv["net"], en))
    y -= 5*mm; c.setFont("Helvetica", 8.5); c.setFillColor(colors.HexColor("#4d4d4d"))
    areas = ", ".join(C.AREAS.get(a, a) for a in order.get("areas_list", []))
    if areas: c.drawString(32*mm, y, T("Bereiche: ", "Sections: ") + areas[:95]); y -= 4.5*mm
    c.drawString(32*mm, y, T("Eintrag: ", "Listing: ") + (order.get("title") or "")[:90]); y -= 4*mm
    c.setFillColor(colors.black); y -= 3*mm; c.setLineWidth(.4); c.line(110*mm, y, W-20*mm, y); y -= 6*mm
    def row(k, v, bold=False):
        nonlocal y
        c.setFont("Helvetica-Bold" if bold else "Helvetica", 10 if bold else 9.5); c.drawString(110*mm, y, k); c.drawRightString(W-20*mm, y, v); y -= 5.5*mm
    row(T("Nettobetrag", "Net amount"), eur(inv["net"], en))
    row(T(f"Umsatzsteuer {inv['vat_rate']*100:.0f} %", f"VAT {inv['vat_rate']*100:.0f}%"), eur(inv["vat"], en))
    row(T("Rechnungsbetrag", "Invoice total"), eur(inv["gross"], en), True)
    if inv.get("vat_note"):
        y -= 2*mm; c.setFont("Helvetica-Oblique", 8.5); c.drawString(20*mm, y, inv["vat_note"][:120]); y -= 5*mm
    # Zahlung
    y -= 6*mm; c.setFont("Helvetica-Bold", 10.5); c.setFillColor(RED); c.drawString(20*mm, y, T("Zahlung", "Payment")); y -= 6*mm
    c.setFillColor(colors.black); c.setFont("Helvetica", 9.5)
    m = pay["method"]; name = P.METHODS[m]["en" if en else "de"]
    lines = [T("Zahlungsart: ", "Payment method: ") + name]
    if pay["status"] == "bezahlt":
        lines.append(T(f"Betrag dankend erhalten am {d(pay.get('paid_at'), en)}.", f"Amount received with thanks on {d(pay.get('paid_at'), en)}."))
    elif m in ("invoice", "bank_transfer"):
        lines += [T(f"Bitte überweisen Sie den Rechnungsbetrag bis {d(inv['due'], en)} ohne Abzug.", f"Please transfer the invoice total by {d(inv['due'], en)} without deduction."),
                  T("Verwendungszweck: ", "Reference: ") + pay["reference"],
                  f"{T('Kontoinhaber', 'Account holder')}: {C.BANK['holder']}", f"IBAN: {C.BANK['iban']} · BIC: {C.BANK['bic']}", C.BANK["bank"]]
    elif m == "sepa_debit":
        lines += [T(f"Der Betrag wird frühestens {C.SEPA_PRENOTIFICATION_DAYS} Tage nach Rechnungsdatum von Ihrem Konto {pay.get('iban_masked','')} eingezogen.",
                    f"The amount will be debited from your account {pay.get('iban_masked','')} no earlier than {C.SEPA_PRENOTIFICATION_DAYS} days after the invoice date."),
                  T("Mandatsreferenz: ", "Mandate reference: ") + (pay.get("mandate_ref") or "") + T(" · Gläubiger-ID: ", " · Creditor ID: ") + C.BANK["creditor_id"]]
    else:
        lines.append(T("Die Zahlung erfolgt über den gewählten Zahlungsdienst.", "Payment is made via the selected payment service."))
    for l in lines: c.drawString(20*mm, y, l[:110]); y -= 5*mm
    if m in ("invoice", "bank_transfer") and pay["status"] != "bezahlt":
        img = ImageReader(P.epc_qr_png(inv["gross"], pay["reference"]))
        c.drawImage(img, W-50*mm, y-4*mm, 30*mm, 30*mm); c.setFont("Helvetica", 7.5); c.drawRightString(W-20*mm, y-7*mm, T("GiroCode für Ihre Banking-App", "EPC QR code for your banking app"))
    if C.BANK_IS_SAMPLE:
        c.setFillColor(RED); c.setFont("Helvetica-Bold", 8); c.drawString(20*mm, y-6*mm, T("Hinweis: Muster-Bankverbindung im Prototyp – nicht überweisen.", "Note: sample bank details in the prototype – do not transfer."))
    # Fuß
    c.setFillColor(colors.HexColor("#4d4d4d")); c.setFont("Helvetica", 7.5)
    f = [f"{C.SELLER['name']} · {C.SELLER['street']} · {C.SELLER['city']} · {C.SELLER['email']}",
         T("Geschäftsführer: ", "Managing directors: ") + C.SELLER["managers"] + f" · {C.SELLER['register']} · " + T("USt-IdNr.: ", "VAT ID: ") + C.SELLER["vat_id"],
         f"{C.BANK['bank']} · IBAN {C.BANK['iban']} · BIC {C.BANK['bic']}"]
    for i, l in enumerate(f): c.drawCentredString(W/2, 16*mm - i*3.8*mm, l)
    c.showPage(); c.save(); buf.seek(0); return buf.getvalue()
