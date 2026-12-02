using PatchbayApi.Models;

namespace PatchbayApi.Data;

public static class DbSeeder
{
    public static void Seed(AppDbContext db, string? dataDirectory = null)
    {
        if (db.Equipment.Any()) return; // already seeded

        if (!string.IsNullOrWhiteSpace(dataDirectory) && TrySeedFromCsv(db, dataDirectory))
        {
            return;
        }

        SeedDemo(db);
    }

    /// <summary>
    /// Loads equipment.csv (Name,Category,IsFragile,ConditionNotes) and members.csv (Name,Role)
    /// from the given folder. Values must not contain commas. Category and Role use the enum
    /// names (Microphone, Mixer, ... / Member, ShowHost, SeniorCoordinator, EditorInChief).
    /// Rows with an unknown category or role are skipped. Returns false when the files are absent.
    /// </summary>
    private static bool TrySeedFromCsv(AppDbContext db, string dataDirectory)
    {
        var equipmentPath = Path.Combine(dataDirectory, "equipment.csv");
        var membersPath = Path.Combine(dataDirectory, "members.csv");
        if (!File.Exists(equipmentPath) || !File.Exists(membersPath)) return false;

        foreach (var cols in ReadRows(equipmentPath))
        {
            if (cols.Length < 2 || string.IsNullOrWhiteSpace(cols[0])) continue;
            if (!Enum.TryParse<EquipmentCategory>(cols[1], true, out var category)) continue;

            db.Equipment.Add(new Equipment
            {
                Name = cols[0],
                Category = category,
                IsFragile = cols.Length > 2 && bool.TryParse(cols[2], out var fragile) && fragile,
                ConditionNotes = cols.Length > 3 && !string.IsNullOrWhiteSpace(cols[3]) ? cols[3] : null
            });
        }

        foreach (var cols in ReadRows(membersPath))
        {
            if (cols.Length < 2 || string.IsNullOrWhiteSpace(cols[0])) continue;
            if (!Enum.TryParse<MemberRole>(cols[1], true, out var role)) continue;

            db.Members.Add(new Member { Name = cols[0], Role = role });
        }

        db.SaveChanges();
        return db.Equipment.Any() && db.Members.Any();
    }

    private static IEnumerable<string[]> ReadRows(string path) =>
        File.ReadLines(path)
            .Skip(1) // header row
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(line => line.Split(',').Select(c => c.Trim()).ToArray());

    private static void SeedDemo(AppDbContext db)
    {
        var mic1 = new Equipment { Name = "Shure SM7B #1", Category = EquipmentCategory.Microphone, IsFragile = true };
        var mic2 = new Equipment { Name = "Rode PodMic #2", Category = EquipmentCategory.Microphone, IsFragile = true };
        var mixer = new Equipment { Name = "Behringer Xenyx 1002", Category = EquipmentCategory.Mixer };
        var cans = new Equipment { Name = "Sony MDR-7506", Category = EquipmentCategory.Headphones };
        var xlr = new Equipment { Name = "XLR Cable (10m)", Category = EquipmentCategory.Cable };

        db.Equipment.AddRange(mic1, mic2, mixer, cans, xlr);

        var host = new Member { Name = "Aditi Rao", Role = MemberRole.ShowHost };
        var member = new Member { Name = "Farhan Ali", Role = MemberRole.Member };
        var coordinator = new Member { Name = "Karthikeya Koyya", Role = MemberRole.EditorInChief };

        db.Members.AddRange(host, member, coordinator);

        db.SaveChanges();
    }
}
