# Prompt templates

PromptCrew provides five built-in prompt structures. Open **Templates** beside the prompt in quick capture, or inside **Tasks & prompts → Compose prompt**. Templates work locally; selecting or previewing one does not call a model or save a round.

| Template | Fields | Useful for |
| --- | --- | --- |
| **RTF** | Role, Task, Format | A short request with an obvious deliverable |
| **ICIO** | Instruction, Context, Input, Output | Transforming or analyzing supplied source material |
| **CO-STAR** | Context, Objective, Style, Tone, Audience, Response | Planning content for a specific reader |
| **CRISPE** | Capacity/Role, Insight, Statement, Personality, Experiment | Briefing a specialist and comparing approaches |
| **Few-shot** | Instruction, Examples, New input, Format | Matching representative input/output examples |

The four named frameworks were requested by the project owner. The supplied [Prompt-Engineering-Guide](https://github.com/oxbshw/Prompt-Engineering-Guide/tree/92e3363226901098c265e73b883833c300964e62) supports the underlying practices: clear instructions, relevant context, persona, delimiters, examples, and explicit deliverables. It does not define those four acronyms. The [research notes](promptcrew-template-research.md) distinguish source findings, framework mappings, attribution, and implementation decisions. All built-in wording was authored for this application.

## Use a template

1. Select an employee and task, then open **Templates**. A new task can be created inline in quick capture.
2. Search or filter the library. Select a structure and fill its fields. Roles, relevant project context, and the task goal are prefilled where applicable; all remain editable. Required fields have an asterisk.
3. Open **Preview prompt** to inspect the exact rendered text. Missing or oversized fields keep insertion disabled. Input data and examples receive fences that preserve their own internal code blocks.
4. Select **Insert into draft**. Existing text defaults to **Append to draft**. **Replace draft** is an explicit choice. **Undo insertion** restores the preceding draft until the inserted text is edited. A failed local write rolls the insertion back.
5. Review or edit the result, then save using the existing prompt workflow. The task, parent, employee, references, notes, and tags stay under your control. Input-only rounds are saved as **Pending output**.

![Select a framework and edit its fields](images/promptcrew/template-fields.png)

![Inspect the generated prompt before insertion](images/promptcrew/template-preview.png)

![Review the inserted prompt in quick capture](images/promptcrew/template-applied.png)

Builder values are saved separately for each template within the current employee/task draft. Switching templates does not rewrite the prompt. Closing the library keeps its form values; it changes the prompt only after insertion. Drafts and template associations recover after restarting the app. Pending saves lock template actions and retain their original request IDs.

## Trace saved work

In **Round & output**, expand **Prompt template snapshot**. The record preserves the template's ID, version, name, structure, filled values, and original generated text alongside the actual final prompt. It identifies a customized final prompt. Output revisions preserve the same template snapshot; revising an input creates another round. Free-form historical rounds remain valid and have no template snapshot.

History cards use a bounded task/objective excerpt for templated rounds so the work remains readable instead of beginning every title with a role heading. Complete variable values and generated text are loaded with record details, not with every history card.

![Inspect the immutable template information on a saved round](images/promptcrew/template-history.png)

## HTTP and Agent tools

All routes require an API key. The catalog and preview are authenticated utilities; they do not retrieve another project's data. Actual saves use the existing project permissions and employee-version checks.

| Operation | HTTP route | Tool operation |
| --- | --- | --- |
| List definitions and field metadata | `GET /api/prompt-templates` | `list_prompt_templates` |
| Validate fields and render without saving | `POST /api/prompt-templates/preview` | `preview_prompt_template` |
| Save final text and optional template provenance | Existing project-scoped round POST | `save_round` |

Preview request:

```json
{
  "operation": "preview_prompt_template",
  "body": {
    "id": "rtf",
    "version": 1,
    "variables": {
      "role": "C# engineer",
      "task": "Review shield overflow and propose three reproducible checks.",
      "format": "A concise Markdown checklist."
    }
  }
}
```

Run the file through `tools/PromptCrew.Tools.exe invoke request.json`, with the existing host connection configured. The response contains `data.renderedPrompt` and the template snapshot. To save it, use the returned text as `body.input` and the original `id/version/variables` object as `body.template`. Include the current employee definition version, project/task IDs, and a newly generated `clientRequestId` as usual. Use the exact request file and ID for retries, including its template fields.

The server builds provenance from its published definition; clients do not supply a trusted template name or pattern. Changes to template metadata under the same request ID conflict. Dictionary key order does not change identity. Omitting `template` retains the older free-form request shape and retry behavior. Definitions use stable ID/version pairs; published versions must retain their rendering semantics.

## Limits and verification

This release has five built-in definitions, not a custom-template CRUD editor. A round tracks the latest applied template; appended text is retained in the final prompt. Detach removes the current draft association while keeping its text. Existing saved snapshots are immutable. User-defined libraries, synchronization, and provider execution are outside this feature.

Field values allow 50,000 characters each and 95,000 in total; the resulting prompt still has the existing 100,000-character limit. Extra fields are rejected. Delimiters improve readability; the Agent host remains responsible for how task data is interpreted and executed. Templates request concise conclusions, assumptions, and checks, rather than hidden internal reasoning.

Verification covers all five structures, required/optional fields, Unicode and nested code fences, deterministic previews, edited final input, canonical retries, project isolation, snapshots after restart/output correction, original-schema migration, actual WPF library/insertion/save bindings, append/replace/undo, local-write rollback, per-employee drafts, pending-request locks, and lost-reply recovery. The Agent demonstration records a seventh templated round after its six handoff rounds.
