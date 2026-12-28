# LLM-Anbindung für Importprüfung

Die Plattform muss ohne LLM laufen. Importierte Einträge bleiben ungeprüft, bis Prüfung und Freigabe erfolgt sind. Private Nachrichten gehen nicht an ein LLM.

## Wofür das LLM vorgesehen ist

1. Suchagent DACH: neue Arbeitgeber und Stellen in Deutschland, Österreich und der Schweiz finden
2. Suchagent Europa: dasselbe für Europa ohne DACH
3. Prüfagent: Stellen validieren, Quellenranking pflegen, bei Unklarheit Rückfragen stellen
4. Unsichere Fälle markieren und einen Administrator per E-Mail informieren

Jobportale und Nachrichten dürfen nur zur Entdeckung neuer Arbeitgeber dienen. Gelistete Stellen kommen von der Arbeitgeberquelle. Keine Quelle schaltet alle Jobs automatisch frei.

Ohne die Angaben unten bleibt die Prüfung regelbasiert: fehlender Titel, ungültige Quelle, fehlende Beschreibung, fehlender Herausgeber.

## Benötigte Informationen

Diese Angaben lokal in `.env` bzw. im Secret-Store hinterlegen, nicht im Chat:

| Angabe | Zweck |
|---|---|
| Anbieter | z. B. eigener Host, Azure OpenAI, OpenAI-kompatible API |
| Basis-URL | Endpunkt der API |
| API-Schlüssel | nur lokal, nie committen |
| Modellname | welches Modell prüfen soll |
| Monatliches Budget in EUR | optional; die Kostenobergrenze kann beim Anbieter liegen |
| Kostenübersicht | Admin sieht geschätzte Kosten je Agent |
| Timeout und Rate-Limit | Schutz vor Hängern und Kosten |
| Erlaubte Daten | nur öffentliche Katalogfelder, keine Nutzerkonten, keine privaten Nachrichten |
| Sprache der Prüfung | Deutsch, Englisch oder beides |
| Unsicherheitsschwelle | ab wann ein Admin benachrichtigt wird |
| Admin-Empfänger | bereits `ADMIN_EMAIL` |
| Aufbewahrung der Prüfprotokolle | wie lange Modellantworten gespeichert werden |
| Region / Auftragsverarbeitung | wo die Daten verarbeitet werden |

## Was bewusst nicht ans LLM geht

- Private Nachrichten
- Passwörter, Tokens, Zahlungsdaten
- Vollständige Bewerberprofile
- Interne Admin-Notizen mit Personenbezug, soweit nicht für die Prüfung nötig
