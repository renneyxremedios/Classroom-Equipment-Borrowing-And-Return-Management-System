using System.Text.Json;

namespace EquipmentProgress;

internal sealed record ItemRecord(string Id, string Name, string Category, string Notes);
internal sealed record AdminRecord(Administrator Account, string Salt, string Hash);
internal sealed record LoanRecord(long Id, string Requisition, string StudentId, string EquipmentId,
    DateTime BorrowedAt, DateTime DueAt, DateTime? ReturnedAt, int? IssuedBy, int? ReceivedBy);

internal sealed record LocalRecords(ItemRecord[] Items, Student[] Students, LoanRecord[] Loans, AdminRecord? Admin)
{
    public static LocalRecords Initial()
    {
        DateTime now = DateTime.Now;
        return new LocalRecords(
            [new("EQ-001", "LCD Projector", "Electronic", "HDMI cable included"),
             new("EQ-002", "Laptop", "Electronic", "Power adapter included"),
             new("EQ-003", "Whiteboard", "Non-Electronic", "Portable"),
             new("EQ-004", "Folding Chair", "Non-Electronic", "Blue")],
            [new("ST-001", "Alex Santos", "BSCS", "1A"),
             new("ST-002", "Jamie Cruz", "BSIT", "2B"),
             new("ST-003", "Taylor Reyes", "BSCS", "3A")],
            [new(1, "SAMPLE-REQ-001", "ST-001", "EQ-002", now.AddDays(-2), now.AddDays(-1), null, null, null),
             new(2, "SAMPLE-REQ-002", "ST-002", "EQ-003", now.AddDays(-5), now.AddDays(-4),
                 now.AddDays(-4).AddHours(-1), null, null)], null);
    }

    public static LocalRecords Read(string path)
    {
        using var input = File.OpenRead(path);
        return JsonSerializer.Deserialize<LocalRecords>(input)
            ?? throw new InvalidDataException("The records file is empty.");
    }

    public void Write(string path)
    {
        string pending = path + ".tmp";
        using (var output = File.Create(pending))
        {
            JsonSerializer.Serialize(output, this);
            output.Flush(flushToDisk: true);
        }
        File.Move(pending, path, overwrite: true);
    }
}
