namespace SisoEntityMapper.App.Services;

/// <summary>What the single-password dialog shows: Enter Password (open) or Remove Password (red confirmation).</summary>
public sealed record PasswordPrompt(
    string Title,
    string FilePath,
    string Message,
    string ConfirmText,
    bool IsDanger,
    bool AllowOpenAnother);
