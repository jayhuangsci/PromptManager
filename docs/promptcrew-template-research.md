# PromptCrew prompt template research

## Sources and scope

The requested repository is [oxbshw/Prompt-Engineering-Guide](https://github.com/oxbshw/Prompt-Engineering-Guide), pinned to [92e3363226901098c265e73b883833c300964e62](https://github.com/oxbshw/Prompt-Engineering-Guide/commit/92e3363226901098c265e73b883833c300964e62), committed on 2025-06-23. All 17 tracked text files were read, including the five guide chapters, beginner tutorial, four example categories, README, contribution instructions, and license. The [complete pinned tree](https://github.com/oxbshw/Prompt-Engineering-Guide/tree/92e3363226901098c265e73b883833c300964e62) contains documentation and examples rather than a template engine or C#/WPF integration.

An audit of those files found no occurrence of the names RTF, ICIO, CO-STAR/COSTAR, or CRISPE. The four names and expansions below are user requirements, not names taught or invented by this repository. The repository does teach concepts useful for implementing them.

The repository [acknowledges DAIR.AI's original guide](https://github.com/oxbshw/Prompt-Engineering-Guide/blob/92e3363226901098c265e73b883833c300964e62/README.md#-acknowledgments). Two directly relevant DAIR.AI source files were also read, pinned separately to [57673726396dd94acb23bdb1e67f27c78ee85a8e](https://github.com/dair-ai/Prompt-Engineering-Guide/commit/57673726396dd94acb23bdb1e67f27c78ee85a8e). Its [Elements of a Prompt](https://github.com/dair-ai/Prompt-Engineering-Guide/blob/57673726396dd94acb23bdb1e67f27c78ee85a8e/pages/introduction/elements.en.mdx) explicitly distinguishes instruction, context, input data, and output indicator; it also says every prompt need not contain all four. This is a separate primary source, not evidence that oxbshw defines ICIO.

## Findings that transfer to the editor

| Finding from the source | Practical application |
| --- | --- |
| Clear tasks, relevant context, and persona are covered in [Best Practices, sections 1–3](https://github.com/oxbshw/Prompt-Engineering-Guide/blob/92e3363226901098c265e73b883833c300964e62/docs/best_practices.md#1-be-clear-and-specific). | Separate the requested action from background facts. Suggest the selected employee's role and responsibilities, with editable task-specific details. |
| [Best Practices, section 4](https://github.com/oxbshw/Prompt-Engineering-Guide/blob/92e3363226901098c265e73b883833c300964e62/docs/best_practices.md#4-use-delimiters) recommends fences or tags to distinguish instructions, context, and examples. | Render visible section headings and clearly delimited source input. Preserve pasted text, including its newlines and internal code fences. |
| [Core Techniques, sections 1–2](https://github.com/oxbshw/Prompt-Engineering-Guide/blob/92e3363226901098c265e73b883833c300964e62/docs/core_techniques.md#2-few-shot-prompting) distinguishes prompting with and without examples and explains the usefulness of examples for format and style. | Make examples optional. When present, pair example input with expected output so examples remain distinct from the live task. |
| The [beginner tutorial](https://github.com/oxbshw/Prompt-Engineering-Guide/blob/92e3363226901098c265e73b883833c300964e62/tutorials/beginner_tutorial.md) progressively adds facts, persona, length, and a more specific objective. | Offer small editable fields and a preview; specify the deliverable, length, and acceptance checks rather than adding generic verbosity. |
| [DAIR.AI's tips](https://github.com/dair-ai/Prompt-Engineering-Guide/blob/57673726396dd94acb23bdb1e67f27c78ee85a8e/pages/introduction/tips.en.mdx) covers instruction placement, separators, precise formats, relevant detail, and direct wording. | Use a clear action verb, an explicit output shape, and only context that helps the task. A named framework alone is not an output specification. |
| [Best Practices, sections 5–6](https://github.com/oxbshw/Prompt-Engineering-Guide/blob/92e3363226901098c265e73b883833c300964e62/docs/best_practices.md#5-iterate-and-refine) recommends iteration and testing across models. | Use PromptCrew's immutable rounds, revisions, recorded model name, output history, and comparisons to evaluate changes. Do not promise a template will improve every model. |

The source also discusses chain-of-thought and other reasoning methods. The proposed product templates should instead request the deliverable, a brief explanation where useful, supporting evidence, assumptions, and checks. They should never request hidden chain-of-thought or private internal reasoning. This is a product design choice, not a claim that the source omits those methods.

## Mapping the four requested structures

The following mappings are implementation recommendations. Keep each framework's supplied labels visible; add shared input, constraints, or examples where the acronym does not name them.

| Framework requested by the user | Fields and useful defaults | Suitable use |
| --- | --- | --- |
| **RTF — Role, Task, Format** | Role: selected employee's role and relevant responsibilities. Task: one concrete action and completion criterion. Format: concise Markdown with named sections or a specified schema. | A short handoff with an obvious deliverable. |
| **ICIO — Instruction, Context, Input, Output** | Instruction: action and acceptance checks. Context: relevant project/task facts. Input: source material or question. Output: required sections, schema, language, and size. | A general default for transforming or analyzing supplied material. |
| **CO-STAR — Context, Objective, Style, Tone, Audience, Response** | Context: relevant facts. Objective: desired outcome. Style: technical brief or another explicit form. Tone: clear and professional. Audience: intended reviewer or user. Response: deliverable shape and length. | Writing and communication where audience and presentation matter. |
| **CRISPE — Capacity/Role, Insight, Statement, Personality, Experiment** | Capacity/Role: employee expertise. Insight: known context and constraints. Statement: exact task. Personality: clear, practical tone. Experiment: two distinct options with brief tradeoffs and one recommendation, when alternatives are useful. | Exploration before choosing a design or approach. |

Shared fields should support source input, constraints, optional examples, and brief evidence/assumptions. Good neutral wording is: “Use the supplied facts; identify material assumptions and missing information. Return the requested deliverable and concise acceptance checks.” Output defaults must be editable; a creative task may need prose, while an integration task may need exact JSON keys and types.

For role/context defaults, use actual stored values or leave a clear field for the user to fill. Do not invent project facts, assume referenced rounds have already been loaded, or silently duplicate the employee's whole base prompt. Show which context is included in the preview. The employee base prompt and recorded employee snapshot already have their own purpose.

## Integration decisions for PromptCrew

These are engineering recommendations based on the existing application, rather than claims made by the guide:

- Keep the final generated prompt editable in `DraftInput`. Selecting a framework should expose its fields or preview; applying it should be an explicit action. Preserve an existing draft, and make any replacement reviewable and recoverable. Moving an imperative draft into an “Input” block can change its meaning even when every character survives.
- Use one rendering path for quick capture and the task editor. Avoid independent field state silently overwriting later freeform edits. Preserve Unicode, whitespace, pasted code, and multiline source material.
- Respect `CanEditDraft`/`CanEditQuick` and pending-request locks. A template action must not mutate a payload awaiting save confirmation, its request ID, employee, task relations, or references.
- Keep templates local and offline. Choosing or applying one should not save a round, invoke a model, change an employee's base prompt, or claim an AI response was generated. PromptCrew records prompts and results; a text template does not add execution capability.
- Retain the existing 100,000-character prompt limit; reject an oversized render with a useful message rather than silently truncating it. Preserve per-employee/per-task draft isolation and immutable historical input.
- Give templates stable IDs and a version if provenance is persisted. Link this note or the pinned source from help. Preserve user-written notes and tags rather than overwriting them with attribution.

Relevant local implementation: [editor view model](../desktop/PromptCrew.Desktop/ViewModels/WorkspaceViewModel.Editor.cs), [quick capture view model](../desktop/PromptCrew.Desktop/ViewModels/WorkspaceViewModel.QuickCapture.cs), [contracts and role templates](../src/PromptCrew.Core/Contracts.cs), and [desktop workflow tests](../tests/PromptCrew.Desktop.Tests/WorkspaceTests.cs).

## Validation and provenance

Meaningful verification should cover all four field mappings, deterministic rendering, input preservation with Unicode/newlines/code fences, employee/task switching and restart recovery, cancellation or replacement behavior, pending-save immutability, size limits, and the same actions in both composition surfaces. A desktop smoke check should confirm keyboard access, readable labels, scrolling, and preview behavior. These checks validate the editor, not model quality.

For quality experiments, keep the task, input, model, and evaluation criteria constant; record alternative prompts as revisions and compare saved outputs against the actual acceptance criteria. Record unsupported claims, omitted constraints, format failures, and useful results. This follows the guide's iteration advice without requiring live model calls in ordinary UI tests.

The requested repository's [LICENSE](https://github.com/oxbshw/Prompt-Engineering-Guide/blob/92e3363226901098c265e73b883833c300964e62/LICENSE) is MIT and identifies **Copyright (c) 2025 MiniMax Agent**. Its [README citation](https://github.com/oxbshw/Prompt-Engineering-Guide/blob/92e3363226901098c265e73b883833c300964e62/README.md#-citation) instead names **oxbshw and contributors** as citation authors; retain both facts rather than substituting one for the other. The license requires preservation of its copyright and permission notices when distributing copies or substantial portions. DAIR.AI's [separate MIT license](https://github.com/dair-ai/Prompt-Engineering-Guide/blob/57673726396dd94acb23bdb1e67f27c78ee85a8e/LICENSE.md) identifies **Copyright (c) 2022 DAIR.AI**. This note paraphrases the sources and recommends newly authored template text rather than importing their example prompts wholesale.
