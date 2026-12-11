# RISE Deployment Guide

## 1. Server (one PC or server that holds the database)
1. Install SQL Server Express and restore/create the `RISE_DB` database.
2. The API applies EF migrations automatically on startup.
3. Start the API:
   ```
   dotnet run --project RISE.API/RISE.API.csproj --urls http://localhost:5000
   ```
4. To run on a network address, change the URL, e.g. `--urls http://0.0.0.0:5000`.
5. Override the JWT secret with an environment variable before starting:
   ```
   Jwt__Key=<long-random-secret>
   ```
6. Override the database connection with:
   ```
   RISE_DB_CONNECTION="Server=<SERVER>;Database=RISE_DB;Trusted_Connection=True;TrustServerCertificate=True;"
   ```

## 2. Client PCs
1. Install the packaged RISE Desktop app.
2. In the app data folder (`%APPDATA%/rise`), edit `server-config.json`:
   ```json
   {
     "connectionString": "Server=<SERVER>;Database=RISE_DB;Trusted_Connection=True;TrustServerCertificate=True;"
   }
   ```
3. Open **Settings → System → Server Connection** and set the **API Server URL** to the server address (e.g. `http://192.168.1.10:5000`), then reload.

## 3. Backup
Back up `RISE_DB` regularly with SQL Server Management Studio or:
```
sqlcmd -S <SERVER> -Q "BACKUP DATABASE RISE_DB TO DISK='C:\Backups\RISE_DB.bak' WITH INIT"
```

## 4. Required production configuration

| Variable | Purpose | Required? |
|---|---|---|
| `Jwt__Key` | JWT signing secret, minimum 32 chars and not the development placeholder | **Yes** outside Development |
| `RISE_DB_CONNECTION` | SQL Server connection string | Yes if not using `appsettings.json` |
| `RISE_ADMIN_PASSWORD` | Password applied to the administrator account at startup | **Recommended** (no fixed default password) |
| `RISE_ALLOW_PUBLIC_REGISTRATION` | Set to `true` only for a controlled pilot; default is admin-only creation | No |
| `RISE_CORS_ORIGINS` | Semicolon/comma-separated browser origins; Electron `file://` is allowed automatically | No |
| `RISE_SMTP_HOST`, `RISE_SMTP_PORT`, `RISE_SMTP_USER`, `RISE_SMTP_PASSWORD`, `RISE_SMTP_FROM`, `RISE_SMTP_USE_SSL` | Password-reset email delivery | Recommended |
| `RISE_DEV_RESET_LINK` | Logs reset links for local testing only — never enable in production | No |

Security notes:
- No fixed default administrator password is seeded. If one is not supplied, a random bootstrap password is printed once to the API console — save it immediately.
- Registration is restricted to administrators by default. New users should be created by an administrator, or signup can be enabled explicitly for a pilot.
- Password-reset links are never returned in API responses; they are delivered by SMTP only.
- Failed logins are rate-limited in-memory (5 attempts / 15 minutes per account+IP). A restart clears the counters; use a reverse proxy for distributed deployments.
- Database backups must never be stored inside the repository. `*.bak` is ignored by Git.

## 5. Notes
- Each account sees only its own farmers, supplies, distributions, utilization, and reports; notifications are per-user.
- Cropping seasons are **office-wide** and shared by all Administrator and DA Officer accounts. No season is seeded automatically; create the first season through the Dashboard before recording distributions.
- Creating a new season archives all accounts' current monitoring records into `UtilizationSeasonRecords`, advances the active season, and gives every account a clean current season while preserving historical records.
- Season settings are per account (`AppSettings.OwnerUserId`). Creating a new season archives that account's monitoring records so previous seasons remain viewable.
- Front-end libraries (Bootstrap, Bootstrap Icons, Chart.js, fonts) are bundled locally under `RISE.Web/vendor/` for offline use.
- Run the automated checks with `dotnet run --project RISE.Tests/RISE.Tests.csproj`.
- See `ISO_25010_Evaluation.md` for the documented quality self-assessment.
