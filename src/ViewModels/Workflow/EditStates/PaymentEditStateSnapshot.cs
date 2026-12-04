using System.Text.Json;
using CbsContractsDesktopClient.Shared.Formatting;

namespace CbsContractsDesktopClient.ViewModels.Workflow.EditStates;

public sealed record PaymentEditStateSnapshot(
    long? Id,
    string? ListKey,
    DateTimeOffset? PaymentAt,
    DateTimeOffset? PrepaymentAt,
    DateTimeOffset? InvoiceAt,
    string? PaymentDeadlineKind,
    int? PaymentDuration,
    DateTimeOffset? PaymentDeadlineAt,
    bool IsFunded,
    DateTimeOffset? FundedAt,
    string? Description)
{
    // Editor baseline for an absent record; Read still requires a persisted positive id.
    internal static PaymentEditStateSnapshot Empty { get; } = new(
        null, null, null, null, null, null, null, null, false, null, null);

    public static PaymentEditStateSnapshot? Read(TableDataRow owner, string model, bool stagePayment)
    {
        InvalidOperationException Invalid(string field, JsonElement value, string expected) =>
            new($"{model} id={owner.GetValue("id")}: payment API contract violation at {field}; value={value}; stage_payment={stagePayment}; expected {expected}.");

        if (!owner.Values.TryGetValue("payment", out var payment))
        {
            throw Invalid("payment", payment, "Payment.edit object or explicit null");
        }

        if (payment.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (payment.ValueKind != JsonValueKind.Object)
        {
            throw Invalid("payment", payment, "Payment.edit object or explicit null");
        }

        if ((model == "Contract" && stagePayment) || (model == "Stage" && !stagePayment))
        {
            throw Invalid("payment", payment, "no payment for this owner in the selected mode");
        }

        JsonElement Field(string name)
        {
            if (!payment.TryGetProperty(name, out var value))
            {
                throw Invalid($"payment.{name}", value, "field included in Payment.edit");
            }

            return value;
        }

        string? Text(string name)
        {
            var value = Field(name);
            return value.ValueKind switch
            {
                JsonValueKind.Null => null,
                JsonValueKind.String => value.GetString(),
                _ => throw Invalid($"payment.{name}", value, "string or null")
            };
        }

        DateTimeOffset? Date(string name)
        {
            var text = Text(name);
            return text is null ? null : AppFormatters.ParseDate(text)
                ?? throw Invalid($"payment.{name}", Field(name), "valid calendar date or null");
        }

        var id = Field("id");
        if (id.ValueKind != JsonValueKind.Number || !id.TryGetInt64(out var paymentId) || paymentId <= 0)
        {
            throw Invalid("payment.id", id, "bigint identity");
        }

        var funded = Field("is_funded");
        if (funded.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw Invalid("payment.is_funded", funded, "non-null boolean");
        }

        var duration = Field("payment_duration");
        int? days = null;
        if (duration.ValueKind != JsonValueKind.Null)
        {
            if (duration.ValueKind != JsonValueKind.Number || !duration.TryGetInt32(out var number))
            {
                throw Invalid("payment.payment_duration", duration, "integer or null");
            }
            days = number;
        }

        var listKey = Text("list_key");
        if (listKey is not null && !Guid.TryParse(listKey, out _))
        {
            throw Invalid("payment.list_key", Field("list_key"), "UUID or null");
        }

        var kind = Field("payment_deadline_kind");
        var deadlineKind = kind.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.String => kind.GetString(),
            JsonValueKind.Number when kind.TryGetInt32(out _) => kind.GetRawText(),
            _ => throw Invalid("payment.payment_deadline_kind", kind, "localized enum string, integer or null")
        };

        return new PaymentEditStateSnapshot(paymentId, listKey,
            Date("payment_at"), Date("prepayment_at"), Date("invoice_at"),
            deadlineKind, days, Date("payment_deadline_at"),
            funded.GetBoolean(), Date("funded_at"), Text("description"));
    }

}
