using System.Text.Json;
using CbsContractsDesktopClient.Models.References;
using CbsContractsDesktopClient.Models.Shell;
using CbsContractsDesktopClient.Shared.Formatting;
using static CbsContractsDesktopClient.Shared.Data.JsonDataReader;

namespace CbsContractsDesktopClient.ViewModels.Workflow.EditStates;

public sealed class ContractEditState : IEditState
{
    private readonly List<PendingAuditEntry> _pendingAuditEntries = [];

    private ContractEditState(ContractEditStateSnapshot original)
    {
        Original = original;
        Payment = new PaymentEditState(original.Payment);
        RestoreOriginal();
    }

    public ContractEditStateSnapshot Original { get; }

    public bool StagePayment { get; set; }

    public void RemoveAutomationCauseAudit(string field)
        => _pendingAuditEntries.RemoveAll(entry => string.Equals(entry.AuditableField, field, StringComparison.OrdinalIgnoreCase));

    public PaymentEditState Payment { get; }

    public PaymentEditState GetPayment(StageEditState stage) => StagePayment ? stage.Payment : Payment;

    public bool? IsFunded => Original.IsFunded;

    public DateTimeOffset? FundedAt => Original.FundedAt;

    public long Id { get; private set; }

    public string? ListKey { get; private set; }

    public string? Name { get; private set; }

    public decimal? Cost { get; private set; }

    public string? ExternalNumber { get; set; }

    public StatusEditState Status { get; private set; } = new(null, null);

    public DateTimeOffset? SignedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; set; }

    public TaskKindEditState TaskKind { get; private set; } = new(null, null, null);

    public string? ContragentName { get; private set; }

    public bool? Governmental { get; private set; }

    public bool IsMultiStage { get; private set; }

    public IReadOnlyList<StageSnapshotEditState> Stages { get; private set; } = [];

    public IReadOnlyList<ContractResponsibleEditState> ContractResponsibles { get; private set; } = [];

    public string DisplayName =>
        string.IsNullOrWhiteSpace(Name)
            ? Id.ToString(System.Globalization.CultureInfo.CurrentCulture)
            : Name;

    public string GetSectionTitle()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new InvalidOperationException("Contract edit state must contain name for contract section title.");
        }

        if (string.IsNullOrWhiteSpace(TaskKind.Name))
        {
            throw new InvalidOperationException("Contract edit state must contain task_kind.name for contract section title.");
        }

        return $"Контракт {Name} {TaskKind.Name}";
    }

    public bool HasExternalNumberChanges =>
        IsExternalNumberChanged(ExternalNumber);

    public bool HasChanges => HasExternalNumberChanges
        || StagePayment != Original.StagePayment
        || Payment.HasChanges;

    public IReadOnlyList<PendingAuditEntry> PendingAuditEntries => _pendingAuditEntries;

    public void SetAutomationCauseAudit(
        string auditableField,
        string detail,
        string before,
        string after)
    {
        if (Id <= 0)
        {
            return;
        }

        var entry = new PendingAuditEntry(
            "Contract",
            Id,
            auditableField,
            "updated",
            detail,
            before,
            after);
        var index = _pendingAuditEntries.FindIndex(existing =>
            string.Equals(existing.AuditableField, auditableField, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            _pendingAuditEntries.Add(entry);
            return;
        }

        _pendingAuditEntries[index] = entry;
    }

    public void ApplyClosedStatusPreview(DateTimeOffset? closedAt)
    {
        Status = new StatusEditState(WorkflowStatusIds.Closed, "Закрыт");
        ClosedAt = closedAt;
    }

    public void RestoreStatusPreview()
    {
        Status = Original.Status;
        ClosedAt = Original.ClosedAt;
    }

    public void RestoreOriginal()
    {
        Id = Original.Id;
        ListKey = Original.ListKey;
        Name = Original.Name;
        Cost = Original.Cost;
        ExternalNumber = Original.ExternalNumber;
        Status = Original.Status;
        SignedAt = Original.SignedAt;
        ClosedAt = Original.ClosedAt;
        TaskKind = Original.TaskKind;
        ContragentName = Original.ContragentName;
        Governmental = Original.Governmental;
        IsMultiStage = Original.IsMultiStage;
        StagePayment = Original.StagePayment;
        Payment.RestoreOriginal();
        Stages = Original.Stages;
        ContractResponsibles = Original.ContractResponsibles;
        _pendingAuditEntries.Clear();
    }

    public void SetContractResponsibles(IReadOnlyList<ContractResponsibleEditState> contractResponsibles)
    {
        ArgumentNullException.ThrowIfNull(contractResponsibles);
        ContractResponsibles = contractResponsibles;
    }

    public void ClearContractResponsibles()
    {
        ContractResponsibles = [];
    }

    public void RestoreContractResponsibles()
    {
        ContractResponsibles = Original.ContractResponsibles;
    }

    public bool IsExternalNumberChanged(string? externalNumber)
    {
        return !string.Equals(
            NormalizeText(externalNumber),
            NormalizeText(Original.ExternalNumber),
            StringComparison.Ordinal);
    }

    public IReadOnlyDictionary<string, object?> BuildFinancialPayload(string? externalNumber, string? comment = null, int? profileId = null)
    {
        if (StagePayment != Original.StagePayment)
        {
            throw new InvalidOperationException("Changing stage_payment requires the separate confirmed payment reassignment operation.");
        }

        if (StagePayment && Payment.HasChanges)
        {
            throw new InvalidOperationException("Contract payment changes are forbidden when stage_payment=true.");
        }

        var request = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["id"] = Id
        };

        if (!string.IsNullOrWhiteSpace(ListKey))
        {
            request["list_key"] = ListKey;
        }

        if (IsExternalNumberChanged(externalNumber))
        {
            request["external_number"] = NormalizeText(externalNumber);
        }

        if (!StagePayment)
        {
            var payment = PaymentEditPayloadBuilder.Build(Payment);
            if (payment.Count > 0)
            {
                request["payment_attributes"] = payment;
            }
        }

        StageEditPayloadBuilderHelpers.AppendCommentAttributes(request, comment, profileId);
        return request;
    }

    internal static bool ReadStagePayment(TableDataRow contract)
    {
        if (!contract.Values.TryGetValue("stage_payment", out var value)
            || value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw Violation(contract, "stage_payment", value, "required boolean");
        }

        return value.GetBoolean();
    }

    private static void ValidateContractSummary(TableDataRow contract, bool stagePayment)
    {
        if (!contract.Values.TryGetValue("is_funded", out var value))
        {
            throw Violation(contract, "is_funded", value, "field included in Contract.list/edit");
        }

        if (!(value.ValueKind is JsonValueKind.True or JsonValueKind.False
            || (stagePayment && value.ValueKind == JsonValueKind.Null)))
        {
            throw Violation(contract, "is_funded", value,
                $"boolean, or null only with stage_payment=true; stage_payment={stagePayment}");
        }

        if (!contract.Values.TryGetValue("funded_at", out var date)
            || (date.ValueKind != JsonValueKind.Null
                && (date.ValueKind != JsonValueKind.String || AppFormatters.ParseDate(date.GetString()) is null)))
        {
            throw Violation(contract, "funded_at", date, $"calendar date or null; stage_payment={stagePayment}");
        }
    }

    private static InvalidOperationException Violation(TableDataRow contract, string field, JsonElement value, string expected)
    {
        return new InvalidOperationException(
            $"Contract id={contract.GetValue("id")}: payment API contract violation at {field}; value={value}; expected {expected}.");
    }

    public static ContractEditState? FromRow(TableDataRow? row)
    {
        if (row is null || row.IsPlaceholder)
        {
            return null;
        }

        var id = TryGetLong(row.GetValue("id"));
        if (id is null)
        {
            throw new InvalidOperationException("Contract.edit API contract violation at id: expected bigint identity.");
        }

        var stagePayment = ReadStagePayment(row);
        ValidateContractSummary(row, stagePayment);
        var payment = PaymentEditStateSnapshot.Read(row, "Contract", stagePayment);
        var stages = ReadStages(row, stagePayment);
        var isMultiStage =
            TryGetBool(row.GetValue("multyStage"))
            ?? TryGetBool(row.GetValue("multiStage"))
            ?? TryGetBool(row.GetValue("is_multistage"))
            ?? stages.Count > 1;

        var statusId = TryGetLong(row.GetValue("status.id")) ?? TryGetLong(row.GetValue("status_id"));
        if (statusId is null)
        {
            throw new InvalidOperationException("Contract edit row must contain status_id or status.id.");
        }

        var statusName = row.GetValue("status.name")?.ToString();
        if (string.IsNullOrWhiteSpace(statusName))
        {
            throw new InvalidOperationException("Contract edit row must contain status.name.");
        }

        return new ContractEditState(new ContractEditStateSnapshot(
            Id: id.Value,
            ListKey: row.GetValue("list_key")?.ToString(),
            Name: row.GetValue("name")?.ToString(),
            Cost: TryGetDecimal(row.GetValue("cost")),
            ExternalNumber: NormalizeText(row.GetValue("external_number")?.ToString()),
            Status: new StatusEditState(
                statusId,
                statusName),
            SignedAt: AppFormatters.ParseDate(row.GetValue("signed_at")),
            ClosedAt: AppFormatters.ParseDate(row.GetValue("closed_at")),
            TaskKind: new TaskKindEditState(
                TryGetLong(row.GetValue("task_kind.id")) ?? TryGetLong(row.GetValue("task_kind_id")),
                row.GetValue("task_kind.name")?.ToString(),
                row.GetValue("task_kind.code")?.ToString()),
            ContragentName: row.GetValue("contragent.name")?.ToString(),
            Governmental: TryGetBool(row.GetValue("governmental")),
            IsMultiStage: isMultiStage,
            Stages: stages,
            ContractResponsibles: ReadContractResponsibles(row),
            StagePayment: stagePayment,
            Payment: payment,
            IsFunded: TryGetBool(row.GetValue("is_funded")),
            FundedAt: AppFormatters.ParseDate(row.GetValue("funded_at"))));
    }

    public static ContractEditState CreateNew()
    {
        return new ContractEditState(new ContractEditStateSnapshot(
            Id: 0,
            ListKey: null,
            Name: null,
            Cost: null,
            ExternalNumber: null,
            Status: new StatusEditState(null, null),
            SignedAt: null,
            ClosedAt: null,
            TaskKind: new TaskKindEditState(null, null, null),
            ContragentName: null,
            Governmental: null,
            IsMultiStage: false,
            Stages: [],
            ContractResponsibles: []));
    }

    private static IReadOnlyList<ContractResponsibleEditState> ReadContractResponsibles(TableDataRow row)
    {
        var contractResponsibles = TryGetArray(row, "contract_responsibles")
            ?? throw new InvalidOperationException("Contract edit row must contain contract_responsibles array.");
        return EnumerateObjectArray(contractResponsibles)
            .Select(static responsible =>
            {
                var id = TryGetLong(responsible, "id")
                    ?? throw new InvalidOperationException("Contract responsible edit row must contain id.");
                var employeeId = TryGetLong(responsible, "employee_id")
                    ?? throw new InvalidOperationException("Contract responsible edit row must contain employee_id.");
                var employee = TryGetObject(responsible, "employee")
                    ?? throw new InvalidOperationException("Contract responsible edit row must contain employee.");
                var fullName = TryGetString(employee, "full_name");
                if (string.IsNullOrWhiteSpace(fullName))
                {
                    throw new InvalidOperationException("Contract responsible edit row must contain employee.full_name.");
                }

                return new ContractResponsibleEditState(
                    id,
                    TryGetString(responsible, "list_key"),
                    employeeId,
                    fullName,
                    TryGetBool(employee, "used")
                        ?? throw new InvalidOperationException("Contract responsible edit row must contain employee.used."),
                    TryGetObject(employee, "position") is { } position ? TryGetString(position, "name") : null);
            })
            .ToList();
    }

    private static IReadOnlyList<StageSnapshotEditState> ReadStages(TableDataRow row, bool stagePayment)
    {
        if (!row.Values.TryGetValue("stages", out var stages) || stages.ValueKind != JsonValueKind.Array)
        {
            throw Violation(row, "stages", stages, "Contract.edit stages array");
        }

        return stages.EnumerateArray()
            .Select(stage =>
            {
                if (stage.ValueKind != JsonValueKind.Object
                    || !stage.TryGetProperty("id", out var id)
                    || id.ValueKind != JsonValueKind.Number || !id.TryGetInt64(out _))
                {
                    throw Violation(row, "stages[]", stage, "Stage.card object with bigint id");
                }

                var payment = PaymentEditStateSnapshot.Read(ToTableDataRow(stage), "Stage", stagePayment);
                return new StageSnapshotEditState(
                    Id: id.GetInt64(),
                    StatusId: TryGetLong(TryGetValue(stage, "status_id"))
                        ?? (TryGetObject(stage, "status") is { } status ? TryGetLong(status, "id") : null),
                    StatusName: TryGetObject(stage, "status") is { } statusName
                        ? TryGetString(statusName, "name")
                        : null,
                    Payment: payment);
            })
            .ToList();
    }

    private static decimal? TryGetDecimal(object? value)
    {
        return value switch
        {
            decimal decimalValue => decimalValue,
            long int64Value => int64Value,
            int int32Value => int32Value,
            string text when decimal.TryParse(
                text,
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture,
                out var parsedValue) => parsedValue,
            _ => null
        };
    }

    private static string? NormalizeText(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

public sealed record ContractEditStateSnapshot(
    long Id,
    string? ListKey,
    string? Name,
    decimal? Cost,
    string? ExternalNumber,
    StatusEditState Status,
    DateTimeOffset? SignedAt,
    DateTimeOffset? ClosedAt,
    TaskKindEditState TaskKind,
    string? ContragentName,
    bool? Governmental,
    bool IsMultiStage,
    IReadOnlyList<StageSnapshotEditState> Stages,
    IReadOnlyList<ContractResponsibleEditState> ContractResponsibles,
    bool StagePayment = false,
    PaymentEditStateSnapshot? Payment = null,
    bool? IsFunded = null,
    DateTimeOffset? FundedAt = null);
