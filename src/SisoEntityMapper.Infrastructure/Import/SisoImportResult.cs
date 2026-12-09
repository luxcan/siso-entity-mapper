using SisoEntityMapper.Core;

namespace SisoEntityMapper.Infrastructure.Import;

/// <summary>The outcome of reading a SISO-REF-010 file. Entries are all <see cref="SisoSource.Imported"/>.</summary>
public sealed record SisoImportResult(string Version, IReadOnlyList<SisoEntry> Entries, IReadOnlyList<string> Warnings);
