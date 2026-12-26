using System.Text;
using System.Text.RegularExpressions;

namespace PromptCrew.Core;

public sealed record PromptTemplateField(string Id, string Label, string Help, string Example,
    bool Required = true, bool Multiline = true, string DefaultValue = "", bool IsData = false);
public sealed record PromptTemplateDefinition(string Id, int Version, string Name, string Category,
    string Description, PromptTemplateField[] Fields);
public sealed record PromptTemplateInput
{
    public string Id { get; init; } = "";
    public int Version { get; init; } = 1;
    public Dictionary<string, string> Variables { get; init; } = [];
}
public sealed record PromptTemplateSnapshot(string Id, int Version, string Name, string Category,
    string Pattern, Dictionary<string, string> Variables, string RenderedPrompt);

public static class PromptTemplates
{
    private const string Guidance = "Follow the requested output format. State assumptions and missing information explicitly; do not invent facts. Give concise conclusions and verifiable checks.";
    // Keep published ID/version pairs when adding a new version; saved and pending prompts refer to them.
    public static IReadOnlyList<PromptTemplateDefinition> All { get; } = [
        new("rtf", 1, "RTF · Quick task", "Everyday",
            "Role, Task, Format. A lightweight starting point for a focused request.", [
                new("role", "Role", "The expertise and responsibility needed for this task.", "Senior C# engineer", Multiline: false),
                new("task", "Task", "One concrete action, including what success looks like.", "Review the combat damage calculation and identify edge cases."),
                new("format", "Output format", "Define the deliverable, length, and structure.", "A Markdown table of findings and three next steps.", DefaultValue: "A concise Markdown answer with actionable next steps.")]),
        new("icio", 1, "ICIO · Work with context", "Everyday",
            "Instruction, Context, Input, Output. Separate the action from the material to work on.", [
                new("instruction", "Instruction", "Specify the transformation or analysis to perform.", "Rewrite this technical document for a product page."),
                new("context", "Context", "Background, intended use, and constraints.", "The reader is evaluating the product without a technical background.", Required: false),
                new("input", "Input data", "Paste the source text or data. It is delimited as task material.", "Paste the document or data here.", IsData: true),
                new("output", "Output requirements", "Describe the audience, format, tone, and limits.", "Under 200 words, plain language, with a clear call to action.", DefaultValue: "Use clear Markdown. Separate supported facts from assumptions.")]),
        new("co-star", 1, "CO-STAR · Plan content", "Planning & content",
            "Context, Objective, Style, Tone, Audience, Response. Shape a deliverable for its reader.", [
                new("context", "Context", "What is happening, and why does this work matter?", "We are preparing a playtest for our combat prototype.", Required: false),
                new("objective", "Objective", "The specific outcome the response should support.", "Write a playtest invitation that explains the purpose and asks for feedback."),
                new("style", "Style", "Specify writing characteristics, rather than a vague quality label.", "Short sentences, concrete details, and a clear structure.", Required: false, DefaultValue: "Clear, specific, and concise."),
                new("tone", "Tone", "The emotional register appropriate for the situation.", "Warm, professional, and direct.", Required: false, Multiline: false, DefaultValue: "Professional and helpful."),
                new("audience", "Audience", "Who will read the result? What do they already know?", "Players familiar with action games but new to this project."),
                new("response", "Response format", "Define the number of variants and the structure of each.", "Three versions, each with a subject line and a short message.", DefaultValue: "A finished Markdown draft, followed by a short checklist.")]),
        new("crispe", 1, "CRISPE · Specialist brief", "Agent & engineering",
            "Capacity/Role, Insight, Statement, Personality, Experiment. Brief a reusable specialist.", [
                new("role", "Capacity and role", "Specify the relevant expertise and ownership.", "A C# architect responsible for performance and maintainability."),
                new("insight", "Insight and background", "Current state, evidence, limitations, and the problem to solve.", "The prototype must remain responsive while loading long task histories.", Required: false),
                new("statement", "Task statement", "The concrete work to perform, with acceptance criteria.", "Find the bottleneck, propose a focused change, and define a reproducible test."),
                new("personality", "Working style", "How should the specialist communicate its findings?", "Lead with findings, then provide evidence and practical fixes.", Required: false, DefaultValue: "Direct and precise. Lead with conclusions and identify uncertainties."),
                new("experiment", "Alternatives and checks", "Ask for useful alternatives and observable validation.", "Compare two approaches by complexity, impact, and test coverage.", DefaultValue: "Offer two approaches with trade-offs and concrete acceptance checks.")]),
        new("few-shot", 1, "Few-shot · Match examples", "Examples & consistency",
            "Show representative input/output pairs, then ask for the same pattern on new input.", [
                new("instruction", "Instruction", "The task the examples illustrate.", "Classify gameplay bug reports by severity."),
                new("examples", "Input/output examples", "Use a small set of representative examples with explicit inputs and outputs.", "Input: A crash on launch.\nOutput: Critical\n\nInput: A slightly misaligned icon.\nOutput: Minor", IsData: true),
                new("input", "New input", "The new material to process using the demonstrated pattern.", "Paste a new bug report here.", IsData: true),
                new("format", "Output format", "Define the exact labels, schema, or response structure.", "Return one severity label and a brief, checkable justification.", DefaultValue: "Follow the examples' format. Add no unsupported facts.")])
    ];

    public static PromptTemplateDefinition Get(string id, int version) => All.FirstOrDefault(t => t.Id == id && t.Version == version)
        ?? throw new CrewException(400, "template_not_found", "That prompt template version is unavailable. Refresh the template catalog.");

    public static PromptTemplateInput Normalize(PromptTemplateInput input)
    {
        var id = Rules.Text(input.Id, "Template ID", 40, true, true);
        if (input.Version < 1 || input.Variables == null || input.Variables.Count > 12)
            throw new CrewException(400, "invalid_template", "Provide a template version and at most 12 field values.");
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in input.Variables.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            Rules.Text(pair.Key, "Template field ID", 40, true);
            values.Add(pair.Key, Rules.Text(pair.Value, "Template field value", 50000));
        }
        if (values.Values.Sum(x => x.Length) > 95000)
            throw new CrewException(400, "invalid_template", "Template field values exceed 95,000 characters in total.");
        return input with { Id = id, Variables = values };
    }

    public static PromptTemplateSnapshot Render(PromptTemplateInput request)
    {
        var input = Normalize(request);
        var template = Get(input.Id, input.Version);
        if (input.Variables.Keys.Any(k => !template.Fields.Any(f => f.Id == k)))
            throw new CrewException(400, "invalid_template_field", "This template does not define one of the supplied fields.");
        foreach (var field in template.Fields)
            Rules.Text(input.Variables.GetValueOrDefault(field.Id), field.Label, 50000, field.Required);
        var pattern = string.Join("\n\n", template.Fields.Select(f => $"## {f.Label}\n{{{{{f.Id}}}}}")) + "\n\n" + Guidance;
        var sections = new List<string>();
        foreach (var field in template.Fields)
        {
            var value = input.Variables.GetValueOrDefault(field.Id, "");
            if (string.IsNullOrWhiteSpace(value)) continue;
            // Values are inserted once, never parsed as template placeholders or executable expressions.
            sections.Add($"## {field.Label}\n" + (field.IsData ? Delimit(value) : value));
        }
        var text = string.Join("\n\n", sections) + "\n\n" + Guidance;
        Rules.Text(text, "Rendered prompt", 100000, true);
        return new(template.Id, template.Version, template.Name, template.Category, pattern, input.Variables, text);
    }
    private static string Delimit(string value)
    {
        var longest = Regex.Matches(value, "`+").Select(x => x.Length).DefaultIfEmpty(0).Max();
        var fence = new string('`', Math.Max(3, longest + 1));
        return fence + "text\n" + value + "\n" + fence;
    }
}
