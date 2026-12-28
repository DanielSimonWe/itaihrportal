# Architekturentscheidungen

Stand: 21.12.2026. Bestätigt durch den Projektinhaber, soweit nicht als offen markiert.

## ADR-001 Backend

C#/.NET. Das vorhandene FastAPI-Backend bleibt als fachliche Referenz unter `_src/backend/legacy`.

## ADR-002 Frontend

HTML und JavaScript von Portal-9 bleiben erhalten. Kein Redesign in dieser Phase.

## ADR-003 Datenbank

- Development: SQLite-Datei oder PostgreSQL
- Test, Staging, Production: PostgreSQL auf eigener VM

Migrationen laufen über einen separat aufzurufenden Befehl, niemals automatisch beim Start in Test, Staging oder Production.

## ADR-004 Domain

Kanonisch ist `https://itaihr.com`. `itaihr.de` leitet auf `.com` weiter. Deutsch bleibt die Standardsprache.

Rechtstexte werden nicht eigenmächtig geändert. Canonicals, Sitemap und technische Domainangaben werden auf `.com` umgestellt. Impressum, Datenschutz und AGB bleiben bis zur rechtlichen Prüfung unverändert und sind als offener Punkt geführt.

## ADR-005 Infrastruktur

```
Internet → Nginx-Management-VM → Webserver-VM → PostgreSQL-VM
```

Alle Systeme laufen als VMs auf einem Proxmox-Server. TLS und Weiterleitung liegen am Nginx.

## ADR-006 E-Mail

Zuerst SMTP. Für Production später Mailjet. Ohne SMTP-Konfiguration bleibt der Versand deaktiviert.

## ADR-007 Rollen

Zum Start gelten alle vorgesehenen Rollen: Administrator, Moderator, Redakteur, Benutzer, Jobsuchender, Freelancer, Unternehmen/Recruiter, Anbieter.

## ADR-008 Nachrichten

Serverseitige authentifizierte Verschlüsselung. Ende-zu-Ende folgt in einer späteren Version. Die aktuelle Umsetzung wird nicht als Ende-zu-Ende bezeichnet.

## ADR-009 Import und KI

Importprüfung durch Agenten. Bei Unsicherheit des prüfenden Agenten kann ein Administrator per E-Mail informiert werden. Vorhandener Katalog wird zuerst importiert, Status ungeprüft.

## ADR-010 Zahlungen

PayPal ist fachlich gewünscht, aber noch nicht live. Details und offene Firmenentscheidungen: `_doc/architecture/paypal.md`.

Stripe, Bankverbindung und SEPA-Gläubiger-ID sind noch nicht freigegeben. Zahlungssimulation bleibt ausgeschlossen.

## Noch offen

- Staging-Hostname, Backup-Ort, CI/CD
- SMTP-Zugangsdaten lokal hinterlegen
- PayPal-Geschäftskonto und Sandbox
- LLM-Endpunkt und Budget
- Aufbewahrungsfristen
- Rechtliche Domainanpassung der Texte
