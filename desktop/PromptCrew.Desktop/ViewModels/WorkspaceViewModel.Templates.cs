using HabitTracker.ViewModels;
using PromptCrew.Core;

namespace PromptCrew.Desktop.ViewModels;

public sealed partial class WorkspaceViewModel
{
    public event Action? PromptTemplatesRequested;
    public RelayCommand PromptTemplatesCommand { get; private set; } = null!;
    public RelayCommand UndoTemplateCommand { get; private set; } = null!;
    public RelayCommand ClearTemplateCommand { get; private set; } = null!;
    public bool CanUsePromptTemplates => !IsBusy && !HasPending && _project != null && _employee != null;
    public bool CanUndoTemplate => CanUsePromptTemplates && _draft.TemplateUndo != null && DraftInput == _draft.TemplateUndo.After;
    public bool HasDraftTemplate => _draft.PromptTemplate != null;
    public string DraftTemplateLabel => _draft.PromptTemplate is { } t ? $"Template: {PromptTemplates.All.FirstOrDefault(d => d.Id == t.Id && d.Version == t.Version)?.Name ?? t.Id} · v{t.Version}" : "Free-form prompt";
    public bool HasRecordTemplate => _round?.Template != null;
    public string RecordTemplateDetails => _round?.Template is not { } t ? "" :
        $"{t.Name} · v{t.Version}\n{(t.RenderedPrompt == _round.Input ? "Original generated prompt" : "Customized after insertion")}\n\n"
        + string.Join("\n\n", t.Variables.Select(v => $"{v.Key}\n{v.Value}"))
        + "\n\nTemplate pattern\n" + t.Pattern + "\n\nGenerated prompt\n" + t.RenderedPrompt;
    private void NotifyTemplates()
    {
        PromptTemplatesCommand ??= new(_ => PromptTemplatesRequested?.Invoke(), () => CanUsePromptTemplates);
        ClearTemplateCommand ??= new(_ => { _draft.PromptTemplate = null; _draft.TemplateUndo = null; NotifyDraft(); ScheduleSave(); }, () => CanUsePromptTemplates && HasDraftTemplate);
        UndoTemplateCommand ??= new(_ =>
        {
            if (!CanUndoTemplate || _draft.TemplateUndo is not { } undo) return;
            _draft.Input = undo.Before; _draft.PromptTemplate = undo.PreviousTemplate; _draft.TemplateUndo = null;
            NotifyDraft(); ScheduleSave(); Status = "Template insertion undone. The earlier draft has been restored.";
        }, () => CanUndoTemplate);
        foreach (var name in new[] { nameof(CanUsePromptTemplates), nameof(CanUndoTemplate), nameof(HasDraftTemplate), nameof(DraftTemplateLabel), nameof(HasRecordTemplate), nameof(RecordTemplateDetails) }) OnPropertyChanged(name);
        PromptTemplatesCommand.RaiseCanExecuteChanged(); UndoTemplateCommand.RaiseCanExecuteChanged(); ClearTemplateCommand.RaiseCanExecuteChanged();
    }
    public TemplateComposer CreateTemplateComposer()
    {
        if (!CanUsePromptTemplates) throw new InvalidOperationException("Finish the current operation or pending save before using templates.");
        var draft = _draft;
        return new(draft.TemplateBuilder, $"{_employee!.Name} · {_employee.Role}\n{_employee.Responsibilities}",
            string.Join("\n\n", new[] { _project!.Goal, _project.Background, _project.Constraints }.Where(s => s.Length > 0)),
            _chain?.Goal ?? "", DraftInput, () => { if (ReferenceEquals(draft, _draft)) ScheduleSave(); });
    }
    public void ApplyPromptTemplate(PromptTemplateInput input, bool replace)
    {
        if (!CanUsePromptTemplates) throw new InvalidOperationException("Finish the current operation or pending save before applying a template.");
        var rendered = PromptTemplates.Render(input);
        var before = DraftInput;
        var after = !replace && !string.IsNullOrWhiteSpace(before) ? before + "\n\n---\n\n" + rendered.RenderedPrompt : rendered.RenderedPrompt;
        Rules.Text(after, "Prompt", 100000, true);
        var previousTemplate = _draft.PromptTemplate; var previousUndo = _draft.TemplateUndo;
        _draft.TemplateUndo = new(before, after, previousTemplate);
        _draft.Input = after; _draft.PromptTemplate = PromptTemplates.Normalize(input);
        try { PersistRequired(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { _draft.Input = before; _draft.PromptTemplate = previousTemplate; _draft.TemplateUndo = previousUndo; NotifyDraft(); throw; }
        NotifyDraft();
        Status = "Template inserted into the draft. Review the prompt, then save the round.";
    }
}
