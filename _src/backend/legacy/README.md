# ITAIHR Backend – Bezahlsystem & API

FastAPI-Server (Port 8002, SQLite) für das ITAIHR-Portal: Anbieter-Konten, Bestellungen, Zahlungen, Rechnungen, Verwaltung.
Interaktive API-Dokumentation (OpenAPI/Swagger): `GET /docs`, Schema: `GET /openapi.json`.

Passend zu **ITAIHR-Portal-9** (Website-Paket). Stand: 15.12.2026.

## Start

```bash
pip install -r requirements.txt
python server.py            # http://localhost:8002
```

Konfiguration: `.env.example` nach `.env` kopieren und ausfüllen (oder Umgebungsvariablen setzen).
Das Admin-Passwort wird beim ersten Start in `.admin_password` erzeugt (oder per `ADMIN_PASSWORD` gesetzt).

## Zahlungsarten

| Methode (`payment_method`) | Abwicklung | Ablauf |
|---|---|---|
| `invoice` – Kauf auf Rechnung | eigene | Rechnung (PDF, GiroCode), Zahlungsziel 14 Tage |
| `bank_transfer` – Vorkasse | eigene | Bankdaten + GiroCode, Freischaltung nach Zahlungseingang |
| `sepa_debit` – SEPA-Lastschrift | eigene | Mandat im Formular, Export als pain.008 für das Online-Banking |
| `card`, `apple_pay`, `google_pay`, `klarna` | Stripe Checkout | Weiterleitung zur Stripe-Zahlungsseite, Bestätigung per Webhook/Status-Abfrage |
| `paypal` | PayPal Orders v2 | Weiterleitung zu PayPal, automatisches Capture |

Ohne API-Schlüssel laufen Stripe und PayPal im **Testmodus** (`mode: "demo"`): die Zahlung kann im Formular simuliert werden.
Zahlungsstatus: `offen`, `ausstehend`, `bezahlt`, `abgebrochen`, `fehlgeschlagen`, `storniert`, `erstattet`.

## Umgebungsvariablen

| Variable | Zweck |
|---|---|
| `STRIPE_SECRET_KEY`, `STRIPE_WEBHOOK_SECRET` | Stripe live/test (sk_live_… / sk_test_…), Webhook-Signatur |
| `PAYPAL_CLIENT_ID`, `PAYPAL_SECRET`, `PAYPAL_ENV` (`sandbox`/`live`), `PAYPAL_WEBHOOK_ID` | PayPal REST |
| `BANK_HOLDER`, `BANK_IBAN`, `BANK_BIC`, `BANK_NAME` | Empfängerkonto (Standard: Musterdaten, bitte ersetzen) |
| `SEPA_CREDITOR_ID` | Gläubiger-Identifikationsnummer der Bundesbank (Standard: Muster) |
| `SEPA_PRENOTIFICATION_DAYS` (5), `INVOICE_DUE_DAYS` (14), `VAT_RATE` (19) | Fristen, USt. |
| `PUBLIC_RETURN_URL` | Rücksprung-URL nach Stripe/PayPal (sonst die Bestellseite) |
| `DEMO_AUTOVERIFY` (1) | Prototyp: neue Anbieter sofort verifiziert – im Livebetrieb `0` |
| `ADMIN_PASSWORD`, `ITAI_DB` | Verwaltung, Datenbankpfad |

## Webhooks

- Stripe: `POST /api/webhooks/stripe` – Events `checkout.session.completed`, `checkout.session.async_payment_succeeded`, `checkout.session.async_payment_failed`, `checkout.session.expired`, `charge.refunded`
- PayPal: `POST /api/webhooks/paypal` – Events `PAYMENT.CAPTURE.COMPLETED`, `PAYMENT.CAPTURE.DENIED`, `PAYMENT.CAPTURE.REFUNDED`, `CHECKOUT.ORDER.APPROVED`

Zusätzlich fragt `GET /api/payments/{id}` den Status beim Anbieter ab (funktioniert auch ohne erreichbare Webhooks).

## Endpunkte

Öffentlich / Anbieter (Header `X-Provider-Token` nach Login):

| Methode | Pfad | Zweck |
|---|---|---|
| GET | `/api/health` | Status |
| GET | `/api/payments/methods` | verfügbare Zahlungsarten inkl. Modus |
| POST | `/api/provider/register` · `/login` · `/logout` · `/verify-email` | Anbieter-Konto |
| GET | `/api/provider/me` | Konto, Bestellungen, Zahlungsstatus, Rechnungslinks |
| POST | `/api/order` | Bestellung; Preis serverseitig; Felder `package`, `months`, `areas[]`, `payment_method`, `sepa_iban`, `sepa_holder`, `sepa_mandate`, `return_url` |
| GET | `/api/payments/{id}?t=TOKEN` | Zahlungsstatus (pollt Stripe/PayPal) |
| POST | `/api/payments/{id}/simulate` | nur Testmodus: `{t, outcome: "paid"\|"abgebrochen"}` |
| POST | `/api/payments/{id}/retry` | neue Checkout-Sitzung nach Abbruch |
| GET | `/api/invoices/{token}.pdf` | Rechnung als PDF |
| POST | `/api/webhooks/stripe` · `/api/webhooks/paypal` | Zahlungsbestätigungen |
| POST | `/api/lead`, `/api/report`, `/api/newsletter`, `/api/track`, `/api/click`, `/api/assistant/log` | Formulare & Statistik |

Verwaltung (Header `X-Admin-Token` nach `POST /api/admin/login`):

| Methode | Pfad | Zweck |
|---|---|---|
| GET | `/api/admin/summary` | Kennzahlen inkl. Umsatz |
| GET | `/api/admin/list/{providers\|orders\|payments\|reports\|leads\|subscribers\|assistant}` | Listen |
| GET | `/api/admin/export/{tab}` | CSV |
| PATCH | `/api/admin/payments/{id}` | Status setzen (`bezahlt` bucht den Zahlungseingang) |
| POST | `/api/admin/payments/{id}/refund` | Erstattung (Stripe/PayPal direkt, sonst manuell vermerkt) |
| GET | `/api/admin/payments/sepa-export?date=YYYY-MM-DD` | SEPA-Lastschriftdatei pain.008.001.08 |
| POST | `/api/admin/payments/camt` | Kontoauszug CAMT.053 `{xml}` – automatischer Abgleich per Verwendungszweck und Betrag |
| GET | `/api/admin/invoices/{id}.pdf` | Rechnung |
| PATCH | `/api/admin/orders/{id}` · `/providers/{id}` · `/reports/{id}` · `/leads/{id}` | Status |

## Steuern

19 % USt. für Kunden in Deutschland und für EU-Kunden ohne USt-IdNr.; Reverse Charge (§ 13b UStG) bei EU-Kunden mit USt-IdNr.; Kunden außerhalb der EU: nicht im Inland steuerbar.
E-Rechnung (XRechnung/ZUGFeRD) ist noch nicht enthalten.

## Website anbinden

Die Website ruft die API über `window.__API_BASE__` auf (in jeder HTML-Datei gesetzt, Platzhalter `__PORT_8002__`).
- Lokal: Platzhalter bleibt stehen, die Seiten nutzen automatisch `http://localhost:8002`.
- Eigenes Hosting: in allen HTML-Dateien `__PORT_8002__` durch die API-Adresse ersetzen, z. B. `https://api.itaihr.de`
  (`grep -rl __PORT_8002__ . | xargs sed -i 's#__PORT_8002__#https://api.itaihr.de#g'`).
- CORS ist offen; für den Livebetrieb in `server.py` (CORSMiddleware) auf die eigene Domain beschränken.
- Betrieb hinter HTTPS (z. B. nginx/Caddy als Reverse Proxy, `uvicorn server:app --host 127.0.0.1 --port 8002`).

## Noch nicht enthalten

- Datenimport-Bereich der Verwaltung (`/api/admin/ingest/*`, Datei `admin-import.js`): Diese Endpunkte waren schon im ursprünglichen Website-Paket vorgesehen, sind im Backend aber nicht umgesetzt. Die Website-Daten (Jobs, Nachrichten, Schulungen) liegen als statische Dateien unter `data/`.
- `POST /api/admin/jobs/refresh` ist ein Platzhalter.
- E-Mail-Versand (Bestätigungen, Rechnungsversand) ist nicht eingerichtet.
