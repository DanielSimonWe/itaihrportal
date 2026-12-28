# Sicherheitsbefunde Prototyp

Bewertung gegen OWASP ASVS, Stand Analyse 21.12.2026. Der Prototyp ist nicht produktionsfähig.

## Kritisch / hoch

1. **Zahlungs-Simulation** – `POST /api/payments/{id}/simulate` bucht Demo-Zahlungen als bezahlt. In Produktion technisch ausschließen.
2. **Demo-Autoverifizierung** – `DEMO_AUTOVERIFY` Default `1`. Neue Anbieter sind sofort `verifiziert` und können bestellen.
3. **E-Mail-Verifizierung wirkungslos** – Registrierung setzt `email_ok=0`, aber nie `code`. `verify-email` akzeptiert dann jeden Code.
4. **Kein E-Mail-Versand** – Verifizierung, Newsletter-DOI und Rechnungen können nicht zugestellt werden.
5. **Offenes CORS** – `allow_origins=["*"]`.
6. **Sessions ohne Timeout** – Token in `sessions` ohne Ablauf und ohne Gerätebindung.
7. **Ein gemeinsames Admin-Passwort** – keine individuellen Admin-Identitäten, kein MFA, Passwortwechsel ohne altes Passwort.
8. **Musterbankverbindung im Code** – IBAN `DE02120300000000202051`, Gläubiger-ID `DE98ZZZ09999999999`.
9. **Capability-URLs** – Zahlungs- und Rechnungstoken in Query/Pfad.
10. **SEPA-IBAN im Klartext** in SQLite.
11. **Admin-Zahlungsliste** liefert Payment-Token und Mandatsdaten.
12. **Rücksprung-Fallback** auf `https://www.perplexity.ai`.
13. **Keine Rate-Limits**, kein Brute-Force-Schutz.
14. **Fehlerdetails an Clients** – `Serverfehler: {exc}`.
15. **Öffentliches `/docs`**.
16. **Uvicorn bindet `0.0.0.0`**.
17. **`.admin_password` im Klartext**, falls `ADMIN_PASSWORD` fehlt.
18. **`.env.example` setzt `VAT_RATE=19`**, Code erwartet `0.19`.

## Mittel

- Passwort-Hashing mit scrypt ist brauchbar, Ziel bleibt Argon2id.
- Geldbeträge als `REAL`/`float`.
- Rechnungsnummern über `COUNT(*)+1`, nicht konkurrenzsicher.
- Stripe prüft beim Polling `payment_status`, Webhook zusätzlich Betrag/Währung nicht vollständig gegen die Bestellung.
- PayPal-Capture kann über Status-Polling ausgelöst werden.
- CAMT-Parser ohne robuste Betrags-/Währungsprüfung.
- Perplexity-Skripte auf allen öffentlichen Seiten.
- Frontend-Tokens im JS-Speicher, anfällig bei XSS.
- Tracking- und Assistant-Felder zwischen Frontend und Backend inkonsistent.

## Positiv

- SQL durchgängig parametrisiert.
- Passwortvergleich mit `compare_digest`.
- Stripe-Webhook ohne Secret fail-closed.
- PayPal-Webhook ohne Konfiguration fail-closed.
- Serverseitige Preisberechnung.
- IBAN-Prüfung per Mod-97.
- Honeypot bei Registrierung und Formularen.
- `esc()` im Frontend für dynamische HTML-Ausgaben.

## Produktionsregeln

- Fehlende sicherheitskritische Konfiguration: Start verweigern oder Funktion deaktivieren.
- Keine Demo-Fallbacks, keine Musterbank, keine Simulation.
- Secrets nur über Umgebung oder Secret-Store.
- Migrationen nur manuell.
