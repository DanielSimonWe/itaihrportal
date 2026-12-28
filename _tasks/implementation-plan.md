# Implementierungsplan

Statuswerte: `offen`, `in Arbeit`, `blockiert`, `erledigt`, `geprüft`.

Eine Phase gilt erst nach erfolgreicher Überprüfung als abgeschlossen.

## Phase 1 – Bestandsaufnahme und Vergleich

Status: `geprüft`

- Archive getrennt entpackt nach `_analysis/portal-3`, `_analysis/portal-9`, `_analysis/backend-2`
- Portal-9 als neuere Baseline bestätigt: einziger Diff ist der API-Platzhalter
- Backend, Daten, Security, Rechtstexte inventarisiert

Abhängigkeiten: keine  
Ergebnis: `_doc/architecture/inventory.md`

## Phase 2 – Rückfragen und Architekturentscheidung

Status: `erledigt`

- Blockierende Antworten vom 21.12.2026 übernommen
- ADRs: `_doc/architecture/decisions.md`

Abhängigkeiten: Phase 1

## Phase 3 – Konsolidierung der Projektstruktur

Status: `in Arbeit`

- Verzeichnisstruktur angelegt
- Portal-9 nach `_src/frontend` kopiert
- Backend-Prototyp unverändert nach `_src/backend/legacy` kopiert
- `.gitignore`, `.env.example`, README, AGENTS.md angelegt
- Originalarchive und `_analysis/` ignoriert

Abhängigkeiten: Phase 1  
Offen: Feinstruktur des Produktionsbackends nach ADR-001

## Phase 4 – Datenbank und Backend

Status: `in Arbeit`

- PostgreSQL-Schema für alle geforderten Entitäten
- Versionierte Migrationen, manueller Aufruf
- Import der JS/JSON-Bestände als ungeprüft
- Katalog-APIs `/api/jobs`, `/api/sponsored`, Verzeichnis
- Erhalt der Preis- und Bestellregeln

Abhängigkeiten: Phase 2 Fragen 1–4, 48–50

## Phase 5 – Security und Authentifizierung

Status: `in Arbeit`

- Argon2id, Session-TTL, CSRF, Rate-Limits, Security-Header
- E-Mail-Verifizierung mit einmaligen Tokens
- Passwort vergessen/ändern, MFA für Admins
- Rollen serverseitig
- Demo-Funktionen entfernen
- Feldverschlüsselung, Schlüsselversionierung

Abhängigkeiten: Phase 4, Fragen 16, 28–31, 43–46

## Phase 6 – Frontend-Integration

Status: `in Arbeit`

- Zentrale API-Basis, Same-Origin `/api`
- Perplexity-Skripte und Platzhalter entfernen
- Kataloge vom Backend
- DE/EN erhalten, Wissensseite EN ergänzen
- SEO, Sitemap, RSS, Fehlerseiten

Abhängigkeiten: Phase 4–5, Frage 2 und 6

## Phase 7 – Administrationsportal

Status: `in Arbeit`

- Eigenständiger geschützter Admin-Bereich
- Dashboard, Benutzer, Content, Commercial, Communication, System
- Individuelle Admin-Identitäten, Audit

Abhängigkeiten: Phase 5

## Phase 8 – Automation Engine

Status: `in Arbeit`

- Persistente Queue, Scheduler, Worker
- Konfigurierbare Workflows, Retry, DLQ, Locks, Limits
- Admin-Steuerung und Laufhistorie

Abhängigkeiten: Phase 4 und 7

## Phase 9 – Datenimport und KI

Status: `blockiert`

- Quellenverwaltung und Ingest-APIs, die das Admin-UI bereits erwartet
- SSRF-Schutz, rechtmäßige Quellen
- Optionale LLM-Schritte, Betrieb ohne LLM
- Keine erfundenen Inhalte

Abhängigkeiten: Phase 8, Fragen 35–42

## Phase 10 – Payment und Communication

Status: `blockiert`

- SMTP, DOI, Rechnungsversand
- Stripe/PayPal Sandbox, Webhooks, Idempotenz
- Simulation in Produktion unmöglich
- Decimal-Beträge, Laufzeitende von Anzeigen

Abhängigkeiten: Phase 5, Fragen 16–27  
Keine Live-Zahlungen ohne Freigabe

## Phase 11 – Testing und Security Review

Status: `offen`

- Unit, API, DB, AuthZ, Payments-Sandbox, Import, Worker, Backup
- Unberechtigte Zugriffe auf Profile, Nachrichten, Rechnungen, Admin
- Ergebnisse nur nach echter Ausführung dokumentieren

Abhängigkeiten: Phase 4–10

## Phase 12 – Staging-Deployment

Status: `blockiert`

- Reproduzierbares Staging
- Health/Readiness, TLS, Backups, Restore-Test

Abhängigkeiten: Phase 11, Fragen 7–15, 52

## Phase 13 – Produktionsfreigabe und Deployment

Status: `blockiert`

- Nur nach erfolgreicher Prüfung und ausdrücklicher Freigabe
- Keine automatischen Pushes oder Produktionsmigrationen

Abhängigkeiten: Phase 12, Frage 53

## Prioritäten nach Freigabe

1. Produktionsbackend-Gerüst, Config-Fail-Closed, PostgreSQL, Migrationen
2. Auth, Mail, Entfernen der Demo-Pfade
3. Katalog-APIs und Datenimport als ungeprüft
4. Frontend-Anbindung ohne Redesign
5. Admin, Payments-Sandbox, Worker/Import
6. Tests, Staging
