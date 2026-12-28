# Lokale Entwicklung

Nur isoliert. Keine Produktionsdaten, keine Live-Zahlungen. Die lokale Entwicklung kann SQLite oder PostgreSQL nutzen.

## Start

```bash
# .env lokal anlegen, Secrets nicht committen
dotnet run --project _src/backend/src/Itaihr.Api -- migrate
dotnet run --project _src/backend/src/Itaihr.Api -- seed
dotnet run --project _src/backend/src/Itaihr.Api
```

`import-catalog` nur bei leerer Datenbank. Einen vorhandenen SQLite-Bestand übernimmt `copy-sqlite`.

Optional der Prüf-Worker:

```bash
dotnet run --project _src/worker/src/Itaihr.Worker
```

Danach: [http://127.0.0.1:8002](http://127.0.0.1:8002)

Tests und Protokoll:

```bash
bash _tests/run.sh
```

Das Protokoll steht in `var/test/protokoll.md`.

Migrationen laufen nur über den Befehl `migrate`, nicht automatisch beim Start.

PostgreSQL:

```bash
# DATABASE_PROVIDER=npgsql und DATABASE_URL in .env setzen, nicht committen
dotnet run --project _src/backend/src/Itaihr.Api -- migrate
dotnet run --project _src/backend/src/Itaihr.Api -- copy-sqlite var/dev/itaihr.db
dotnet run --project _src/backend/src/Itaihr.Api -- seed
```

`copy-sqlite` leert die Zieltabellen und übernimmt den vorhandenen SQLite-Bestand. Schema-Migrationen laufen nur über `migrate`, nicht beim Start. Für Test, Stage und Produktion braucht die PostgreSQL-Verbindung SSL. Die lokale Datei `var/dev/itaihr.db` bleibt als Quelle erhalten.

## Hinweise

- SQLite-Datei: `var/dev/itaihr.db`
- SMTP lokal über IONOS: `smtp.ionos.de`, Port 587, STARTTLS. Zugangsdaten nur in `.env`. Ohne SMTP schreibt Development Mails nach `var/dev/mail`
- Verwaltung lokal: `admin@localhost`, Passwort aus `.env`, MFA-Code `123456`. Außerhalb von Development bleibt Authenticator-MFA Pflicht.
- Stripe-Sandbox ist lokal aktiv, sobald `STRIPE_SECRET_KEY` in `.env` steht; Live-Zahlungen bleiben gesperrt
- Stripe-Webhook lokal mit `stripe listen --forward-to http://127.0.0.1:8002/api/webhooks/stripe --events checkout.session.completed,checkout.session.async_payment_succeeded,checkout.session.async_payment_failed,checkout.session.expired`
- Apple Pay im Stripe-Checkout braucht Safari und eine Karte in Apple Wallet; im Cursor-Browser erscheint der Button, die Zahlung lässt sich dort aber nicht abschließen
- Importierte Katalogeinträge bleiben ungeprüft
- `/api/ready` prüft die Datenbankverbindung
- Der Worker prüft Importe. Der Agent Aufräumen archiviert abgelaufene Einträge und Links, die zweimal mit 404 oder 410 antworten. Gelöscht wird nichts.
- Suchagenten DACH und Europa sowie der Prüfagent laufen über den Worker oder in der Verwaltung unter KI-Agenten > Agenten. Agent anklicken: Reiter Einstellungen, Anweisung (Skill) und Läufe, Start über "Jetzt starten".
- LLM lokal: `LLM_PROVIDER`, `LLM_BASE_URL`, `LLM_API_KEY` und `LLM_MODEL` in `.env`; Schlüssel nicht committen
- Geschätzte Agentenkosten stehen in der Verwaltung unter KI-Agenten > Agenten, Reiter Kosten
