# Composer-Parallellauf ITAIHR

Nur Testumgebung: https://test.itaihr.com

Dieser Lauf ist die parallele Kurzfassung von `_tasks/hermes-testtag.md`. Andere Kontonamen, keine Stundenwartezeiten. Die fachlichen Grenzen bleiben gleich. Hermes behält den Tagesprompt unverändert.

Ziel: prüfen, ob Registrierung, Bestätigung, Jobbörse, interne Nachrichten, TESTJOBS-Bewerbung und Anbieterkonto in einem Durchgang funktionieren.

## Harte Grenzen

- Bewerbungen nur auf Firma `TESTJOBS`.
- Vor jeder Bewerbung `GET /api/testjobs` lesen. Nur IDs aus dieser Antwort verwenden.
- Eine Bewerbung geht nur mit `POST /api/jobs/{id}/apply` und Header `X-User-Token`.
- Keine Bewerbung auf andere Firmen.
- Keine externen Bewerbungslinks öffnen, auch nicht bei echten Stellen.
- Echte Stellen dürfen angesehen und gefiltert werden. Absenden, Kontaktformular an Arbeitgeber und Original-Links sind verboten.
- Private Nachrichten nur zwischen den Testkonten dieses Laufs.
- Keine Live-Zahlung, keine echte Karte, kein PayPal live. Stripe nur im Testmodus starten und den Checkout nicht mit Zahlungsdaten abschließen.
- Keine Admin-Rechte verwenden.
- Passwörter, Bestätigungscodes, Tokens und Nachrichteninhalte nicht in den Abschlussbericht schreiben.

## Personen dieses Laufs

Nicht die Hermes-Namen Lea, Jonas, Mira, Tobias, Aylin, Nordlicht, Sophie oder Cem verwenden.

1. Nora Weiss, `JobSeeker`, Berlin.
2. Felix Brandt, `JobSeeker`, Hamburg.
3. Ines Krüger, `Freelancer`, München.
4. Karim Haddad, `CompanyRecruiter`, Köln.
5. Pia Lorenz, `User`, Remote.
6. Anbieterkonto Silberbach Test GmbH, klarer Testname.
7. Elena Vogt, `JobSeeker`.
8. Omar Saleh, `Freelancer`.

Plus-Adressen derselben lesbaren Mailbox, jede Person eine eigene Adresse. Präfix dieses Laufs: `info+itaihr-c-`.

## Ablauf, parallel statt Tagesblöcke

Kurze Pausen nur gegen Rate-Limits. Unabhängige Konten gleichzeitig anlegen und bestätigen.

### Schritt 1, Konten

- Nora, Felix, Ines, Karim, Pia, Elena und Omar registrieren.
- Bestätigungsmails lesen und E-Mail bestätigen.
- Einloggen und Jobbörse öffnen. TESTJOBS filtern. Noch keine Bewerbung in diesem Schritt außer den späteren Apply-Schritten.

### Schritt 2, Gespräche und erste Bewerbungen, parallel wo unabhängig

- Nora schreibt Pia intern. Pia antwortet.
- Felix schreibt Nora intern.
- Karim schreibt Ines intern. Ines antwortet.
- Elena schreibt Omar intern. Omar antwortet.
- Nora lädt `GET /api/testjobs` und bewirbt sich intern auf genau eine TESTJOBS-Stelle.
- Felix lädt `GET /api/testjobs` und bewirbt sich intern auf eine andere TESTJOBS-Stelle.
- Elena bewirbt sich intern auf eine noch freie TESTJOBS-Stelle.
- Pia liest die Jobbörse erneut. Als Rolle `User` nur intern bewerben, wenn die Oberfläche das für TESTJOBS anbietet.

### Schritt 3, Anbieter, Reset, Abschluss

- Silberbach Test GmbH als Anbieter registrieren und E-Mail bestätigen.
- Kontostatus lesen. Ohne Verifizierung keinen Kauf erzwingen.
- Wenn Bestellen möglich ist, zuerst das kostenlose Basis-Paket.
- Premium nur starten, wenn Checkout Testmodus ist. Checkout öffnen, nicht bezahlen.
- Passwort-Reset nur für ein Testkonto dieses Laufs, Mail lesen, mit neuem Passwort einloggen.
- Alle Konten dieses Laufs kurz einloggen, Posteingang lesen, ausloggen.
- Erneut `GET /api/testjobs` lesen.

## Abbruch

Sofort stoppen, wenn eine Bewerbung eine andere Firma als `TESTJOBS` treffen würde, wenn ein externer Bewerbungslink nötig wäre, oder wenn eine Zahlung live gehen würde.

## Bericht

Ohne Passwörter, Codes, Tokens und Nachrichteninhalte:

- angelegte Personen mit Rolle und E-Mail
- Uhrzeit des Laufs
- gesendete interne Gespräche, nur Beteiligte und Betreff
- TESTJOBS-Bewerbungen mit Stellen-ID
- Kaufversuch und ob Checkout, Sperre oder fehlende Verifizierung
- Fehler und Abbrüche
- Unterschied zum Hermes-Tagesprompt: andere Namen, paralleler Kurzlauf
