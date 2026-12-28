"""Zahlungsarten und Schnittstellen: Rechnung, Vorkasse-Überweisung (GiroCode), SEPA-Lastschrift (eigenes Mandat,
pain.008-Export), Stripe Checkout (Kreditkarte, Apple Pay, Google Pay, Klarna), PayPal Orders API v2,
Webhooks (Stripe-Signatur, PayPal-Verifikation) und CAMT.053-Kontoauszugsabgleich."""
import base64, hashlib, hmac, io, json, re, time, datetime as dt, xml.etree.ElementTree as ET
from decimal import Decimal, ROUND_HALF_UP
import httpx, segno
import segno.helpers
import config as C

METHODS = {
    "invoice":      {"de": "Kauf auf Rechnung", "en": "Invoice", "d_de": f"Zahlbar innerhalb von {C.INVOICE_DUE_DAYS} Tagen per Überweisung", "d_en": f"Payable within {C.INVOICE_DUE_DAYS} days by bank transfer", "via": "own"},
    "bank_transfer":{"de": "Vorkasse per Überweisung", "en": "Prepayment by bank transfer", "d_de": "Mit GiroCode für die Banking-App, Freischaltung nach Zahlungseingang", "d_en": "With EPC QR code for your banking app, activation after receipt", "via": "own"},
    "sepa_debit":   {"de": "SEPA-Lastschrift", "en": "SEPA direct debit", "d_de": "Bequemer Einzug vom Firmenkonto per SEPA-Mandat", "d_en": "Convenient collection from your business account via SEPA mandate", "via": "own"},
    "card":         {"de": "Kreditkarte", "en": "Credit card", "d_de": "Visa, Mastercard, American Express", "d_en": "Visa, Mastercard, American Express", "via": "stripe"},
    "paypal":       {"de": "PayPal", "en": "PayPal", "d_de": "Bezahlen mit Ihrem PayPal-Konto", "d_en": "Pay with your PayPal account", "via": "paypal"},
    "apple_pay":    {"de": "Apple Pay", "en": "Apple Pay", "d_de": "Auf iPhone, iPad und Mac mit Safari", "d_en": "On iPhone, iPad and Mac with Safari", "via": "stripe"},
    "google_pay":   {"de": "Google Pay", "en": "Google Pay", "d_de": "Auf Android und in Chrome", "d_en": "On Android and in Chrome", "via": "stripe"},
    "klarna":       {"de": "Klarna", "en": "Klarna", "d_de": "Sofort bezahlen oder später per Klarna", "d_en": "Pay now or later with Klarna", "via": "stripe"},
}

def mode(method):
    via = METHODS[method]["via"]
    if via == "stripe": return "live" if C.STRIPE_SECRET_KEY.startswith("sk_live") else ("test" if C.STRIPE_SECRET_KEY else "demo")
    if via == "paypal": return ("live" if C.PAYPAL_ENV == "live" else "test") if C.PAYPAL_CLIENT_ID and C.PAYPAL_SECRET else "demo"
    return "live"

def methods_public(lang="de"):
    en = lang == "en"
    return [{"id": k, "name": v["en" if en else "de"], "desc": v["d_en" if en else "d_de"], "provider": v["via"], "mode": mode(k)} for k, v in METHODS.items()]

# ---------- Beträge ----------
def money(x): return Decimal(str(x)).quantize(Decimal("0.01"), rounding=ROUND_HALF_UP)

def vat_for(country, vat_id):
    """19 % USt; Reverse Charge bei EU-Unternehmen außerhalb Deutschlands mit USt-IdNr.; 0 % außerhalb der EU (nicht steuerbar)."""
    c = (country or "DE").strip().upper()[:2]
    v = (vat_id or "").replace(" ", "").upper()
    eu = {"AT","BE","BG","CY","CZ","DK","EE","ES","FI","FR","GR","HR","HU","IE","IT","LT","LU","LV","MT","NL","PL","PT","RO","SE","SI","SK"}
    if c == "DE" or not c: return C.VAT_RATE, ""
    if c in eu and re.match(r"^[A-Z]{2}[0-9A-Z]{8,12}$", v): return 0.0, "Steuerschuldnerschaft des Leistungsempfängers (Reverse Charge, § 13b UStG / Art. 196 MwSt-Richtlinie)"
    if c in eu: return C.VAT_RATE, ""
    return 0.0, "Nicht im Inland steuerbare Leistung (§ 3a Abs. 2 UStG)"

# ---------- IBAN / SEPA ----------
def iban_valid(iban):
    s = re.sub(r"\s+", "", iban or "").upper()
    if not re.match(r"^[A-Z]{2}\d{2}[A-Z0-9]{11,30}$", s): return False
    r = s[4:] + s[:4]
    n = "".join(str(int(ch, 36)) for ch in r)
    return int(n) % 97 == 1

def iban_mask(iban):
    s = re.sub(r"\s+", "", iban).upper(); return s[:4] + " **** **** " + s[-4:]

def epc_qr_svg(amount, reference, name=None, iban=None, bic=None):
    """GiroCode (EPC069-12) als SVG-Data-URI."""
    q = segno.helpers.make_epc_qr(name=name or C.BANK["holder"], iban=iban or C.BANK["iban"], amount=float(amount), text=reference[:140], bic=bic or C.BANK["bic"], encoding=1)
    buf = io.BytesIO(); q.save(buf, kind="svg", scale=5, border=2, dark="#111")
    return "data:image/svg+xml;base64," + base64.b64encode(buf.getvalue()).decode()

def epc_qr_png(amount, reference):
    q = segno.helpers.make_epc_qr(name=C.BANK["holder"], iban=C.BANK["iban"], amount=float(amount), text=reference[:140], bic=C.BANK["bic"], encoding=1)
    buf = io.BytesIO(); q.save(buf, kind="png", scale=6, border=2); buf.seek(0); return buf

def pain008(debits, collection_date):
    """SEPA-Lastschrift-Datei pain.008.001.08 (CORE) für den Upload ins Online-Banking/EBICS."""
    ns = "urn:iso:std:iso:20022:tech:xsd:pain.008.001.08"
    ET.register_namespace("", ns)
    q = lambda t: f"{{{ns}}}{t}"
    root = ET.Element(q("Document")); cd = ET.SubElement(root, q("CstmrDrctDbtInitn"))
    msg_id = "ITAIHR-" + dt.datetime.utcnow().strftime("%Y%m%d%H%M%S")
    total = sum(money(d["amount"]) for d in debits)
    gh = ET.SubElement(cd, q("GrpHdr"))
    for k, v in (("MsgId", msg_id), ("CreDtTm", dt.datetime.utcnow().replace(microsecond=0).isoformat()), ("NbOfTxs", str(len(debits))), ("CtrlSum", f"{total:.2f}")): ET.SubElement(gh, q(k)).text = v
    ET.SubElement(ET.SubElement(gh, q("InitgPty")), q("Nm")).text = C.BANK["holder"]
    pi = ET.SubElement(cd, q("PmtInf"))
    ET.SubElement(pi, q("PmtInfId")).text = msg_id + "-1"; ET.SubElement(pi, q("PmtMtd")).text = "DD"
    ET.SubElement(pi, q("NbOfTxs")).text = str(len(debits)); ET.SubElement(pi, q("CtrlSum")).text = f"{total:.2f}"
    pt = ET.SubElement(pi, q("PmtTpInf")); ET.SubElement(ET.SubElement(pt, q("SvcLvl")), q("Cd")).text = "SEPA"
    ET.SubElement(ET.SubElement(pt, q("LclInstrm")), q("Cd")).text = "CORE"; ET.SubElement(pt, q("SeqTp")).text = "RCUR"
    ET.SubElement(pi, q("ReqdColltnDt")).text = collection_date
    ET.SubElement(ET.SubElement(pi, q("Cdtr")), q("Nm")).text = C.BANK["holder"]
    ET.SubElement(ET.SubElement(ET.SubElement(pi, q("CdtrAcct")), q("Id")), q("IBAN")).text = C.BANK["iban"]
    ET.SubElement(ET.SubElement(ET.SubElement(pi, q("CdtrAgt")), q("FinInstnId")), q("BICFI")).text = C.BANK["bic"]
    ET.SubElement(pi, q("ChrgBr")).text = "SLEV"
    oth = ET.SubElement(ET.SubElement(ET.SubElement(ET.SubElement(pi, q("CdtrSchmeId")), q("Id")), q("PrvtId")), q("Othr"))
    ET.SubElement(oth, q("Id")).text = C.BANK["creditor_id"]; ET.SubElement(ET.SubElement(oth, q("SchmeNm")), q("Prtry")).text = "SEPA"
    for d in debits:
        tx = ET.SubElement(pi, q("DrctDbtTxInf"))
        ET.SubElement(ET.SubElement(tx, q("PmtId")), q("EndToEndId")).text = d["reference"][:35]
        a = ET.SubElement(tx, q("InstdAmt"), Ccy="EUR"); a.text = f"{money(d['amount']):.2f}"
        mr = ET.SubElement(ET.SubElement(tx, q("DrctDbtTx")), q("MndtRltdInf"))
        ET.SubElement(mr, q("MndtId")).text = d["mandate_ref"]; ET.SubElement(mr, q("DtOfSgntr")).text = d["mandate_date"]
        ET.SubElement(ET.SubElement(tx, q("DbtrAgt")), q("FinInstnId"))
        ET.SubElement(ET.SubElement(tx, q("Dbtr")), q("Nm")).text = d["holder"][:70]
        ET.SubElement(ET.SubElement(ET.SubElement(tx, q("DbtrAcct")), q("Id")), q("IBAN")).text = d["iban"]
        ET.SubElement(ET.SubElement(tx, q("RmtInf")), q("Ustrd")).text = d["reference"][:140]
    return b'<?xml version="1.0" encoding="UTF-8"?>\n' + ET.tostring(root, encoding="utf-8")

def parse_camt053(xml_bytes):
    """Gutschriften aus einem CAMT.053/054-Kontoauszug: [{amount, text, date}]"""
    root = ET.fromstring(xml_bytes); out = []
    strip = lambda t: t.split("}")[-1]
    for ntry in root.iter():
        if strip(ntry.tag) != "Ntry": continue
        vals = {strip(e.tag): (e.text or "") for e in ntry.iter()}
        if vals.get("CdtDbtInd") != "CRDT": continue
        texts = " ".join((e.text or "") for e in ntry.iter() if strip(e.tag) in ("Ustrd", "Ref", "AddtlNtryInf", "EndToEndId"))
        amt = next((e.text for e in ntry.iter() if strip(e.tag) == "Amt"), "0")
        date = next((e.text for e in ntry.iter() if strip(e.tag) in ("Dt", "DtTm")), "")
        out.append({"amount": float(amt), "text": texts, "date": date[:10]})
    return out

# ---------- Stripe (REST, ohne SDK) ----------
STRIPE_TYPES = {"card": ["card"], "apple_pay": ["card"], "google_pay": ["card"], "klarna": ["klarna"]}

def _stripe(method, path, data=None):
    r = httpx.request(method, "https://api.stripe.com/v1" + path, data=data, auth=(C.STRIPE_SECRET_KEY, ""), timeout=20)
    j = r.json()
    if r.status_code >= 400: raise RuntimeError(j.get("error", {}).get("message", "Stripe-Fehler"))
    return j

def stripe_checkout(pay, order, return_url, lang):
    data = {"mode": "payment", "success_url": f"{return_url}?zahlung={pay['id']}&t={pay['token']}", "cancel_url": f"{return_url}?zahlung={pay['id']}&t={pay['token']}&abbruch=1",
            "client_reference_id": str(pay["id"]), "customer_email": order["email"], "locale": "en" if lang == "en" else "de",
            "metadata[payment_id]": str(pay["id"]), "metadata[order_id]": str(order["id"]),
            "payment_intent_data[metadata][payment_id]": str(pay["id"]), "payment_intent_data[description]": pay["reference"],
            "line_items[0][quantity]": "1", "line_items[0][price_data][currency]": "eur",
            "line_items[0][price_data][unit_amount]": str(int(money(pay["amount"]) * 100)),
            "line_items[0][price_data][product_data][name]": f"ITAIHR {order['package_name']} · {order['months']} Monate"}
    for i, t in enumerate(STRIPE_TYPES[pay["method"]]): data[f"payment_method_types[{i}]"] = t
    s = _stripe("POST", "/checkout/sessions", data)
    return s["id"], s["url"]

def stripe_status(session_id):
    s = _stripe("GET", f"/checkout/sessions/{session_id}")
    return {"paid": s.get("payment_status") == "paid", "expired": s.get("status") == "expired", "intent": s.get("payment_intent")}

def stripe_refund(intent_id, amount=None):
    d = {"payment_intent": intent_id}
    if amount: d["amount"] = str(int(money(amount) * 100))
    return _stripe("POST", "/refunds", d)

def stripe_verify(payload: bytes, header: str, tolerance=300):
    """Stripe-Signature: t=...,v1=... → HMAC-SHA256(secret, f"{t}.{payload}")"""
    if not C.STRIPE_WEBHOOK_SECRET: return False
    parts = dict(p.split("=", 1) for p in (header or "").split(",") if "=" in p)
    t = parts.get("t", ""); sigs = [v for k, v in (p.split("=", 1) for p in header.split(",") if "=" in p) if k == "v1"]
    if not t or abs(time.time() - int(t)) > tolerance: return False
    exp = hmac.new(C.STRIPE_WEBHOOK_SECRET.encode(), f"{t}.".encode() + payload, hashlib.sha256).hexdigest()
    return any(hmac.compare_digest(exp, s) for s in sigs)

# ---------- PayPal Orders API v2 ----------
_pp_token = {"v": None, "exp": 0}
def _pp_auth():
    if _pp_token["v"] and _pp_token["exp"] > time.time() + 60: return _pp_token["v"]
    r = httpx.post(C.PAYPAL_API + "/v1/oauth2/token", data={"grant_type": "client_credentials"}, auth=(C.PAYPAL_CLIENT_ID, C.PAYPAL_SECRET), timeout=20)
    r.raise_for_status(); j = r.json(); _pp_token.update(v=j["access_token"], exp=time.time() + j.get("expires_in", 3000)); return j["access_token"]

def _pp(method, path, body=None, headers=None):
    h = {"Authorization": "Bearer " + _pp_auth(), "Content-Type": "application/json", **(headers or {})}
    r = httpx.request(method, C.PAYPAL_API + path, json=body, headers=h, timeout=20)
    j = r.json() if r.content else {}
    if r.status_code >= 400: raise RuntimeError(j.get("message") or j.get("error_description") or "PayPal-Fehler")
    return j

def paypal_create(pay, order, return_url, lang):
    body = {"intent": "CAPTURE", "purchase_units": [{"reference_id": str(pay["id"]), "custom_id": str(pay["id"]), "invoice_id": pay["reference"],
            "description": f"ITAIHR {order['package_name']}"[:127], "amount": {"currency_code": "EUR", "value": f"{money(pay['amount']):.2f}"}}],
            "payment_source": {"paypal": {"experience_context": {"brand_name": "ITAIHR", "locale": "en-GB" if lang == "en" else "de-DE", "user_action": "PAY_NOW",
            "shipping_preference": "NO_SHIPPING", "return_url": f"{return_url}?zahlung={pay['id']}&t={pay['token']}", "cancel_url": f"{return_url}?zahlung={pay['id']}&t={pay['token']}&abbruch=1"}}}}
    j = _pp("POST", "/v2/checkout/orders", body, {"PayPal-Request-Id": f"itaihr-{pay['id']}"})
    link = next((l["href"] for l in j.get("links", []) if l["rel"] in ("payer-action", "approve")), None)
    return j["id"], link

def paypal_status(pp_order_id):
    """Status abfragen; genehmigte Zahlungen werden direkt eingezogen (Capture)."""
    j = _pp("GET", f"/v2/checkout/orders/{pp_order_id}")
    if j.get("status") == "APPROVED":
        j = _pp("POST", f"/v2/checkout/orders/{pp_order_id}/capture", {}, {"PayPal-Request-Id": f"cap-{pp_order_id}"})
    cap = None
    try: cap = j["purchase_units"][0]["payments"]["captures"][0]["id"]
    except Exception: pass
    return {"paid": j.get("status") == "COMPLETED", "capture": cap, "status": j.get("status")}

def paypal_refund(capture_id, amount=None):
    body = {"amount": {"currency_code": "EUR", "value": f"{money(amount):.2f}"}} if amount else {}
    return _pp("POST", f"/v2/payments/captures/{capture_id}/refund", body)

def paypal_verify(headers, event):
    if not (C.PAYPAL_WEBHOOK_ID and C.PAYPAL_CLIENT_ID): return False
    body = {"auth_algo": headers.get("paypal-auth-algo"), "cert_url": headers.get("paypal-cert-url"), "transmission_id": headers.get("paypal-transmission-id"),
            "transmission_sig": headers.get("paypal-transmission-sig"), "transmission_time": headers.get("paypal-transmission-time"),
            "webhook_id": C.PAYPAL_WEBHOOK_ID, "webhook_event": event}
    try: return _pp("POST", "/v1/notifications/verify-webhook-signature", body).get("verification_status") == "SUCCESS"
    except Exception: return False
