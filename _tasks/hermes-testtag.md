# Hermes-Testtag ITAIHR

Nur Testumgebung: https://test.itaihr.com

Heute nicht in einem Durchlauf fertig werden. Der Testtag dauert mehrere Stunden. Zwischen den Blöcken wartest du. Keine Massenanlage in wenigen Minuten.

## Harte Grenzen

- Bewerbungen nur auf Firma `TESTJOBS`.
- Vor jeder Bewerbung `GET /api/testjobs` lesen. Nur IDs aus dieser Antwort verwenden.
- Eine Bewerbung geht nur mit `POST /api/jobs/{id}/apply` und Header `X-User-Token`.
- Keine Bewerbung auf andere Firmen, auch nicht „nur mal schauen“.
- Keine externen Bewerbungslinks öffnen, auch nicht bei echten Stellen.
- Echte Stellen darfst du ansehen und filtern. Absenden, Kontaktformular an Arbeitgeber und Original-Links sind verboten.
- Private Nachrichten nur zwischen den Testkonten dieses Laufs.
- Keine Live-Zahlung, keine echte Karte, kein PayPal live. Stripe nur im Testmodus starten und den Checkout nicht mit echten Zahlungsdaten abschließen.
- Keine Admin-Rechte verwenden, außer ein Testkonto hängt an der E-Mail-Bestätigung. Dann stoppen und den Blocker melden.
- Passwörter, Bestätigungscodes und Nachrichteninhalte nicht in den Abschlussbericht schreiben.

## Was die Plattform hat

- Registrierung und Login: `/konto.html`, Rollen `User`, `JobSeeker`, `Freelancer`, `CompanyRecruiter`.
- Anbieterkonto: `/anbieter.html`.
- Nachrichtensystem: `/api/messages` und `/api/messages/inbox`, Oberfläche im Konto.
- Es gibt kein Credit-Guthaben. Käufe sind Werbpakete über das Anbieterkonto. Wenn Checkout gesperrt ist, Bestellung nicht erzwingen und den Status notieren.
- TESTJOBS-Stellen sind mit `[TEST]` und Firma `TESTJOBS` markiert. Sie sind keine echten Stellen.
- Registrierung schickt eine Bestätigungsmail an das Testkonto. Hinweise zu Registrierung, Login, Bestellung und Zahlung gehen an die Betriebsadresse. Private Nachrichteninhalte gehen nicht per E-Mail raus.

## Personen

Lege über den Tag mindestens diese Personen an. Jede Person ist ein eigenes Konto mit eigener E-Mail, eigenem Namen und eigener Rolle. Wiederverwenden nur, wenn der Block ausdrücklich ein bestehendes Konto verlangt.

1. Lea Sommer, `JobSeeker`, Berlin, sucht HR-Stelle.
2. Jonas Keller, `JobSeeker`, Hamburg, Quereinsteiger Recruiting.
3. Mira Hofmann, `Freelancer`, München, People Analytics.
4. Tobias Reuter, `CompanyRecruiter`, Köln, schreibt suchende Personen intern an.
5. Aylin Demir, `User`, Remote, schaut Stellen und schreibt anderen Testpersonen.
6. Anbieterkonto Nordlicht Test GmbH, nur Testfirma, keine echte Firma erfinden außer diesem klaren Testnamen.
7. Später zwei weitere Personen: eine zweite Jobsuchende und ein zweiter Freelancer, damit Gespräche nicht immer dieselben zwei Konten sind.

Nur Postfächer verwenden, die du selbst lesen kannst. Plus-Adressen derselben lesbaren Mailbox sind erlaubt, solange jede Person eine eigene Adresse hat.

## Zeitplan

Arbeite in Blöcken. Nach jedem Block ausloggen. Dann mindestens 25 Minuten warten, bevor der nächste Block beginnt. Zwischen größeren Abschnitten 40 bis 50 Minuten warten. Der ganze Lauf soll etwa vier bis sechs Stunden dauern.

### Block 1, Start

- Lea und Jonas registrieren, Mails bestätigen, einloggen.
- Beide lesen die Jobbörse und filtern nach TESTJOBS.
- Noch keine Bewerbung.

Warten: 30 Minuten.

### Block 2, erste Gespräche

- Aylin registrieren, bestätigen, einloggen.
- Lea schreibt Aylin intern.
- Aylin antwortet.
- Jonas schreibt Lea intern.

Warten: 35 Minuten.

### Block 3, erste TESTJOBS-Bewerbung

- Lea lädt `GET /api/testjobs`.
- Lea bewirbt sich intern auf genau eine TESTJOBS-Stelle.
- Prüfen, dass die Bewerbung im eigenen Posteingang als internes Gespräch liegt.
- Jonas bewirbt sich noch nicht.

Warten: 40 Minuten.

### Block 4, Recruiter und Freelancer

- Tobias und Mira registrieren, bestätigen, einloggen.
- Tobias schreibt Mira intern wegen eines Testgesprächs.
- Mira antwortet.
- Tobias darf keine echte Stelle und keinen externen Link verwenden.

Warten: 30 Minuten.

### Block 5, zweite Bewerbung und Rollenwechsel

- Jonas lädt `GET /api/testjobs` und bewirbt sich intern auf eine andere TESTJOBS-Stelle als Lea.
- Mira schreibt Jonas intern.
- Aylin liest die Jobbörse erneut, bewirbt sich aber nicht, weil sie Rolle `User` hat. Nur wenn die Oberfläche die interne TESTJOBS-Bewerbung anbietet, darf Aylin sich intern bewerben.

Warten: 45 Minuten.

### Block 6, Anbieter und Kaufversuch

- Nordlicht Test GmbH als Anbieter registrieren und E-Mail bestätigen.
- Einloggen und Kontostatus lesen.
- Wenn das Konto nicht verifiziert ist, keinen Kauf erzwingen. Status notieren.
- Wenn Bestellen möglich ist, zuerst das kostenlose Basis-Paket.
- Premium nur starten, wenn der Checkout Testmodus ist. Checkout öffnen, aber nicht mit echten Zahlungsdaten abschließen.
- Danach ausloggen.

Warten: 40 Minuten.

### Block 7, neue Personen am Nachmittag

- Zwei neue Konten: Sophie Brandt, `JobSeeker`, und Cem Yildiz, `Freelancer`.
- Beide bestätigen und einloggen.
- Sophie schreibt Cem intern.
- Cem antwortet.
- Sophie bewirbt sich intern auf eine noch nicht von ihr verwendete TESTJOBS-Stelle.
- Lea loggt sich erneut ein und liest ihren Posteingang. Keine neue Bewerbung in diesem Block.

Warten: 35 Minuten.

### Block 8, gemischte Nutzung

- Tobias schreibt Sophie intern.
- Sophie antwortet.
- Jonas loggt sich erneut ein und schreibt Mira.
- Ein Passwort-Reset nur für ein Testkonto anstoßen, wenn du die Mail lesen kannst. Danach mit dem neuen Passwort einloggen.
- Erneut `GET /api/testjobs` lesen und sicherstellen, dass nur TESTJOBS intern bewerbbar ist.

Warten: 30 Minuten.

### Block 9, Abschlussrunde

- Alle heute angelegten Testkonten nacheinander kurz einloggen, Posteingang lesen, ausloggen.
- Keine neuen Bewerbungen außer TESTJOBS, und nur intern.
- Anbieterkonto noch einmal öffnen und Bestellstatus notieren.
- Abschlussbericht schreiben.

## Abbruch

Sofort stoppen, wenn eine Bewerbung eine andere Firma als `TESTJOBS` treffen würde, wenn ein externer Bewerbungslink nötig wäre, oder wenn eine Zahlung live gehen würde.

## Bericht

Am Ende, ohne Passwörter und ohne Nachrichteninhalte:

- angelegte Personen mit Rolle und E-Mail
- Uhrzeiten der Blöcke
- gesendete interne Gespräche, nur Beteiligte und Betreff
- TESTJOBS-Bewerbungen mit Stellen-ID
- Kaufversuche und ob Checkout, Sperre oder fehlende Verifizierung
- Fehler und Abbrüche
