using CommunityToolkit.Mvvm.Input;
using SisoEntityMapper.Core.Checks;

namespace SisoEntityMapper.App.ViewModels;

/// <summary>One row of the Problems panel; Go switches to its sheet and selects its cell.</summary>
public sealed partial class ProblemItemViewModel
{
    private readonly MainViewModel _owner;

    internal ProblemItemViewModel(MainViewModel owner, Problem problem)
    {
        _owner = owner;
        Problem = problem;
    }

    public Problem Problem { get; }

    public bool IsError => Problem.Severity == ProblemSeverity.Error;

    [RelayCommand]
    private void Go() => _owner.GoToProblem(Problem);
}
