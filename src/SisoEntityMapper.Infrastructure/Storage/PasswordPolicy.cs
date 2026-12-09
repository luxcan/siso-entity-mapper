namespace SisoEntityMapper.Infrastructure.Storage;

/// <summary>Rules for workbook passwords. The password itself is never stored, logged or cached.</summary>
public static class PasswordPolicy
{
    public const int MinimumLength = 8;

    public static bool IsAcceptable(string? password) =>
        password is not null && password.Length >= MinimumLength && !password.Contains('\0', StringComparison.Ordinal);

    internal static void Require(string? password, string parameterName)
    {
        if (!IsAcceptable(password))
        {
            throw new ArgumentException($"A Password Needs At Least {MinimumLength} Characters.", parameterName);
        }
    }
}
