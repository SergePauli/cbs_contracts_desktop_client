using System.Text.Json;
using CbsContractsDesktopClient.Models.References;
using CbsContractsDesktopClient.ViewModels.Workflow;
using CbsContractsDesktopClient.ViewModels.Workflow.EditStates;
using Xunit;

namespace CbsContractsDesktopClient.Tests;

public sealed class ContractEditStateTests
{
    public static IEnumerable<object[]> ContractStatuses =>
        WorkflowStatusIds.ContractStatusIds.Select(id => new object[] { id });

    [Theory]
    [MemberData(nameof(ContractStatuses))]
    public void StatusTransitions_ReturnOnlyAllowedContractStatuses(long originalStatusId)
    {
        var state = ContractEditState.FromRow(CreateRow(
            ("id", 20L), ("status_id", originalStatusId), ("status.name", $"Status {originalStatusId}")))!;
        var closedAt = new DateTimeOffset(2026, 10, 2, 0, 0, 0, TimeSpan.Zero);

        state.ApplyClosedStatusPreview(closedAt);

        Assert.Equal(WorkflowStatusIds.Closed, state.Status.Id);
        Assert.Contains(state.Status.Id!.Value, WorkflowStatusIds.ContractStatusIds);
        Assert.Equal(closedAt, state.ClosedAt);

        state.RestoreStatusPreview();

        Assert.Equal(originalStatusId, state.Status.Id);
        Assert.Contains(state.Status.Id!.Value, WorkflowStatusIds.ContractStatusIds);
        Assert.Null(state.ClosedAt);

        state.ApplyClosedStatusPreview(closedAt);
        state.RestoreOriginal();

        Assert.Equal(originalStatusId, state.Status.Id);
        Assert.Contains(state.Status.Id!.Value, WorkflowStatusIds.ContractStatusIds);
        Assert.Null(state.ClosedAt);
    }

    [Fact]
    public void FromRow_RequiresContractStatusId()
    {
        var row = CreateRow(
            ("id", 20L),
            ("name", "12/26/001"),
            ("status.name", "Draft"),
            ("task_kind.name", "Task"));

        var exception = Assert.Throws<InvalidOperationException>(() => ContractEditState.FromRow(row));

        Assert.Equal("Contract edit row must contain status_id or status.id.", exception.Message);
    }

    [Fact]
    public void FromRow_RequiresContractStatusName()
    {
        var row = CreateRow(
            ("id", 20L),
            ("name", "12/26/001"),
            ("status_id", 0L),
            ("task_kind.name", "Договор"));

        var exception = Assert.Throws<InvalidOperationException>(() => ContractEditState.FromRow(row));

        Assert.Equal("Contract edit row must contain status.name.", exception.Message);
    }

    [Fact]
    public void FromRow_KeepsRequiredContractStatusForDirectDialogDisplay()
    {
        var row = CreateRow(
            ("id", 20L),
            ("name", "12/26/001"),
            ("status_id", 0L),
            ("status.name", "В проекте"),
            ("task_kind.name", "Договор"));

        var state = ContractEditState.FromRow(row);

        Assert.NotNull(state);
        Assert.Equal(0L, state!.Status.Id);
        Assert.Equal("В проекте", state.Status.Name);
    }

    [Fact]
    public void GetSectionTitle_UsesContractNameAndTaskKindName()
    {
        var row = CreateRow(
            ("id", 20L),
            ("name", "12/26/001"),
            ("status_id", 0L),
            ("status.name", "Draft"),
            ("task_kind.name", "Task"));

        var state = ContractEditState.FromRow(row);

        Assert.NotNull(state);
        var title = state!.GetSectionTitle();
        Assert.Contains("12/26/001", title);
        Assert.Contains("Task", title);
    }

    [Fact]
    public void FromRow_ReadsContractResponsibleEmployeeFullName()
    {
        var row = CreateRow(
            ("id", 20L),
            ("status_id", 1L),
            ("status.name", "Подписан"),
            ("contract_responsibles", new object[]
            {
                new
                {
                    id = 41L,
                    list_key = "responsible-41",
                    employee_id = 101L,
                    employee = new { used = true, full_name = "Иванов Иван Иванович" }
                }
            }));

        var state = ContractEditState.FromRow(row)!;

        var responsible = Assert.Single(state.ContractResponsibles);
        Assert.Equal(41L, responsible.Id);
        Assert.Equal("responsible-41", responsible.ListKey);
        Assert.Equal(101L, responsible.EmployeeId);
        Assert.Equal("Иванов Иван Иванович", responsible.FullName);
    }

    [Fact]
    public void FromRow_RejectsContractResponsibleWithoutEmployeeFullName()
    {
        var row = CreateRow(
            ("id", 20L),
            ("status_id", 1L),
            ("status.name", "Подписан"),
            ("contract_responsibles", new object[]
            {
                new
                {
                    id = 41L,
                    employee_id = 101L,
                    employee = new { name = "Иванов И.И." }
                }
            }));

        var exception = Assert.Throws<InvalidOperationException>(() => ContractEditState.FromRow(row));

        Assert.Equal("Contract responsible edit row must contain employee.full_name.", exception.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FromRow_PreservesResponsibleEmploymentStatusAndPosition(bool used)
    {
        var row = CreateRow(("id", 20L), ("status_id", 1L), ("status.name", "Подписан"), ("contract_responsibles", new object[]
        {
            new { id = 41L, employee_id = 101L, employee = new
            {
                full_name = "Иванов Иван Иванович", used,
                position = new { name = "Начальник отдела снабжения" }
            } }
        }));

        var responsible = Assert.Single(ContractEditState.FromRow(row)!.ContractResponsibles);

        Assert.Equal(used, responsible.IsUsed);
        Assert.Equal("Начальник отдела снабжения", responsible.PositionName);
        Assert.Equal(101L, responsible.EmployeeId);
        Assert.Equal(41L, responsible.Id);
    }

    [Fact]
    public void FromRow_RejectsResponsibleWithoutExplicitEmploymentStatus()
    {
        var row = CreateRow(("id", 20L), ("status_id", 1L), ("status.name", "Подписан"), ("contract_responsibles", new object[]
        {
            new { id = 41L, employee_id = 101L, employee = new { full_name = "Иванов" } }
        }));

        var error = Assert.Throws<InvalidOperationException>(() => ContractEditState.FromRow(row));
        Assert.Equal("Contract responsible edit row must contain employee.used.", error.Message);
    }

    [Fact]
    public void FinancialComment_UsesContractNestedAttributesWithoutCreatingPayment()
    {
        var state = Assert.IsType<ContractEditState>(ContractEditState.FromRow(CreateRow(
            ("id", 20L), ("status_id", 1L), ("status.name", "Подписан"), ("stage_payment", false))));

        var payload = state.BuildFinancialPayload(null, "  Комментарий об оплате  ", 99);

        Assert.Equal(20L, payload["id"]);
        var comment = Assert.Single(Assert.IsType<Dictionary<string, object?>[]>(payload["comments_attributes"]));
        Assert.Equal("Комментарий об оплате", comment["content"]);
        Assert.Equal(99, comment["profile_id"]);
        Assert.DoesNotContain("payment_attributes", payload.Keys);
        Assert.False(state.Payment.HasChanges);
    }

    private static TableDataRow CreateRow(params (string Key, object? Value)[] values)
    {
        var rowValues = values.ToDictionary(
            static value => value.Key,
            static value => JsonSerializer.SerializeToElement(value.Value));
        rowValues.TryAdd("stages", JsonSerializer.SerializeToElement(Array.Empty<object>()));
        rowValues.TryAdd("stage_payment", JsonSerializer.SerializeToElement(true));
        rowValues.TryAdd("is_funded", JsonSerializer.SerializeToElement(false));
        rowValues.TryAdd("funded_at", JsonSerializer.SerializeToElement<object?>(null));
        rowValues.TryAdd("payment", JsonSerializer.SerializeToElement<object?>(null));
        rowValues.TryAdd("contract_responsibles", JsonSerializer.SerializeToElement(Array.Empty<object>()));
        return new TableDataRow
        {
            Values = rowValues
        };
    }
}
