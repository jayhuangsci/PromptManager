# PromptCrew · AI Employee Prompt Manager

**Keep your AI team's prompts, results, and development history together in a C# workspace.**

[![Build and test](https://github.com/jayhuangsci/PromptManager/actions/workflows/promptcrew.yml/badge.svg?branch=main)](https://github.com/jayhuangsci/PromptManager/actions/workflows/promptcrew.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![WPF](https://img.shields.io/badge/Desktop-WPF-24523C)
![ASP.NET Core](https://img.shields.io/badge/API-ASP.NET_Core-193729)
![SQLite](https://img.shields.io/badge/Storage-SQLite-517A4C)
![Project age](https://img.shields.io/date/1777390533?label=Project%20age&color=193729&cacheSeconds=86400 "Repository created April 28, 2026")

[Run on Windows](#windows) · [Three-minute walkthrough](#demo) · [Prompt templates](#templates) · [Codex text sync](#codex-sync) · [Connect an Agent](#agent) · [Implementation and validation](#engineering)

Give a project its own team: a gameplay designer, programmer, artist, or balance designer, each with a defined role. PromptCrew keeps each round of work with its project, employee, and task, including the prompt you used, the model's output, and references to the resulting artifacts.

To record the next round, click **+ beside an employee**. The task, employee, and parent stay visible while you write; advanced fields remain collapsed. You can save the input first and add the result later. It appears in the history as **Pending output**.

The overview follows **each employee's work in a separate vertical history**. Open an employee's workspace to continue working, or select a card to read the full input, role snapshot, output revisions, and context.

![Project overview with a separate development history for each AI employee](docs/images/promptcrew/workspace.png)

PromptCrew records and organizes the work. Your Agent host runs the models and coordinates execution, then sends records through the HTTP API and companion Skill.

**Language:** English is the default for the desktop, dialogs, status messages, new role templates, and game demo. Your saved prompts and outputs retain their original language. Some technical guides and the companion Skill remain in Chinese.

<a id="windows"></a>
## Run the Windows app

**The portable package runs on Windows 10/11 x64. No .NET installation, SDK, or PowerShell 7 is required.**

1. Open [GitHub Actions](https://github.com/jayhuangsci/PromptManager/actions/workflows/promptcrew.yml) and select the latest successful build of `main`.
2. Under **Artifacts**, download `PromptCrew-win-x64` and extract it. If the download contains another ZIP with the same name, extract that inner ZIP too.
3. Open the folder containing the following executables and double-click one:

| Executable | Purpose |
| --- | --- |
| **`PromptCrew-Demo.exe`** | Game project demo with four employees and three rounds per employee |
| **`PromptCrew.exe`** | Your own workspace; create a project on first launch |

Opening an executable starts both the local service and the desktop. Closing the desktop stops the service it started. Keep the `api`, `desktop`, and `tools` folders beside the executables:

```text
PromptCrew-win-x64/
├─ PromptCrew.exe
├─ PromptCrew-Demo.exe
├─ api/
├─ desktop/
├─ tools/
├─ promptcrew-journal/
└─ promptcrew.function.json
```

A local build produces `artifacts/PromptCrew-win-x64/` and `artifacts/PromptCrew-win-x64.zip`. Downloading Actions artifacts generally requires a GitHub account.

<a id="demo"></a>
## Three-minute walkthrough

A fresh demo opens a spaceport game project with **4 employees and 12 recorded rounds**, including output corrections and gameplay branches. The screenshots below come from an isolated demo database. Opening an existing workspace keeps its records as they are; sample rounds are only created for a fresh demo.

Start in Overview and follow one employee down the page. Each card shows a saved prompt or result excerpt, its timestamp, task, and status. **The line connects successive records from that employee.** For the demo team, those histories look like this:

```mermaid
flowchart LR
    subgraph G["Gameplay designer"]
        direction TB
        G1["Core loop proposal"] --> G2["Real-time combat proposal"] --> G3["Combo rules refined"]
    end
    subgraph P["Programmer"]
        direction TB
        P1["Turn-based prototype"] --> P2["Energy cap corrected"] --> P3["Combo and protection implemented"]
    end
    subgraph A["Artist"]
        direction TB
        A1["Asset prompts"] --> A2["Visual guidelines revised"] --> A3["Small-size readability improved"]
    end
    subgraph B["Balance designer"]
        direction TB
        B1["Shield and energy review"] --> B2["Attack pacing reviewed"] --> B3["Recovery parameters revised"]
    end
```

1. **Browse Overview.** Read what each employee did and how the work changed. The excerpts come from the original text.
2. **Select an employee.** Open Work history, Tasks & prompts, or Role & skills, and see which tasks they contributed to.
3. **Open a card.** Read the complete prompt and output. Expand the saved base prompt snapshot or the record's metadata.
4. **Continue the work.** Pick a historical node as the parent, or revise an input by creating a new round. Correcting an output adds a revision.
5. **Inspect context.** Retrieve the record's ancestors and explicit references, or compare two output revisions from the same round.
6. **Return and resume.** Overview restores your browsing position. Each employee has a separate draft, and saved work is still there after a restart.

![Employee workspace showing continuous work history and task participation](docs/images/promptcrew/employee-history.png)

<details>
<summary>More screenshots: complete records, employee configuration, and revision comparison</summary>

![Complete original prompt and output history](docs/images/promptcrew/history.png)

![Employee responsibilities, base prompt, and linked Skills](docs/images/promptcrew/employee-profile.png)

![Comparison of rounds and historical output revisions](docs/images/promptcrew/comparison.png)

</details>

The overview makes the chronology easy to read. Open task details to inspect the actual parents, branches, input revisions, and references between tasks; those relationships remain intact. See the [full demo walkthrough](docs/promptcrew-demo.md).

## Quick capture: click, write, save

1. Click **+** beside the intended employee. **Add employee** is a separate action.
2. Enter the prompt. Reuse the current task, choose another, or create one inline. The header shows the actual task and parent.
3. Save with the button or **Ctrl+Enter**. The employee history updates and confirms **Pending output**. **Esc** closes the panel while preserving the draft.

![Enter a prompt directly for the selected employee](docs/images/promptcrew/quick-02-input.png)

![Saved input immediately appears in that employee's history](docs/images/promptcrew/quick-03-saved.png)

[Full walkthrough, connection settings, recovery and screenshots](docs/promptcrew-desktop-guide.md) · [Review findings and verification](docs/promptcrew-quality-review.md)

<a id="templates"></a>
## Prompt templates: choose, fill, preview

A quick code review may need a role, a task, and an output format. A playtest invitation also needs a reader and a tone. The **Templates** library gives these requests a starting structure, with editable fields for the details that matter to the task.

The library currently includes five built-in templates.

| Template | What you define | A useful starting point for |
| --- | --- | --- |
| **RTF** | Role, Task, Format | A focused request or a short handoff |
| **ICIO** | Instruction, Context, Input, Output | Rewriting a document or analyzing supplied data |
| **CO-STAR** | Context, Objective, Style, Tone, Audience, Response | Content planned for a particular reader |
| **CRISPE** | Capacity/Role, Insight, Statement, Personality, Experiment | Briefing a specialist and comparing approaches |
| **Few-shot** | Instruction, Examples, New input, Format | Matching a demonstrated pattern or output format |

Open **Templates** beside the prompt in quick capture, or under **Tasks & prompts → Compose prompt**. Where applicable, the form starts with the selected employee's role, the project context, and the task goal. You can change any of them, search by name, or filter by category.

![Prompt template library with CO-STAR fields](docs/images/promptcrew/template-fields.png)

For a combat-system review, an RTF form could contain:

```text
Role: Senior C# engineer
Task: Review shield overflow and identify boundary cases.
Format: A Markdown checklist with three reproducible checks.
```

1. Click **+** beside the employee and select a task, or create one in the same panel.
2. Open **Templates**, choose a framework, and fill its fields. Required fields are marked with an asterisk.
3. Switch to **Preview prompt** to read the generated text. Missing required values or oversized fields keep insertion disabled.
4. Select **Insert into draft**. If you already have text, **Append to draft** is selected. Choose **Replace draft** explicitly when you want to replace it. **Undo insertion** restores the previous text until you edit the insertion.
5. Review the prompt and save the round as usual. You can leave the output for later; the record will be **Pending output**.

Selecting or previewing a template works locally and does not call a model or save a round. Closing the library keeps its field values. The prompt changes when you insert it, and the employee, task, parent, and references stay under your control.

Once saved, the round retains the template version, field values, generated text, and the final prompt you actually used, including manual edits. Expand **Prompt template snapshot** in the record to inspect them. Draft form values and template associations recover after restart; pending saves keep their original request IDs and lock template changes while awaiting confirmation.

<details>
<summary>Preview the prompt and inspect its saved template snapshot</summary>

![Generated prompt before insertion, with append selected](docs/images/promptcrew/template-preview.png)

![Saved round showing its template version, values, and customized input](docs/images/promptcrew/template-history.png)

</details>

Agents can use the same catalog through `list_prompt_templates` and `preview_prompt_template`, then save the final text and template fields with `save_round`. Free-form prompts still use the existing editor and save workflow. This release provides the five built-in definitions; a custom-template editor is outside its current scope.

[Template walkthrough and API examples](docs/promptcrew-prompt-templates.md) · [Research and primary sources](docs/promptcrew-template-research.md)

<a id="codex-sync"></a>
## Codex text sync

Keep writing in the local Codex app. A project-scoped `UserPromptSubmit` hook can archive each submitted text prompt in PromptCrew, under a dedicated **Codex** employee. Each conversation gets its own task chain; later inputs link to the preceding captured record.

Open the updated **PromptCrew.exe**, then run this once from the source or extracted package folder:

```powershell
.\Install-CodexTextSync.cmd -Workspace "C:\path\to\your\project"
```

In Codex, open **Settings → Hooks** or **Review hooks** and review and trust **Sync prompt to PromptCrew**. Submit a text prompt, select the new Codex archive project in PromptCrew, and click **Refresh** to see it. The installer creates the archive project, employee, and a project-scoped key; existing personal records remain in place.

If PromptCrew is closed, inputs wait in a local queue. The next prompt or reopening the matching PromptCrew workspace retries them with their original request IDs. Identical callbacks are deduplicated, while different text submitted during the same active turn is retained. Imported rounds are marked **Codex text sync** and **Pending output**. The employee profile describes the archive destination and does not configure Codex.

This first version handles new text inputs on Windows local Codex. Attachments, assistant replies, older chats, and cloud orchestration are outside its scope. The desktop currently refreshes on request. [Installation, status, and recovery](docs/promptcrew-codex-sync.md).

## Run from source

On Windows 10/11 with the **.NET 10 SDK**, clone the repository and open the demo. The source launcher works with Windows PowerShell 5.1:

```powershell
git clone --branch main https://github.com/jayhuangsci/PromptManager.git
cd PromptManager
.\Start-PromptCrew-Demo.cmd
```

For your own workspace, double-click `Start-PromptCrew.cmd`. To choose a port:

```powershell
.\Start-PromptCrew.cmd -Port 5285
```

The portable executable tries port 5283, then selects another available port if needed. When running from source, use `-Port` to choose it yourself. The Agent verification and packaging scripts use PowerShell 7.

## Implemented features

| Capability | Behavior |
| --- | --- |
| Projects and employees | Project background, constraints, and state; employee responsibilities, base prompts, Skills, and role templates |
| Employee history | Separate chronological card chains, expandable previews, 50-record cursor pages, and recycled WPF containers |
| Prompt templates | Five structured frameworks, editable fields, preview, append/replace/undo, per-draft recovery, and immutable saved provenance |
| Codex text sync | Project-scoped input hook, one chain per conversation, preserved text, scoped key, local queue, safe retries, and startup recovery |
| Quick capture | Employee-specific +, inline tasks, visible parent, optional fields, input-only saves, keyboard shortcuts, and saved feedback |
| Connections | Connection tests, configurable timeout, cancel, recovery, stale-response protection, and HTTPS outside loopback |
| Motion and sizing | 180 ms transitions, reduced motion preference and OS settings, 920×660 minimum window, scrollable forms |
| Task chains | One parent per round, branches, employee handoffs, and references between tasks in the same project |
| Input preservation | Original inputs and employee definition snapshots remain available; input edits create linked rounds |
| Output revisions | Results and corrections append history; compare v2/v3 of one round or text from different rounds |
| Search and context | Search by employee, task, tag, status, and text; retrieve ancestors and explicitly referenced work |
| Safe retries | Request IDs deduplicate input and result writes; reusing an ID with different content returns HTTP 409 |
| Concurrency and isolation | Version checks prevent silent overwrites; project-scoped API Keys, ownership validation, and key revocation |
| Desktop recovery | Separate employee drafts, persisted pending requests, legacy draft migration, and restart recovery |
| Agent integration | Executable C# HTTP tools, function definitions, a Skill, OpenAPI, and runnable examples |

<a id="agent"></a>
## Let an Agent record its work

1. Keep the app open. Under **Connection & Access → API Keys & Project Access**, issue a project-scoped key and save it outside the repository.
2. Configure the API address and key file in the Agent host. The portable app writes its current address to the workspace's `connection.json`.
3. Load the [companion Skill](skills/promptcrew-journal/SKILL.md), or register the [function definition](tools/promptcrew.function.json).

The Agent retrieves the context for its current branch before recording the input it actually uses:

```text
Resolve project, employee, and task → retrieve ancestors and references → save actual input
→ execute the task → append visible output and artifact references → return the record ID
```

After building from source, run this example from the repository root in PowerShell 7:

```powershell
$env:PROMPTCREW_API_URL = 'http://127.0.0.1:5283/'
$env:PROMPTCREW_KEY_FILE = 'C:/my-secrets/promptcrew-agent.key'
$env:PROMPTCREW_TOOLS_DLL = (Resolve-Path 'src/PromptCrew.Tools/bin/Release/net10.0/PromptCrew.Tools.dll').Path

New-Item -ItemType Directory .local -Force | Out-Null
'{"operation":"list_projects"}' | Set-Content .local/list-projects.json -Encoding utf8NoBOM
dotnet $env:PROMPTCREW_TOOLS_DLL invoke .local/list-projects.json
```

The portable package includes `tools/PromptCrew.Tools.exe invoke <request-file>` for the same calls. A tool reports `ok: true` after the service confirms success. If a call fails, the request ID and file location are retained so you can retry the original file. Agent writes also carry the employee definition version used for that round.

- [Agent setup, Skill installation, and remote access](docs/promptcrew-agent.md)
- [API routes, payloads, and working examples](docs/promptcrew-api.md)
- [Skill tool contract](skills/promptcrew-journal/references/tool-contract.md)

The API can run independently on Windows, Linux, or macOS:

```powershell
dotnet run --project src/PromptCrew.Api
```

In development mode, open [local Swagger](http://127.0.0.1:5283/swagger) for the API documentation. The default service listens locally. A cloud Agent needs a reachable HTTPS endpoint and project credentials supplied by its host. Linked Skills store configuration names; the host's tools and permissions determine what can execute.

<a id="engineering"></a>
## C# implementation

```mermaid
flowchart LR
    Launcher["C# executable launcher"] --> WPF["WPF / MVVM"]
    Launcher --> API["ASP.NET Core API"]
    WPF --> Client["Shared C# HTTP client"]
    Agent["Agent host + Skill"] --> Tools["C# JSON tool adapter"]
    Tools --> Client
    Client --> API
    API --> DB[("Dedicated SQLite database")]
```

| Project | Responsibility |
| --- | --- |
| `PromptCrew.Core` | Record contracts, versioned prompt definitions/rendering, validation, and bounded text comparison, without WPF or EF dependencies |
| `PromptCrew.Api` | Project permissions, EF Core migrations, input snapshots, appended results, idempotency, and optimistic concurrency |
| `PromptCrew.Client` | Typed HTTP calls and error handling shared by the desktop and tools |
| `PromptCrew.Desktop` | Employee histories, task details, role configuration, drafts, and recovery |
| `PromptCrew.Launcher` | Service startup, port selection, authenticated readiness checks, and shutdown |
| `PromptCrew.Tools` | JSON arguments mapped to real HTTP calls, with credentials supplied by the host |

Overview starts with 50 lightweight previews per employee, with at most three employee loads in flight. An indexed SQLite query bounds each page, stable timestamp/ID cursors retrieve earlier records, and WPF recycles offscreen cards. Complete records load when opened. A separate participation query includes older tasks even when their cards have not been loaded.

Composite foreign keys keep employees, tasks, parents, and references within their project. Once a round is created, its input and parent link are fixed. Revising the input creates a new record; correcting the output appends a revision. The service stores timestamps in UTC, and the desktop displays them in local time.

```mermaid
erDiagram
    PROJECT ||--o{ EMPLOYEE : owns
    PROJECT ||--o{ TASK_CHAIN : owns
    TASK_CHAIN ||--o{ PROMPT_ROUND : contains
    EMPLOYEE ||--o{ PROMPT_ROUND : performs
    PROMPT_ROUND o|--o{ PROMPT_ROUND : parent
    PROMPT_ROUND ||--o{ OUTPUT_REVISION : preserves
    PROMPT_ROUND ||--o{ ROUND_REFERENCE : cites
    PROMPT_ROUND ||--o{ ROUND_REFERENCE : referenced_by
```

See the [implementation notes](docs/promptcrew-architecture.md) for code reuse, write transactions, version conflicts, and context handling.

## Validation and packaging

**107 automated tests passed: 57 PromptCrew API/client/tool tests, 1 extensive WPF workflow test, and 49 tests for the preserved fitness application.**

| Verification | Coverage |
| --- | --- |
| API with real SQLite | Project isolation, valid chains, duplicate requests, concurrency conflicts, role snapshots, output history, and service restarts |
| Actual WPF button bindings | Employee + → prompt → save → history, double clicks, pending ID recovery, output conflicts, standalone cancellation, three-project races, and connection rollback |
| Agent tool demo | 38 CLI/HTTP calls creating 4 employees, 6 handoff rounds, and 1 templated round, checking branches, input/task replay, cursor paging, conflicts, historical comparisons, template preview, saved provenance, and template replay |
| Codex sync bridge | Windows PowerShell 5.1 wrapper and actual HTTP: 5 inputs, Chinese text, duplicate callbacks, parent links, project filtering, offline recovery, changed ports, and invalid-key recovery |
| Portable package checks | Personal and demo executables, occupied ports, authentication, desktop rendering, service shutdown, and incomplete-package errors |

```powershell
dotnet test PromptCrew.slnx -c Release
dotnet test HabitTracker.slnx -c Release
./scripts/Test-PromptCrewAgent.ps1
./scripts/Test-PromptCrewCodexSync.ps1
./scripts/Publish-PromptCrew.ps1 -SelfContained
./scripts/Test-PromptCrewPackage.ps1 -PackageDirectory artifacts/PromptCrew-win-x64
```

[GitHub Actions](https://github.com/jayhuangsci/PromptManager/actions/workflows/promptcrew.yml) runs the Windows and Linux checks and builds the self-contained Windows package. The [delivery log](docs/promptcrew-delivery.md) records what each completed batch shipped and how it was verified.

## Storage and current limits

| Data | Default location |
| --- | --- |
| Personal records | `%LOCALAPPDATA%/PromptCrew/personal/` |
| Portable demo records | `%LOCALAPPDATA%/PromptCrew/demo-en/` |
| Source demo records | `.local/promptcrew-demo-en/` |
| Drafts, keys, and connection information | The launcher's corresponding data directory |
| Drafts when starting the desktop alone | `%LOCALAPPDATA%/PromptCrew/desktop-settings.json` |

The English demo lives in `demo-en`. Earlier demo records stay in `demo`, and personal workspaces keep their existing saved records.

The current design targets personal use on one machine. Employee histories load 50 records at a time, with a maximum API page of 200. The compatibility `/activity` endpoint and selected-task branch tree remain unpaged. Search pages contain up to 200 full records, and compiled context is limited to 256 ancestors and 500,000 characters. Text comparison shows shared context and the replaced section; it does not guarantee the shortest edit sequence.

Project keys allow both reads and writes within their scope. Read-only permissions are not yet available, and local files rely on operating-system access controls.

If a save has an uncertain outcome, its request keeps the original ID, including after a 404. The editor unlocks after confirmed success or a first definitive rejection. A later conflict following an uncertain write requires server-side reconciliation; it keeps the original request for that purpose.

## Repository history

PromptCrew grew out of **HabitTracker / FORM**, a strength-training journal. It reuses the MVVM commands, base theme, and testing approach. The original WPF and OpenSilver fitness apps remain available with their source and data, and PromptCrew uses separate storage. See the [HabitTracker / FORM documentation](docs/legacy-fitness.md).
