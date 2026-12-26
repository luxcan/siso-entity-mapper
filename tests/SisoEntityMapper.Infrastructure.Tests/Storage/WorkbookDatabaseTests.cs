using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Microsoft.Data.Sqlite;
using SisoEntityMapper.Core;
using SisoEntityMapper.Core.Sheets;
using SisoEntityMapper.Core.Tests;
using SisoEntityMapper.Infrastructure.Import;
using SisoEntityMapper.Infrastructure.Storage;

namespace SisoEntityMapper.Infrastructure.Tests.Storage;

public sealed class WorkbookDatabaseTests : IDisposable
{
    private const string Password = "correct horse";
    private const string OtherPassword = "battery staple";

    private readonly TempFolder _folder = new();

    private string DbPath => _folder.File("Exercise.db");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void SampleWorkbook_RoundTripsExactly()
    {
        string expected = CreateSample();

        using WorkbookSession reopened = OpenOrFail(Password);

        Assert.Equal(expected, WorkbookDump.Of(reopened.Workbook));
    }

    [Fact]
    public void SisoFieldNames_AreSavedWithTheImport_AndReadBack()
    {
        using (WorkbookSession session = CreateOrFail(Password))
        {
            session.Workbook.SetSisoFieldNames(new SisoFieldNames(
                new Dictionary<int, string> { [1] = "Platform" },
                [new SisoDomainNames(new HashSet<int> { 1, 3 }, new Dictionary<int, string> { [2] = "Air" }, new HashSet<int> { 2 })],
                new Dictionary<int, string> { [225] = "United States of America (USA)" },
                deprecatedCountries: new HashSet<int> { 225 }));
            session.SaveSisoImport();
        }

        using WorkbookSession reopened = OpenOrFail(Password);
        SisoFieldNames names = reopened.Workbook.SisoFieldNames;
        Assert.Equal(("Platform", "Air", "Air", "United States of America (USA)"), (names.KindName(1), names.DomainName(1, 2), names.DomainName(3, 2), names.CountryName(225)));
        Assert.True(names.IsDomainDeprecated(3, 2));
        Assert.Equal([225], names.DeprecatedCountries);
    }

    [Fact]
    public void Workbook_WithoutStoredFieldNames_OpensWithNone()
    {
        CreateSample();
        using WorkbookSession reopened = OpenOrFail(Password);

        Assert.True(reopened.Workbook.SisoFieldNames.IsEmpty);
    }

    [Fact]
    public void Reopened_NewIdsComeAfterStoredIds()
    {
        CreateSample();
        using WorkbookSession reopened = OpenOrFail(Password);
        long maxStoredId = reopened.Workbook.Systems.SelectMany(s => s.Entities).Max(e => e.Id);

        SimulationSystem added = reopened.Workbook.AddSystem("System E");

        Assert.True(added.Id > maxStoredId);
    }

    [Fact]
    public void WrongPassword_ReturnsTypedResultAndLeavesTheFileUnchanged()
    {
        CreateSample();
        byte[] before = SHA256.HashData(File.ReadAllBytes(DbPath));

        WorkbookOpenResult result = WorkbookDatabase.Open(DbPath, OtherPassword);

        Assert.Equal(WorkbookOpenStatus.WrongPasswordOrInvalidFile, result.Status);
        Assert.Null(result.Session);
        Assert.Equal(before, SHA256.HashData(File.ReadAllBytes(DbPath)));
    }

    [Fact]
    public void FileOnDisk_IsEncrypted()
    {
        CreateSample();

        AssertEncryptedOnDisk();
    }

    [Fact]
    public void NotAWorkbook_IsReportedAsInvalid()
    {
        File.WriteAllText(DbPath, "just some text, not a database");

        Assert.Equal(WorkbookOpenStatus.WrongPasswordOrInvalidFile, WorkbookDatabase.Open(DbPath, Password).Status);
    }

    [Fact]
    public void MissingFile_IsNotFound()
    {
        Assert.Equal(WorkbookOpenStatus.NotFound, WorkbookDatabase.Open(DbPath, Password).Status);
    }

    [Fact]
    public void Create_RefusesAnExistingFile()
    {
        CreateSample();

        Assert.Equal(WorkbookCreateStatus.FileExists, WorkbookDatabase.Create(DbPath, Password).Status);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("eight\0chars")]
    public void Create_RejectsPasswordsThatBreakThePolicy(string password)
    {
        Assert.Throws<ArgumentException>(() => WorkbookDatabase.Create(DbPath, password));
        Assert.False(File.Exists(DbPath));
    }

    [Fact]
    public void Password_WithQuotes_Works()
    {
        const string quoted = "it's \"quoted\" ';--";
        using (WorkbookSession session = CreateOrFail(quoted))
        {
            session.Workbook.AddSystem("System A");
            session.SaveChanges();
        }

        using WorkbookSession reopened = OpenOrFail(quoted);

        Assert.Equal("System A", Assert.Single(reopened.Workbook.Systems).Name);
    }

    [Fact]
    public void TheSameEntityName_WithDifferentTypes_SavesAndReopens()
    {
        using (WorkbookSession session = CreateOrFail(Password))
        {
            SimulationSystem a = session.Workbook.AddSystem("System A");
            session.Workbook.AddEntity(a.Id, "R_Tank", "20:100:007:001:000:000:000");
            session.Workbook.AddEntity(a.Id, "r_tank", "20:100:007:002:000:000:000");
            session.SaveChanges();
        }

        using WorkbookSession reopened = OpenOrFail(Password);

        Assert.Equal(
            ["R_Tank 20:100:007:001:000:000:000", "r_tank 20:100:007:002:000:000:000"],
            Assert.Single(reopened.Workbook.Systems).Entities.Select(e => $"{e.Name} {e.EntityType}"));
    }

    [Fact]
    public void OpenAndClosedGroups_AreSavedWithTheWorkbook_PerSheet()
    {
        long keptId, removedId;
        using (WorkbookSession session = CreateOrFail(Password))
        {
            SimulationSystem kept = session.Workbook.AddSystem("CGF Red");
            SimulationSystem removed = session.Workbook.AddSystem("CGF Blue");
            (keptId, removedId) = (kept.Id, removed.Id);
            session.Workbook.SetGroupState(Workbook.GroupStateKey(SheetKind.System, kept.Id), ["Land · Domain 1:1"]);
            session.Workbook.SetGroupState(Workbook.GroupStateKey(SheetKind.System, removed.Id), ["Air · Domain 1:2"]);
            session.Workbook.SetGroupState("mapping", ["Tank · Category 1:1:*:1"]);
            session.SaveChanges();

            session.Workbook.SetGroupState("siso_list", ["Platform · Kind 1"]); // a click on a divider: saved on its own
            session.SaveGroupStates();
            session.Workbook.RemoveSystem(removed.Id);
            session.SaveChanges();
        }

        using WorkbookSession reopened = OpenOrFail(Password);

        Assert.Equal(
            [("mapping", "Tank · Category 1:1:*:1"), ("siso_list", "Platform · Kind 1"), ($"system:{keptId}", "Land · Domain 1:1")],
            reopened.Workbook.GroupStates.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => (s.Key, Assert.Single(s.Value))));
        Assert.False(reopened.Workbook.GroupStates.ContainsKey($"system:{removedId}")); // its sheet is gone
    }

    [Fact]
    public void VersionOneFile_IsUpgraded_KeepingEveryEntityAndCustomValue()
    {
        CreateSample();
        using (SqliteConnection raw = WorkbookConnection.Open(DbPath, Password, SqliteOpenMode.ReadWrite))
        {
            BackToSharedColumns(raw);

            // Back to version 1's entity table, whose rule was one name per system.
            SqliteCommands.Execute(raw, "PRAGMA foreign_keys = OFF");
            SqliteCommands.Execute(
                raw,
                """
                CREATE TABLE entity_v1 (
                  id INTEGER PRIMARY KEY,
                  system_id INTEGER NOT NULL REFERENCES system(id) ON DELETE CASCADE,
                  row_order INTEGER NOT NULL,
                  name TEXT NOT NULL,
                  entity_type TEXT NOT NULL DEFAULT '',
                  siso_text TEXT NOT NULL DEFAULT '',
                  is_fallback_target INTEGER NOT NULL DEFAULT 0,
                  UNIQUE (system_id, name COLLATE NOCASE)
                );
                INSERT INTO entity_v1 SELECT * FROM entity;
                DROP TABLE entity;
                ALTER TABLE entity_v1 RENAME TO entity;
                CREATE INDEX ix_entity_siso ON entity(siso_text);
                PRAGMA user_version = 1;
                """);
            Assert.True(Convert.ToInt64(SqliteCommands.Scalar(raw, "SELECT count(*) FROM entity_custom_value"), System.Globalization.CultureInfo.InvariantCulture) > 0);
        }

        using (WorkbookSession upgraded = OpenOrFail(Password))
        {
            AssertUpgradedSample(upgraded.Workbook);

            // The upgraded file takes a second entity of the same name with another type.
            SimulationSystem system = upgraded.Workbook.Systems[0];
            NativeEntity first = system.Entities[0];
            upgraded.Workbook.AddEntity(system.Id, first.Name, "99:99:99:99:99:99:99");
            upgraded.SaveChanges();
        }

        using WorkbookSession reopened = OpenOrFail(Password);
        SimulationSystem reread = reopened.Workbook.Systems[0];
        Assert.Equal(2, reread.Entities.Count(e => e.Name == reread.Entities[0].Name));
    }

    [Fact]
    public void VersionTwoFile_GivesEachSharedColumnToTheSystemsThatUseIt_KeepingEveryValue()
    {
        CreateSample();
        using (SqliteConnection raw = WorkbookConnection.Open(DbPath, Password, SqliteOpenMode.ReadWrite))
        {
            BackToSharedColumns(raw);
        }

        string upgradedDump;
        using (WorkbookSession upgraded = OpenOrFail(Password))
        {
            AssertUpgradedSample(upgraded.Workbook);
            upgraded.SaveChanges();
            upgradedDump = WorkbookDump.Of(upgraded.Workbook);
        }

        using WorkbookSession reopened = OpenOrFail(Password);
        Assert.Equal(upgradedDump, WorkbookDump.Of(reopened.Workbook));
    }

    [Fact]
    public void VersionThreeFile_TakesItsSisoVersionAsTheOneThatAddedAndDeprecatedItsTypes()
    {
        string expected = CreateSample();
        using (SqliteConnection raw = WorkbookConnection.Open(DbPath, Password, SqliteOpenMode.ReadWrite))
        {
            SqliteCommands.Execute(raw, "ALTER TABLE siso_entry DROP COLUMN added_with; ALTER TABLE siso_entry DROP COLUMN deprecated_with; PRAGMA user_version = 3;");
        }

        using WorkbookSession upgraded = OpenOrFail(Password);

        Assert.Equal(expected, WorkbookDump.Of(upgraded.Workbook));
        Assert.All(upgraded.Workbook.SisoList.Entries.Where(e => !e.IsCustom), e => Assert.Equal(upgraded.Workbook.SisoVersion, e.AddedWith));
        Assert.Contains(upgraded.Workbook.SisoList.Entries, e => e.IsDeprecated);
        Assert.All(upgraded.Workbook.SisoList.Entries, e => Assert.Equal(e.IsDeprecated ? upgraded.Workbook.SisoVersion : null, e.DeprecatedWith));
    }

    [Fact]
    public void SisoReimport_RemembersWhichVersionAddedEachType()
    {
        CreateSample();
        SisoEntityType added = SisoEntityType.Parse("9:9:9:9:0:0:0");
        string before;
        using (WorkbookSession session = OpenOrFail(Password))
        {
            before = session.Workbook.SisoVersion;
            session.Workbook.ReplaceImported(
                [new SisoEntry(SisoEntityType.Parse("1:2:222:1:3:0:0"), "Fighter, Type 1", SisoSource.Imported), new SisoEntry(added, "New", SisoSource.Imported)], "v38");
            session.SaveSisoImport();
        }

        using WorkbookSession reopened = OpenOrFail(Password);

        Assert.Equal(
            [before, "v38"],
            reopened.Workbook.SisoList.Entries.Where(e => !e.IsCustom).Select(e => e.AddedWith));
    }

    [Fact]
    public void ColumnOrder_IsRemembered_ForEachSystem()
    {
        CreateSample();
        SystemColumn[] order;
        using (WorkbookSession session = OpenOrFail(Password))
        {
            SimulationSystem b = session.Workbook.Systems.Single(s => s.Name == "System B");
            var remarks = new SystemColumn(SystemColumnKind.Custom, session.Workbook.AddCustomColumn(b.Id, "Remarks", null, CustomColumnType.Text).Id);
            order = [.. b.Columns.Where(c => c != remarks), remarks]; // behind Check
            session.Workbook.SetColumnOrder(b.Id, order);
            session.SaveChanges();
        }

        using WorkbookSession reopened = OpenOrFail(Password);

        Assert.Equal(order, reopened.Workbook.Systems.Single(s => s.Name == "System B").Columns);
        SimulationSystem a = reopened.Workbook.Systems.Single(s => s.Name == "System A");
        Assert.Equal(SystemColumnKind.Check, a.Columns[^1].Kind);
        Assert.DoesNotContain(a.CustomColumns, c => c.Name == "Remarks");
    }

    [Fact]
    public void DamagedColumnOrder_OnlyLosesTheOrder_NotTheWorkbook()
    {
        string expected = CreateSample();
        using (SqliteConnection raw = WorkbookConnection.Open(DbPath, Password, SqliteOpenMode.ReadWrite))
        {
            SqliteCommands.Execute(raw, "UPDATE system SET column_order = 'x,Custom:y,Custom:,99,,Custom:123456'");
        }

        using WorkbookSession reopened = OpenOrFail(Password);

        Assert.Equal(expected, WorkbookDump.Of(reopened.Workbook));
    }

    /// <summary>
    /// The sample file as version 2 had it: one RCS, IR and ABC shared by all systems, no column order, and a column nobody
    /// has filled in.
    /// </summary>
    private static void BackToSharedColumns(SqliteConnection raw)
    {
        SqliteCommands.Execute(raw, "PRAGMA foreign_keys = OFF");
        SqliteCommands.Execute(
            raw,
            """
            CREATE TABLE custom_column_v2 (
              id INTEGER PRIMARY KEY, name TEXT NOT NULL, unit TEXT NOT NULL DEFAULT '',
              type TEXT NOT NULL CHECK (type IN ('Text','Number')), sort_order INTEGER NOT NULL
            );
            INSERT INTO custom_column_v2 SELECT MIN(id), name, unit, type, sort_order FROM custom_column GROUP BY name;
            INSERT INTO custom_column_v2 (name, type, sort_order) VALUES ('Unused', 'Text', 3);
            UPDATE entity_custom_value SET column_id =
              (SELECT v2.id FROM custom_column_v2 v2 JOIN custom_column c ON c.name = v2.name WHERE c.id = entity_custom_value.column_id);
            DROP TABLE custom_column;
            ALTER TABLE custom_column_v2 RENAME TO custom_column;
            ALTER TABLE system DROP COLUMN column_order;
            ALTER TABLE siso_entry DROP COLUMN added_with;
            ALTER TABLE siso_entry DROP COLUMN deprecated_with;
            PRAGMA user_version = 2;
            """);
    }

    private static void AssertUpgradedSample(Workbook workbook)
    {
        Assert.Equal(
            ["System A: RCS (dBsm) Number, IR (W/sr) Number, Unused Text", "System B: RCS (dBsm) Number, IR (W/sr) Number, ABC Text", "System C: ", "System D: "],
            workbook.Systems.Select(s => $"{s.Name}: {string.Join(", ", s.CustomColumns.Select(c => $"{c.HeaderText} {c.Type}"))}"));
        Assert.Equal(new SampleWorkbook().Workbook.Systems.SelectMany(Entities), workbook.Systems.SelectMany(Entities));

        static IEnumerable<string> Entities(SimulationSystem s) => s.Entities.Select(e =>
            $"{s.Name} {e.Name} {e.EntityType} {e.SisoText} " + string.Join(", ", s.CustomColumns.Where(c => e.CustomValues.ContainsKey(c.Id)).Select(c => $"{c.Name}={e.CustomValues[c.Id]}")));
    }

    [Fact]
    public void NewerFileVersion_IsRefused()
    {
        CreateSample();
        using (SqliteConnection raw = WorkbookConnection.Open(DbPath, Password, SqliteOpenMode.ReadWrite))
        {
            using SqliteCommand command = raw.CreateCommand();
            command.CommandText = "PRAGMA user_version = 99";
            command.ExecuteNonQuery();
        }

        WorkbookOpenResult result = WorkbookDatabase.Open(DbPath, Password);

        Assert.Equal(WorkbookOpenStatus.MadeByNewerVersion, result.Status);
        Assert.Contains("newer version", result.Detail, StringComparison.Ordinal);
    }

    [Fact]
    public void DamagedContent_IsReportedWithoutAPartialLoad()
    {
        CreateSample();
        using (SqliteConnection raw = WorkbookConnection.Open(DbPath, Password, SqliteOpenMode.ReadWrite))
        {
            using SqliteCommand command = raw.CreateCommand();
            command.CommandText = "UPDATE siso_entry SET code = '1:*:2' WHERE rowid = (SELECT MIN(rowid) FROM siso_entry)";
            Assert.Equal(1, command.ExecuteNonQuery());
        }

        WorkbookOpenResult result = WorkbookDatabase.Open(DbPath, Password);

        Assert.Equal(WorkbookOpenStatus.DamagedContent, result.Status);
        Assert.Null(result.Session);
    }

    [Fact]
    public void DamagedFieldNames_OnlyLoseTheNames_NotTheWorkbook()
    {
        string expected = CreateSample();
        using (SqliteConnection raw = WorkbookConnection.Open(DbPath, Password, SqliteOpenMode.ReadWrite))
        {
            using SqliteCommand command = raw.CreateCommand();
            command.CommandText = "UPDATE setting SET value = '{\"Kinds\":{\"x\":\"y\"}' WHERE key = 'siso_field_names'";
            Assert.Equal(1, command.ExecuteNonQuery());
        }

        using WorkbookSession reopened = OpenOrFail(Password);

        Assert.True(reopened.Workbook.SisoFieldNames.IsEmpty);
        Assert.Equal(expected, WorkbookDump.Of(reopened.Workbook));
    }

    [Fact]
    public void ChangePassword_OldFailsNewWorks()
    {
        CreateSample();
        using (WorkbookSession session = OpenOrFail(Password))
        {
            Assert.True(session.ChangePassword(Password, OtherPassword));
            session.Workbook.AddSystem("Added After Rekey");
            session.SaveChanges();
        }

        Assert.Equal(WorkbookOpenStatus.WrongPasswordOrInvalidFile, WorkbookDatabase.Open(DbPath, Password).Status);
        using WorkbookSession reopened = OpenOrFail(OtherPassword);
        Assert.Contains(reopened.Workbook.Systems, s => s.Name == "Added After Rekey");
        Assert.Empty(Directory.GetFiles(_folder.Path, "*.bak"));
    }

    [Fact]
    public void ChangePassword_WithWrongCurrentPassword_ChangesNothing()
    {
        CreateSample();
        using (WorkbookSession session = OpenOrFail(Password))
        {
            Assert.False(session.ChangePassword("not the password", OtherPassword));
        }

        OpenOrFail(Password).Dispose();
    }

    [Fact]
    public void ChangePassword_FailureMidRekey_RestoresTheBackup()
    {
        string expected = CreateSample();
        using (WorkbookSession session = OpenOrFail(Password))
        {
            session.AfterRekey = () => throw new IOException("Simulated failure");

            WorkbookStorageException ex = Assert.Throws<WorkbookStorageException>(() => session.ChangePassword(Password, OtherPassword));

            Assert.Contains("old password still works", ex.Message, StringComparison.Ordinal);
            session.SaveChanges();
        }

        Assert.Equal(WorkbookOpenStatus.WrongPasswordOrInvalidFile, WorkbookDatabase.Open(DbPath, OtherPassword).Status);
        using WorkbookSession reopened = OpenOrFail(Password);
        Assert.Equal(expected, WorkbookDump.Of(reopened.Workbook));
        Assert.Empty(Directory.GetFiles(_folder.Path, "*.bak"));
    }

    [Fact]
    public void NoPassword_CreatesAPlainWorkbookThatOpensWithoutAPassword()
    {
        string expected = CreateSample(password: null);

        Assert.StartsWith("SQLite format 3", Encoding.Latin1.GetString(File.ReadAllBytes(DbPath), 0, 15), StringComparison.Ordinal);
        using WorkbookSession reopened = OpenOrFail(password: null);
        Assert.False(reopened.IsPasswordProtected);
        Assert.Equal(expected, WorkbookDump.Of(reopened.Workbook));
    }

    [Fact]
    public void ProtectedWorkbook_OpenedWithoutAPassword_AsksForIt()
    {
        CreateSample();

        WorkbookOpenResult result = WorkbookDatabase.Open(DbPath);

        Assert.Equal(WorkbookOpenStatus.PasswordRequired, result.Status);
        Assert.Null(result.Session);
    }

    [Fact]
    public void AddPassword_EncryptsAPlainWorkbook()
    {
        string expected = CreateSample(password: null);
        using (WorkbookSession session = OpenOrFail(password: null))
        {
            session.AddPassword(Password);
            Assert.True(session.IsPasswordProtected);
        }

        Assert.Equal(WorkbookOpenStatus.PasswordRequired, WorkbookDatabase.Open(DbPath).Status);
        AssertEncryptedOnDisk();
        using WorkbookSession reopened = OpenOrFail(Password);
        Assert.Equal(expected, WorkbookDump.Of(reopened.Workbook));
    }

    [Fact]
    public void RemovePassword_DecryptsAProtectedWorkbook()
    {
        string expected = CreateSample();
        using (WorkbookSession session = OpenOrFail(Password))
        {
            Assert.False(session.RemovePassword(OtherPassword));
            Assert.True(session.RemovePassword(Password));
            Assert.False(session.IsPasswordProtected);
        }

        using WorkbookSession reopened = OpenOrFail(password: null);
        Assert.Equal(expected, WorkbookDump.Of(reopened.Workbook));
    }

    [Fact]
    public void PasswordActions_MatchTheProtection()
    {
        CreateSample(password: null);
        using WorkbookSession session = OpenOrFail(password: null);

        Assert.Throws<InvalidOperationException>(() => session.ChangePassword(Password, OtherPassword));
        Assert.Throws<InvalidOperationException>(() => session.RemovePassword(Password));
        session.AddPassword(Password);
        Assert.Throws<InvalidOperationException>(() => session.AddPassword(OtherPassword));
    }

    [Fact]
    public void AddPassword_FailureMidRekey_LeavesThePlainWorkbook()
    {
        string expected = CreateSample(password: null);
        using (WorkbookSession session = OpenOrFail(password: null))
        {
            session.AfterRekey = () => throw new IOException("Simulated failure");

            Assert.Throws<WorkbookStorageException>(() => session.AddPassword(Password));
            Assert.False(session.IsPasswordProtected);
        }

        using WorkbookSession reopened = OpenOrFail(password: null);
        Assert.Equal(expected, WorkbookDump.Of(reopened.Workbook));
    }

    [Fact]
    public void ProtectedWorkbook_IsNotEncryptedWithTheLibraryDefaultCipher()
    {
        string expected = CreateSample();

        Assert.Throws<SqliteException>(() => ReadWithLibraryDefaultCipher(Password));
        using WorkbookSession reopened = OpenOrFail(Password);
        Assert.Equal(expected, WorkbookDump.Of(reopened.Workbook));
    }

    [Fact]
    public void SisoReimport_KeepsCustomEntriesAndTypedSisoText()
    {
        CreateSample();
        using (WorkbookSession session = OpenOrFail(Password))
        {
            session.Workbook.ReplaceImported([new SisoEntry(SisoEntityType.Parse("1:2:222:1:3:0:0"), "Fighter, Type 1", SisoSource.Imported)], "v38");
            session.SaveSisoImport();
        }

        using WorkbookSession reopened = OpenOrFail(Password);
        Workbook workbook = reopened.Workbook;
        Assert.Equal("v38", workbook.SisoVersion);
        Assert.Equal(1, workbook.SisoList.ImportedCount);
        Assert.Equal(3, workbook.SisoList.CustomCount);
        Assert.Equal("1:2:225:1:2:0:0", workbook.Systems.Single(s => s.Name == "System B").Entities.Single(e => e.Name == "Fighter_Gen4_C").SisoText);
    }

    [Fact]
    public void SisoReimport_FailureRollsBackCompletely()
    {
        string expected = CreateSample();
        using (WorkbookSession session = OpenOrFail(Password))
        {
            session.BeforeImportCommit = () => throw new InvalidOperationException("Simulated failure");
            session.Workbook.ReplaceImported([], "v38");

            Assert.Throws<InvalidOperationException>(session.SaveSisoImport);
        }

        using WorkbookSession reopened = OpenOrFail(Password);
        Assert.Equal(expected, WorkbookDump.Of(reopened.Workbook));
    }

    [Fact]
    public void BundledSisoList_SavesAndLoadsQuickly()
    {
        SisoImportResult import;
        using (FileStream xml = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Data", "SISO-REF-010.xml")))
        {
            import = SisoRef010XmlImporter.Import(xml, "SISO-REF-010.xml");
        }

        var watch = Stopwatch.StartNew();
        using (WorkbookSession session = CreateOrFail(Password))
        {
            session.Workbook.ReplaceImported(import.Entries, import.Version);
            session.SaveSisoImport();
        }

        using WorkbookSession reopened = OpenOrFail(Password);
        watch.Stop();

        Assert.Equal(import.Entries.Count, reopened.Workbook.SisoList.ImportedCount);
        Assert.Equal(import.Entries.Count(e => e.IsDeprecated), reopened.Workbook.SisoList.Entries.Count(e => e.IsDeprecated));
        Assert.InRange(watch.Elapsed.TotalSeconds, 0, 10);
    }

    [Fact]
    public void Create_InAMissingFolder_IsNotWritable()
    {
        WorkbookCreateResult result = WorkbookDatabase.Create(_folder.File(Path.Combine("missing", "x.db")), Password);

        Assert.Equal(WorkbookCreateStatus.FolderNotWritable, result.Status);
    }

    [Fact]
    public void Create_InAReadOnlyFolder_IsNotWritable()
    {
        // Folder permissions are tested with Windows ACLs.
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        string folder = _folder.File("readonly");
        var directory = Directory.CreateDirectory(folder);
        var deny = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.CreateFiles, AccessControlType.Deny);
        DirectorySecurity security = directory.GetAccessControl();
        security.AddAccessRule(deny);
        directory.SetAccessControl(security);
        try
        {
            WorkbookCreateResult result = WorkbookDatabase.Create(Path.Combine(folder, "x.db"), Password);

            Assert.Equal(WorkbookCreateStatus.FolderNotWritable, result.Status);
            Assert.Null(result.Session);
        }
        finally
        {
            security.RemoveAccessRule(deny);
            directory.SetAccessControl(security);
        }
    }

    /// <summary>Creates the workbook with the prototype sample data, saves it, closes it, and returns its dump.</summary>
    private string CreateSample(string? password = Password)
    {
        using WorkbookSession session = CreateOrFail(password);
        var sample = new SampleWorkbook(session.Workbook);
        sample.Workbook.ReplaceImported(
            sample.Workbook.SisoList.Entries.Where(e => !e.IsCustom).Select((e, i) => e with { IsDeprecated = i % 5 == 0 }),
            sample.Workbook.SisoVersion);
        session.SaveSisoImport();
        session.SaveChanges();
        return WorkbookDump.Of(session.Workbook);
    }

    private WorkbookSession CreateOrFail(string? password)
    {
        WorkbookCreateResult result = WorkbookDatabase.Create(DbPath, password);
        return result.Session ?? throw new InvalidOperationException(result.Detail);
    }

    private void AssertEncryptedOnDisk()
    {
        foreach (string file in Directory.GetFiles(_folder.Path))
        {
            string raw = Encoding.Latin1.GetString(File.ReadAllBytes(file));
            Assert.DoesNotContain("SQLite format 3", raw, StringComparison.Ordinal);
            Assert.DoesNotContain("Fighter_Gen4_A", raw, StringComparison.Ordinal);
        }
    }

    /// <summary>Reads <see cref="DbPath"/> with the library's default cipher (ChaCha20-Poly1305), not the workbook settings.</summary>
    private void ReadWithLibraryDefaultCipher(string password)
    {
        using var connection = new SqliteConnection($"Data Source={DbPath};Mode=ReadOnly;Pooling=False");
        connection.Open();
        SqliteCommands.Execute(connection, $"PRAGMA key = '{password}'");
        SqliteCommands.Scalar(connection, "SELECT count(*) FROM sqlite_master");
    }

    private WorkbookSession OpenOrFail(string? password)
    {
        WorkbookOpenResult result = WorkbookDatabase.Open(DbPath, password);
        return result.Session ?? throw new InvalidOperationException($"{result.Status}: {result.Detail}");
    }
}
