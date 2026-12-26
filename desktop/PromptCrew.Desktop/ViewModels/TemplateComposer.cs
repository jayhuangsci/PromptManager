using System.Collections.ObjectModel;
using HabitTracker.ViewModels;
using PromptCrew.Core;

namespace PromptCrew.Desktop.ViewModels;

public sealed class TemplateFieldEditor(PromptTemplateField definition, string value) : ViewModelBase
{
    private string _value = value;
    public PromptTemplateField Definition { get; } = definition;
    public string Label => Definition.Label + (Definition.Required ? " *" : " (optional)");
    public string Help => Definition.Help;
    public string Example => Definition.Example;
    public bool Multiline => Definition.Multiline;
    public string Value { get => _value; set => SetProperty(ref _value, value); }
}

public sealed class TemplateComposer : ViewModelBase
{
    private readonly TemplateBuilderDraft _draft;
    private readonly string _role, _context, _task;
    private readonly Action _persist;
    private PromptTemplateDefinition? _selected;
    private string _preview = "", _validation = "", _search = "", _category = "All categories";
    private bool _canApply, _replace;
    public TemplateComposer(TemplateBuilderDraft draft, string role, string context, string task, string existingInput, Action persist)
    {
        _draft = draft; _role = role; _context = context; _task = task; _persist = persist;
        HasExistingInput = !string.IsNullOrWhiteSpace(existingInput);
        _replace = !HasExistingInput;
        SelectedTemplate = PromptTemplates.All.FirstOrDefault(t => t.Id == draft.SelectedId) ?? PromptTemplates.All[0];
    }
    public ObservableCollection<TemplateFieldEditor> Fields { get; } = [];
    public IEnumerable<PromptTemplateDefinition> AvailableTemplates => PromptTemplates.All.Where(t =>
        (Category == "All categories" || t.Category == Category)
        && (Search.Length == 0 || (t.Name + " " + t.Description + " " + t.Category).Contains(Search, StringComparison.OrdinalIgnoreCase)));
    public string[] Categories => ["All categories", .. PromptTemplates.All.Select(t => t.Category).Distinct()];
    public string Search { get => _search; set { if (SetProperty(ref _search, value)) FilterChanged(); } }
    public string Category { get => _category; set { if (SetProperty(ref _category, value)) FilterChanged(); } }
    private void FilterChanged()
    {
        OnPropertyChanged(nameof(AvailableTemplates));
        if (_selected == null || !AvailableTemplates.Any(t => t.Id == _selected.Id)) SelectedTemplate = AvailableTemplates.FirstOrDefault();
    }
    public PromptTemplateDefinition? SelectedTemplate
    {
        get => _selected;
        set
        {
            if (!SetProperty(ref _selected, value)) return;
            foreach (var item in Fields) item.PropertyChanged -= FieldChanged;
            Fields.Clear();
            if (value != null)
            {
                _draft.SelectedId = value.Id;
                if (!_draft.Values.TryGetValue(value.Id, out var values)) _draft.Values[value.Id] = values = [];
                foreach (var item in value.Fields)
                {
                    if (!values.TryGetValue(item.Id, out var text)) values[item.Id] = text = Default(item);
                    var editor = new TemplateFieldEditor(item, text); editor.PropertyChanged += FieldChanged; Fields.Add(editor);
                }
                _persist();
            }
            OnPropertyChanged(nameof(Title)); OnPropertyChanged(nameof(Description)); UpdatePreview();
        }
    }
    private string Default(PromptTemplateField item) => item.Id switch
    {
        "role" => _role,
        "context" or "insight" => _context,
        "task" or "objective" or "statement" or "instruction" => _task,
        _ => item.DefaultValue
    };
    private void FieldChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TemplateFieldEditor.Value) || _selected == null || sender is not TemplateFieldEditor item) return;
        _draft.Values[_selected.Id][item.Definition.Id] = item.Value; UpdatePreview(); _persist();
    }
    public string Title => _selected?.Name ?? "No matching templates";
    public string Description => _selected?.Description ?? "Try another search or category.";
    public string Preview { get => _preview; private set => SetProperty(ref _preview, value); }
    public string Validation { get => _validation; private set => SetProperty(ref _validation, value); }
    public bool CanApply { get => _canApply; private set => SetProperty(ref _canApply, value); }
    public bool HasExistingInput { get; }
    public bool ReplaceExisting { get => _replace; set => SetProperty(ref _replace, value); }
    public void ResetFields()
    {
        if (_selected == null) return;
        var current = _selected; _draft.Values.Remove(current.Id); _selected = null; SelectedTemplate = current;
    }
    public string DestinationHint => HasExistingInput ? "Your draft already contains text. Append is selected to preserve it; choose Replace only if intended." : "The completed template will be inserted into your prompt draft. Saving the round is a separate step.";
    public PromptTemplateInput Input => new() { Id = _selected?.Id ?? "", Version = _selected?.Version ?? 1, Variables = Fields.ToDictionary(f => f.Definition.Id, f => f.Value) };
    private void UpdatePreview()
    {
        if (_selected == null) { Preview = ""; Validation = "Select a template."; CanApply = false; return; }
        var missing = Fields.Where(f => f.Definition.Required && string.IsNullOrWhiteSpace(f.Value)).Select(f => f.Definition.Label).ToArray();
        if (missing.Length > 0)
        {
            Preview = "Complete the required fields to generate the prompt.";
            Validation = "Required: " + string.Join(", ", missing); CanApply = false; return;
        }
        try
        {
            var rendered = PromptTemplates.Render(Input);
            Preview = rendered.RenderedPrompt; Validation = $"Ready · {Preview.Length:N0} characters · v{rendered.Version}"; CanApply = true;
        }
        catch (CrewException e) { Preview = ""; Validation = e.Message; CanApply = false; }
    }
}
