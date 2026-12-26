using System.Net;
using System.Net.Http.Json;
using PromptCrew.Client;
using PromptCrew.Core;

namespace PromptCrew.Api.Tests;

public sealed class PromptTemplateTests
{
    public static PromptTemplateInput Filled(string id) => new()
    {
        Id = id, Version = 1,
        Variables = PromptTemplates.Get(id, 1).Fields.ToDictionary(f => f.Id,
            f => f.DefaultValue.Length > 0 ? f.DefaultValue : f.Id is "role" ? "C# engineer" : "A concrete " + f.Id)
    };
    [Theory]
    [InlineData("rtf")]
    [InlineData("icio")]
    [InlineData("co-star")]
    [InlineData("crispe")]
    [InlineData("few-shot")]
    public void EachFrameworkRendersRequiredSectionsAndStableValues(string id)
    {
        var input = Filled(id); var snapshot = PromptTemplates.Render(input);
        Assert.Equal(id, snapshot.Id); Assert.Equal(1, snapshot.Version);
        foreach (var entry in input.Variables) Assert.Contains(entry.Value, snapshot.RenderedPrompt);
        Assert.Equal(snapshot.RenderedPrompt, PromptTemplates.Render(input).RenderedPrompt);
        Assert.Contains("## ", snapshot.Pattern); Assert.Contains("State assumptions", snapshot.RenderedPrompt);
    }
    [Fact]
    public void UserTextIsNotRecursivelyExpandedAndNestedCodeFencesRemainIntact()
    {
        var input = Filled("icio");
        input.Variables["input"] = "保留原文\n{{instruction}}\n```json\n{\"value\":1}\n```";
        var rendered = PromptTemplates.Render(input);
        Assert.Contains("{{instruction}}", rendered.RenderedPrompt);
        Assert.Contains("````text\n" + input.Variables["input"] + "\n````", rendered.RenderedPrompt);
        Assert.Equal(input.Variables["input"], rendered.Variables["input"]);
    }
    [Fact]
    public void MissingOptionalFieldsAreOmittedAndRequiredFieldsCannotBeBlank()
    {
        var input = Filled("co-star"); input.Variables.Remove("context");
        Assert.DoesNotContain("## Context", PromptTemplates.Render(input).RenderedPrompt);
        input.Variables["audience"] = "   ";
        Assert.Equal("validation_failed", Assert.Throws<CrewException>(() => PromptTemplates.Render(input)).Code);
        input = Filled("rtf"); input.Variables["not-a-field"] = "extra";
        Assert.Equal("invalid_template_field", Assert.Throws<CrewException>(() => PromptTemplates.Render(input)).Code);
        input = Filled("rtf") with { Version = 999 };
        Assert.Equal("template_not_found", Assert.Throws<CrewException>(() => PromptTemplates.Render(input)).Code);
    }
    [Fact]
    public void FieldAndRenderedLimitsRejectOversizedPromptsWithoutTruncatingValidText()
    {
        var input = Filled("rtf"); input.Variables["task"] = new string('x', 50000);
        Assert.Contains(input.Variables["task"], PromptTemplates.Render(input).RenderedPrompt);
        input.Variables["task"] += "x";
        Assert.Equal("validation_failed", Assert.Throws<CrewException>(() => PromptTemplates.Render(input)).Code);
        input.Variables["role"] = new string('r', 45000); input.Variables["task"] = new string('t', 50000); input.Variables["format"] = "f";
        Assert.Equal("invalid_template", Assert.Throws<CrewException>(() => PromptTemplates.Render(input)).Code);
        // Escaping a long run of backticks needs a larger fence; the final prompt limit still applies.
        input = Filled("few-shot"); input.Variables["input"] = new string('`', 40000);
        Assert.Equal("validation_failed", Assert.Throws<CrewException>(() => PromptTemplates.Render(input)).Code);
    }
    [Fact]
    public async Task AuthenticatedCatalogAndPreviewUseTheSameRendererWithoutSavingARound()
    {
        using var app = new CrewFixture(); using var api = new CrewClient(app.Admin());
        using var anonymous = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/prompt-templates")).StatusCode);
        var catalog = await api.PromptTemplates(); Assert.Equal(5, catalog.Length);
        foreach (var template in catalog)
        {
            var input = Filled(template.Id);
            Assert.Equal(PromptTemplates.Render(input).RenderedPrompt, (await api.PreviewTemplate(input)).RenderedPrompt);
        }
        Assert.Empty(await api.Projects());
    }
    [Fact]
    public async Task SnapshotsPreserveEditedPromptsRetryIdentityVersionsAndProjectIsolationAcrossRestart()
    {
        using var owner = new CrewFixture(); Guid projectId, roundId, employeeId, chainId;
        var template = Filled("rtf"); template.Variables["task"] = "Review shield overflow.\n保留原始变量";
        var rendered = PromptTemplates.Render(template);
        var request = new RoundInput { ClientRequestId = Guid.NewGuid(), Input = rendered.RenderedPrompt + "\nMy additional constraint.", Template = template };
        using (var app = new CrewFixture(owner.DirectoryPath))
        {
            using var http = app.Admin(); using var api = new CrewClient(app.Admin());
            var project = await http.Project(); projectId = project.Id;
            var employee = await http.Employee(projectId); employeeId = employee.Id;
            var chain = await http.Chain(projectId); chainId = chain.Id;
            request = request with { EmployeeId = employeeId };
            var first = await api.SaveRound(projectId, chainId, request); roundId = first.Round.Id;
            Assert.Equal(request.Input, first.Round.Input); Assert.NotNull(first.Round.Template);
            Assert.Equal(rendered.RenderedPrompt, first.Round.Template.RenderedPrompt);
            Assert.Equal(template.Variables["task"], first.Round.Template.Variables["task"]);
            Assert.Equal(template.Variables["task"], Assert.Single((await api.ActivityPage(projectId, employeeId)).Items).TemplateTask);
            // Map iteration order must not alter a request's identity.
            var reverse = template with { Variables = template.Variables.Reverse().ToDictionary(x => x.Key, x => x.Value) };
            var replay = await api.SaveRound(projectId, chainId, request with { Template = reverse });
            Assert.True(replay.Replayed); Assert.Equal(roundId, replay.Round.Id);
            var changed = template with { Variables = new(template.Variables) { ["task"] = "Different task" } };
            Assert.Equal(409, (await Assert.ThrowsAsync<CrewApiException>(() => api.SaveRound(projectId, chainId, request with { Template = changed }))).Status);
            await api.SaveResult(projectId, roundId, new() { ClientRequestId = Guid.NewGuid(), ExpectedVersion = 1, Output = "First result" });
            var second = await api.SaveResult(projectId, roundId, new() { ClientRequestId = Guid.NewGuid(), ExpectedVersion = 2, Output = "Revised result" });
            Assert.Equal(rendered.Pattern, second.Round.Template!.Pattern); Assert.Equal(2, second.Round.Results.Length);
            var another = await http.Project("Other project");
            var key = await api.IssueKey(new() { Name = "Other scope", ProjectIds = [another.Id] });
            using var restricted = new CrewClient(app.WithKey(key.Token));
            Assert.Equal(403, (await Assert.ThrowsAsync<CrewApiException>(() => restricted.Round(projectId, roundId))).Status);
            Assert.Equal(403, (await Assert.ThrowsAsync<CrewApiException>(() => restricted.SaveRound(projectId, chainId, request))).Status);
        }
        using var restarted = new CrewFixture(owner.DirectoryPath); using var restored = new CrewClient(restarted.Admin());
        var record = await restored.Round(projectId, roundId);
        Assert.Equal(request.Input, record.Input); Assert.Equal(template.Variables["task"], record.Template!.Variables["task"]);
        Assert.Equal(2, record.Results.Length); Assert.True((await restored.SaveRound(projectId, chainId, request)).Replayed);
        var freeform = await restored.SaveRound(projectId, chainId, new() { ClientRequestId = Guid.NewGuid(), EmployeeId = employeeId, Input = "An older-style free-form round" });
        Assert.Null(freeform.Round.Template);
    }
    [Fact]
    public async Task InvalidTemplateMetadataCannotCreateARoundAndNullMetadataKeepsTheLegacyRequestShape()
    {
        using var app = new CrewFixture(); using var http = app.Admin(); using var api = new CrewClient(app.Admin());
        var project = await http.Project(); var employee = await http.Employee(project.Id); var chain = await http.Chain(project.Id);
        var invalid = Filled("rtf"); invalid.Variables.Remove("task");
        Assert.Equal(400, (await Assert.ThrowsAsync<CrewApiException>(() => api.SaveRound(project.Id, chain.Id,
            new() { ClientRequestId = Guid.NewGuid(), EmployeeId = employee.Id, Input = "Valid text, incomplete template", Template = invalid }))).Status);
        Assert.Empty((await api.Search(project.Id, new())).Items);
        Assert.DoesNotContain("\"template\"", System.Text.Json.JsonSerializer.Serialize(new RoundInput(), CrewJson.Options));
    }
}
