using System.Data;

namespace EquipmentProgress;

public interface IEquipmentStore : IDisposable
{
    bool NeedsAdmin { get; }
    void CreateAdmin(string username, string displayName, string password);
    Administrator? Login(string username, string password);

    (int Total, int Available, int Borrowed, int Overdue, int Students) Summary();
    DataTable Equipment();
    DataTable AvailableEquipment();
    void SaveEquipment(Equipment item, bool editing);
    void DeleteEquipment(string id);
    DataTable Students();
    void SaveStudent(Student student, bool editing);
    void DeleteStudent(string id);

    DataTable Loans(bool activeOnly = false);
    void Borrow(string requisition, string studentId, DateTime borrowedAt, DateTime dueAt,
        List<string> equipmentIds, int administratorId);
    void Return(long loanId, int administratorId);
}
