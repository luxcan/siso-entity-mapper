namespace SisoEntityMapper.Infrastructure.Storage;

/// <summary>The outcome of opening a workbook file. <see cref="Session"/> is set only when <see cref="Status"/> is Opened.</summary>
/// <param name="Status">What happened.</param>
/// <param name="Session">The open workbook, when it succeeded.</param>
/// <param name="Detail">A user-facing reason when the file could not be opened.</param>
public sealed record WorkbookOpenResult(WorkbookOpenStatus Status, WorkbookSession? Session, string Detail);
