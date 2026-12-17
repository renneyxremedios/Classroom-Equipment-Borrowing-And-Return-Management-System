# Classroom Equipment Borrowing and Return Management System

A Windows Forms application for managing classroom equipment, students, borrowing, and returns. It uses .NET 8 and a local SQLite database. No database server or database password is required.

## Build and run

On Windows with the .NET 8 SDK or a compatible newer SDK, run these commands from the folder containing `EquipmentProj.csproj`.

```powershell
dotnet build EquipmentProj.csproj
dotnet run --project EquipmentProj.csproj
```

## Using the workspace

1. On first launch, create the administrator account, then sign in. Use that same account after logging out or restarting.
2. Open **Equipment** or **Students** to add, edit, search, or delete records. **Handling Notes** shows instructions for the selected equipment category.
3. Under **Borrow Item**, select a student, enter a requisition number and deadline, and add one or more available items. **Save Borrowing** records all selected items together.
4. Under **Return Item**, select a loan and confirm its return. Each item can be returned separately.
5. **Dashboard** shows availability, outstanding loans, and overdue items. **Borrowing History** includes active and returned items and supports search. Records referenced by history are protected from deletion.

## Database and upgrades

The first build restores Microsoft.Data.Sqlite from NuGet. The app embeds `Database/schema.sql` and creates `%LOCALAPPDATA%\ClassroomEquipmentProgress\equipment.db` for the current Windows user. A fresh installation includes four equipment items, three students and two example requisitions prefixed with `SAMPLE-`. One instance can edit the database at a time.

If the previous version's `records.json` exists in that folder, the app imports it once instead of adding sample data. Close the old version first. The original file stays unchanged as a backup. Continue using your existing administrator credentials. New changes are written only to SQLite. Keep both files private.

The forms use `IEquipmentStore`. Its SQLite implementation stores salted PBKDF2 credentials in `Admins` and links `Students` and `Equipment` through `Loans` and `LoanItems`. Each checkout runs in a transaction. The database allows only one open loan per item. Return times belong to individual items so a requisition can be partially returned.

## Smoke test

```powershell
dotnet run --project EquipmentProj.csproj -- --smoke-test
```

The test uses temporary databases. It checks account setup and login, catalog changes, multi-item borrowing, duplicate checkout rejection, rollback, partial returns, dashboard counts, history protection, foreign keys, persistence after reopening and one-time import from JSON.

## Team

- Renneyx Remedios — integration and administration
- Clark Vincent Chicote — equipment management and OOP
- Philip Sotto — student management and borrowing interface
