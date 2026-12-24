---
name: add-ef-migration
description: Add an EF Core migration to this service after changing an entity or its configuration. Use when the database schema changes.
---

# Add an EF Core migration

1. Change the entity in `Event-Driven-Architecture.Domain/Entities/` and its mapping in
   `Event-Driven-Architecture.Infrastructure/Persistence/Configurations/` (lengths from the entity's constants, indexes). A new
   entity also needs a `DbSet` in `Event-Driven-Architecture.Infrastructure/Persistence/AppDbContext.cs`.
2. Make sure the EF Core tools are available: `dotnet tool install --global dotnet-ef` once. They need a
   solution that builds, so run `dotnet build` first.
3. From the solution's folder:

   ```
   dotnet ef migrations add <Name> --project Event-Driven-Architecture.Infrastructure --startup-project Event-Driven-Architecture.Api --output-dir Persistence/Migrations
   ```

   Name it for the change (`AddOrderNote`), not `Update1`. The first migration also creates the tables that exist already.
4. Read the generated migration: check types, lengths and nullability, and that nothing is dropped by accident. It must not
   create the outbox tables (`wolverine_...`), which the service creates itself. Never edit a migration that has been
   applied anywhere; add a new one.
5. Build and test. The tests create their tables from the model, so they do not prove that the migration runs. When a local
   database is available, apply it with `dotnet ef database update` (same `--project` and `--startup-project`).
