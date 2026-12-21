using Microsoft.Data.Sqlite;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Storage;

/// <summary>
/// An open workbook file and its loaded <see cref="Core.Workbook"/>. Keeps one connection open until disposed.
/// Call <see cref="SaveChanges"/> after each user action and <see cref="SaveSisoImport"/> after a SISO-REF-010 import.
/// </summary>
public sealed class WorkbookSession : IDisposable
{
    private SqliteConnection _connection;

    internal WorkbookSession(string path, SqliteConnection connection, Workbook workbook, bool isPasswordProtected)
    {
        Path = path;
        _connection = connection;
        Workbook = workbook;
        IsPasswordProtected = isPasswordProtected;
    }

    public string Path { get; }

    public Workbook Workbook { get; }

    /// <summary>True when the file is encrypted and needs its password to open.</summary>
    public bool IsPasswordProtected { get; private set; }

    /// <summary>Test seam: runs inside the import transaction, just before it commits.</summary>
    internal Action? BeforeImportCommit { get; set; }

    /// <summary>Test seam: runs right after the database is re-keyed, before the new password is verified.</summary>
    internal Action? AfterRekey { get; set; }

    /// <summary>Saves the user's content (everything except imported SISO entries) in one transaction.</summary>
    /// <exception cref="WorkbookStorageException">The write failed; the file keeps its previous content.</exception>
    public void SaveChanges() =>
        Guard("Your changes couldn't be saved", () => SqliteWorkbookRepository.SaveContent(_connection, Workbook));

    /// <summary>Saves only which groups each sheet has open or closed (<see cref="Workbook.GroupStates"/>).</summary>
    /// <exception cref="WorkbookStorageException">The write failed; the file keeps its previous group states.</exception>
    public void SaveGroupStates() =>
        Guard("The open and closed groups couldn't be saved", () => SqliteWorkbookRepository.SaveGroupStates(_connection, Workbook));

    /// <summary>Saves the imported SISO entries and version in one transaction, after <see cref="Workbook.ReplaceImported"/>.</summary>
    /// <exception cref="WorkbookStorageException">The write failed; the file keeps its previous SISO entries.</exception>
    public void SaveSisoImport() =>
        Guard("The import couldn't be saved", () => SqliteWorkbookRepository.SaveImported(_connection, Workbook, BeforeImportCommit));

    /// <summary>Changes the password of a protected workbook (see <see cref="Rekey"/> for the safety steps).</summary>
    /// <returns>False when <paramref name="currentPassword"/> is wrong (nothing changes).</returns>
    /// <exception cref="InvalidOperationException">The workbook has no password; use <see cref="AddPassword"/>.</exception>
    public bool ChangePassword(string currentPassword, string newPassword)
    {
        ArgumentNullException.ThrowIfNull(currentPassword);
        PasswordPolicy.Require(newPassword, nameof(newPassword));
        RequireProtected(true);
        return PasswordOpens(currentPassword) && Rekey(currentPassword, newPassword);
    }

    /// <summary>Encrypts a workbook that has no password.</summary>
    /// <exception cref="InvalidOperationException">The workbook already has a password; use <see cref="ChangePassword"/>.</exception>
    public void AddPassword(string newPassword)
    {
        PasswordPolicy.Require(newPassword, nameof(newPassword));
        RequireProtected(false);
        Rekey(currentPassword: null, newPassword);
    }

    /// <summary>Decrypts a protected workbook, so it opens without a password.</summary>
    /// <returns>False when <paramref name="currentPassword"/> is wrong (nothing changes).</returns>
    public bool RemovePassword(string currentPassword)
    {
        ArgumentNullException.ThrowIfNull(currentPassword);
        RequireProtected(true);
        return PasswordOpens(currentPassword) && Rekey(currentPassword, newPassword: null);
    }

    public void Dispose()
    {
        _connection.Dispose();
        SqliteConnection.ClearAllPools();
    }

    private bool PasswordOpens(string password)
    {
        try
        {
            using SqliteConnection probe = WorkbookConnection.Open(Path, password, SqliteOpenMode.ReadOnly);
            return true;
        }
        catch (WrongPasswordException)
        {
            return false;
        }
    }

    private void RequireProtected(bool expected)
    {
        if (IsPasswordProtected != expected)
        {
            throw new InvalidOperationException(expected ? "This workbook has no password." : "This workbook already has a password.");
        }
    }

    /// <summary>
    /// Re-encrypts (or decrypts, when <paramref name="newPassword"/> is null) the file. A copy is made first;
    /// if anything fails, the copy is restored and the old password (or none) keeps working.
    /// </summary>
    /// <exception cref="WorkbookStorageException">The change failed and the file was restored.</exception>
    private bool Rekey(string? currentPassword, string? newPassword)
    {
        string safetyCopy = Path + ".password-change.bak";
        CopyTo(safetyCopy, currentPassword);
        try
        {
            SqliteCommands.Scalar(_connection, "PRAGMA journal_mode = DELETE");
            WorkbookConnection.Rekey(_connection, newPassword);
            AfterRekey?.Invoke();
            Reconnect(newPassword);
        }
        catch (Exception ex)
        {
            RestoreFrom(safetyCopy, currentPassword);
            WorkbookDatabase.DeleteWorkbookFiles(safetyCopy);
            throw new WorkbookStorageException("The password couldn't be changed. The old password still works.", ex);
        }

        WorkbookDatabase.DeleteWorkbookFiles(safetyCopy);
        IsPasswordProtected = newPassword is not null;
        return true;
    }

    /// <summary>Copies the database with the SQLite backup API into a new file keyed like the workbook.</summary>
    private void CopyTo(string targetPath, string? password)
    {
        WorkbookDatabase.DeleteWorkbookFiles(targetPath);
        using SqliteConnection target = WorkbookConnection.Open(targetPath, password, SqliteOpenMode.ReadWriteCreate);
        _connection.BackupDatabase(target);
    }

    private void Reconnect(string? password)
    {
        _connection.Dispose();
        _connection = WorkbookConnection.Open(Path, password, SqliteOpenMode.ReadWrite);
        SqliteCommands.Scalar(_connection, "PRAGMA journal_mode = WAL");
    }

    private void RestoreFrom(string backupPath, string? password)
    {
        _connection.Dispose();
        SqliteConnection.ClearAllPools();
        WorkbookDatabase.DeleteWorkbookFiles(Path);
        File.Copy(backupPath, Path);
        Reconnect(password);
    }

    private static void Guard(string what, Action action)
    {
        try
        {
            action();
        }
        catch (SqliteException ex)
        {
            throw new WorkbookStorageException($"{what}: {ex.Message}", ex);
        }
    }
}
