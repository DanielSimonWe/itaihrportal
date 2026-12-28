# Fortschritt

## 2026-12-21

- Drei Archive getrennt entpackt.
- Portal-3 und Portal-9 verglichen: 47 Dateien, ausschließlich API-Platzhalter. Portal-9 ist Baseline.
- Backend-2 vollständig gelesen: Zahlungslogik vorhanden, Security und Betrieb nicht produktionsreif.
- Datenbestände gezählt und Qualitätsprobleme festgehalten.
- Projektstruktur angelegt, Arbeitskopien unter `_src/` erzeugt.
- Bestandsaufnahme, API-Inventar, Sicherheitsbefunde, Plan und Rückfragen dokumentiert.
- Keine Produktionsänderung, keine Zahlung, kein Deployment, kein Git-Push.

Nächster Schritt: Antworten auf `_tasks/questions.md`. Danach Implementierung in isolierter Entwicklungsumgebung.

## 2026-12-21 Nachmittag

- Architekturentscheidungen übernommen: C#, HTML/JS, SQLite in DEV, PostgreSQL ab Test, Domain `.com`
- PayPal-Ablauf dokumentiert
- C#-Solution begonnen
- Keine Produktionsänderung, keine Zahlung, kein Deployment, kein Git-Push
- C#-API lokal lauffähig: SQLite, Auth-Grundlage, Katalogimport 6019 neu / 219 aktualisiert, alle Einträge unverified
- Tests ausgeführt: 6 bestanden
- Zahlungssimulation deaktiviert, Admin-APIs ohne Token 401

## 2026-12-21 später

- Lokale API ohne Container, SQLite-Datei, `http://127.0.0.1:8002`
- Same-Origin-API im Frontend aktiv; Jobbörse lädt 290 ungeprüfte Stellen aus `/api/jobs`
- Verzeichnis DE/EN lädt Katalog aus `/api/dir`
- Admin-Listen, Importprüfung und Worker-Grundlage ergänzt
- Tests ausgeführt: 8 bestanden
- Keine Produktionsänderung, keine Zahlung, kein Deployment, kein Git-Push

## 2026-12-21 PayPal-Vorbereitung

- PayPal Orders v2 im C#-Backend vorbereitet, nur Sandbox
- Ohne Zugangsdaten bleibt PayPal deaktiviert
- Live-Zahlungen und Simulation bleiben gesperrt
- Tests ausgeführt: 9 bestanden
- Keine echte Zahlung, kein Deployment, kein Git-Push

## 2026-12-21 Umsetzung ohne weitere Rückfragen

- Perplexity entfernt, Canonicals/Sitemap/RSS technisch auf itaihr.com, Rechtstexte unverändert
- EN-Wissensseite aus dem vorhandenen DE-Inhalt ergänzt
- Jobbörse und Verzeichnis laden `/api/jobs` und `/api/dir`; importierte Einträge sind als ungeprüft gekennzeichnet
- Startseite zeigt Live-Zahlen aus der API, kuratierte Bretter bleiben redaktionell
- Konto/Account, Nachrichten, Passwort ändern/vergessen, Admin-Benutzer/Audit/Queue
- Rate-Limits, Origin-Prüfung, Admin-Passwort mit aktuellem Passwort, Audit
- Persistente Worker-Queue, regelbasierte Importprüfung, LLM/SMTP/PayPal fail-closed
- Versionierte Migration, SQLite-Sortierung für DateTimeOffset korrigiert
- Startseite `/` und `/en/` werden ausgeliefert, eigene 404-Seiten
- Tests ausgeführt: 18 bestanden
- Browser lokal geprüft: Startseite DE/EN, Jobbörse, Verzeichnis DE/EN, Konto, Account, Wissen DE/EN, Admin-Anmeldung
- Keine Produktionsänderung, keine Zahlung, kein Deployment, kein Git-Push

## 2026-12-21 weitere Umsetzung ohne Rückfragen

- Zahlungs-UI zeigt nur freigeschaltete Wege; Simulation entfernt
- Technisches Rechnungs-PDF für Anbieter mit Capability-Token
- Nachrichtenantworten im bestehenden Gespräch, Datenexport, Kontolöschung ohne Rechnungen
- Admin kann Benutzer sperren und entsperren
- Queue-Claim in Transaktion, Worker für Importprüfung und Stellenablauf nach 45 Tagen
- `/api/ready`, HSTS außerhalb Development
- Tests ausgeführt: 25 bestanden
- Keine Produktionsänderung, keine Zahlung, kein Deployment, kein Git-Push

## 2026-12-22 Stripe-Sandbox

- Stripe Checkout, Webhooks, Rechnungsanlage und Tax-Vorbereitung lokal ergänzt
- `automatic_tax` bleibt aus, weil die Sandbox keine Steuerregistrierung hat
- Live-Zahlungen und Simulation bleiben gesperrt
- Tests ausgeführt: 25 bestanden
- WeChat Pay, Bancontact, MB WAY, Satispay und EPS im Checkout ausgeschlossen
- Bestellformular sendet die Laufzeit als Text; die API akzeptiert Zahl und Text
- Lokale Stripe-Sandboxzahlung über 353,43 € mit Testkarte abgeschlossen, Status bezahlt
- Tests ausgeführt: 25 bestanden
- Keine echte Zahlung, kein Deployment, kein Git-Push

## 2026-12-22 Job-Agenten

- Suchagent DACH und Suchagent Europa ohne DACH ergänzt
- Jobportale nur zur Entdeckung neuer Arbeitgeber, Stellen von Arbeitgeberquellen
- Prüfagent mit transparentem Quellenranking, Stichprobe und ohne Pauschalfreigabe
- Rückfragen und Skill-Anpassung in der Verwaltung
- Geschätzte Agentenkosten in der Verwaltung
- Tests ausgeführt: 27 bestanden
- Kein Deployment, kein Git-Push

## 2026-12-22 Verwaltung neu gegliedert

- Menü links, eine Seite je Aufgabe, Reiter nach Status, Details in einer Seitenleiste
- Eigene Dateien `admin.html`, `admin.css`, `admin.js`, `admin-pages.js`; öffentliche Seiten nicht umgebaut
- Agentenstart von Hand läuft nur noch einmal, zweiter Start während eines Laufs wird abgelehnt
- Knöpfe für Erstattung, SEPA-Export und Kontoauszug entfernt, solange die API sie sperrt
- Alle Seiten und Reiter lokal im Browser geöffnet, keine Skriptfehler
- Tests ausgeführt: 28 bestanden
- Kein Deployment, kein Git-Push

## 2026-12-22 Aufräumen

- Beim Import werden Bewerbungsschluss, Gültigkeit und Veranstaltungsende gespeichert, soweit sie eindeutig dastehen
- Agent Aufräumen archiviert abgelaufene Einträge und tote Links, löscht nichts
- Tests ausgeführt: 30 bestanden
- Kein Deployment, kein Git-Push

## 2026-12-22 Testsuite

- Ein Lauf über `bash _tests/run.sh` baut Backend und Worker, prüft JavaScript und führt die automatischen Tests aus
- Protokoll: `var/test/protokoll.md`
- Die Suite fand zwei echte Fehler: Frankreich und Tschechien wurden wegen der Zeichenfolge CH als DACH gelesen, und Titel wie Recruiter oder AI Recruiter fielen aus der HR-Erkennung
- Tests ausgeführt: 90 bestanden
- Kein Deployment, kein Git-Push
