# ITAIHR

Produktionsplattform für IT und AI im Human-Resources-Umfeld. Betreiberin ist die softwarenaut GmbH.

Zielbetrieb: [https://itaihr.com](https://itaihr.com)

## Stand

Die lokale Entwicklung läuft mit dem C#-Backend und SQLite. Test, Stage und Produktion sind für PostgreSQL vorgesehen.

- Frontend-Baseline: `ITAIHR-Portal-9` (Arbeitskopie unter `_src/frontend`)
- Backend: `_src/backend/src/Itaihr.Api`
- Backend-Prototyp unverändert unter `_src/backend/legacy`
- Originalarchive und Analyseverzeichnisse gehören nicht ins produktive Repository

Die Plattform ist noch nicht produktionsreif. Offene Punkte stehen in [`_tasks/questions.md`](_tasks/questions.md).

## Struktur

```
_src/frontend     Statisches DE/EN-Portal (Portal-9)
_src/backend      C#-Backend unter src/, Legacy-Prototyp unter legacy/
_src/worker       Automation Engine (noch nicht implementiert)
_doc              Architektur, API, Security, Deployment
_tasks            Plan, Fortschritt, Rückfragen
_tests            Automatisierte Tests
_config           Konfigurationsvorlagen
_deployment       Deployment-Artefakte
```

## Lokale Entwicklung

Nur isoliert, ohne Produktionsdaten und ohne echte Zahlungen. Development nutzt SQLite.

```bash
# .env lokal anlegen, Secrets nicht committen
dotnet run --project _src/backend/src/Itaihr.Api -- migrate
dotnet run --project _src/backend/src/Itaihr.Api -- seed
dotnet run --project _src/backend/src/Itaihr.Api -- import-catalog
dotnet run --project _src/backend/src/Itaihr.Api
```

Danach: [http://localhost:8002](http://localhost:8002)

Migrationen laufen nur über den Befehl `migrate`, nicht automatisch beim Start.

## Sicherheit

Passwörter, API-Keys und Produktionsschlüssel gehören nicht in Chat, Quellcode oder Git. Lokale Werte stehen ausschließlich in `.env` bzw. einem Secret-Store.

Datenbankmigrationen dürfen in Produktion niemals automatisch beim Anwendungsstart laufen.

## Dokumentation

- Bestandsaufnahme: [`_doc/architecture/inventory.md`](_doc/architecture/inventory.md)
- API-Ist-Stand: [`_doc/api/inventory.md`](_doc/api/inventory.md)
- Sicherheitsbefunde: [`_doc/security/findings.md`](_doc/security/findings.md)
- Implementierungsplan: [`_tasks/implementation-plan.md`](_tasks/implementation-plan.md)
- Rückfragen: [`_tasks/questions.md`](_tasks/questions.md)
