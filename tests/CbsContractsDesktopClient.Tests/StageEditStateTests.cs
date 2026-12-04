using System.Text.Json;
using CbsContractsDesktopClient.Models.References;
using CbsContractsDesktopClient.ViewModels.Workflow;
using CbsContractsDesktopClient.ViewModels.Workflow.EditStates;
using Xunit;

namespace CbsContractsDesktopClient.Tests;

public sealed class StageEditStateTests
{
    [Fact]
    public void GetSectionTitle_ReturnsSimpleTitleForSingleStageContract()
    {
        var stage = StageEditState.FromRow(CreateStageRow(
            ("id", 10L),
            ("priority", 0),
            ("task_kind.name", "Поставка"),
            ("cost", 1200m)), stagePayment: true);
        var contract = ContractEditState.FromRow(CreateContractRow(
            ("id", 20L),
            ("name", "12/26/001"),
            ("status_id", 0L),
            ("status.name", "Draft"),
            ("task_kind.name", "Договор"),
            ("multyStage", false)));

        Assert.Equal("Этап", stage.GetSectionTitle(contract));
        Assert.Null(stage.GetSectionTitleAmount(contract));
    }

    [Fact]
    public void GetSectionTitle_ReturnsNumberAndTaskWithAmountForMultistageContract()
    {
        var stage = StageEditState.FromRow(CreateStageRow(
            ("id", 10L),
            ("priority", 1),
            ("task_kind.name", "Поставка"),
            ("cost", 1200m)), stagePayment: true);
        var contract = ContractEditState.FromRow(CreateContractRow(
            ("id", 20L),
            ("name", "12/26/001"),
            ("status_id", 0L),
            ("status.name", "Draft"),
            ("task_kind.name", "Договор"),
            ("multyStage", true)));

        Assert.Equal("Этап 01 Поставка", stage.GetSectionTitle(contract));
        Assert.Contains("1", stage.GetSectionTitleAmount(contract));
        Assert.Contains("руб", stage.GetSectionTitleAmount(contract));
    }

    [Fact]
    public void ApplyStatusAfterContractSigned_FillsEmptyStatusForNonPaymentStage()
    {
        var stage = StageEditState.FromRow(CreateStageRow(
            ("id", 101L),
            ("status_id", null),
            ("deadline_kind", StageDeadlineBusinessRules.DeadlineWorkingDays)), stagePayment: true);

        var changed = stage.ApplyStatusAfterContractSigned();

        Assert.True(changed);
        Assert.Equal(WorkflowStatusIds.InProgress, stage.Status.Id);
        Assert.Equal("В работе", stage.Status.Name);
        Assert.Empty(stage.Comment);
    }

    [Fact]
    public void ApplyStatusAfterContractSigned_PreservesExistingStatus()
    {
        var stage = StageEditState.FromRow(CreateStageRow(
            ("id", 102L),
            ("status_id", WorkflowStatusIds.Frozen),
            ("status.name", "Заморожен"),
            ("deadline_kind", StageDeadlineBusinessRules.DeadlineWorkingDays)), stagePayment: true);

        var changed = stage.ApplyStatusAfterContractSigned();

        Assert.False(changed);
        Assert.Equal(WorkflowStatusIds.Frozen, stage.Status.Id);
        Assert.Equal("Заморожен", stage.Status.Name);
        Assert.Empty(stage.Comment);
    }

    [Theory]
    [InlineData(StageDeadlineBusinessRules.DeadlineCalendarPrepayment)]
    [InlineData(StageDeadlineBusinessRules.DeadlineWorkingPrepayment)]
    public void ApplyStatusAfterContractSigned_PreservesEmptyStatusForPrepaymentMode(string deadlineKind)
    {
        var stage = StageEditState.FromRow(CreateStageRow(
            ("id", 103L),
            ("status_id", null),
            ("deadline_kind", deadlineKind)), stagePayment: true);

        var changed = stage.ApplyStatusAfterContractSigned();

        Assert.False(changed);
        Assert.Null(stage.Status.Id);
        Assert.Empty(stage.Comment);
    }

    public static IEnumerable<object?[]> StageStatusTransitions()
    {
        foreach (var statusId in WorkflowStatusIds.StageStatusIds.Select(id => (long?)id).Prepend(null))
        foreach (var deadlineKind in new[]
        {
            StageDeadlineBusinessRules.DeadlineWorkingDays,
            StageDeadlineBusinessRules.DeadlineCalendarDays,
            StageDeadlineBusinessRules.DeadlineCalendarPlan,
            StageDeadlineBusinessRules.DeadlineCalendarPrepayment,
            StageDeadlineBusinessRules.DeadlineWorkingPrepayment
        })
        {
            yield return [statusId, deadlineKind];
        }
    }

    [Theory]
    [MemberData(nameof(StageStatusTransitions))]
    public void ApplyStatusAfterContractSigned_ReturnsOnlyAllowedStageStatus(long? statusId, string deadlineKind)
    {
        var stage = StageEditState.FromRow(CreateStageRow(
            ("id", 106L), ("status_id", statusId), ("deadline_kind", deadlineKind)), stagePayment: true);
        var shouldChange = statusId is null
            && deadlineKind is not (StageDeadlineBusinessRules.DeadlineCalendarPrepayment
                or StageDeadlineBusinessRules.DeadlineWorkingPrepayment);

        var changed = stage.ApplyStatusAfterContractSigned();

        Assert.Equal(shouldChange, changed);
        Assert.Equal(shouldChange ? WorkflowStatusIds.InProgress : statusId, stage.Status.Id);
        if (stage.Status.Id is long resultId)
        {
            Assert.Contains(resultId, WorkflowStatusIds.StageStatusIds);
        }
    }

    [Theory]
    [MemberData(nameof(StageStatusTransitions))]
    public void ApplyInProgressAfterPayment_ReturnsOnlyAllowedStageStatus(long? statusId, string deadlineKind)
    {
        foreach (var paymentAt in new DateTimeOffset?[] { null, new(2026, 10, 2, 0, 0, 0, TimeSpan.Zero) })
        foreach (var prepaymentAt in new DateTimeOffset?[] { null, new(2026, 10, 1, 0, 0, 0, TimeSpan.Zero) })
        {
            var stage = StageEditState.FromRow(CreateStageRow(
                ("id", 107L), ("status_id", statusId), ("deadline_kind", deadlineKind)), stagePayment: true);
            var shouldChange = statusId is null
                && deadlineKind is (StageDeadlineBusinessRules.DeadlineCalendarPrepayment
                    or StageDeadlineBusinessRules.DeadlineWorkingPrepayment)
                && (paymentAt ?? prepaymentAt) is not null;

            var changed = stage.ApplyInProgressAfterPayment(paymentAt, prepaymentAt);

            Assert.Equal(shouldChange, changed);
            Assert.Equal(shouldChange ? WorkflowStatusIds.InProgress : statusId, stage.Status.Id);
            if (stage.Status.Id is long resultId)
            {
                Assert.Contains(resultId, WorkflowStatusIds.StageStatusIds);
            }
        }
    }

    [Fact]
    public void SetAutomationCauseAudit_ReplacesEntryForSameCauseField()
    {
        var stage = StageEditState.FromRow(CreateStageRow(("id", 105L)), stagePayment: true);

        stage.SetAutomationCauseAudit("payment_at", "Первое изменение", "-", "01.09.2026");
        stage.SetAutomationCauseAudit("payment_at", "Изменены статус и сроки этапа", "-", "02.09.2026");

        var audit = Assert.Single(stage.PendingAuditEntries);
        Assert.Equal("Stage", audit.AuditableType);
        Assert.Equal(105L, audit.AuditableId);
        Assert.Equal("payment_at", audit.AuditableField);
        Assert.Equal("updated", audit.Action);
        Assert.Equal("Изменены статус и сроки этапа", audit.Detail);
        Assert.Equal("-", audit.Before);
        Assert.Equal("02.09.2026", audit.After);
    }

    [Theory]
    [InlineData("calendar_prepayment", 3)]
    [InlineData("working_prepayment", 2)]
    public void PaymentDependencies_RecalculateAndUndoUnsavedStatus(string deadlineKind, int deadlineOffset)
    {
        var stage = StageEditState.FromRow(CreateStageRow(
            ("id", 105L), ("deadline_kind", deadlineKind), ("duration", 3)), stagePayment: false);
        var payment = new PaymentEditState(null);
        var paidAt = new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero);
        payment.PaymentAt = paidAt;

        stage.UpdatePaymentDependencies(payment, []);

        Assert.Equal(paidAt, stage.StartAt);
        Assert.Equal(paidAt.Date.AddDays(deadlineOffset), stage.DeadlineAt?.Date);
        Assert.Equal(WorkflowStatusIds.InProgress, stage.Status.Id);

        payment.PaymentAt = null;
        stage.UpdatePaymentDependencies(payment, []);

        Assert.Equal(stage.Original.StartAt, stage.StartAt);
        Assert.Equal(stage.Original.DeadlineAt, stage.DeadlineAt);
        Assert.Equal(stage.Original.Status, stage.Status);
        Assert.False(stage.HasChanges);
    }

    [Fact]
    public void PaymentDependencies_PreferPrepaymentAndPreserveSavedStatus()
    {
        var stage = StageEditState.FromRow(CreateStageRow(
            ("id", 105L), ("deadline_kind", "calendar_prepayment"), ("duration", 3),
            ("status_id", WorkflowStatusIds.Done), ("status.name", "Выполнено")), stagePayment: false);
        var paidAt = new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero);
        var payment = new PaymentEditState(null) { PaymentAt = paidAt, PrepaymentAt = paidAt.AddDays(-2) };

        stage.UpdatePaymentDependencies(payment, []);
        Assert.Equal(payment.PrepaymentAt, stage.StartAt);

        payment.PrepaymentAt = null;
        stage.UpdatePaymentDependencies(payment, []);
        Assert.Equal(paidAt, stage.StartAt);

        payment.PaymentAt = null;
        stage.UpdatePaymentDependencies(payment, []);
        Assert.Equal(WorkflowStatusIds.Done, stage.Status.Id);
    }

    private static TableDataRow CreateStageRow(params (string Key, object? Value)[] values)
    {
        return CreateRow([("payment", null), .. values]);
    }

    private static TableDataRow CreateContractRow(params (string Key, object? Value)[] values)
    {
        return CreateRow([.. values, ("stages", Array.Empty<object>()), ("stage_payment", true), ("is_funded", false), ("funded_at", null), ("payment", null), ("contract_responsibles", Array.Empty<object>())]);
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
