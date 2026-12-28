# Rückfragen an den Projektinhaber

## Beantwortet am 21.12.2026

1. Backend: C#
2. Frontend: HTML und JS bleiben
3. PostgreSQL ja; Development zunächst SQLite-Datei; Test/Stage/Prod PostgreSQL
4. Kanonisch `.com`; `.de` leitet weiter; Deutsch bleibt Standardsprache
5. Proxmox, Nginx-Management-VM, Webserver-VM, PostgreSQL-VM
6. Zuerst SMTP, Production später Mailjet
7. PayPal: siehe `_doc/architecture/paypal.md` – fachliche Fragen beantwortet, Konto und Sandbox noch offen
8. Alle Rollen bereits zum Start
9. Serverseitige Verschlüsselung; E2E später
10. Import mit LLM-Prüfung; bei Unsicherheit Admin per E-Mail
11. Vorhandenen Katalog zuerst importieren

## Noch offen, nicht blockierend für den lokalen Start

- Staging-Hostname
- Backup-Speicherort und Fristen
- CI/CD
- SMTP-Zugang lokal hinterlegen, nicht im Chat
- Mailjet später
- PayPal-Geschäftskonto und Sandbox lokal hinterlegen
- Stripe: Sandbox für Payments, Invoicing und Tax begonnen; Live weiter gesperrt
- Bankverbindung und SEPA-Gläubiger-ID lokal hinterlegen
- E-Rechnung XRechnung/ZUGFeRD
- LLM-Endpunkt und Budget
- Community-Funktionen
- Aufbewahrung privater Nachrichten
- Rechtliche Anpassung von Impressum, Datenschutz und AGB auf itaihr.com
