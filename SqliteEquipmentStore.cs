using System.Data;
using Microsoft.Data.Sqlite;

namespace EquipmentProgress;

public sealed partial class SqliteEquipmentStore : IEquipmentStore
{
    private readonly SqliteDatabase db;

    public SqliteEquipmentStore(string directory) => db = new SqliteDatabase(directory);
    public void Dispose() => db.Dispose();

    public bool NeedsAdmin => db.Number("SELECT COUNT(*) FROM Admins") == 0;

    public void CreateAdmin(string username, string displayName, string password)
    {
        if (!NeedsAdmin) throw new InvalidOperationException("Administrator already exists.");
        username = username.Trim();
        displayName = displayName.Trim();
        if (username.Length is < 3 or > 50 || !username.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.'))
            throw new ArgumentException("Use 3 to 50 letters, digits, underscores, periods or hyphens for the username.");
        if (displayName.Length == 0 || password.Length < 8)
            throw new ArgumentException("Enter a full name and a password with at least 8 characters.");

        var (salt, hash) = Passwords.Create(password);
        db.InsertAdmin(new Administrator(1, username, displayName), salt, hash);
    }

    public Administrator? Login(string username, string password)
    {
        var rows = db.Query("SELECT Id, Username, DisplayName, Salt, Hash FROM Admins WHERE Username = @user",
            ("@user", username.Trim())).Rows;
        if (rows.Count == 0) return null;
        var row = rows[0];
        if (!Passwords.Check(password, (string)row["Salt"], (string)row["Hash"])) return null;
        return new Administrator(Convert.ToInt32(row["Id"]), (string)row["Username"], (string)row["DisplayName"]);
    }

    public DataTable Equipment() => db.Query("""
        SELECT e.Id AS ID, e.Name, e.Category, e.Notes,
               CASE WHEN i.Id IS NULL THEN 'Available' ELSE 'Borrowed' END AS Status
        FROM Equipment e
        LEFT JOIN LoanItems i ON i.EquipmentId = e.Id AND i.ReturnedAt IS NULL
        ORDER BY e.Name COLLATE NOCASE, e.Id
        """);

    public DataTable AvailableEquipment() => db.Query("""
        SELECT Id AS ID, Name, Category, Notes FROM Equipment e
        WHERE NOT EXISTS (SELECT 1 FROM LoanItems WHERE EquipmentId = e.Id AND ReturnedAt IS NULL)
        ORDER BY Name COLLATE NOCASE, Id
        """);

    public DataTable Students() =>
        db.Query("SELECT Id AS ID, Name, Course, Section FROM Students ORDER BY Name COLLATE NOCASE, Id");

    public void SaveEquipment(Equipment item, bool editing)
    {
        if (!editing)
        {
            AddRecord(() => db.InsertEquipment(item.Id, item.Name, item.Category, item.Notes));
            return;
        }
        RequireUpdate(db.Execute("UPDATE Equipment SET Name = @name, Category = @category, Notes = @notes WHERE Id = @id",
            ("@name", item.Name), ("@category", item.Category), ("@notes", item.Notes), ("@id", item.Id)));
    }

    public void SaveStudent(Student student, bool editing)
    {
        if (!editing)
        {
            AddRecord(() => db.InsertStudent(student));
            return;
        }
        RequireUpdate(db.Execute("UPDATE Students SET Name = @name, Course = @course, Section = @section WHERE Id = @id",
            ("@name", student.Name), ("@course", student.Course), ("@section", student.Section), ("@id", student.Id)));
    }

    private static void AddRecord(Action insert)
    {
        try { insert(); }
        catch (SqliteException error) when (error.SqliteExtendedErrorCode is 1555 or 2067)
        {
            throw new ArgumentException("This ID already exists.", error);
        }
    }

    private static void RequireUpdate(int affected)
    {
        if (affected == 0) throw new InvalidOperationException("The selected record no longer exists.");
    }

    public void DeleteEquipment(string id) => Delete("DELETE FROM Equipment WHERE Id = @id", id, "equipment");
    public void DeleteStudent(string id) => Delete("DELETE FROM Students WHERE Id = @id", id, "student");

    private void Delete(string sql, string id, string type)
    {
        try { db.Execute(sql, ("@id", id)); }
        catch (SqliteException error) when (error.SqliteExtendedErrorCode == 787)
        {
            throw new InvalidOperationException($"This {type} has borrowing history and cannot be deleted.", error);
        }
    }
}
