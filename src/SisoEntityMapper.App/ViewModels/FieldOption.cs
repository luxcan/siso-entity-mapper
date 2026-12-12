namespace SisoEntityMapper.App.ViewModels;

/// <summary>
/// One choice in a code-field filter, e.g. Kind "1 Platform (20,720)". <see cref="Value"/> is the field's number
/// (<see cref="SisoCodeFilterViewModel.AnyValue"/> for "All"); <see cref="Name"/> is what typing a letter jumps to.
/// </summary>
public sealed record FieldOption(int Value, string Text, string Name);
