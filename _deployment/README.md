# Deployment

Noch nicht implementiert. Ziel: reproduzierbares Deployment für Development, Staging und Production.

Vorgesehen, nach Infrastrukturentscheidung:

- Reverse Proxy mit TLS
- Same-Origin `/api`
- getrennte Datenbanken je Umgebung
- Health- und Readiness-Checks
- manueller Migrationsschritt
- Backup und Restore
- Worker-Prozess getrennt vom Webprozess

Ein produktives Deployment erfolgt erst nach Prüfung und ausdrücklicher Freigabe.
