namespace SisoEntityMapper.Core.Checks;

/// <summary>
/// The Check column of the SISO Entity List, for custom entries only. First match wins:
/// conflicts with an imported code, outside the custom Extra range, OK.
/// Invalid codes ("Field Out Of Range") cannot exist on an entry; they are rejected when the code is typed,
/// with the reason from <see cref="SisoEntityType.Parse"/>.
/// </summary>
public static class CustomEntryCheck
{
    public const string OkText = "OK";

    public static string Evaluate(SisoEntry entry, SisoEntityList sisoList, byte customExtraMin)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(sisoList);
        if (!entry.IsCustom)
        {
            return string.Empty;
        }

        if (sisoList.IsImported(entry.Code))
        {
            return "Conflicts With SISO";
        }

        return entry.Code.Extra < customExtraMin ? "Outside Custom Range" : OkText;
    }
}
