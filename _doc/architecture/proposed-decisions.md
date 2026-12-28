# Vorgeschlagene Architekturentscheidungen

Status: Vorschlag, noch nicht vom Projektinhaber bestätigt.

## ADR-001 Backend

Vorschlag: vorhandenes FastAPI-Backend weiterentwickeln.

Begründung: Zahlungs-, Rechnungs-, SEPA- und Admin-Logik liegt bereits in Python vor. Eine Migration auf C#/.NET würde diese Logik neu schreiben, ohne fachlichen Gewinn für den ersten Produktivstand.

## ADR-002 Frontend

Vorschlag: HTML/JS-Portal-9 erhalten, Design nicht neu bauen, API-Anbindung und fehlende Bereiche ergänzen.

Begründung: Das Portal ist inhaltlich und gestalterisch vollständig genug als öffentliche Oberfläche. Ein Framework-Rewrite wäre Overengineering.

## ADR-003 Datenbank

Vorschlag: PostgreSQL als verbindliche Produktionsdatenbank. SQLite nur noch für isolierte Altanalyse.

Migrationen: versioniert, separat aufrufbar, niemals automatisch beim App-Start in Produktion.

## ADR-004 Repository

Vorschlag: Monorepository mit `_src/frontend`, `_src/backend`, `_src/worker`.

## ADR-005 Laufzeit

Vorschlag: modularer Monolith plus Worker-Prozess. Reverse Proxy, TLS, Same-Origin `/api`. Docker Compose für Development und Staging, sofern die Infrastruktur das zulässt.

## ADR-006 Nachrichten

Vorschlag bis zur Entscheidung: serverseitige authentifizierte Verschlüsselung (AES-256-GCM), strenge Teilnehmerprüfung, kein Admin-Defaultzugriff. Das wird nicht als Ende-zu-Ende-Verschlüsselung bezeichnet.

Echte E2E nur nach ausdrücklicher Anforderung, weil Suche, Moderation, Meldefunktion und Account-Wiederherstellung sich dadurch grundlegend ändern.
