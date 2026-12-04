using System.Text.Json;
using CbsContractsDesktopClient.Models.References;
using CbsContractsDesktopClient.ViewModels.Workflow;
using CbsContractsDesktopClient.ViewModels.Workflow.EditStates;
using Xunit;

namespace CbsContractsDesktopClient.Tests;

public sealed class StageFinEditPayloadBuilderTests
{
    [Fact]
    public void BuildForUpdate_SerializesOnlyChangedFinancialFieldsAndComment()
    {
        var sourceRow = CreateRow(
            ("id", 15L),
            ("list_key", "stage-key"),
            ("status_id", 2L),
            ("start_at", null),
            ("deadline_at", null),
            ("payment", new
            {
                id = 77L,
                list_key = "757c3799-6a01-4187-bb30-7b6c17ad1e18",
                payment_at = (string?)null,
                prepayment_at = (string?)null,
                invoice_at = "Tue May 12 2026",
                funded_at = (string?)null,
                is_funded = false,
                payment_deadline_kind = (string?)null,
                payment_duration = (int?)null,
                payment_deadline_at = (string?)null,
                description = (string?)null
            }));

        var payload = StageFinEditPayloadBuilder.BuildForUpdate(
            sourceRow,
            new StageFinEditPayloadInput(
                Id: 15L,
                ListKey: "stage-key",
                StatusId: 2L,
                Payment: new PaymentEditState(PaymentEditStateSnapshot.Read(sourceRow, "Stage", true))
                {
                    PaymentAt = new DateTimeOffset(2026, 5, 14, 0, 0, 0, TimeSpan.Zero),
                    InvoiceAt = new DateTimeOffset(2026, 5, 12, 0, 0, 0, TimeSpan.Zero),
                    FundedAt = new DateTimeOffset(2026, 5, 15, 0, 0, 0, TimeSpan.Zero),
                    IsFunded = true
                },
                StartAt: null,
                DeadlineAt: null,
                Comment: " paid ",
                ProfileId: 7));

        Assert.Equal(15L, payload["id"]);
        Assert.Equal("stage-key", payload["list_key"]);
        Assert.False(payload.ContainsKey("status_id"));
        var payment = Assert.IsType<Dictionary<string, object?>>(payload["payment_attributes"]);
        Assert.Equal(77L, payment["id"]);
        Assert.Equal("757c3799-6a01-4187-bb30-7b6c17ad1e18", payment["list_key"]);
        Assert.Equal("Thu May 14 2026", payment["payment_at"]);
        Assert.False(payment.ContainsKey("invoice_at"));
        Assert.Equal("Fri May 15 2026", payment["funded_at"]);
        Assert.Equal(true, payment["is_funded"]);
        Assert.DoesNotContain("payment_at", payload.Keys);
        Assert.DoesNotContain("funded_at", payload.Keys);
        Assert.DoesNotContain("is_funded", payload.Keys);
        var comments = Assert.IsType<Dictionary<string, object?>[]>(payload["comments_attributes"]);
        Assert.Equal("paid", comments[0]["content"]);
        Assert.Equal(7, comments[0]["profile_id"]);
    }

    private static TableDataRow CreateRow(params (string Key, object? Value)[] values)
    {
        return new TableDataRow
        {
            Values = values.ToDictionary(
                static value => value.Key,
                static value => JsonSerializer.SerializeToElement(value.Value))
        };
    }
}
