namespace SisoEntityMapper.App.ViewModels;

/// <summary>What one paste did, for the summary shown afterwards.</summary>
internal sealed class PasteOutcome
{
    public int Pasted { get; set; }

    public int RowsAdded { get; set; }

    public int ReadOnly { get; set; }

    public int Outside { get; set; }

    /// <summary>"Row 4 · Entity Type: why", one per rejected value or row.</summary>
    public List<string> Errors { get; } = [];

    public bool Changed => Pasted > 0 || RowsAdded > 0;
}
