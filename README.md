# Classroom Equipment Borrowing and Return Management System

A Windows Forms application for managing classroom equipment, students, borrowing, and returns. This progress version runs locally with the .NET 8 Windows Desktop runtime and stores records in a JSON file.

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

Initial records include four equipment items, three students and two example requisitions prefixed with `SAMPLE-`. Changes are saved under `%LOCALAPPDATA%\ClassroomEquipmentProgress\records.json` for the current Windows user. One running instance can edit this file at a time. The administrator password is stored as a salted hash.

## Smoke test

```powershell
dotnet run --project EquipmentProj.csproj -- --smoke-test
```

The test uses a temporary folder. It checks account setup and login, catalog changes, multi-item borrowing, partial returns, dashboard counts, history protection, and recovery of saved records after reopening.

## Team

- Renneyx Remedios — integration and administration
- Clark Vincent Chicote — equipment management and OOP
- Philip Sotto — student management and borrowing interface
