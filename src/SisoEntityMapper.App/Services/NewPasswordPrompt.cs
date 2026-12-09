namespace SisoEntityMapper.App.Services;

/// <summary>What the set-password dialog shows: New Workbook, Add Password or Change Password.</summary>
/// <param name="Title">Dialog title.</param>
/// <param name="FilePath">The workbook file.</param>
/// <param name="AskCurrentPassword">Change Password: also ask for the current one.</param>
/// <param name="OfferNoPassword">New Workbook: offer "No Password" as well as "Protect With A Password".</param>
/// <param name="ConfirmText">The primary button.</param>
public sealed record NewPasswordPrompt(
    string Title,
    string FilePath,
    bool AskCurrentPassword,
    bool OfferNoPassword,
    string ConfirmText);
