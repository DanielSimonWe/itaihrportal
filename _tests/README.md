# Tests

Ein Lauf prüft den Build von Backend und Worker, die JavaScript-Dateien und die automatischen Tests. Er schreibt ein Protokoll und beendet sich mit einem Fehler, wenn etwas nicht stimmt.

```bash
bash _tests/run.sh
```

Das Protokoll liegt danach hier:

```text
var/test/protokoll.md
```

Der Lauf verwendet eine eigene Testdatenbank und einen eigenen Mail-Ordner. Er fasst die lokale Entwicklungsdatenbank nicht an, führt keine Zahlungen aus und ruft weder Stripe noch PayPal noch OpenAI auf. Suchagenten werden nicht gegen fremde Seiten gestartet.

Geprüft werden unter anderem öffentliche Seiten, Katalogregeln, Anmeldung, Verwaltung, Aufräumen, Zahlungsperren und die Anfragebegrenzung.

Ein Test gilt nur als bestanden, wenn dieser Lauf ihn wirklich ausgeführt hat.
