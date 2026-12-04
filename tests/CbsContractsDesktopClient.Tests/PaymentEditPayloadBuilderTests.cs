using CbsContractsDesktopClient.ViewModels.Workflow.EditStates;
using Xunit;

namespace CbsContractsDesktopClient.Tests;

public sealed class PaymentEditPayloadBuilderTests
{
    [Fact]
    public void EmptyEditor_DoesNotCreatePayment()
    {
        var state = new PaymentEditState(null);
        Assert.False(state.HasPersistedRecord);
        Assert.False(state.HasChanges);
        Assert.Empty(PaymentEditPayloadBuilder.Build(state));
    }

    [Fact]
    public void NewInvoice_ExplicitlySendsFalseFundingFlag_WithoutActualPaymentDate()
    {
        var state = new PaymentEditState(null)
        {
            InvoiceAt = new DateTimeOffset(2026, 10, 27, 0, 0, 0, TimeSpan.Zero)
        };
        var payload = PaymentEditPayloadBuilder.Build(state);
        Assert.Equal(3, payload.Count);
        Assert.Equal(state.ListKey, payload["list_key"]);
        Assert.Equal("Tue Oct 27 2026", payload["invoice_at"]);
        Assert.Equal(false, payload["is_funded"]);
        Assert.DoesNotContain("id", payload.Keys);
        Assert.DoesNotContain("payment_at", payload.Keys);
        Assert.False(state.HasPersistedRecord);
        Assert.Null(state.Original.InvoiceAt);
    }
}
