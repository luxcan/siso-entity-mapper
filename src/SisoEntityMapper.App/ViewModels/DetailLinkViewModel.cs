using System.Windows.Input;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>One item in the details pane: plain text, or a link when it has a command; <see cref="IsEmphasis"/> marks the type itself.</summary>
public sealed record DetailLinkViewModel(string Text, ICommand? Command = null, string ToolTip = "", bool IsEmphasis = false)
{
    public bool IsLink => Command is not null;

    /// <summary>The last of a comma-separated row of links (no comma after it).</summary>
    public bool IsLast { get; init; }
}
