# Codex text sync

Submit a text prompt in a bound local Codex project and keep a copy in PromptCrew. The bridge uses the documented [UserPromptSubmit hook](https://learn.chatgpt.com/docs/hooks#userpromptsubmit), not a transcript reader. It reads only the event's prompt, model, working directory, session ID, and turn ID.

## Install once for a project

1. Open the updated personal **PromptCrew.exe**. Keep it open while installing.
2. From the repository or extracted Windows package, run:

   ```powershell
   .\Install-CodexTextSync.cmd -Workspace "C:\Projects\MyGame"
   ```

3. In Codex, select **Review hooks** or open **Settings → Hooks**. Review and trust **Sync prompt to PromptCrew**. Codex requires trust for new or changed non-managed hooks; installing a file does not grant it automatically. Reopen the project or start a new conversation if it has not loaded the new hook.
4. Submit a short test prompt. In PromptCrew, select the new **Codex · MyGame** project and click **Refresh**. Open the **Codex** employee to see the input.

The installer works with Windows PowerShell 5.1. The portable package includes the runtime and tools; installing from source requires the .NET 10 SDK to publish the helper. A source workspace started with `Start-PromptCrew.cmd` also supplies the required connection file.

Use `-ProjectName "My game archive"` to name a new project, or `-ProjectId "<project-guid>"` to use an existing one. The installer creates a dedicated Codex archive employee. An existing employee with the same name must be renamed before using that option. `-DataDirectory "C:\path\to\workspace-data"` selects a non-default workspace; the default is `%LOCALAPPDATA%/PromptCrew/personal`.

The generated `.codex/hooks.json` is specific to this machine. Existing hooks are preserved, with a backup in the local sync directory when applicable. Git repositories receive a local `info/exclude` rule for this file. Reinstalling the same binding preserves its project, employee, and key. The installer does not add a startup service or bypass Codex's hook trust.

## What gets recorded

| Source | PromptCrew record |
| --- | --- |
| Bound workspace, including child directories | The configured project |
| Codex session | One task chain |
| Submitted text | One immutable round under the Codex employee |
| Further captured input in that conversation | The previous captured round as parent |
| Codex model and source IDs | Model metadata and record notes |

Original text, including Unicode, whitespace, line breaks, and code fences, is retained. Rounds use `source: Codex` and start as `PendingOutput`. The archive profile is metadata for organizing records; it is not a base prompt sent to Codex.

Identity includes the binding, session, turn, and exact text. Repeated identical callbacks produce one record. Different text during the same active turn produces another record; identical text in another turn also produces another record. Two identical submissions within the same turn cannot be distinguished from a repeated callback using these fields. Conflicting source metadata is reported while the original entry is preserved.

The bridge uses project-scoped credentials, separate from the administrator credential used for installation. Key contents are not stored in the binding or printed. The hook runs in the background; successful output is empty so it adds no model context. Transfer failures retain a local status and queued input without blocking the Codex prompt.

## Retry and inspect

Each binding lives under `%LOCALAPPDATA%/PromptCrew/codex-sync/<workspace-id>/`. `binding.json` contains paths and destination IDs, `project.key` holds the scoped credential, and `queue/` holds pending inputs, receipts, conversation progress, and `status.json`. Keep the pending files when troubleshooting.

The installer prints the tools path. Use it to inspect or retry:

```powershell
& "C:\path\printed\by\installer\PromptCrew.Tools.exe" codex-status --binding "C:\path\to\binding.json"
& "C:\path\printed\by\installer\PromptCrew.Tools.exe" codex-flush --binding "C:\path\to\binding.json"
```

The next prompt or reopening the matching PromptCrew workspace retries queued transfers. The launcher updates `connection.json`, allowing a changed local port to be picked up. Requests keep their IDs and frozen save payload after a network attempt. A reply lost after commit is confirmed through the existing idempotent API. Authentication and project errors retain pending inputs for correction and retry.

Disable **Sync prompt to PromptCrew** in Codex to stop future capture. Existing records and pending inputs remain available.

## Scope and verification

This release supports Windows local Codex text submissions. It does not import old chats, read transcripts, sync attachments or assistant output, reconstruct fork ancestry, or capture private reasoning. A forked session starts a new task chain. A separate worktree or directory is outside the current workspace binding and needs its own configuration. Parent links show captured input order. Inputs allow 100,000 characters; oversized text reports an error instead of being truncated. The desktop needs **Refresh** to load external writes.

Nine automated regressions cover original text, conversation separation, same-turn steering, replay, lost replies, concurrent capture/flush, scopes, destination isolation, safe hook installation, receipt recovery, and setup reinstallation. The [Windows verification script](../scripts/Test-PromptCrewCodexSync.ps1) invokes the generated PowerShell 5.1 wrapper and a real HTTP service. It records five inputs and checks Unicode, duplicates, parent links, filtering, offline recovery, changed ports, and invalid-key recovery. It replays documented payloads; it does not claim that an untrusted native Codex hook has run.
