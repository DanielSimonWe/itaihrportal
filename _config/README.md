# Konfiguration

- Vorlage: `/.env.example`
- Lokale Werte: `/.env` (gitignored)
- Produktion: Secret-Store bzw. geschützte Serverkonfiguration, niemals Git

Sicherheitskritische Werte ohne Fallback: `SECRET_KEY`, Verschlüsselungsschlüssel, Datenbank-URL, SMTP, Zahlungsanbieter, Bankverbindung.

`PAYMENTS_MODE=disabled` ist der sichere Default, bis Sandbox- oder Live-Zugänge freigegeben sind.
