use utf-8 for reading, file creation, or updates

Build output rules:
- Keep generated `artifacts`, `bin`, and `obj` directories excluded from MSBuild default items in the application and referenced UI library. For isolated verification builds, set BOTH OutputPath and OutDir to the same absolute directory under the workspace's excluded `bin` directory. Setting OutDir alone can leave WinUI XBF output in the normal Debug directory beside an older DLL, breaking XAML connection IDs at runtime. Do not use relative `OutDir=artifacts/...`, which is propagated to referenced projects and can recursively copy generated content into later builds. Never mix DLL and XBF files from different builds.

Release 1.2.0 branch context:
- Only when the current Git branch is `codex/payment-model-migration`, read and follow [docs/Release-1.2.0-Payment-Plan.md](docs/Release-1.2.0-Payment-Plan.md) before working on payment changes. It records the approved plan, ownership boundaries, implementation order, and unresolved API/business decisions. Keep its progress and agreed decisions current. This branch-specific context does not apply on other branches.

Workflow rules:
- Changes to WorkflowStatusIds (including status constants and the StageStatusIds/ContractStatusIds sets) require separate explicit user approval before editing. Reading or using the existing definitions in business logic, dialogs, filters, and tests does not require this approval. Do not ask again for a change already explicitly approved in the current conversation.
- Do not create or run new tests until the code changes are approved.
- Add or update tests immediately before committing approved changes.
- When formatting UI output, render static text that is always present, such as labels like "прочие задачи: ", with the normal text style for that area. Render dynamic text that depends on the selected row or object, such as IDs, names, task lists, and performer lists, with the bold/accent style for that area.
- Confirm application architecture decisions before implementing them: first discuss where new code belongs, how it should be named, and its ownership boundaries; only write code after the decision is approved.
- When creating form or dialog layouts, avoid showing semantically duplicate information; if a field is already present in the input area, do not repeat it in the summary block unless it adds distinct context.
- Desktop layouts are for large screens, not touch-first UI: keep dialog/forms dense and compact, with small secondary labels, tight field heights, minimal padding/gaps, and no oversized touch spacing unless explicitly requested. Input font sizes, heights, paddings, and vertical text alignment must be visually consistent across all dialog inputs.
- When constructing dialog grids, date input columns must have a fixed width everywhere; do not place date inputs in star-sized columns because that creates visual stair-step alignment defects.
- Do not reduce input font size just to make forms denser. For compact inputs, calculate vertical padding from the relationship `control height - font size`; horizontal padding should be comparable to vertical padding or larger, never near-zero.
- Form editor values, including TextBox, ComboBox, date, number, and similar input controls, must use normal font weight; do not make entered/editable field values bold.
- Preserve the approved compact contract dialog layout: TextBox horizontal padding is 6 px and vertical padding is 1 px (`Padding="6,1,6,1"`). Use `VerticalAlignment="Center"` so taller neighboring buttons do not stretch inputs. In narrow fixed-width columns, set `MinWidth="0"` so the input stays within its column. Do not increase field heights or change these paddings without explicit layout approval.
- When customizing a standard TextBox style, base it on `DefaultTextBoxStyle`; do not replace the standard template with an implicit style lacking BasedOn. Keep custom styles scoped to the owning dialog/editor, and check their effect on nested CalendarInput/Dropdown text boxes as well as ordinary fields. Preserve existing control templates, font size, compact density, and date column widths when changing payment UI.
- Do not use the standard WinUI ComboBox in project UI. Use the custom Pauli.WinUiKit Dropdown control instead.
- Do not add defensive fallbacks to code without approval; propose them first, explain the scenario they handle, and wait for confirmation.
- Do not mask data contract violations with defensive fallbacks, nullable workarounds, or silent checks; throw an exception at the boundary where invalid data is detected.
- Do not produce excessive code: avoid needless parameters, wrapper methods, generic abstractions, or defensive branches when a single concrete business operation is required.
- Keep new functions minimal and contract-specific: do not add checks beyond the function contract or false universality. Wrap function bodies in try/catch only where it adds code-location context to rethrown exceptions; responsibility for satisfying the callee contract belongs to the calling code.
- Keep API request builders next to the entity store/state they serialize.
- Dialogs must not build API update payloads directly; they should collect UI input and delegate change serialization to the entity store/state payload builder.
- Follow SRP strictly. This is especially important for asynchronous event handlers: memory cleanup, state updates, data loading, and UI invalidation must stay separate unless a single responsibility explicitly requires crossing that boundary.
- Keep rendering and state mutation strictly separated throughout the project. Methods that render, rebuild, refresh, invalidate, or otherwise update visual controls may only read application/domain state and update view-owned UI state; they must never mutate entity edit state, stores, or API payload state. Perform state transitions only in explicit commands, user-action handlers, or store methods before requesting a render.
- Avoid dynamically recreating XAML nodes by replacing `Content`. Define stable visual structure in XAML and update the properties of existing elements when displayed state changes.

Rails API rules:
- Treat `api/index` and `api/count` as read-only query endpoints.
- Never serialize an `edit`/`card`/`list` response row back into an update request.
- Create/update must go through `ModelMutationService` with explicit payload builders.
- Update payloads must include only the entity `id`, changed parameters, and `list_key` when the source entity has it.
- Nested changes are allowed only through explicit Rails nested attributes such as `comments_attributes` or `tasks_attributes`.
- Do not send read-model expansions such as `comments`, `contract`, `status`, `task_kind`, `tasks`, `revision`, `revisions`, or `stages` in update payloads.
- Keep the detailed contract in `docs/Rails-API-Contract.md` in sync with code and tests.
