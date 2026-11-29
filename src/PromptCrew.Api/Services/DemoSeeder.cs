using Microsoft.EntityFrameworkCore;
using PromptCrew.Api.Data;
using PromptCrew.Core;

namespace PromptCrew.Api.Services;

public static class DemoSeeder
{
    public static async Task Seed(CrewDbContext db, CrewService service)
    {
        if (await db.Projects.AnyAsync()) return;
        await using var transaction = await db.Database.BeginTransactionAsync();
        var actor = AccessScope.Administrator;
        var ct = CancellationToken.None;
        var project = await service.SaveProject(null, new ProjectInput
        {
            Name = "Starport · Game Demo", Goal = "Build a combat prototype with four AI teammates and explore turn-based and real-time approaches.",
            Background = "A space-exploration game. A squad recovers energy from an abandoned starport while facing robotic guards. Battles last about three minutes.",
            Constraints = "Record and organize prompts in this phase, without paid model calls. Use C# for the prototype and placeholder art."
        }, actor, ct);
        var team = new List<EmployeeDto>();
        foreach (var template in RoleTemplates.All)
            team.Add(await service.SaveEmployee(project.Id, null, new EmployeeInput { Name = template.Name, Role = template.Role,
                Responsibilities = template.Responsibilities, BasePrompt = template.BasePrompt, Skills = template.Skills }, actor, ct));
        var chain = await service.SaveChain(project.Id, null, new ChainInput { Name = "Combat Prototype", Goal = "Design, implement, and balance a testable combat system.",
            AcceptanceCriteria = "Deterministic action order, tested damage edge cases, and separate turn-based and real-time branches." }, actor, ct);
        async Task<RoundDto> Round(int employee, Guid? parent, string input, string output, string[] tags, Guid[]? refs = null)
        {
            var saved = await service.SaveRound(project.Id, chain.Id, new RoundInput { ClientRequestId = Guid.NewGuid(),
                EmployeeId = team[employee].Id, ParentRoundId = parent, Input = input, Model = "Demo · manual example", Source = EntrySource.Manual,
                Tags = tags, ReferenceRoundIds = refs ?? [] }, actor, ct);
            return (await service.SaveResult(project.Id, saved.Round.Id, new ResultInput { ClientRequestId = Guid.NewGuid(),
                ExpectedVersion = saved.Round.Version, Output = output, Artifacts = ["demo://battle/" + saved.Round.Number] }, actor, ct)).Round;
        }
        var design = await Round(0, null, "Design the combat loop. Define shared rules for turn-based and real-time branches, including win and loss conditions.",
            "Core loop: choose a target → spend energy → resolve shield and health damage → enemy response.\nWin by defeating all guards; lose when squad health reaches zero.\nExplore two branches: turn-based planning and real-time timing.", ["combat", "rules"]);
        var code = await Round(1, design.Id, "Implement turn-based BattleState and ApplyAction. Absorb damage with shields before applying overflow to health.",
            "public record BattleState(int Health, int Shield, int Energy);\n\npublic static BattleState Hit(BattleState s, int damage)\n{\n    var incoming = Math.Max(0, damage);\n    var overflow = Math.Max(0, incoming - s.Shield);\n    return s with { Shield = Math.Max(0, s.Shield - incoming), Health = Math.Max(0, s.Health - overflow) };\n}\n\nHandoff to Balance Designer: evaluate action costs and average battle duration.", ["combat", "turn-based", "code"]);
        var balance = await Round(3, code.Id, "Review shield, health, and energy costs. Provide reproducible examples and hand corrections back to the programmer.",
            "Example: 100 health, 30 shield, and 25 damage per hit. After hit one: 5 shield, 100 health. After hit two: 0 shield, 80 health.\nA basic attack costs 2 energy; recover 3 per turn. Cap energy at 6 to prevent unlimited stockpiling.", ["combat", "balance"]);
        var fixedRound = await Round(1, balance.Id, "Add an energy cap and input validation. Document the damage and recovery boundaries covered by tests.",
            "Recover energy with Math.Clamp(energy + 3, 0, 6). Require energy >= 2 before attacking.\nTest zero and negative damage, shield overflow, lethal damage, insufficient energy, and recovery above the cap.", ["combat", "revision"]);
        await service.SaveResult(project.Id, fixedRound.Id, new ResultInput { ClientRequestId = Guid.NewGuid(), ExpectedVersion = fixedRound.Version,
            Output = fixedRound.LatestOutput + "\nUpdate: validate energy when loading a save as well. The original output remains in version history.", Note = "Add save-load boundary checks" }, actor, ct);
        var realTime = await Round(0, design.Id, "Explore real-time combat from the original design. Replace turns with cooldowns and wind-up; explain the trade-offs.",
            "Real-time branch: basic attack cooldown 1.2 s, wind-up 0.25 s; dodging costs 2 energy. Pause the simulation while the menu is open.\nMore immediate feedback requires clock-driven updates, input buffering, and animation synchronization. Keep this separate from turn-based code.", ["combat", "real-time", "branch"]);
        var art = await Round(2, realTime.Id, "Write asset prompts for shield impacts and attack wind-up, referencing the original gameplay design.",
            "Asset prompt: top-down science-fiction robot, clear silhouette, amber wind-up ring, cyan shield fragments, transparent background, no text.\nDeliver four wind-up frames and six impact frames, aligned to the same pivot.", ["art", "handoff"], [design.Id]);
        var rules = await Round(0, realTime.Id, "Refine real-time rules with combo windows and brief protection after taking damage.",
            "Allow combos within 0.4 s of the previous hit; grant 0.6 s of protection after taking damage. Deduct dodge energy before invulnerability; rejected input spends nothing.\nHandoff: keep cooldown, wind-up, and protection in separate state fields for testing.", ["gameplay", "rules-refinement"]);
        var implementation = await Round(1, rules.Id, "Implement combo windows and hit protection. Add tests at each timing boundary.",
            "Add ComboDeadline and InvulnerableUntil using one simulation clock. Test before, at, and after the deadline, plus repeated hits.\nHandoff: recalculate damage pacing using the 1.2 s attack cooldown.", ["code", "real-time"]);
        var tuning = await Round(3, implementation.Id, "Evaluate attack pacing, combo gains, and energy recovery in the real-time branch.",
            "A 25-damage attack every 1.2 s yields about 20.8 DPS. Limit a two-hit combo to a 15% bonus so stationary attacks do not dominate dodging.", ["balance", "review"], [balance.Id]);
        var artRevision = await Round(2, art.Id, "Unify shield effects and energy icons. Revise the asset prompts to match the visual guidelines.",
            "Use cyan for shields, light green for energy, and amber for warnings. Keep icon stroke widths and safe margins consistent.\nAvoid fine, high-frequency texture so each asset remains readable at 32 pixels.", ["art", "visual-guidelines"]);
        await Round(2, artRevision.Id, "Improve wind-up assets after thumbnail review. Keep the animation readable at small sizes.",
            "Use two clear arcs for the wind-up ring and fewer fragments while preserving the silhouette. Check 32, 64, and 128 pixels, then deliver frame-by-frame prompts with transparent backgrounds.", ["art", "asset-polish"]);
        await Round(3, tuning.Id, "Revise energy recovery after boundary tests and record the decision for the next playtest.",
            "Recover 1 energy every 2 s, capped at 6. Taking damage does not reset recovery. Stress-test repeated dodges, low-energy inputs, and pause/resume.\nDecision: preserve meaningful action choices and tune the interval using playtest data.", ["balance", "parameter-review"]);
        await transaction.CommitAsync();
    }
}
