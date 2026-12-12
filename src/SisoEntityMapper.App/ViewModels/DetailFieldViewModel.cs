namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// One field of the code in the details pane, e.g. Category · 80 · Motorcycle. <see cref="IsNaming"/> marks the field that
/// names the type (its deepest set field); <see cref="IsUnset"/> a 0 below the category that just means "not specified".
/// </summary>
public sealed record DetailFieldViewModel(string Field, string Value, string Meaning, bool IsNaming, bool IsUnset);
