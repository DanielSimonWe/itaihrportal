# Backend

## Ist-Stand

`legacy/` enthält den unveränderten FastAPI-Prototyp aus `ITAIHR-Backend-2`:

- Anbieterkonten, Bestellungen, Zahlungen, Rechnungen
- SQLite, offenes CORS, Demo-Zahlungen, keine E-Mail
- fehlende Import- und Katalog-APIs

Dieser Code ist die fachliche Referenz, nicht der Produktionsstand.

## Ziel

Das Produktionsbackend ist C#/.NET unter `_src/backend/src`. Development verwendet SQLite, Test/Stage/Prod PostgreSQL.

```bash
dotnet run --project src/Itaihr.Api -- migrate
dotnet run --project src/Itaihr.Api -- seed
dotnet run --project src/Itaihr.Api -- import-catalog
dotnet run --project src/Itaihr.Api
```

Migrationen laufen niemals automatisch beim Start.
