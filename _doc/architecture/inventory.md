# Bestandsaufnahme ITAIHR

Stand der Analyse: 21.12.2026  
Quellen: drei ZIP-Archive, getrennt entpackt nach `_analysis/`.

## 1. Archive

| Archiv | Inhalt | Dateien | Zeitstempel |
|---|---|---|---|
| `ITAIHR Portal (3) (1).zip` | Statisches DE/EN-Portal | 174 | 15.12.2026 15:13 |
| `ITAIHR-Portal-9 (1).zip` | Statisches DE/EN-Portal | 174 | 15.12.2026 15:42–16:13 |
| `ITAIHR-Backend-2 (1).zip` | FastAPI + SQLite | 8 | 15.12.2026 15:57–16:20 |

Es gibt keine bestehende Produktionsdatenbank, keine CI/CD-Dateien, kein Docker-Setup und keine Testsuite.

## 2. Frontend-Vergleich

Beide Portale haben denselben Dateibaum. 47 Dateien unterscheiden sich. Der gesamte Diff besteht aus einer Zeile:

- Portal-3: `window.__API_BASE__='port/8002'` bzw. Fallback `'port/8002'`
- Portal-9: `window.__API_BASE__='__PORT_8002__'` bzw. Fallback `'__PORT_8002__'`

Portal-3 ist damit in Produktion kaputt: `common.js` behandelt nur Werte mit Präfix `__PORT_` als unaufgelöst. `port/8002` würde als relative API-Adresse verwendet.

Portal-9 ist die neuere und korrekte Baseline. Portal-3 wird nicht übernommen.

Arbeitskopie: `_src/frontend`.

## 3. Frontend-Ist-Stand

Statisches HTML/CSS/JS, kein Bundler, kein `package.json`. Deutsch im Root, Englisch unter `en/`. Design, Navigation und Inhalte sind vorhanden und sollen erhalten bleiben.

### Vorhandene Bereiche

Startseite, Jobbörse, Freelance-Projekte (UI vorhanden, Daten leer), KI-Tools, HR-Software, Dienstleister, Beratung, Schulungen, News, Community/Events, Wissensbereich (nur DE), Verzeichnis, Anbieterportal, Newsletter, Admin.

### Fehlend gegenüber dem Zielbild

- Allgemeines Benutzerkonto für Jobsuchende, Freelancer, Recruiter
- Internes Nachrichtensystem
- Persistente Sessions
- Serverseitige Katalog-APIs (`/api/jobs`, `/api/sponsored`)
- Import-Backend
- E-Mail-Versand
- Englische Wissensseite
- Community-Funktionen über Eventliste und Warteliste hinaus

### Integrationen

- API-Basis: Platzhalter `__PORT_8002__`; lokal Fallback `http://localhost:8002`; in Produktion ohne Ersetzung API aus
- Auth-Token nur im Speicher, Header `X-Provider-Token` / `X-Admin-Token`
- Consent-Cookie `itaihr_consent`, Statistik nur nach Einwilligung
- Suchassistent läuft clientseitig über statische Daten
- Auf allen 44 HTML-Seiten liegt ein Perplexity-Inline-Edit-Skript für den iframe-Betrieb

Kanonische URLs, Sitemap, robots.txt und Open Graph verwenden durchgängig `https://itaihr.de`, nicht `itaihr.com`.

## 4. Backend-Ist-Stand

FastAPI-Monolith, Port 8002, SQLite, fünf Laufzeitabhängigkeiten: FastAPI, Uvicorn, httpx, segno, reportlab.

Vorhandene Fachlogik, die erhalten werden soll:

- Anbieterregistrierung mit Risikohinweisen
- Serverseitige Paketpreise und Mindestlaufzeit 3 Monate
- USt-Logik inkl. Reverse Charge
- Rechnung, Vorkasse, SEPA-Lastschrift, Stripe Checkout, PayPal Orders v2
- PDF-Rechnung mit GiroCode
- SEPA pain.008 und CAMT.053-Abgleich
- Webhook-Idempotenz
- Admin-Listen, CSV, manuelle Buchung, Erstattung

Nicht produktionsfähig:

- SQLite, Schemaanlage beim Start
- CORS `*`
- Sessions ohne Ablauf
- E-Mail-Verifizierung unvollständig (`code` wird bei Registrierung nie gesetzt)
- `DEMO_AUTOVERIFY` standardmäßig an
- Zahlungs-Simulation
- Muster-IBAN und Muster-Gläubiger-ID als Code-Default
- Rücksprung-URL-Fallback `https://www.perplexity.ai`
- Kein SMTP
- `/api/admin/jobs/refresh` ist ein Stub
- `/api/admin/ingest/*` fehlt vollständig
- `/api/jobs` und `/api/sponsored` fehlen
- Geldbeträge in SQLite als `REAL`
- OpenAPI `/docs` öffentlich

Details: `_doc/api/inventory.md`, `_doc/security/findings.md`.

## 5. Datenbestände

Verzeichnis-Snapshot `data/dir/` vom 09.12.2026, DE und EN mit gleichen URLs:

| Datensatz | Anzahl | Qualitätshinweis |
|---|---:|---|
| Jobs | 292 | 210 älter als 30 Tage; ältester Eintrag 2019-08-21 |
| News | 1.220 | durchgängig Boilerplate-Beschreibung, Link zum Herausgeber |
| Software | 2.469 | 2.451 als Open Source markiert, viele GitHub-Repos |
| AI | 1.758 | 100 % GitHub; 1.618 Agents, 140 Workflows |
| Dienstleister | 96 | EN: 56 ohne Beschreibung |
| Schulungen | 13 | teilweise nicht HR-spezifisch |
| Events | 1 | Termin 13.12.2026, Verzeichnis dünn |

Weitere Quellen:

- `data/jobs.js`: 389 Jobs, Stand 13.12.2026; 224 älter als 30 Tage; nur 219 URLs überlappen mit `dir/jobs.json`
- `data/imported.js`: freigegebene Importcharge vom 09.12.2026
- Kuratierte Redaktion in `content.js`, `ai.js`, `it-hr.js`, `trainings-hr.js`
- `data/projects.js`: leer
- Keine stabilen IDs; Deduplizierung bisher über URL

Vorhandene Daten werden beim Import als ungeprüft übernommen, nicht als verifiziert oder aktuell.

## 6. Preise

Netto, EUR, Stand Dezember 2026, identisch in Frontend und Backend:

- Basis: 0 €
- Premium 1–4 Bereiche: 99 / 179 / 249 / 329 € pro Monat
- Premium alle 6 Bereiche: 399 € pro Monat
- Newsletter-Sponsoring: auf Anfrage
- Mindestlaufzeit Premium: 3 Monate

## 7. Rechtliches und Domain

Betreiberin laut Impressum: softwarenaut GmbH, Max-Planck-Straße 4, 85609 Dornach bei München, HRB 201712, USt-IdNr. DE285741262.

Datenschutz und AGB sind als Entwurf gekennzeichnet. Newsletter-Versanddienstleister fehlt. Hosting ist in der Datenschutzerklärung als IONOS / itaihr.de beschrieben. Footertext „Keine Cookies“ widerspricht dem Consent-Cookie.

`itaihr.com` kommt in den gelieferten Dateien nicht vor. Die Mission nennt `https://itaihr.com` als Produktionsdomain.

Rechtstexte werden nicht eigenmächtig geändert. Offene Prüfpunkte: `_doc/security/compliance-open-points.md`.

## 8. Empfohlene technische Linie

Bis zur Bestätigung durch den Projektinhaber nur als Vorschlag:

- FastAPI weiterentwickeln, keine Migration auf .NET
- HTML/JS-Frontend erhalten und anbinden, kein Redesign
- PostgreSQL als Produktionsdatenbank
- Monorepository
- Same-Origin `/api` hinter Reverse Proxy
- Worker als eigener Prozess, kein Microservice-Schnitt

Blockierende Fragen: `_tasks/questions.md`.
