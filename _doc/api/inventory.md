# API-Ist-Stand Backend-2

Quelle: `_src/backend/legacy/server.py` und Frontend-Aufrufe in Portal-9.

## Implementiert

| Methode | Pfad | Auth | Hinweis |
|---|---|---|---|
| GET | `/api/health` | keine | |
| GET | `/api/payments/methods` | keine | inkl. Demo-Modus |
| POST | `/api/track` | keine | Frontend sendet `p`/`s`, Backend liest `section`/`page` |
| POST | `/api/click` | keine | |
| POST | `/api/assistant/log` | keine | Frontend sendet `n`, Backend liest `hits` |
| GET | `/api/stats/public` | keine | |
| POST | `/api/lead` | keine | |
| POST | `/api/report` | keine | |
| POST | `/api/newsletter` | keine | `mail: false` |
| GET | `/api/newsletter/confirm` | Token | |
| GET | `/api/newsletter/unsubscribe` | Token | |
| POST | `/api/provider/register` | keine | setzt keinen E-Mail-Code |
| POST | `/api/provider/login` | keine | Session ohne TTL |
| POST | `/api/provider/logout` | Token optional | |
| POST | `/api/provider/verify-email` | Provider | wirkungslos, solange `code` leer ist |
| GET | `/api/provider/me` | Provider | |
| POST | `/api/order` | Provider, Status `verifiziert` | Preis serverseitig |
| GET | `/api/payments/{id}?t=` | Capability-Token | |
| POST | `/api/payments/{id}/simulate` | Capability-Token | nur `mode=demo` |
| POST | `/api/payments/{id}/retry` | Provider + Token | |
| GET | `/api/invoices/{token}.pdf` | Capability-Token | |
| POST | `/api/webhooks/stripe` | Signatur | ohne Secret fail-closed |
| POST | `/api/webhooks/paypal` | PayPal-Verify | ohne Webhook-ID fail-closed |
| POST | `/api/admin/login` | Passwort | ein gemeinsames Admin-Passwort |
| POST | `/api/admin/password` | Admin | ohne Prüfung des alten Passworts |
| GET | `/api/admin/summary` | Admin | `mail: false` |
| GET | `/api/admin/list/{tab}` | Admin | |
| GET | `/api/admin/export/{tab}` | Admin | CSV |
| PATCH | `/api/admin/orders/{id}` | Admin | |
| PATCH | `/api/admin/providers/{id}` | Admin | |
| PATCH | `/api/admin/reports/{id}` | Admin | |
| PATCH | `/api/admin/leads/{id}` | Admin | |
| DELETE | `/api/admin/subscribers/{id}` | Admin | |
| PATCH | `/api/admin/payments/{id}` | Admin | |
| POST | `/api/admin/payments/{id}/refund` | Admin | |
| GET | `/api/admin/payments/sepa-export` | Admin | |
| POST | `/api/admin/payments/camt` | Admin | |
| GET | `/api/admin/invoices/{id}.pdf` | Admin | ID ist Payment-ID |
| GET | `/docs`, `/openapi.json`, `/redoc` | keine | FastAPI-Default |

## Vom Frontend erwartet, im Backend fehlend oder Stub

| Methode | Pfad | Ist |
|---|---|---|
| POST | `/api/admin/jobs/refresh` | Stub, immer `started: false` |
| GET | `/api/admin/ingest/summary` | fehlt |
| GET | `/api/admin/ingest/sources` | fehlt |
| PATCH | `/api/admin/ingest/sources/{id}` | fehlt |
| GET | `/api/admin/ingest/items` | fehlt |
| PATCH | `/api/admin/ingest/items/{id}` | fehlt |
| POST | `/api/admin/ingest/run` | fehlt |
| POST | `/api/admin/ingest/export` | fehlt |
| GET | `/api/jobs` | fehlt, Frontend fällt auf `data/jobs.js` zurück |
| GET | `/api/sponsored` | fehlt |

## SQLite-Tabellen

`providers`, `sessions`, `orders`, `payments`, `invoices`, `leads`, `subscribers`, `reports`, `tracks`, `clicks`, `assistant`, `settings`, `webhooks`.

Nicht vorhanden: Benutzerrollen außer Anbieter/Admin, Jobs, Kataloge, Nachrichten, Importquellen, Workflows, Audit-Logs, MFA, Passwort-Reset.
