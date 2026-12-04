using static CbsContractsDesktopClient.Shared.Formatting.AppFormatters;

namespace CbsContractsDesktopClient.ViewModels.Workflow.EditStates;

public static class PaymentEditPayloadBuilder
{
    public static Dictionary<string, object?> Build(PaymentEditState state)
    {
        var payload = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (!state.HasChanges)
        {
            return payload;
        }

        if (state.HasPersistedRecord)
        {
            payload["id"] = state.Id;
        }

        if (state.ListKey is not null)
        {
            payload["list_key"] = state.ListKey;
        }

        var original = state.Original;
        AppendChange(payload, "payment_at", FormatDate(original.PaymentAt), FormatDate(state.PaymentAt));
        AppendChange(payload, "prepayment_at", FormatDate(original.PrepaymentAt), FormatDate(state.PrepaymentAt));
        AppendChange(payload, "invoice_at", FormatDate(original.InvoiceAt), FormatDate(state.InvoiceAt));
        AppendChange(payload, "payment_deadline_kind", original.PaymentDeadlineKind, state.PaymentDeadlineKind);
        AppendChange(payload, "payment_duration", original.PaymentDuration, state.PaymentDuration);
        AppendChange(payload, "payment_deadline_at", FormatDate(original.PaymentDeadlineAt), FormatDate(state.PaymentDeadlineAt));
        if (!state.HasPersistedRecord || original.IsFunded != state.IsFunded)
        {
            payload["is_funded"] = state.IsFunded;
        }
        AppendChange(payload, "funded_at", FormatDate(original.FundedAt), FormatDate(state.FundedAt));
        AppendChange(payload, "description", original.Description, state.Description);
        return payload;
    }

    private static void AppendChange(IDictionary<string, object?> payload, string field, object? original, object? value)
    {
        if (!Equals(original, value))
        {
            payload[field] = value;
        }
    }
}
