using System.Data;
using Microsoft.Data.Sqlite;

namespace EquipmentProgress;

public sealed partial class SqliteEquipmentStore
{
    public (int Total, int Available, int Borrowed, int Overdue, int Students) Summary()
    {
        var row = db.Query("""
            SELECT (SELECT COUNT(*) FROM Equipment) AS Total,
                   (SELECT COUNT(*) FROM Students) AS Students,
                   COUNT(*) AS Borrowed, COUNT(*) FILTER (WHERE l.DueAt < @now) AS Overdue
            FROM LoanItems i JOIN Loans l ON l.Id = i.LoanId
            WHERE i.ReturnedAt IS NULL
            """, ("@now", DateTime.Now.Ticks)).Rows[0];
        int total = Convert.ToInt32(row["Total"]);
        int borrowed = Convert.ToInt32(row["Borrowed"]);
        return (total, total - borrowed, borrowed, Convert.ToInt32(row["Overdue"]), Convert.ToInt32(row["Students"]));
    }

    public DataTable Loans(bool activeOnly = false)
    {
        // The return screen uses LoanID to identify an individual item.
        var rows = db.Query("""
            SELECT i.Id AS LoanID, l.Requisition, s.Id AS StudentID, s.Name AS Borrower,
                   e.Id AS EquipmentID, e.Name AS Equipment, l.BorrowedAt, l.DueAt, i.ReturnedAt,
                   CASE WHEN i.ReturnedAt IS NOT NULL THEN 'RETURNED'
                        WHEN l.DueAt < @now THEN 'OVERDUE' ELSE 'BORROWED' END AS Status
            FROM LoanItems i JOIN Loans l ON l.Id = i.LoanId
            JOIN Students s ON s.Id = l.StudentId JOIN Equipment e ON e.Id = i.EquipmentId
            WHERE @active = 0 OR i.ReturnedAt IS NULL
            ORDER BY l.BorrowedAt DESC, i.Id DESC
            """, ("@now", DateTime.Now.Ticks), ("@active", activeOnly));

        var result = new DataTable();
        foreach (DataColumn column in rows.Columns) result.Columns.Add(column.ColumnName);
        foreach (DataRow row in rows.Rows)
        {
            result.Rows.Add(row["LoanID"], row["Requisition"], row["StudentID"], row["Borrower"],
                row["EquipmentID"], row["Equipment"], FormatDate(row["BorrowedAt"]), FormatDate(row["DueAt"]),
                FormatDate(row["ReturnedAt"]), row["Status"]);
        }
        return result;
    }

    private static string? FormatDate(object ticks) =>
        ticks is DBNull ? null : new DateTime((long)ticks).ToString("yyyy-MM-dd HH:mm");

    private void CheckOperator(int id)
    {
        if (db.Number("SELECT COUNT(*) FROM Admins WHERE Id = @id", ("@id", id)) == 0)
            throw new InvalidOperationException("A registered administrator is required.");
    }

    public void Borrow(string requisition, string studentId, DateTime borrowedAt, DateTime dueAt,
        List<string> equipmentIds, int administratorId)
    {
        db.InTransaction(() =>
        {
            CheckOperator(administratorId);
            if (db.Number("SELECT COUNT(*) FROM Students WHERE Id = @id", ("@id", studentId)) == 0)
                throw new ArgumentException("Choose a registered student.");
            if (equipmentIds.Count == 0) throw new ArgumentException("Choose at least one item.");

            long? loanId = null;
            foreach (string id in equipmentIds)
            {
                var loan = new BorrowingTransaction(requisition, studentId, id, borrowedAt, dueAt);
                loanId ??= db.InsertLoan(loan.RequisitionNo, loan.StudentId, loan.BorrowedAt, loan.DueAt, administratorId);
                try { db.InsertLoanItem(loanId.Value, loan.EquipmentId); }
                catch (SqliteException error) when (error.SqliteExtendedErrorCode is 787 or 2067)
                {
                    throw new InvalidOperationException($"Equipment {id} is unavailable or already selected.", error);
                }
            }
        });
    }

    public void Return(long loanId, int administratorId)
    {
        db.InTransaction(() =>
        {
            CheckOperator(administratorId);
            int updated = db.Execute("""
                UPDATE LoanItems SET ReturnedAt = @now, ReceivedBy = @admin
                WHERE Id = @id AND ReturnedAt IS NULL
                """, ("@now", DateTime.Now.Ticks), ("@admin", administratorId), ("@id", loanId));
            if (updated == 0) throw new InvalidOperationException("Loan is missing or already returned.");
        });
    }
}
