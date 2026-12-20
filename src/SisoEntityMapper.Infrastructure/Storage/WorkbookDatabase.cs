using Microsoft.Data.Sqlite;
using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Storage;

/// <summary>
/// Creates and opens workbook files. A workbook may have a password: then the file is encrypted
/// (SQLite3 Multiple Ciphers, AEGIS-256 with an Argon2id key) and the password keys the connection and is not kept.
/// Without one it is a plain SQLite file. One workbook = one file.
/// </summary>
public static class WorkbookDatabase
{
    public const string DefaultFileName = "SisoEntityMapper.db";

    private const int ReadOnly = 8;
    private const int IoError = 10;
    private const int CannotOpen = 14;

    /// <summary>The default workbook path: <see cref="DefaultFileName"/> in the app's own folder.</summary>
    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, DefaultFileName);

    /// <param name="path">Where to create the file; it must not exist.</param>
    /// <param name="password">The password that encrypts the file, or null for a workbook without a password.</param>
    /// <exception cref="ArgumentException">The password breaks <see cref="PasswordPolicy"/>.</exception>
    public static WorkbookCreateResult Create(string path, string? password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (password is not null)
        {
            PasswordPolicy.Require(password, nameof(password));
        }

        string fullPath = Path.GetFullPath(path);
        if (File.Exists(fullPath))
        {
            return new WorkbookCreateResult(WorkbookCreateStatus.FileExists, null, $"{fullPath} Already Exists.");
        }

        if (!Directory.Exists(Path.GetDirectoryName(fullPath)))
        {
            return NotWritable(fullPath, "This folder doesn't exist.");
        }

        SqliteConnection connection;
        try
        {
            connection = WorkbookConnection.Open(fullPath, password, SqliteOpenMode.ReadWriteCreate);
            WorkbookSchema.Migrate(connection, fromVersion: 0);
        }
        catch (Exception ex) when (IsNotWritable(ex))
        {
            DeleteWorkbookFiles(fullPath);
            return NotWritable(fullPath, ex.Message);
        }

        try
        {
            SqliteCommands.Scalar(connection, "PRAGMA journal_mode = WAL");
            SqliteWorkbookRepository.WriteNewFileSettings(connection, DateTime.UtcNow);
            return new WorkbookCreateResult(WorkbookCreateStatus.Created, new WorkbookSession(fullPath, connection, new Workbook(), password is not null), string.Empty);
        }
        catch
        {
            connection.Dispose();
            DeleteWorkbookFiles(fullPath);
            throw;
        }
    }

    /// <summary>
    /// Opens and fully loads a workbook. Nothing is loaded unless everything loads.
    /// Call with no password first: a protected workbook answers <see cref="WorkbookOpenStatus.PasswordRequired"/>.
    /// </summary>
    /// <param name="path">The workbook file.</param>
    /// <param name="password">The password, or null to open a workbook without one.</param>
    public static WorkbookOpenResult Open(string path, string? password = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            return new WorkbookOpenResult(WorkbookOpenStatus.NotFound, null, $"{fullPath} wasn't found. It may have been moved or deleted.");
        }

        SqliteConnection connection;
        try
        {
            connection = WorkbookConnection.Open(fullPath, password, SqliteOpenMode.ReadWrite);
        }
        catch (WrongPasswordException ex)
        {
            return password is null
                ? new WorkbookOpenResult(WorkbookOpenStatus.PasswordRequired, null, "This workbook is protected with a password.")
                : new WorkbookOpenResult(WorkbookOpenStatus.WrongPasswordOrInvalidFile, null, ex.Message);
        }

        try
        {
            int version = WorkbookSchema.ReadVersion(connection);
            if (version == 0)
            {
                connection.Dispose();
                return new WorkbookOpenResult(WorkbookOpenStatus.WrongPasswordOrInvalidFile, null, "This isn't a SISO Entity Mapper workbook.");
            }

            if (version > WorkbookSchema.CurrentVersion)
            {
                connection.Dispose();
                return new WorkbookOpenResult(
                    WorkbookOpenStatus.MadeByNewerVersion,
                    null,
                    "This workbook was made by a newer version of SISO Entity Mapper. Please update the app to open it.");
            }

            WorkbookSchema.Migrate(connection, version);
            SqliteCommands.Scalar(connection, "PRAGMA journal_mode = WAL");
            Workbook workbook = SqliteWorkbookRepository.Load(connection);
            return new WorkbookOpenResult(WorkbookOpenStatus.Opened, new WorkbookSession(fullPath, connection, workbook, password is not null), string.Empty);
        }
        catch (InvalidDataException ex)
        {
            connection.Dispose();
            return new WorkbookOpenResult(WorkbookOpenStatus.DamagedContent, null, ex.Message);
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>Deletes a workbook file with its WAL side files.</summary>
    internal static void DeleteWorkbookFiles(string path)
    {
        foreach (string file in new[] { path, path + "-wal", path + "-shm" })
        {
            File.Delete(file);
        }
    }

    private static WorkbookCreateResult NotWritable(string fullPath, string reason) =>
        new(WorkbookCreateStatus.FolderNotWritable, null, $"Couldn't create {fullPath}: {reason}");

    private static bool IsNotWritable(Exception ex) => ex switch
    {
        SqliteException sqlite => sqlite.SqliteErrorCode is ReadOnly or IoError or CannotOpen,
        UnauthorizedAccessException => true,
        IOException => true,
        _ => false,
    };
}
