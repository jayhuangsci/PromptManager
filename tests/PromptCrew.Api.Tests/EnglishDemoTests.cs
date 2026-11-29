using Microsoft.Extensions.DependencyInjection;
using PromptCrew.Api.Data;
using PromptCrew.Api.Services;
using PromptCrew.Client;
using PromptCrew.Core;

namespace PromptCrew.Api.Tests;

public sealed class EnglishDemoTests
{
    [Fact]
    public async Task EnglishDemoPreservesUnicodeUserRecordsWhenOpenedAgain()
    {
        using var app = new CrewFixture();
        async Task Seed()
        {
            using var scope = app.Services.CreateScope();
            await DemoSeeder.Seed(scope.ServiceProvider.GetRequiredService<CrewDbContext>(), scope.ServiceProvider.GetRequiredService<CrewService>());
        }
        await Seed();
        using var api = new CrewClient(app.Admin());
        var project = Assert.Single(await api.Projects());
        Assert.Equal("Starport · Game Demo", project.Name);
        var employees = await api.Employees(project.Id);
        Assert.Equal(4, employees.Length);
        var programmer = Assert.Single(employees, x => x.Skills.Contains("implementation"));
        Assert.Equal("Programmer", programmer.Name);
        var rounds = (await api.Search(project.Id, new())).Items;
        Assert.Equal(12, rounds.Length);
        foreach (var text in rounds.SelectMany(r => new[] { r.Input, r.LatestOutput, r.EmployeeSnapshot.BasePrompt }))
            Assert.DoesNotMatch(@"\p{IsCJKUnifiedIdeographs}", text);

        const string original = "  保留用户的原始提示词\nDo not translate my saved work.  ";
        var chain = Assert.Single(await api.Chains(project.Id));
        var saved = (await api.SaveRound(project.Id, chain.Id, new()
        { ClientRequestId = Guid.NewGuid(), EmployeeId = programmer.Id, Input = original })).Round;
        await Seed(); // Existing workspaces must never be rewritten to match the demo language.
        var reopened = await api.Round(project.Id, saved.Id);
        Assert.Equal(original, reopened.Input);
        Assert.Equal(saved.EmployeeSnapshot.BasePrompt, reopened.EmployeeSnapshot.BasePrompt);
        Assert.Equal(saved.Version, reopened.Version);
        Assert.Equal(13, (await api.Search(project.Id, new())).Total);
    }
}
