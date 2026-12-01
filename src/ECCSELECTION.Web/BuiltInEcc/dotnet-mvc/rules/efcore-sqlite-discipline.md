---
name: efcore-sqlite-discipline
description: Enforces EF Core + SQLite best practices including AsNoTracking read queries, unique index contracts, idempotent seeding, and backward-compatible DDL startup guards.
---

# EF Core & SQLite Discipline

## Query & Tracking Rules
- Always use `.AsNoTracking()` on read-only queries in Services to avoid unnecessary change-tracker overhead.
- Project only required columns when listing large catalogs or logs.
- Avoid N+1 queries by batching lookups with `.Contains(...)` and `ToDictionaryAsync(...)`.

## Schema & Seeding Contracts
- Define explicit `MaxLength`, `IsRequired()`, and unique indexes in `AppDbContext.OnModelCreating`.
- Make seeders idempotent: check existing records by unique natural key (e.g., `Path`) and respect manual override flags (`IsManuallyEdited == true`).
- When adding new tables to an existing `EnsureCreated()` SQLite database, execute an idempotent `CREATE TABLE IF NOT EXISTS` statement during startup.

## Concurrency & Error Handling
- Always pass `CancellationToken` to async EF Core calls (`ToListAsync`, `FirstOrDefaultAsync`, `SaveChangesAsync`).
- Never suppress `DbUpdateException` silently; log the failure context and surface actionable error messages.
