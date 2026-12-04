# Rails API Contract

## Read requests

- Contract edit `contract_responsibles[].employee` includes `full_name`, explicit boolean `used`, and `position.name` when a position is assigned. Saved responsibles remain available in the editor even when absent from `Contragent.card.employees`; dismissal is determined by `used: false`, not absence from that list. Contragent employee options also provide `used` and `position.name`.

- Employee dialog position autocomplete queries `Position` with preset `item`, filter `name__start` (starts with), sort `name asc`, and limit 25.
- Table/list/card/edit data is loaded through `api/index` and `api/count`.
- `api/index` responses are read models. They may contain expanded objects and arrays such as `comments`, `contract`, `status`, `tasks`, `revision`, `stages`.
- Read models must not be reused as update payloads.
- For both Contract and Stage queries, the shared query builder converts the legacy saved filter `is_funded Equals "null"` to `is_funded__null: true` for `api/index` and `api/count`. Boolean values keep their equality semantics; the literal string `"null"` in other fields is not converted.
- YrestAPI grouped filters use an `or` array whose entries contain `and` groups. Filters placed alongside `or` apply to the complete grouped expression.
- Excel export uses one `api/count` followed by `api/index` batches of up to 1000 rows, with a fixed copy of the current filters and sorts. It does not call mutation endpoints. See [Table Excel Export](Table-Excel-Export.md).

## Payment API contract for release 1.2.0

Target contract documented on 25 October 2026 from
[payment_changes.md](../payment_changes.md) and user clarifications in
[the release plan](Release-1.2.0-Payment-Plan.md). This section does not claim
that migration is implemented. The matrix covers payment-related fields only;
unrelated pre-existing Contract/Stage fields retain their existing contract.

### Read preset matrix

| Model / preset | Payment-related fields | Preset boundary |
| --- | --- | --- |
| `Contract.stage` | Required boolean `stage_payment`; `payment`: `Payment.edit` or null | Funding summary is not specified here; do not require it |
| `Contract.list` | Inherits `stage`; top-level `is_funded`, `funded_at` summaries | Do not assume stages are loaded |
| `Contract.edit` | Inherits `list`; `stages[]` uses updated `Stage.card` with `payment` | Nested payments use `Payment.edit` |
| `Stage.list` | `payment`: `Payment.edit` or null; `contract`: `Contract.stage` with its mode/payment | No flat financial fields; no requirement for Contract funding summary |
| `Stage.card` | `payment`: `Payment.edit` or null; also used inside `Contract.edit.stages[]` | No flat financial fields; do not assume an undocumented nested contract |
| `Payment.item` | `id` only | Other Payment fields absent |
| `Payment.edit` | `id`, financial fields below, `list_key` | Owner and service timestamps absent |
| `Payment.card` | All `edit` fields plus `payable_type`, `payable_id`, `created_at`, `updated_at` | No expanded `payable` |
| `Payment.list` | Same as `card` | No expanded `payable` |

An omitted field outside a preset is not an explicit null. For included fields,
distinguish missing, null and invalid type; do not silently supply defaults.
`payment = null` means no record; `payment.payment_at = null` does not.

### Payment field matrix

| Field | Type / meaning | Nullability / requirement |
| --- | --- | --- |
| `id` | bigint, Payment identity | Required for existing records |
| `payment_at` | date, actual payment | Explicitly nullable, not required to create Payment |
| `prepayment_at` | date, prepayment | Same nullability/default as the corresponding pre-decomposition Stage field |
| `invoice_at` | date, invoice | Same nullability/default as the corresponding pre-decomposition Stage field |
| `payment_deadline_kind` | int with `localize: true`; keys `c_plan`, `c_days`, `w_days` | Same enum representation, mapping, nullability/default as the former Stage field |
| `payment_duration` | int, payment days | Same nullability/default as the former Stage field; zero is not null |
| `payment_deadline_at` | date, payment deadline | Same nullability/default as the corresponding pre-decomposition Stage field |
| `is_funded` | bool, accounting closure | Required boolean; explicitly send it on creation, including false. Omission produced null in live creation tests; null violates the client contract |
| `funded_at` | date, accounting closure date | Same nullability/default as the former Stage field; relation to flag is a separate business rule |
| `description` | string, payment note | Use the analogous Stage nullable/default contract; separate from owner comments |
| `list_key` | UUID, list/logging identity | Preserve if present; use the analogous Stage identity/default convention |
| `payable_type`, `payable_id` | string (`Contract`/`Stage`), bigint | Owner identity in `card/list`, absent from nested `edit` |
| `created_at`, `updated_at` | datetime | Service timestamps in `card/list`, not user input |

User clarification: formats and nullable/default rules follow the corresponding Stage
fields before decomposition; those columns still exist in the database. Use that
schema as the reference rather than inventing new rules. The stricter is_funded
validation above/below remains required by the normalized client contract.

### Ownership and validation

Implementation status for step 1.2: `ContractEditState.FromRow` consumes
`Contract.edit` (including its summary and `stages` array), not `Contract.stage`.
The edit graph passes `stage_payment` explicitly to `StageEditState.FromRow`
for `Stage.card` rows nested in that contract. `PaymentEditStateSnapshot.Read`
reads only `Payment.edit` fields and does not require owner/service fields from
`Payment.card`. Snapshots retain the payment identity, note and nullable dates.
Step 1.3 adds a separate `PaymentEditState` to each owner, with immutable original
values, change tracking and restoration. Stage no longer duplicates financial
fields in its state/snapshot. `ContractEditState.GetPayment(stage)` selects the
active editor by `stage_payment`; it does not copy Contract payment into Stage.
An absent Payment has an empty editor baseline with no id; this is not a persisted
record and does not relax validation of API responses.

- `stage_payment` is non-nullable, default `false` for creation. Select the owner
  by this field, independently of stage count: `false` uses Contract payment and
  forbids Stage payments; `true` uses Stage payments and forbids Contract payment.
- Payment ownership is 1:1, enforced by `(payable_type, payable_id)` uniqueness.
- Contract funding summaries remain top-level read-only API values. Do not
  recalculate or normalize them in the client. With common payment they come
  from the Contract payment; with stage payment `is_funded` aggregates stage
  closure flags and `funded_at` is the maximum available closure date, or null.
- User clarification after database normalization supersedes the older source's
  permissive null cases: `Contract.is_funded = null` is allowed only when
  `stage_payment = true` and displayed as partially closed. With `false`, null
  violates the contract even if Payment is absent. `Payment.is_funded = null`
  violates the contract in either mode.
- Validate only fields included in the loaded preset. Throw at the read-to-state
  boundary with model/id, preset or field path, offending value, expected rule
  and relevant `stage_payment`; never coerce invalid null to false.

### Stage migration

| Removed Stage field | New stage-payment path |
| --- | --- |
| `payment_at` | `payment.payment_at` |
| `prepayment_at` | `payment.prepayment_at` |
| `invoice_at` | `payment.invoice_at` |
| `payment_deadline_kind` | `payment.payment_deadline_kind` |
| `payment_duration` | `payment.payment_duration` |
| `payment_deadline_at` | `payment.payment_deadline_at` |
| `is_funded` | `payment.is_funded` |
| `funded_at` | `payment.funded_at` |

For common payment use the owning Contract's payment, not copied Stage values.
Do not fall back to removed fields. Stage `deadline_kind`, `duration`, `start_at`,
`deadline_at` remain execution fields, even when derived from a payment date.

### Mutation matrix

| Operation | Explicit write shape |
| --- | --- |
| Contract-owned Payment create/update | `Contract.payment_attributes` |
| Stage-owned Payment create/update | `Stage.payment_attributes` |
| New stage inside Contract creation/edit | `Contract.stages_attributes[].payment_attributes`, only in stage-payment mode |
| Existing stage update in Contract editor | Separate Stage mutation with its `payment_attributes` |
| Owner update without Payment changes | Omit `payment_attributes` |
| Mode change with reassignment/deletion | Separate confirmed operation; API request contract pending |

- Use `ModelMutationService` and explicit builders. Query endpoints remain read-only.
- Existing owner payload: owner `id`, source `list_key` if present, changed owner
  fields and intentional nested attributes only.
- Existing Payment nested payload: Payment `id`, source `list_key` if present,
  changed input fields only; allowed clears are explicit null.
- New Payment does not require `payment_at`; do not fabricate an `id`.
  Use the analogous pre-decomposition Stage defaults/key conventions.
- Never send read object `payment`, expanded `payable`, service timestamps,
  Contract funding summaries or removed flat Stage financial fields as payment updates.
  Ordinary financial edits do not reassign ownership.
- `description` is separate from `comments_attributes`.
- Mutation responses are acknowledgements/new identities; reload full state via query API.

Step 1.4 implementation:

- `EditStates/PaymentEditPayloadBuilder.Build` returns only the contents of
  `payment_attributes`, or an empty dictionary when no user values changed.
  Dates use the existing invariant Rails date formatter and compare by calendar day.
- A new absent-payment editor allocates a stable UUID `list_key` once, following
  the existing new-Stage convention. That key is serialized only when financial
  values actually change; opening/restoring an empty editor creates no API record.
  Existing Payment retains its source id/key; unchanged fields are omitted and
  explicit clears remain null. No payable linkage or service fields are serialized.
- Creating a nonempty new Payment always includes the editor's `is_funded` value,
  including false. The API does not supply a false default: initial creation tests
  without this parameter returned null. This is an explicit required create field,
  not a read-time replacement for invalid API data. Existing updates still omit
  an unchanged flag; an untouched empty editor still produces no Payment payload.
- `StageFinEditPayloadInput` and `StageCommerEditPayloadInput` carry the Payment
  edit state instead of duplicated flat financial input fields. Both Stage builders
  use the shared nested builder; Stage execution fields/comments remain on Stage.
- `ContractCommerEditPayloadBuilder` includes common payment on Contract, or payment
  of new stages under `stages_attributes[].payment_attributes` in stage-payment mode.
  Existing Stage updates remain separate mutations. Creating Contract explicitly
  includes `stage_payment` (false by default); ordinary updates never switch that mode.
- `ContractEditState.BuildFinancialPayload` contains changed external number,
  common payment fields and an optional comment through `comments_attributes`,
  in addition to owner identity. Financial comments belong to Contract when
  `stage_payment=false`, and to the selected Stage when `true`; Enter uses the
  existing owner-specific comment workflow, Save uses the owner payload builder.
  The financial dialog
  delegates serialization and its hosts save Contract changes even when no Stage
  fields changed. Contract summaries are never included in updates.
- Serializing incompatible-owner payment edits or switching a persisted mode via
  ordinary Contract builders throws. The separate confirmed reassignment/deletion
  operation remains a later step and has no guessed mutation parameters here.
- The existing Stage mutation guard also rejects read-model key `payment`;
  `payment_attributes` remains allowed.
- Layout changes, calendar recalculation migration and mode-switch UI remain
  subsequent release steps. Step 1.4 does not claim those scenarios are complete.

### Enum, date and nullable/default compatibility

Live mutation verification on 27 October 2026 (development API): all nine
financial fields were changed through the owner builders and `ModelMutationService`
for Contract 6370 / Payment 6279 and Stage 6396 (Contract 6371) / Payment 6280.
Both Contract.edit responses matched the submitted values. Original values,
including nulls, were restored using the same delta builders and verified by
another read; Payment ids/list keys were preserved. This verifies existing-record
updates and restoration.

Creation was additionally verified with temporary Contract 6374 / Payment 6288
(common payment) and Contract 6375 / Payment 6289 (stage payment). Both saved
invoice/terms/note with payment_at and prepayment_at null and is_funded false.
The contracts were deleted in finally and query reads confirmed removal of their
stages and payments. Mode reassignment remains outside this verification.

User confirmation on 25 October 2026: Payment fields retain the enum/date
formats and nullable/default rules of the corresponding Stage fields before
decomposition. The original Stage columns still exist in the database and are
the schema reference; their continued existence does not authorize reading or
writing removed flat fields through the new API.

Retain the existing enum keys `c_plan`, `c_days`, `w_days`, their existing
mapping/localization behavior, and the established date parsing/serialization.
`AppFormatters.FormatDate` emits invariant `ddd MMM dd yyyy`, for example
`Sun Oct 25 2026`. Payment dates have calendar-date semantics: do not shift
the day through timezone conversion. Service timestamps remain datetime.

Use the pre-decomposition Stage schema/default conventions when implementing
creation and determining nullable user-input fields. No new API-format
confirmation is required for these migrated fields. Do not invent numeric enum
mappings or additional accepted formats. Existing Stage columns are a reference,
not a fallback data source. Explicit normalized `is_funded` requirements in this
section take precedence over permissive historical data handling.

## Create and update requests

- Employee create/update payloads trim email contact values and lowercase them with `ToLowerInvariant()` before serialization into `person_attributes.person_contacts_attributes[].contact_attributes.value`. Other contact types retain their case. Existing contacts are still compared without case sensitivity, so a case-only difference does not create/delete a contact.
- Create uses `POST model/add/{Model}`.
- Update uses `PUT model/{Model}/{id}`.
- Mutation requests always ask Rails for `data_set: "item"` because the response is only an acknowledgement; for newly created rows the client only needs the returned `id`.
- Full entity/table reads must be requested from the GO read/query layer, not inferred from Rails mutation responses.
- Payloads are wrapped as:

```json
{
  "data_set": "item",
  "Stage": {
    "id": 123,
    "status_id": 5,
    "comments_attributes": [
      { "content": "...", "profile_id": 1 }
    ]
  }
}
```

- Update payloads must contain only the entity `id`, changed scalar fields, `list_key` when the source entity has it, and Rails nested attributes intentionally built by a payload builder.
- For nested writes use `*_attributes`, for example `comments_attributes` and `tasks_attributes`.
- When changing the region of an existing contragent address, `contragent_addresses_attributes[].address_attributes` contains the selected Address `id` and changed `area_id`; the outer `address_id` alone does not identify the nested record for update.
- Contract responsible employees are changed only through `contract_responsibles_attributes`.
  New entries contain `list_key` and `employee_id`; removed persisted entries contain `id`, optional source `list_key`, and `_destroy: "1"`.
  Changing `contragent_id` clears the existing contract responsible composition in the same Contract mutation.
- In the contract editor, updates to persisted `Stage` and `Revision` rows are sent as separate
  `PUT model/Stage/{id}` and `PUT model/Revision/{id}` mutations so that each change is attributed
  to its own model in the audit log.
- `stages_attributes` and `revisions_attributes` in a Contract mutation are reserved for creating
  new child rows and destroying persisted child rows. They must not contain ordinary updates to
  persisted Stage or Revision fields.
- Do not send expanded read-model fields such as `comments`, `contract`, `status`, `task_kind`, `tasks`, `revision`, `revisions`, `stages`.

## Stage expansion in the contract editor

- `Stage.used` stores whether the stage branch is expanded in the contract editor.
  Multiple stages may have `used: true`; all stages may have `used: false`.
- Opening or rebuilding the editor reads this value without changing it. User expansion or
  collapse changes only that stage's edit state, independently of the selected stage.
- Expansion changes are persisted by the ordinary Save action through the existing explicit
  Stage payload builder and `ModelMutationService`; cancellation discards unsaved changes.
- Adding or deleting another stage must not normalize existing `used` values to a single active stage.
- This describes the desktop client's contract; server-side acceptance of multiple `used: true`
  values must also be maintained. `Revision.used` retains its existing meaning.

## Automatic workflow audit entries

- Allowed Stage and Contract status IDs are defined once in `WorkflowStatusIds.StageStatusIds`
  and `WorkflowStatusIds.ContractStatusIds`. `Draft` (`0`) and `Signed` (`1`) are Contract statuses only.
  A Stage may have `status_id = null` (undefined status).
- Contract signing may move a Stage with an empty status to `InProgress` (`2`) only
  when its deadline mode is not based on prepayment. Other existing Stage statuses are preserved.
- Selecting Annulled or Frozen for a Contract applies that status to its non-deleted Stages,
  including Stages with an undefined status, except those whose current edit status is Closed.
  The cascade updates edit state before rendering and uses the existing stage mutation builders
  on save. Actual changes produce a Contract cause audit entry for `status_id`.
- Status filter providers and edit dialogs use these entity-specific sets independently:
  dialogs determine their input options and do not consume table filter options.
- Automatic workflow changes are recorded by creating a separate `Audit` row after the related
  `Contract` or `Stage` mutation succeeds.
- The client-created Audit row describes the source field whose user-entered change triggered the
  automatic workflow cascade. Rails creates the ordinary Audit rows for every field actually changed
  by the resulting Contract and Stage mutations.
- The create payload contains only `auditable_type`, `auditable_id`, `auditable_field`, `action`,
  `detail`, `before`, `after`, `user_id`, and `person_id`.
- `action` uses the Rails enum key `updated`.
- `auditable_field`, `before`, and `after` identify the source change that triggered the cascade.
- A client-created cause Audit row is added only when the cascade actually changes at least one
  dependent field. Repeated changes of the same source field before save replace the pending cause
  row instead of creating duplicates.
- `detail` names only the dependent fields actually changed by that cascade. For contract signing,
  it distinguishes a single changed stage status from multiple statuses and mentions stage deadlines
  only when at least one start or deadline date changed.
- Automatic workflow text must not be added to `comments_attributes`; that collection is reserved
  for comments entered by the user.

```json
{
  "data_set": "item",
  "Audit": {
    "auditable_type": "Contract",
    "auditable_id": 456,
    "auditable_field": "signed_at",
    "action": "updated",
    "detail": "Изменение даты подписания запустило автоматическое изменение статусов и сроков этапов",
    "before": "-",
    "after": "29.08.2026",
    "user_id": 17,
    "person_id": 42
  }
}
```

## Stage update guard

`ModelMutationService.UpdateAsync` rejects Stage payloads that contain read-model keys before any HTTP request is sent. This is intentional: if it fails, fix the dialog payload builder instead of weakening the guard.

## Order cost from positions

- Creating an Order from selected needs includes `cost`, calculated as the decimal sum of the selected StageOrder `cost` values. A null position cost contributes zero; a missing or malformed field is a contract error.
- `StageOrderNeedsPayloadBuilder` serializes the calculated cost; creation and position linking use `ModelMutationService`.
- Editing an Order loads all its StageOrder.order positions through paginated read-only queries. Focusing the cost input compares its value with the same calculated sum.
- A mismatch offers an explicit correction in a flyout. Accepting changes only the editor value; the ordinary Order update payload includes `cost` only when changed. No position response rows are serialized back to the API.
