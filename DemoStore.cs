using System.Data;

namespace EquipmentProgress;

public sealed class DemoStore : IDisposable
{
    private static readonly StringComparer Ids = StringComparer.OrdinalIgnoreCase;
    private LocalRecords records;
    private readonly string? path;
    private readonly FileStream? sessionLock;

    public DemoStore() => records = LocalRecords.Initial();

    public DemoStore(string directory)
    {
        Directory.CreateDirectory(directory);
        path = Path.Combine(directory, "records.json");
        try
        {
            sessionLock = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException error) when ((error.HResult & 0xffff) == 32)
        {
            throw new IOException("The records are open in another instance. Close it and try again.", error);
        }

        try
        {
            records = File.Exists(path) ? LocalRecords.Read(path) : LocalRecords.Initial();
        }
        catch
        {
            sessionLock.Dispose();
            throw;
        }
    }

    public void Dispose() => sessionLock?.Dispose();

    private void Save(LocalRecords next)
    {
        if (path != null) next.Write(path);
        records = next;
    }

    public bool NeedsAdmin => records.Admin is null;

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
        Save(records with { Admin = new(new Administrator(1, username, displayName), salt, hash) });
    }

    public Administrator? Login(string username, string password)
    {
        var admin = records.Admin;
        if (admin == null || !Ids.Equals(admin.Account.Username, username.Trim())) return null;
        return Passwords.Check(password, admin.Salt, admin.Hash) ? admin.Account : null;
    }

    private IEnumerable<LoanRecord> Outstanding => records.Loans.Where(l => l.ReturnedAt is null);

    public (int Total, int Available, int Borrowed, int Overdue, int Students) Summary()
    {
        int borrowed = Outstanding.Count();
        return (records.Items.Length, records.Items.Length - borrowed, borrowed,
            Outstanding.Count(l => l.DueAt < DateTime.Now), records.Students.Length);
    }

    public DataTable Equipment() => EquipmentTable(availableOnly: false);
    public DataTable AvailableEquipment() => EquipmentTable(availableOnly: true);

    private DataTable EquipmentTable(bool availableOnly)
    {
        var borrowed = Outstanding.Select(l => l.EquipmentId).ToHashSet(Ids);
        var table = Table("ID", "Name", "Category", "Notes");
        if (!availableOnly) table.Columns.Add("Status");
        foreach (var item in records.Items.OrderBy(i => i.Name).ThenBy(i => i.Id))
        {
            bool onLoan = borrowed.Contains(item.Id);
            if (availableOnly && onLoan) continue;
            var row = table.Rows.Add(item.Id, item.Name, item.Category, item.Notes);
            if (!availableOnly) row["Status"] = onLoan ? "Borrowed" : "Available";
        }
        return table;
    }

    private static DataTable Table(params string[] columns)
    {
        var table = new DataTable();
        foreach (string column in columns) table.Columns.Add(column);
        return table;
    }

    public DataTable Students()
    {
        var table = Table("ID", "Name", "Course", "Section");
        foreach (var s in records.Students.OrderBy(s => s.Name).ThenBy(s => s.Id))
            table.Rows.Add(s.Id, s.Name, s.Course, s.Section);
        return table;
    }

    public DataTable Loans(bool activeOnly = false)
    {
        var table = Table("LoanID", "Requisition", "StudentID", "Borrower", "EquipmentID",
            "Equipment", "BorrowedAt", "DueAt", "ReturnedAt", "Status");
        var students = records.Students.ToDictionary(s => s.Id, Ids);
        var items = records.Items.ToDictionary(i => i.Id, Ids);
        var loans = activeOnly ? Outstanding : records.Loans;
        foreach (var loan in loans.OrderByDescending(l => l.BorrowedAt).ThenByDescending(l => l.Id))
        {
            string status = loan.ReturnedAt.HasValue ? "RETURNED" : loan.DueAt < DateTime.Now ? "OVERDUE" : "BORROWED";
            table.Rows.Add(loan.Id, loan.Requisition, loan.StudentId, students[loan.StudentId].Name,
                loan.EquipmentId, items[loan.EquipmentId].Name, loan.BorrowedAt.ToString("yyyy-MM-dd HH:mm"),
                loan.DueAt.ToString("yyyy-MM-dd HH:mm"), loan.ReturnedAt?.ToString("yyyy-MM-dd HH:mm"), status);
        }
        return table;
    }

    private static T[] Upsert<T>(T[] rows, T value, Predicate<T> matches, bool editing)
    {
        int index = Array.FindIndex(rows, matches);
        if (index < 0 && editing) throw new InvalidOperationException("The selected record no longer exists.");
        if (index >= 0 && !editing) throw new ArgumentException("This ID already exists.");
        if (!editing) return [.. rows, value];
        var updated = (T[])rows.Clone();
        updated[index] = value;
        return updated;
    }

    public void SaveEquipment(Equipment item, bool editing)
    {
        var value = new ItemRecord(item.Id, item.Name, item.Category, item.Notes);
        Save(records with { Items = Upsert(records.Items, value, i => Ids.Equals(i.Id, item.Id), editing) });
    }

    public void SaveStudent(Student student, bool editing)
    {
        var value = new Student(student.Id, student.Name, student.Course, student.Section);
        Save(records with { Students = Upsert(records.Students, value, s => Ids.Equals(s.Id, student.Id), editing) });
    }

    public void DeleteEquipment(string id)
    {
        if (records.Loans.Any(l => Ids.Equals(l.EquipmentId, id)))
            throw new InvalidOperationException("This equipment has borrowing history and cannot be deleted.");
        Save(records with { Items = records.Items.Where(i => !Ids.Equals(i.Id, id)).ToArray() });
    }

    public void DeleteStudent(string id)
    {
        if (records.Loans.Any(l => Ids.Equals(l.StudentId, id)))
            throw new InvalidOperationException("This student has borrowing history and cannot be deleted.");
        Save(records with { Students = records.Students.Where(s => !Ids.Equals(s.Id, id)).ToArray() });
    }

    private void CheckOperator(int id)
    {
        if (records.Admin?.Account.Id != id)
            throw new InvalidOperationException("A registered administrator is required.");
    }

    public void Borrow(string requisition, string studentId, DateTime borrowedAt, DateTime dueAt,
        List<string> equipmentIds, int administratorId)
    {
        CheckOperator(administratorId);
        var student = records.Students.FirstOrDefault(s => Ids.Equals(s.Id, studentId))
            ?? throw new ArgumentException("Choose a registered student.");
        if (equipmentIds.Count == 0) throw new ArgumentException("Choose at least one item.");
        var unavailable = Outstanding.Select(l => l.EquipmentId).ToHashSet(Ids);
        long nextId = records.Loans.Select(l => l.Id).DefaultIfEmpty().Max();
        var additions = new List<LoanRecord>();
        foreach (string id in equipmentIds)
        {
            var item = records.Items.FirstOrDefault(i => Ids.Equals(i.Id, id));
            if (item == null || !unavailable.Add(id))
                throw new InvalidOperationException($"Equipment {id} is unavailable or already selected.");
            var loan = new BorrowingTransaction(requisition, student.Id, item.Id, borrowedAt, dueAt);
            additions.Add(new(++nextId, loan.RequisitionNo, loan.StudentId, loan.EquipmentId,
                loan.BorrowedAt, loan.DueAt, null, administratorId, null));
        }
        Save(records with { Loans = [.. records.Loans, .. additions] });
    }

    public void Return(long loanId, int administratorId)
    {
        CheckOperator(administratorId);
        var loan = Outstanding.FirstOrDefault(l => l.Id == loanId)
            ?? throw new InvalidOperationException("Loan is missing or already returned.");
        var returned = loan with { ReturnedAt = DateTime.Now, ReceivedBy = administratorId };
        Save(records with { Loans = Upsert(records.Loans, returned, l => l.Id == loanId, true) });
    }
}
