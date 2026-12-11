# RISE — ISO/IEC 25010:2023 Product Quality Self-Assessment

**System:** RISE (Rice Information, Supply and Evaluation) — Rice Farmer Management and Data Analytics System  
**Assessment date:** 2026-11-30  
**Scope:** `RISE.API` (ASP.NET Core 11 Web API, EF Core 11, SQL Server), `RISE.Web` (JavaScript SPA), `RISE.Desktop` (Electron shell)  
**Method:** Internal document/code review, automated checks, and endpoint verification.  
**Status:** **Self-assessment only — not a certified conformity evaluation.**

> ISO/IEC 25010:2023 defines a *product quality model* and a way to evaluate it. It is not software that can be installed. A formal conformity claim would require documented quality requirements, measurable targets, recorded test evidence, and an evaluation report produced under a defined process. This document records what RISE currently demonstrates and what remains.

---

## Summary of results

| # | Characteristic (2023) | Status | Evidence / gaps |
|---|---|---|---|
| 1 | Functional suitability | **Partially met** | Core workflows implemented and verified; some originally planned modules are out of scope. |
| 2 | Performance efficiency | **Not demonstrated** | No benchmarks, no pagination, no capacity measurements. |
| 3 | Compatibility | **Partially met → improved** | Genuine `.xlsx`, configurable endpoints, local assets; desktop installer not revalidated. |
| 4 | Interaction capability | **Partially met** | Responsive RISE theme, filters, confirmations, formal print output; no accessibility audit. |
| 5 | Reliability | **Partially met → improved** | Transactions, soft deletes, archive, 21 automated checks; no tested restore procedure. |
| 6 | Security | **Partially met → improved** | JWT/BCrypt, roles, per-account isolation, audit, rate limit, SMTP reset; token revocation absent. |
| 7 | Maintainability | **Partially met** | Modular services added; `api.js` remains ~2.3k lines; no structured coverage report. |
| 8 | Flexibility | **Partially met** | Configurable API/DB/CORS, offline assets; deployment on new sites not independently validated. |
| 9 | Safety | **Not demonstrated / limited applicability** | Not a safety-critical system; no formal hazard analysis. |

---

## 1. Functional suitability

**Implemented and verified:** farmer registration with duplicate detection; grouped assistance distribution with atomic stock deduction; per-item utilization monitoring with target dates and overdue/due-soon notifications; cropping-season creation with archiving; history; reports; notifications; notification preferences; genuine Excel export; formal A4 print documents; per-account data isolation.

**Gaps:** no bulk import after the export-only decision; no user-management UI (admin API exists); password reset requires SMTP configuration; farms/associations/plantings/harvests were removed as unused.

**Evidence:** `FarmersController.cs`, `DistributionsController.cs`, `UtilizationController.cs`, `MonitoringSeasonController.cs`, `ReportsController.cs`, `ExcelController.cs`, `print.js`, `excel-io.js`; API checks returned HTTP 200 for all live endpoints. Farmer `FullName` is a persisted computed column derived from the name parts by SQL Server, so no duplicate user input or app-maintained value is required.

## 2. Performance efficiency

**Implemented:** SQL Server indexes, `ExecuteUpdateAsync` for atomic stock updates, filtered queries scoped by owner.

**Gaps:** no response-time benchmark, no load test, lists load all rows (no pagination), no caching. Capacity and time behaviour are **not demonstrated**.

## 3. Compatibility

**Implemented:** real `.xlsx` workbooks verified to open in Microsoft Excel (2 sheets for farmer/supply exports, 4 for the combined report); API base URL configurable via `config.js`/Settings; DB connection via `RISE_DB_CONNECTION`; Electron `file://` origin allowed in CORS; Bootstrap, Bootstrap Icons, Chart.js and fonts bundled under `RISE.Web/vendor/` so the UI works offline.

**Gaps:** the packaged installer previously reported an Electron-builder NSIS schema error and has not been revalidated in this assessment.

## 4. Interaction capability

**Implemented:** dark-green/gold theme, responsive grid, autocomplete with loading/empty/error states, search/filter/sort, confirmation dialogs for destructive actions, toast feedback, organized quantity cards with per-category rows, formal print layouts with page numbers and A4 sizing.

**Gaps:** no WCAG/keyboard/screen-reader audit; no formal usability test with target users.

## 5. Reliability

**Implemented:** transactions for distribution creation, item deletion and imports; soft deletion; season archiving; duplicate protection; centralized exception middleware with correlation IDs; 21 automated checks (`RISE.Tests`), all passing.

**Gaps:** no automated backup/restore rehearsal; no health endpoint beyond `/api/auth/admin-exists`; JWT remains valid until expiry after logout.

## 6. Security

**Implemented in this phase:** no fixed default administrator password (bootstrap or `RISE_ADMIN_PASSWORD`); JWT key must be strong and non-default outside Development; public registration disabled by default with first-account bootstrap preserved; password-reset links no longer returned by the API and delivered only through configurable SMTP; login rate limiting (5 failures / 15 minutes per account+IP); `.bak` files removed and `*.bak` added to `.gitignore`; per-account ownership on all operational tables; audit logging with user id, correlation id and structured logs.

**Remaining gaps:** tokens cannot be revoked server-side before the 8-hour expiry; rate-limit state is process-local (a reverse proxy is needed for multi-instance deployments); SMTP must be configured for reset emails to actually arrive.

## 7. Maintainability

**Implemented:** separate services (`XlsxService`, `OwnerScope`, `LoginRateLimiter`, `EmailSenderService`, `NotificationService`, `print.js`, `excel-io.js`), EF migrations for schema evolution, automated test harness.

**Gaps:** `api.js` is approximately 2,319 lines with inline HTML strings; historical repair/cleanup migrations remain; no coverage report or CI pipeline.

## 8. Flexibility

**Implemented:** configurable API URL, DB connection, CORS origins, SMTP, registration policy; Electron and browser clients; local assets for offline use.

**Gaps:** deployment on a fresh office PC has not been independently validated in this assessment; installer rebuild not verified.

## 9. Safety

RISE is an administrative records system, not a safety-critical controller. The standard's safety characteristic (freedom from unacceptable risk of harm to persons/property/environment due to system faults) has limited applicability. Formal hazard analysis is not demonstrated. Confirmation dialogs reduce the risk of accidental destructive actions but are not a substitute for a safety case.

---

## Automated test evidence

Command: `dotnet run --project RISE.Tests/RISE.Tests.csproj`  
Result: **21 tests executed, 21 passed, 0 failed** (2026-11-30).

Covered: canonical name generation, Wet/Dry season classification, assistance-type classification, OOXML workbook creation/ZIP signature/sheet naming/row read-back, login rate-limit threshold and reset, owner claim resolution.

## Metrics recorded

| Metric | Value |
|---|---|
| Database tables in use | 15 (all with live application references) |
| Automated tests | 21 passing |
| Compiler warnings/errors (API) | 0 / 0 |
| Frontend JS syntax checks | Passed (`api.js`, `excel-io.js`, `print.js`, `config.js`, `distribution-schedule.js`) |
| CSS brace balance | 0 |
| Live endpoint checks | HTTP 200 for farmers, supplies, supplies/options, categories, distributions, utilization, monitoring-season/history, reports, notifications |
| Excel integration | `.xlsx` files opened successfully in Microsoft Excel |

## Remediation roadmap (priority order)

1. **Performance:** add pagination and response-time benchmarks; publish measured targets.
2. **Reliability:** document and rehearse a backup/restore procedure; add a real health endpoint; consider refresh-token revocation.
3. **Maintainability:** split `api.js` into feature modules; add CI to run `RISE.Tests` on every change.
4. **Interaction capability:** perform a WCAG 2.2 AA audit and a user usability test.
5. **Flexibility:** rebuild and validate the Electron installer; perform a clean-site deployment rehearsal.
6. **Conformity:** convert this document into a full evaluation record with requirement IDs, measurement method, acceptance criteria, and results, then seek independent review.

## Conclusion

RISE now implements concrete quality controls across all nine ISO/IEC 25010:2023 characteristics, with the strongest evidence in functional suitability, security, reliability, and flexibility. Performance efficiency, accessibility, and safety are the weakest areas. **The system does not claim certified ISO/IEC 25010:2023 conformity**; this document is an honest internal self-assessment suitable as a basis for an academic evaluation chapter or a future formal audit.
