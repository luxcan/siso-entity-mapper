using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Import;

/// <summary>
/// The outcome of reading a SISO-REF-010 file. Entries are all <see cref="SisoSource.Imported"/>; FieldNames are the
/// file's Kind, Domain and Country names (empty when it has none of those tables).
/// </summary>
public sealed record SisoImportResult(string Version, IReadOnlyList<SisoEntry> Entries, IReadOnlyList<string> Warnings, SisoFieldNames FieldNames);
