# Stripe-Anbindung

Stand: 22.12.2026. Sandbox zuerst. Keine Live-Zahlungen ohne ausdrückliche Freigabe.

## Produkte

- Payments: Stripe-hosted Checkout Sessions für einmalige Premium-Laufzeiten in EUR
- Invoicing: `invoice_creation` nach erfolgreicher Checkout-Zahlung, zusätzlich das technische ITAIHR-PDF
- Tax: Stripe Tax vorbereitet, `automatic_tax` erst bei aktiver Registrierung und gesetztem `STRIPE_TAX_CODE`

## Ablauf

1. Anbieter wählt Stripe auf der Anbieterseite
2. Server legt die Bestellung mit serverseitigem Betrag an
3. Stripe Checkout übernimmt die Zahlung mit dynamischen Zahlungsarten. Ausgeschlossen sind WeChat Pay, Bancontact, MB WAY, Satispay und EPS. Apple Pay erscheint nur in Safari bzw. auf Apple-Geräten mit einer Karte in Wallet.
4. Webhook `checkout.session.completed` und `checkout.session.async_payment_succeeded` erfüllen die Bestellung nur bei `payment_status` ungleich `unpaid`
5. Rückkehrseite allein schaltet nichts frei; die Statusabfrage prüft die Session zusätzlich serverseitig

## Steuer

Die Sandbox hat Tax Settings `active`, aber keine Registrierung. Eine Testberechnung für Deutschland mit `txcd_20060002` lieferte `taxability_reason=not_collecting`. Deshalb bleibt `automatic_tax` aus, bis eine Registrierung im Stripe-Dashboard hinterlegt ist. Die bisherigen Bruttopreise mit 19 % USt. bleiben bis dahin maßgeblich.

Kandidaten für den Produktsteuercode, rechtlich vom Steuerberater zu bestätigen:

- `txcd_20060002` Advertising Services
- `txcd_10000000` General - Electronically Supplied Services (aktueller Konto-Default)
- `txcd_20060048` Consulting Services für Beratungsleistungen von softwarenaut, nicht für ITAIHR-Anzeigen

## Schlüssel

Secrets nur in `.env` oder einem Secret-Store. Keine Schlüssel im Quellcode. Live-Schlüssel nur mit `PAYMENTS_LIVE=approved` außerhalb von Development.

Webhook lokal: `stripe listen --forward-to http://127.0.0.1:8002/api/webhooks/stripe`
