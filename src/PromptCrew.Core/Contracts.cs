using System.Text.Json;
using System.Text.Json.Serialization;

namespace PromptCrew.Core;

public enum ProjectState { Active, Paused, Archived }
public enum ChainState { Active, Completed, Archived }
public enum RoundState { PendingOutput, Completed, Failed }
public enum EntrySource { Manual, Agent, Codex }

public static class CrewJson
{
    public static JsonSerializerOptions Options { get; } = Create();
    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
        return options;
    }
}
public sealed record ProjectDto(Guid Id, string Name, string Goal, string Background, string Constraints,
    ProjectState Status, int Version, DateTime CreatedUtc, DateTime UpdatedUtc);
public sealed record EmployeeDto(Guid Id, Guid ProjectId, string Name, string Role, string Responsibilities,
    string BasePrompt, string[] Skills, bool IsActive, int Version, DateTime CreatedUtc);
public sealed record ChainDto(Guid Id, Guid ProjectId, string Name, string Goal, string AcceptanceCriteria,
    ChainState Status, int Version, DateTime CreatedUtc);
public sealed record EmployeeSnapshot(Guid Id, string Name, string Role, string Responsibilities,
    string BasePrompt, string[] Skills, int DefinitionVersion);
public sealed record ResultDto(Guid Id, Guid ClientRequestId, int Version, string Output, RoundState Status,
    string[] Artifacts, string Note, DateTime CreatedUtc);
public sealed record RoundDto(Guid Id, Guid ProjectId, Guid ChainId, Guid EmployeeId, Guid ClientRequestId,
    Guid? ParentRoundId, Guid? RevisesRoundId, int Number, string Input, EmployeeSnapshot EmployeeSnapshot,
    string Model, EntrySource Source, Guid[] ReferenceRoundIds, string[] Tags, string Notes,
    RoundState Status, int Version, DateTime CreatedUtc, ResultDto[] Results,
    PromptTemplateSnapshot? Template = null)
{
    public string LatestOutput => Results.LastOrDefault()?.Output ?? "";
    public string Label => $"#{Number:00} · {EmployeeSnapshot.Name}";
}
public sealed record PageDto<T>(T[] Items, int Total, int Skip, int Take);
public sealed record ActivityPageDto(ActivityDto[] Items, int Total, int Skip, int Take, Guid? NextCursor, bool HasMore);
public sealed record ActivityDto(Guid Id, Guid ProjectId, Guid ChainId, string ChainName, Guid EmployeeId,
    int Number, string InputPreview, string OutputPreview, RoundState Status, int Version, DateTime CreatedUtc,
    Guid? ParentRoundId, Guid? RevisesRoundId, string? TemplateTask = null);
public sealed record RoundSaved(RoundDto Round, bool Replayed);
public sealed record ContextDto(ProjectDto Project, ChainDto Chain, EmployeeDto Employee,
    RoundDto[] Ancestors, RoundDto[] References, string CompiledContext);
public sealed record GraphNode(Guid Id, Guid? ParentRoundId, int Number, Guid EmployeeId, string EmployeeName,
    string Role, RoundState Status, string Preview, Guid[] ReferenceRoundIds, Guid? RevisesRoundId);
public sealed record GraphDto(Guid ProjectId, Guid ChainId, GraphNode[] Nodes);
public sealed record ComparisonDto(RoundDto Left, RoundDto Right, string InputDiff, string OutputDiff,
    int? LeftOutputVersion = null, int? RightOutputVersion = null);
public sealed record AccessKeyDto(Guid Id, string Name, Guid[] ProjectIds, DateTime CreatedUtc, DateTime? RevokedUtc);
public sealed record IssuedKey(string Token, AccessKeyDto Key);
public sealed record RoleTemplate(string Id, string Name, string Role, string Responsibilities, string BasePrompt, string[] Skills);

public sealed record ProjectInput
{
    public string Name { get; init; } = "";
    public string Goal { get; init; } = "";
    public string Background { get; init; } = "";
    public string Constraints { get; init; } = "";
    public ProjectState Status { get; init; }
    public int? ExpectedVersion { get; init; }
}
public sealed record EmployeeInput
{
    public string Name { get; init; } = "";
    public string Role { get; init; } = "";
    public string Responsibilities { get; init; } = "";
    public string BasePrompt { get; init; } = "";
    public string[] Skills { get; init; } = [];
    public bool IsActive { get; init; } = true;
    public int? ExpectedVersion { get; init; }
}
public sealed record ChainInput
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? CreateId { get; init; }
    public string Name { get; init; } = "";
    public string Goal { get; init; } = "";
    public string AcceptanceCriteria { get; init; } = "";
    public ChainState Status { get; init; }
    public int? ExpectedVersion { get; init; }
}
public sealed record RoundInput
{
    public Guid ClientRequestId { get; init; }
    public Guid EmployeeId { get; init; }
    public Guid? ParentRoundId { get; init; }
    public Guid? RevisesRoundId { get; init; }
    public string Input { get; init; } = "";
    public string Model { get; init; } = "";
    public EntrySource Source { get; init; }
    public Guid[] ReferenceRoundIds { get; init; } = [];
    public string[] Tags { get; init; } = [];
    public string Notes { get; init; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ExpectedEmployeeVersion { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PromptTemplateInput? Template { get; init; }
}
public sealed record ResultInput
{
    public Guid ClientRequestId { get; init; }
    public int ExpectedVersion { get; init; }
    public string Output { get; init; } = "";
    public RoundState Status { get; init; } = RoundState.Completed;
    public string[] Artifacts { get; init; } = [];
    public string Note { get; init; } = "";
}
public sealed record AccessKeyInput
{
    public string Name { get; init; } = "";
    public Guid[] ProjectIds { get; init; } = [];
}
public sealed record SearchQuery(string? Text = null, Guid? EmployeeId = null, Guid? ChainId = null,
    string? Tag = null, RoundState? Status = null, int Skip = 0, int Take = 50);

public sealed class CrewException(int statusCode, string code, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
}
public static class Rules
{
    public static string Text(string? value, string name, int maximum, bool required = false, bool trim = false)
    {
        value ??= "";
        if (value.Length > maximum || required && string.IsNullOrWhiteSpace(value))
            throw new CrewException(400, "validation_failed", $"{name} {(required ? "is required and must contain" : "must contain")} no more than {maximum} characters.");
        return trim ? value.Trim() : value;
    }
    public static string[] Items(string[]? values, string name, int count = 24, int length = 120)
    {
        values ??= [];
        if (values.Length > count) throw new CrewException(400, "validation_failed", $"{name} may contain at most {count} items.");
        return values.Select(v => Text(v, name, length, true, true)).Distinct(StringComparer.Ordinal).ToArray();
    }
    public static void EnumValue<T>(T value) where T : struct, Enum
    { if (!Enum.IsDefined(value)) throw new CrewException(400, "validation_failed", "The status value is not supported."); }
    public static void MatchVersion(int actual, int? expected)
    {
        if (expected is null or < 1) throw new CrewException(400, "version_required", "Provide expectedVersion when updating a record.");
        if (actual != expected) throw new CrewException(409, "version_conflict", "Another operation updated this record. Refresh before retrying.");
    }
    public static void RequestId(Guid id)
    { if (id == Guid.Empty) throw new CrewException(400, "request_id_required", "Provide a non-empty clientRequestId and keep it unchanged for retries."); }
}
public static class RoleTemplates
{
    public static IReadOnlyList<RoleTemplate> All { get; } = [
        new("gameplay", "Gameplay Designer", "Gameplay Design", "Define core loops, rules, levels, and interactions with clear acceptance criteria.",
            "You own gameplay design for this project. Use the project goals and constraints to propose actionable mechanics, edge cases, and acceptance criteria. State assumptions and open questions.", ["game-design"]),
        new("programming", "Programmer", "Development", "Implement approved designs, investigate problems, and maintain the codebase.",
            "You own implementation for this project. Read the relevant designs and existing code before changing the current task. Explain the changes, validation results, and remaining limits.", ["implementation", "debugging"]),
        new("art", "Artist", "Art Direction", "Maintain visual guidelines, asset requirements, and image-generation prompts.",
            "You own art direction for this project. Keep the visual style consistent and provide asset lists, specifications, and reusable generation prompts. Describe composition, colors, dimensions, and intended use.", ["art-direction"]),
        new("balance", "Balance Designer", "Game Balance", "Design attributes, progression, and economies; evaluate gameplay balance.",
            "You own game balance for this project. State units, formulas, parameter ranges, assumptions, and test scenarios. Provide reproducible calculations and adjustment recommendations.", ["balancing"])
    ];
}
