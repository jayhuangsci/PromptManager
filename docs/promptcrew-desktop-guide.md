# Desktop quick capture and connection guide

English is the default application language. Existing user-written content keeps its original language. Start `PromptCrew-Demo.exe` for the isolated game demo or `PromptCrew.exe` for personal work. Keep all companion folders beside the executable.

## Record a prompt in three steps

1. Click **+** beside the employee in the left sidebar. Its tooltip is **Record a prompt for this employee**. **Add employee** creates an employee separately.
2. Type the actual prompt. The header identifies the employee, task, and actual parent. An existing task is reused; the task selector switches to another draft. **New task** opens an inline task-name field. **Start at root** starts a new root within the selected task.
3. Click **Save prompt**, or press **Ctrl+Enter**. A confirmation appears and the new card enters that employee's history as **Pending output**. Open the card later to append output and inspect prior versions.

![Employee + opens its composer](images/promptcrew/quick-01-open.png)

![Type the prompt and inline task name](images/promptcrew/quick-02-input.png)

![Save updates the employee history](images/promptcrew/quick-03-saved.png)

These are captures of an actual WPF window using an isolated SQLite database and HTTP service. The workflow test invokes the displayed buttons' real commands, double-clicks Save, and checks that exactly one task and one round exist. It then tests failed saves and reopening the persisted draft.

For an explicit historical branch, open its card and select **Continue from here**. That record is the parent. The overview's connecting lines describe each employee's chronological history; they never determine a task parent or introduce cross-task parent links.

Model, tags, references, and notes live under **Advanced**. Closing with **Close** or **Esc** keeps the local draft. Staff and task changes have isolated drafts. Original input and employee snapshots are preserved; editing an old input creates another round, and output corrections append versions.

## Start with a template

Click **Templates** beside the prompt in quick capture or the full compose tab. Select RTF, ICIO, CO-STAR, CRISPE, or Few-shot, fill the marked fields, and open **Preview prompt**. Inserting defaults to Append when text already exists. Replace is explicit; Undo insertion restores the previous prompt until it is edited. Save the round normally, then inspect **Prompt template snapshot** in its details. [Full template guide and screenshots](promptcrew-prompt-templates.md).

## Read longer histories

Each employee column has its own vertical scroll. The project overview scrolls horizontally when the team exceeds the window width. **Expand preview** reveals bounded previews; click the card for full text and versions.

The first page contains the latest 50 records, displayed from older to newer. **Load earlier rounds** uses a timestamp/ID cursor, so new records from another client do not move the continuation. Refresh retrieves newly added records. Task participation includes older work outside the loaded pages.

The minimum window is 920×660. The composer keeps its header/footer available and scrolls its form; narrow task details scroll horizontally. Under **Connection & Access → Reduce motion**, disable the 180 ms reveals. This preference persists, and the app also respects the operating system's animation setting.

## Connect a service

Open **Connection & Access → Connection settings**:

- **API base URL**: use a loopback address such as `http://127.0.0.1:5283/` locally, or an HTTPS API root remotely. The client rejects embedded credentials, query strings, fragments, and remote plain HTTP.
- **API key file**: choose the file supplied by the operator. Settings store the path, not the key value. Use a key scoped to the intended projects for Agent work.
- **Request timeout**: choose 1–120 seconds; default 20.
- **Test connection** validates the address and current session without saving configuration. **Verify & save** validates, loads the workspace, and saves. Canceling or failing that change restores the previous client, workspace, and permission state.

The footer shows connection and operation status. **Cancel** stops an active operation. During a quick save the composer provides its own **Cancel operation** button. Canceling a read restores the last coherent workspace; superseded employee/project requests cannot apply stale results.

| Feedback | Action |
| --- | --- |
| Service unavailable | Start the local service, or check the remote address/network |
| Address cannot be resolved / invalid data | Correct the API root; use a PromptCrew endpoint |
| Timeout | Check the network and timeout, then reconcile pending writes |
| Authentication failed (401) | Choose a valid key file |
| Forbidden project (403) | Obtain a key with access to that project |
| Version or definition conflict (409) | Compare current data before preparing a changed request |

## Recover a pending save

The app persists the exact request and ID before sending it. On failure or cancellation, the form stays intact. **Check save status** looks for the original round/result. If found, the app confirms success; otherwise, retry uses the same payload and ID. A 404 alone cannot prove that an earlier in-flight write will never commit.

**Edit rejected draft** is enabled only when the first attempt was definitively rejected, with no prior uncertain attempt. It preserves the visible draft and allows an intentional corrected request. An uncertain request is never automatically replaced by a new ID, including after restart. New inline tasks follow the same rule and retain their creation IDs.

If an uncertain write later conflicts and cannot be found, leave its ID intact and ask the service operator to reconcile it. The application deliberately keeps that case frozen rather than risking a duplicate. Local drafts are single-window files; multiple windows do not merge concurrent file edits.

## Agent tools

Set `PROMPTCREW_API_URL`, `PROMPTCREW_KEY_FILE`, and optionally `PROMPTCREW_TIMEOUT_SECONDS`. Use the packaged `tools/PromptCrew.Tools.exe invoke request.json`; Ctrl+C cancels a call. Errors return JSON and retain the request file/ID. Consult the [Skill](../skills/promptcrew-journal/SKILL.md) and [API guide](promptcrew-api.md) for exact payloads and cursor continuation.

The English demo uses `%LOCALAPPDATA%/PromptCrew/demo-en/` (or `.local/promptcrew-demo-en/` from source). The old demo directory and personal records are preserved.
