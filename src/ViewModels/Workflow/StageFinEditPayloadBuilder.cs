using CbsContractsDesktopClient.Models.References;
using CbsContractsDesktopClient.Shared.Data;
using CbsContractsDesktopClient.ViewModels.Workflow.EditStates;
using static CbsContractsDesktopClient.Shared.Formatting.AppFormatters;

namespace CbsContractsDesktopClient.ViewModels.Workflow;

public sealed record StageFinEditPayloadInput(
    long Id,
    string? ListKey,
    long? StatusId,
    PaymentEditState Payment,
    DateTimeOffset? StartAt,
    DateTimeOffset? DeadlineAt,
    string? Comment,
    int? ProfileId);

public static class StageFinEditPayloadBuilder
{
    public static IReadOnlyDictionary<string, object?> BuildForUpdate(
        StageEditState state,
        string? comment,
        int? profileId)
    {
        ArgumentNullException.ThrowIfNull(state);

        var request = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["id"] = state.Id
        };

        if (!string.IsNullOrWhiteSpace(state.ListKey))
        {
            request["list_key"] = state.ListKey;
        }

        AppendChangedLong(request, "status_id", state.Original.Status.Id, state.Status.Id);
        AppendChangedDate(request, "start_at", state.Original.StartAt, state.StartAt);
        AppendChangedDate(request, "deadline_at", state.Original.DeadlineAt, state.DeadlineAt);

        var payment = PaymentEditPayloadBuilder.Build(state.Payment);
        if (payment.Count > 0)
        {
            request["payment_attributes"] = payment;
        }

        StageEditPayloadBuilderHelpers.AppendCommentAttributes(request, comment, profileId);

        return request;
    }

    public static IReadOnlyDictionary<string, object?> BuildForUpdate(
        TableDataRow sourceRow,
        StageFinEditPayloadInput input)
    {
        ArgumentNullException.ThrowIfNull(sourceRow);
        ArgumentNullException.ThrowIfNull(input);

        var request = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
        {
            ["id"] = input.Id
        };

        if (!string.IsNullOrWhiteSpace(input.ListKey))
        {
            request["list_key"] = input.ListKey;
        }

        AppendChangedLong(request, sourceRow, "status_id", input.StatusId, "status.id");
        AppendChangedDate(request, sourceRow, "start_at", input.StartAt);
        AppendChangedDate(request, sourceRow, "deadline_at", input.DeadlineAt);

        var payment = PaymentEditPayloadBuilder.Build(input.Payment);
        if (payment.Count > 0)
        {
            request["payment_attributes"] = payment;
        }

        StageEditPayloadBuilderHelpers.AppendCommentAttributes(
            request,
            input.Comment,
            input.ProfileId);

        return request;
    }

    private static void AppendChangedLong(
        IDictionary<string, object?> request,
        TableDataRow sourceRow,
        string key,
        long? value,
        string fallbackKey)
    {
        var originalValue = JsonDataReader.TryGetLong(sourceRow.GetValue(key))
            ?? JsonDataReader.TryGetLong(sourceRow.GetValue(fallbackKey));
        if (originalValue != value)
        {
            request[key] = value;
        }
    }

    private static void AppendChangedLong(
        IDictionary<string, object?> request,
        string key,
        long? originalValue,
        long? value)
    {
        if (originalValue != value)
        {
            request[key] = value;
        }
    }

    private static void AppendChangedDate(
        IDictionary<string, object?> request,
        TableDataRow sourceRow,
        string key,
        DateTimeOffset? value)
    {
        var originalValue = ToDateOnly(ParseDate(sourceRow.GetValue(key)));
        var currentValue = ToDateOnly(value);
        if (originalValue != currentValue)
        {
            request[key] = FormatDate(value);
        }
    }

    private static void AppendChangedDate(
        IDictionary<string, object?> request,
        string key,
        DateTimeOffset? originalValue,
        DateTimeOffset? value)
    {
        var originalDate = ToDateOnly(originalValue);
        var currentDate = ToDateOnly(value);
        if (originalDate != currentDate)
        {
            request[key] = FormatDate(value);
        }
    }

    private static DateOnly? ToDateOnly(DateTimeOffset? value)
    {
        return value is null
            ? null
            : DateOnly.FromDateTime(value.Value.Date);
    }
}
