namespace SisoEntityMapper.Infrastructure.Tables;

/// <summary>One exported value; <see cref="IsNumber"/> values go into Excel as numbers (CSV writes the text either way).</summary>
public sealed record ExportCell(string Text, bool IsNumber = false);
