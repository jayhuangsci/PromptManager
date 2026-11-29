using System.Collections.ObjectModel;
using HabitTracker.ViewModels;
using PromptCrew.Core;

namespace PromptCrew.Desktop.ViewModels;

public sealed record Choice<T>(T Value, string Label)
{
    public override string ToString() => Label;
}
public sealed class RoundNode(GraphNode node) : ViewModelBase
{
    private bool _selected;
    public bool IsSelected { get => _selected; set => SetProperty(ref _selected, value); }
    public GraphNode Node { get; } = node;
    public Guid Id => Node.Id;
    public string Label => $"#{Node.Number:00}  {Node.EmployeeName}";
    public string Detail => $"{Node.Role} · {Labels.State(Node.Status)}";
    public string Preview => Node.Preview.Replace("\r", " ").Replace("\n", " ");
    public bool IsExpanded { get; set; } = true;
    public ObservableCollection<RoundNode> Children { get; } = [];
}
public static class Labels
{
    public static string State(RoundState value) => value switch { RoundState.PendingOutput => "Pending output", RoundState.Completed => "Completed", _ => "Failed" };
    public static Choice<ProjectState>[] ProjectStates { get; } = [new(ProjectState.Active, "Active"), new(ProjectState.Paused, "Paused"), new(ProjectState.Archived, "Archived")];
    public static Choice<ChainState>[] ChainStates { get; } = [new(ChainState.Active, "Active"), new(ChainState.Completed, "Completed"), new(ChainState.Archived, "Archived")];
    public static Choice<RoundState>[] ResultStates { get; } = [new(RoundState.Completed, "Completed"), new(RoundState.Failed, "Failed")];
}
