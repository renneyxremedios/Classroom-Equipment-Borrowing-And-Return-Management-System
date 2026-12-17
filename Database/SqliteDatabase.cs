using System.Data;
using Microsoft.Data.Sqlite;

namespace EquipmentProgress;

internal sealed class SqliteDatabase : IDisposable
{
    private readonly FileStream sessionLock;
    private readonly SqliteConnection connection;
    private SqliteTransaction? transaction;

    public SqliteDatabase(string directory)
    {
        Directory.CreateDirectory(directory);
        var options = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, "equipment.db"),
            ForeignKeys = true,
            Pooling = false
        };
        connection = new SqliteConnection(options.ToString());
        string legacyPath = Path.Combine(directory, "records.json");
        try
        {
            // Share the old application's lock so it cannot edit records during import.
            sessionLock = new FileStream(legacyPath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException error) when ((error.HResult & 0xffff) == 32)
        {
            throw new IOException("The records are open in another instance. Close it and try again.", error);
        }

        try
        {
            connection.Open();
            connection.CreateCollation("NOCASE", StringComparer.OrdinalIgnoreCase.Compare);
            long version = Number("PRAGMA user_version");
            if (version == 0)
            {
                var data = File.Exists(legacyPath) ? LocalRecords.Read(legacyPath) : LocalRecords.Initial();
                InTransaction(() => Initialize(data));
            }
            else if (version != 1)
                throw new InvalidDataException("Unsupported equipment database version.");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        connection.Dispose();
        sessionLock.Dispose();
    }

    public void InTransaction(Action action)
    {
        using var pending = connection.BeginTransaction();
        transaction = pending;
        try
        {
            action();
            pending.Commit();
        }
        finally
        {
            transaction = null;
        }
    }

    private SqliteCommand Command(string sql, (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    public int Execute(string sql, params (string, object?)[] parameters)
    {
        using var command = Command(sql, parameters);
        return command.ExecuteNonQuery();
    }

    public long Number(string sql, params (string, object?)[] parameters)
    {
        using var command = Command(sql, parameters);
        return Convert.ToInt64(command.ExecuteScalar());
    }

    public DataTable Query(string sql, params (string, object?)[] parameters)
    {
        using var command = Command(sql, parameters);
        using var reader = command.ExecuteReader();
        var table = new DataTable();
        // Joins repeat student and equipment IDs. Do not infer unique keys from their source tables.
        for (int i = 0; i < reader.FieldCount; i++)
            table.Columns.Add(reader.GetName(i), reader.GetFieldType(i));
        while (reader.Read())
        {
            var values = new object[reader.FieldCount];
            reader.GetValues(values);
            table.Rows.Add(values);
        }
        return table;
    }

    private void Initialize(LocalRecords data)
    {
        using var schema = typeof(SqliteDatabase).Assembly.GetManifestResourceStream("Database.schema.sql")
            ?? throw new InvalidDataException("Missing embedded database schema.");
        using var reader = new StreamReader(schema);
        Execute(reader.ReadToEnd());

        if (data.Admin is { } admin)
            InsertAdmin(admin.Account, admin.Salt, admin.Hash);
        foreach (var item in data.Items)
            InsertEquipment(item.Id, item.Name, item.Category, item.Notes);
        foreach (var student in data.Students)
            InsertStudent(student);

        // Previous versions stored one row per item, including partial returns.
        foreach (var group in data.Loans.GroupBy(l => new
                 { l.Requisition, l.StudentId, l.BorrowedAt, l.DueAt, l.IssuedBy }))
        {
            var key = group.Key;
            long loanId = InsertLoan(key.Requisition, key.StudentId, key.BorrowedAt, key.DueAt, key.IssuedBy);
            foreach (var item in group)
                InsertLoanItem(loanId, item.EquipmentId, item.Id, item.ReturnedAt, item.ReceivedBy);
        }
        Execute("PRAGMA user_version = 1");
    }

    public void InsertAdmin(Administrator admin, string salt, string hash) =>
        Execute("INSERT INTO Admins (Id, Username, DisplayName, Salt, Hash) VALUES (@id, @user, @name, @salt, @hash)",
            ("@id", admin.Id), ("@user", admin.Username), ("@name", admin.DisplayName), ("@salt", salt), ("@hash", hash));

    public void InsertEquipment(string id, string name, string category, string notes) =>
        Execute("INSERT INTO Equipment (Id, Name, Category, Notes) VALUES (@id, @name, @category, @notes)",
            ("@id", id), ("@name", name), ("@category", category), ("@notes", notes));

    public void InsertStudent(Student student) =>
        Execute("INSERT INTO Students (Id, Name, Course, Section) VALUES (@id, @name, @course, @section)",
            ("@id", student.Id), ("@name", student.Name), ("@course", student.Course), ("@section", student.Section));

    public long InsertLoan(string requisition, string studentId, DateTime start, DateTime due, int? admin) =>
        Number("""
            INSERT INTO Loans (Requisition, StudentId, BorrowedAt, DueAt, IssuedBy)
            VALUES (@req, @student, @start, @due, @admin) RETURNING Id
            """, ("@req", requisition), ("@student", studentId), ("@start", start.Ticks),
            ("@due", due.Ticks), ("@admin", admin));

    public void InsertLoanItem(long loanId, string equipmentId, long? id = null, DateTime? returned = null, int? admin = null) =>
        Execute("""
            INSERT INTO LoanItems (Id, LoanId, EquipmentId, ReturnedAt, ReceivedBy)
            VALUES (@id, @loan, @equipment, @returned, @admin)
            """, ("@id", id), ("@loan", loanId), ("@equipment", equipmentId),
            ("@returned", returned?.Ticks), ("@admin", admin));
}
