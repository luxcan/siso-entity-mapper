namespace SisoEntityMapper.Infrastructure.Storage;

/// <summary>The outcome of creating a workbook file. <see cref="Session"/> is set only when <see cref="Status"/> is Created.</summary>
/// <param name="Status">What happened.</param>
/// <param name="Session">The open workbook, when it succeeded.</param>
/// <param name="Detail">A user-facing reason when the file could not be created.</param>
public sealed record WorkbookCreateResult(WorkbookCreateStatus Status, WorkbookSession? Session, string Detail);
