namespace CbsContractsDesktopClient.ViewModels.Workflow.EditStates;

public sealed class PaymentEditState : IEditState
{
    public PaymentEditState(PaymentEditStateSnapshot? original)
    {
        Original = original ?? PaymentEditStateSnapshot.Empty;
        ListKey = original is null ? Guid.NewGuid().ToString() : original.ListKey;
        RestoreOriginal();
    }

    public PaymentEditStateSnapshot Original { get; }
    public long? Id => Original.Id;
    public string? ListKey { get; }
    public bool HasPersistedRecord => Id is not null;

    public DateTimeOffset? PaymentAt { get; set; }
    public DateTimeOffset? PrepaymentAt { get; set; }
    public DateTimeOffset? InvoiceAt { get; set; }
    public string? PaymentDeadlineKind { get; set; }
    public int? PaymentDuration { get; set; }
    public DateTimeOffset? PaymentDeadlineAt { get; set; }
    public bool IsFunded { get; set; }
    public DateTimeOffset? FundedAt { get; set; }
    public string? Description { get; set; }

    public DateTimeOffset? BaseDate => PrepaymentAt ?? PaymentAt;

    public bool HasChanges =>
        PaymentAt?.Date != Original.PaymentAt?.Date
        || PrepaymentAt?.Date != Original.PrepaymentAt?.Date
        || InvoiceAt?.Date != Original.InvoiceAt?.Date
        || !string.Equals(PaymentDeadlineKind, Original.PaymentDeadlineKind, StringComparison.Ordinal)
        || PaymentDuration != Original.PaymentDuration
        || PaymentDeadlineAt?.Date != Original.PaymentDeadlineAt?.Date
        || IsFunded != Original.IsFunded
        || FundedAt?.Date != Original.FundedAt?.Date
        || !string.Equals(Description, Original.Description, StringComparison.Ordinal);

    public void RestoreOriginal()
    {
        PaymentAt = Original.PaymentAt;
        PrepaymentAt = Original.PrepaymentAt;
        InvoiceAt = Original.InvoiceAt;
        PaymentDeadlineKind = Original.PaymentDeadlineKind;
        PaymentDuration = Original.PaymentDuration;
        PaymentDeadlineAt = Original.PaymentDeadlineAt;
        IsFunded = Original.IsFunded;
        FundedAt = Original.FundedAt;
        Description = Original.Description;
    }
}
