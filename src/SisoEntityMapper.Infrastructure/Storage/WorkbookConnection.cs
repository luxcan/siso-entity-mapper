using Microsoft.Data.Sqlite;

namespace SisoEntityMapper.Infrastructure.Storage;

/// <summary>
/// Opens workbook connections (SQLite3 Multiple Ciphers). A workbook may have a password (encrypted) or not (plain SQLite).
/// Protected workbooks use AEGIS-256 with an Argon2id key. Every cipher setting is written out rather than left to the
/// library defaults: a file only opens with the exact settings it was encrypted with, and the file does not record them.
/// The cipher settings and the key are applied before anything reads the file: a statement run before the key
/// (even SELECT quote(...)) reads the file unkeyed and the key then fails. The password is not put in the connection string,
/// so the connection does not keep it.
/// </summary>
internal static class WorkbookConnection
{
    private const int NotADatabase = 26;

    private static readonly string[] s_cipherSettings =
    [
        "PRAGMA cipher = 'aegis'",
        "PRAGMA algorithm = 'aegis-256'",
        "PRAGMA tcost = 2",
        "PRAGMA mcost = 19456",
        "PRAGMA pcost = 1",
    ];

    static WorkbookConnection() => SQLitePCL.Batteries_V2.Init();

    /// <param name="path">The workbook file.</param>
    /// <param name="password">The password, or null for a workbook without one.</param>
    /// <param name="mode">How to open the file.</param>
    /// <exception cref="WrongPasswordException">The password is wrong or missing, or the file is not a workbook.</exception>
    public static SqliteConnection Open(string path, string? password, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Pooling = false,
            ForeignKeys = true,
        }.ToString());
        try
        {
            connection.Open();
            foreach (string setting in s_cipherSettings)
            {
                SqliteCommands.Scalar(connection, setting);
            }

            if (password is not null)
            {
                ApplyKey(connection, "key", password);
            }

            SqliteCommands.Scalar(connection, "SELECT count(*) FROM sqlite_master");
            return connection;
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == NotADatabase)
        {
            connection.Dispose();
            throw new WrongPasswordException(ex);
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>Re-encrypts the open database with a new password, or decrypts it when <paramref name="password"/> is null.</summary>
    public static void Rekey(SqliteConnection connection, string? password) => ApplyKey(connection, "rekey", password ?? string.Empty);

    private static void ApplyKey(SqliteConnection connection, string pragma, string password)
    {
        // PRAGMA takes no parameters. The literal is quoted here (only ' needs doubling in SQLite);
        // NUL characters are rejected by PasswordPolicy before we get here.
        string literal = "'" + password.Replace("'", "''", StringComparison.Ordinal) + "'";
        SqliteCommands.Execute(connection, $"PRAGMA {pragma} = {literal}");
    }
}
