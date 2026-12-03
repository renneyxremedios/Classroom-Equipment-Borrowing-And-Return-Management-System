namespace EquipmentProgress;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Contains("--smoke-test"))
        {
            SmokeTest.Run();
            return;
        }

        ApplicationConfiguration.Initialize();
        string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ClassroomEquipmentProgress");
        try
        {
            using var store = new DemoStore(directory);
            while (true)
            {
                using var login = new LoginForm(store);
                if (login.ShowDialog() != DialogResult.OK) break;
                if (login.SignedIn is null) continue; // Setup completed. Prompt for sign-in.

                using var workspace = new MainForm(store, login.SignedIn);
                Application.Run(workspace);
                if (!workspace.LoggedOut) break;
            }
        }
        catch (Exception error)
        {
            MessageBox.Show($"Could not open the local records in {directory}.\n\n{error.Message}",
                "Startup problem", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

internal static class SmokeTest
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception(message);
    }

    private static void ExpectFailure<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}.");
    }

    public static void Run()
    {
        string directory = Directory.CreateTempSubdirectory("equipment-smoke-").FullName;
        try
        {
            long loanId;
            using (var store = new DemoStore(directory))
            {
                ExpectFailure<IOException>(() => { using var other = new DemoStore(directory); });
                Check(store.NeedsAdmin, "First launch should require setup.");
                ExpectFailure<ArgumentException>(() => store.CreateAdmin("a", "Test User", "short"));
                store.CreateAdmin("operator", "Test User", "test-password");
                ExpectFailure<InvalidOperationException>(() => store.CreateAdmin("another", "Test", "test-password"));
                Check(store.Login("operator", "incorrect") == null, "Wrong password accepted.");
                int admin = store.Login("Operator", "test-password")!.Id;

                var student = new Student("TEST-S", "First Name", "BSCS", "1A");
                store.SaveStudent(student, false);
                store.SaveStudent(new Student(student.Id, "Updated Name", "BSIT", "1B"), true);
                var item = Equipment.Create("TEST-E", "Projector", "Electronic", "");
                var updated = Equipment.Create(item.Id, "Stand", "Non-Electronic", "Portable");
                Check(item.HandlingInstructions() != updated.HandlingInstructions(), "Handling instructions should differ.");
                store.SaveEquipment(item, false);
                ExpectFailure<ArgumentException>(() => store.SaveEquipment(item, false));
                store.SaveEquipment(updated, true);

                var before = store.Summary();
                DateTime start = DateTime.Now.AddHours(-2);
                DateTime due = start.AddHours(1);
                ExpectFailure<ArgumentException>(() => store.Borrow("TEST", student.Id, start, start, [item.Id], admin));
                ExpectFailure<InvalidOperationException>(() => store.Borrow("TEST", student.Id, start, due, [item.Id, "EQ-002"], admin));
                Check(store.Summary() == before, "A rejected requisition changed inventory.");
                store.Borrow("TEST", student.Id, start, due, [item.Id, "EQ-001"], admin);
                Check(store.Summary().Available == before.Available - 2 && store.Summary().Overdue == before.Overdue + 2,
                    "Dashboard totals did not reflect the multi-item loan.");
                var rows = store.Loans(true).Select("Requisition = 'TEST'");
                Check(rows.Length == 2, "Both items should have an active loan.");
                var row = rows.Single(r => (string)r["EquipmentID"] == item.Id);
                Check((string)row["Borrower"] == "Updated Name" && (string)row["Equipment"] == "Stand", "Edited details missing.");
                loanId = Convert.ToInt64(row["LoanID"]);
            }

            using (var reopened = new DemoStore(directory))
            {
                Check(!reopened.NeedsAdmin, "Administrator was lost after reopening.");
                int admin = reopened.Login("operator", "test-password")!.Id;
                reopened.Return(loanId, admin);
                ExpectFailure<InvalidOperationException>(() => reopened.Return(loanId, admin));
                ExpectFailure<InvalidOperationException>(() => reopened.DeleteStudent("TEST-S"));
                ExpectFailure<InvalidOperationException>(() => reopened.DeleteEquipment("TEST-E"));
                Check(reopened.Loans(true).Select("Requisition = 'TEST'").Length == 1, "Partial return failed.");
                reopened.SaveStudent(new Student("TEMP", "Temporary", "", ""), false);
                reopened.DeleteStudent("TEMP");
                reopened.SaveEquipment(Equipment.Create("TEMP", "Temporary", "Electronic", ""), false);
                reopened.DeleteEquipment("TEMP");
            }

            using var final = new DemoStore(directory);
            Check(final.Loans().Select("Requisition = 'TEST' AND Status = 'RETURNED'").Length == 1, "Return history was lost.");
            Check(final.AvailableEquipment().Select("ID = 'TEST-E'").Length == 1, "Returned item unavailable.");
            Check(final.Equipment().Select("ID = 'TEMP'").Length == 0 && final.Students().Select("ID = 'TEMP'").Length == 0,
                "Deleted records reappeared.");
            Console.WriteLine("PASS: administrator setup and login, equipment and student CRUD, multi-item borrowing, returns, dashboard, history and local persistence.");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
