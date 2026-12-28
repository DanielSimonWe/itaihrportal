"""Konfiguration über Umgebungsvariablen. Ohne Zugangsdaten laufen Stripe und PayPal im Testmodus (simuliert)."""
import os, secrets, pathlib

BASE = pathlib.Path(__file__).parent
# optionale .env-Datei neben config.py (KEY=WERT je Zeile); echte Umgebungsvariablen haben Vorrang
_envf = BASE / ".env"
if _envf.exists():
    for _l in _envf.read_text(encoding="utf-8").splitlines():
        _l = _l.strip()
        if _l and not _l.startswith("#") and "=" in _l:
            _k, _v = _l.split("=", 1)
            if _v.strip(): os.environ.setdefault(_k.strip(), _v.strip())
DB_PATH = os.getenv("ITAI_DB", str(BASE / "itaihr.db"))

def env(k, d=""):
    return os.getenv(k, d).strip()

# Verkäufer (Rechnungsaussteller) – laut Impressum
SELLER = {
    "name": "softwarenaut GmbH",
    "street": "Max-Planck-Straße 4",
    "city": "85609 Dornach bei München",
    "country": "Deutschland",
    "vat_id": "DE285741262",
    "register": "Amtsgericht München, HRB 201712",
    "managers": "Dr. Bahadur Shah, Daniel Wolf",
    "email": "info@softwarenaut.de",
    "phone": "+49 (0)89 / 309 089 309",
}

# Bankverbindung für Rechnung, Vorkasse und SEPA-Lastschrift (vor dem Livegang ersetzen)
BANK = {
    "holder": env("BANK_HOLDER", "softwarenaut GmbH"),
    "iban": env("BANK_IBAN", "DE02120300000000202051"),   # Muster-IBAN, bitte ersetzen
    "bic": env("BANK_BIC", "BYLADEM1001"),                # Muster-BIC, bitte ersetzen
    "bank": env("BANK_NAME", "Musterbank (bitte ersetzen)"),
    "creditor_id": env("SEPA_CREDITOR_ID", "DE98ZZZ09999999999"),  # Gläubiger-ID, Muster
}
BANK_IS_SAMPLE = not env("BANK_IBAN")

VAT_RATE = float(env("VAT_RATE", "0.19"))
INVOICE_DUE_DAYS = int(env("INVOICE_DUE_DAYS", "14"))
SEPA_PRENOTIFICATION_DAYS = int(env("SEPA_PRENOTIFICATION_DAYS", "5"))

# Zahlungsdienstleister
STRIPE_SECRET_KEY = env("STRIPE_SECRET_KEY")
STRIPE_WEBHOOK_SECRET = env("STRIPE_WEBHOOK_SECRET")
PAYPAL_CLIENT_ID = env("PAYPAL_CLIENT_ID")
PAYPAL_SECRET = env("PAYPAL_SECRET")
PAYPAL_ENV = env("PAYPAL_ENV", "sandbox")  # sandbox | live
PAYPAL_WEBHOOK_ID = env("PAYPAL_WEBHOOK_ID")
PAYPAL_API = "https://api-m.paypal.com" if PAYPAL_ENV == "live" else "https://api-m.sandbox.paypal.com"

# Betrieb
DEMO_AUTOVERIFY = env("DEMO_AUTOVERIFY", "1") == "1"   # Prototyp: neue Anbieter sofort verifiziert
PUBLIC_RETURN_URL = env("PUBLIC_RETURN_URL")           # optional feste Rücksprung-URL nach Zahlung

_pw_file = BASE / ".admin_password"
if env("ADMIN_PASSWORD"):
    ADMIN_PASSWORD_INITIAL = env("ADMIN_PASSWORD")
elif _pw_file.exists():
    ADMIN_PASSWORD_INITIAL = _pw_file.read_text().strip()
else:
    ADMIN_PASSWORD_INITIAL = "itaihr-" + secrets.token_urlsafe(9)
    _pw_file.write_text(ADMIN_PASSWORD_INITIAL)

# Preise (netto, € pro Monat) – identisch mit data/pricing.js
PACKAGES = {
    "basis": {"name": "Basis-Eintrag", "name_en": "Basic listing", "price": 0, "areas": 0, "kind": "free"},
    "premium_1": {"name": "Premium-Eintrag – 1 Bereich", "name_en": "Premium listing – 1 section", "price": 99, "areas": 1, "kind": "premium"},
    "premium_2": {"name": "Premium-Eintrag – 2 Bereiche", "name_en": "Premium listing – 2 sections", "price": 179, "areas": 2, "kind": "premium"},
    "premium_3": {"name": "Premium-Eintrag – 3 Bereiche", "name_en": "Premium listing – 3 sections", "price": 249, "areas": 3, "kind": "premium"},
    "premium_4": {"name": "Premium-Eintrag – 4 Bereiche", "name_en": "Premium listing – 4 sections", "price": 329, "areas": 4, "kind": "premium"},
    "premium_all": {"name": "Premium-Eintrag – Alle 6 Bereiche", "name_en": "Premium listing – All 6 sections", "price": 399, "areas": 6, "kind": "premium"},
    "newsletter": {"name": "Newsletter-Sponsoring", "name_en": "Newsletter sponsoring", "price": None, "areas": 0, "kind": "request"},
}
AREAS = {"jobs": "Jobbörse", "schulungen": "Schulungen", "dienstleister": "Dienstleister", "it": "IT für HR", "ai": "AI für HR", "events": "Events"}
MIN_MONTHS = 3
