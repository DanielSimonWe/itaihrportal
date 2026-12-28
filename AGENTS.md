# AGENTS.md – ITAIHR

## Auftrag

ITAIHR wird als produktionsfähige Plattform für reale Benutzer, Unternehmen und zahlende Kunden fertiggestellt. Kein weiterer Prototyp.

## Verbindliche Arbeitsregeln

- Originalarchive, Analyseverzeichnisse, Datenbanken, Backups und Secrets gehören nicht ins produktive Repository.
- Portal-9 ist die Frontend-Baseline. Portal-3 darf nicht ungeprüft darüber kopiert werden.
- Bestehende Geschäftslogik, Inhalte, Design sowie Deutsch und Englisch erhalten. Kein unnötiges Redesign.
- Rechtsverbindliche Texte nicht eigenmächtig ändern. Technische Umsetzung ist keine rechtliche Konformität.
- Keine erfundenen Stellen, Anbieter, Quellen, Bewertungen oder Veranstaltungen.
- Importierte und vorhandene Daten nicht ungeprüft als verifiziert oder aktuell kennzeichnen.
- Private Nachrichten niemals ungefragt an LLMs oder externe Automatisierung geben.
- Keine eigenen kryptografischen Algorithmen. Passwörter hashen, nicht reversibel verschlüsseln.
- Produktionsstart bei fehlender sicherheitskritischer Konfiguration verweigern oder die betroffene Funktion sicher deaktivieren.
- Zahlungssimulationen im Produktivbetrieb technisch ausschließen.
- Keine echten Zahlungen, Abbuchungen oder Rückerstattungen ohne ausdrückliche Freigabe.
- Keine automatischen Git-Pushes und keine Produktionsmigrationen.
- Datenbankmigrationen in Produktion niemals automatisch beim Start ausführen.
- Bis zur Klärung blockierender Fragen nur isolierte Entwicklungs- und Testkonfigurationen verwenden.
- Tests nur als bestanden melden, wenn sie tatsächlich ausgeführt wurden.

## Aktuelle Baseline

- Frontend: `_src/frontend` (Kopie von ITAIHR-Portal-9)
- Backend-Prototyp: `_src/backend/legacy` (ITAIHR-Backend-2)
- Offene Entscheidungen: `_tasks/questions.md`
- Plan: `_tasks/implementation-plan.md`
