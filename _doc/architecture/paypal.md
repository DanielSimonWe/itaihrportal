# PayPal-Anbindung

Stand der öffentlichen PayPal-Angaben für Deutschland: Gebührenseite vom 04.11.2026. Keine Rechts- oder Steuerberatung.

## Wie schwer ist die Anbindung?

Technisch mittel. Der bisherige Prototyp nutzt bereits PayPal Orders API v2: Bestellung anlegen, Kunde zu PayPal weiterleiten, Zahlung einziehen, Status per Webhook oder Abfrage bestätigen. Im C#-Backend wird derselbe Ablauf neu gebaut.

Die eigentliche Arbeit liegt bei Konto, Freigaben, Webhooks, Abgleich von Betrag und Währung, Idempotenz und Tests in der Sandbox.

## Ablauf für ITAIHR

1. PayPal-Geschäftskonto der softwarenaut GmbH
2. Sandbox-App im PayPal Developer Portal
3. Checkout: Kunde wählt PayPal, Server erzeugt die Order mit serverseitigem Betrag
4. Kunde zahlt bei PayPal, nicht auf itaihr.com
5. Server captured die Zahlung und prüft Betrag, Währung und Bestellbezug
6. Webhook bestätigt denselben Vorgang noch einmal
7. Erst danach gilt die Zahlung als bezahlt und die Anzeige kann freigeschaltet werden

Kartendaten speichert ITAIHR nicht.

## Kann die Firma einfach ein Konto anlegen und Zahlungen empfangen?

Ein Geschäftskonto lässt sich online eröffnen. Für den Empfang von Kundenzahlungen reicht ein Privatkonto nicht.

PayPal verlangt für ein Geschäftskonto unter anderem Name, E-Mail, Handelsregisternummer, Unternehmensbeschreibung und Geschäftskonto. Ab einem jährlichen Empfang von 2.500 Euro ist eine erweiterte Identitäts- und Geschäftsverifizierung Pflicht, sonst bleiben Empfang und Auszahlung eingeschränkt.

Auszahlungen gehen auf das hinterlegte Firmenbankkonto.

## Was die Firma beachten muss

- Geschäftskonto auf die softwarenaut GmbH, nicht auf eine Privatperson
- Sandbox zuerst, Live erst nach Freigabe
- API-Zugang über Client-ID und Secret, lokal bzw. im Secret-Store, nicht im Chat
- Webhook-URL unter `https://itaihr.com/api/webhooks/paypal`
- Gebühren: PayPal Checkout Inland derzeit 2,99 % plus 0,39 EUR Festgebühr; internationale Zahlungen zusätzlich
- Rückerstattungen, Käuferschutz und Chargebacks gehören in AGB und Buchhaltung
- Datenschutz: Weitergabe von Name, E-Mail, Betrag und Bestellnummer an PayPal; PayPal (Europe) ist in der bestehenden Datenschutzerklärung bereits genannt
- Rechnungen stellt weiterhin ITAIHR aus
- Keine Live-Zahlungen ohne ausdrückliche Freigabe

## Was wir von der Firma brauchen, ohne Secrets im Chat

- Bestätigung, dass ein PayPal-Geschäftskonto der GmbH existiert oder angelegt wird
- Sandbox-Zugang lokal in `.env`
- Freigabe, PayPal als Zahlungsart im Checkout anzubieten
- Klärung, ob PayPal zusätzlich Karte/Apple Pay/Google Pay über PayPal Checkout laufen soll oder weiter über Stripe

## Technischer Stand

Im C#-Backend ist der Sandbox-Ablauf vorbereitet: Order anlegen, Rücksprung, Capture, Betragsprüfung, Webhook-Verifikation. Ohne `PAYPAL_CLIENT_ID` und `PAYPAL_SECRET` bleibt PayPal deaktiviert. `PAYPAL_ENV=live` allein schaltet keine Live-Zahlung frei. Live braucht zusätzlich `PAYMENTS_LIVE=approved` und eine ausdrückliche Freigabe. Simulation bleibt aus.
