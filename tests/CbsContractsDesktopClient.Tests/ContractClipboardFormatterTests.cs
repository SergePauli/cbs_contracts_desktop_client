using System.Text.Json;
using CbsContractsDesktopClient.Models.References;
using CbsContractsDesktopClient.ViewModels.Workflow;
using CbsContractsDesktopClient.ViewModels.Workflow.EditStates;
using Xunit;

namespace CbsContractsDesktopClient.Tests;

public sealed class ContractClipboardFormatterTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BuildForContract_UsesInternalNumberWhenExternalNumberIsBlank(string? externalNumber)
    {
        var contract = CreateContractState(null);
        contract.ExternalNumber = externalNumber;
        var text = ContractClipboardFormatter.BuildForContract(
            contract, RevisionEditState.CreateNew(0, "Договор"), []);

        Assert.StartsWith("ООО Ромашка Договор № 26/001/20", text);
    }

    [Fact]
    public void BuildForStage_UsesRevisionDescriptionDatesAndResponsibleFullNames()
    {
        var contract = CreateContractState(signedAt: "Sun May 03 2026");
        var revision = RevisionEditState.CreateNew(0, "Договор поставки");
        var stage = StageEditState.FromRow(CreateRow(
            ("id", 501L),
            ("start_at", "Mon May 04 2026"),
            ("deadline_at", "Thu May 14 2026")), stagePayment: true);

        var text = ContractClipboardFormatter.BuildForStage(contract, revision, stage);

        Assert.Equal(
            $"ООО Ромашка Договор поставки № EXT-77 от 03.05.2026 | работы проводятся с 04.05.2026 до 14.05.2026{Environment.NewLine}"
            + "Иванов Иван Иванович, Петров Пётр Петрович",
            text);
    }

    [Fact]
    public void BuildForContract_WithoutSignedDate_OmitsDatePrefix()
    {
        var contract = CreateContractState(signedAt: null);
        var revision = RevisionEditState.CreateNew(0, "Дополнительное соглашение");

        var text = ContractClipboardFormatter.BuildForContract(contract, revision, []);

        Assert.Equal(
            $"ООО Ромашка Дополнительное соглашение № EXT-77{Environment.NewLine}"
            + $"Иванов Иван Иванович{Environment.NewLine}Петров Пётр Петрович",
            text);
        Assert.DoesNotContain(" от ", text);
        Assert.DoesNotContain("Ошибочный тип", text);
    }

    [Fact]
    public void BuildForContract_IncludesOnlyResponsibleContactsAndKeepsSeparateLines()
    {
        var text = ContractClipboardFormatter.BuildForContract(
            CreateContractState(null), RevisionEditState.CreateNew(0, "Договор"),
            [
                new EmployeeBoxItem { Id = 999, Contacts = ["unrelated@example.com"] },
                new EmployeeBoxItem { Id = 102, Contacts = [] },
                new EmployeeBoxItem { Id = 101, Contacts = ["ivan@example.com", "+7 999 123 45 67"] }
            ]);

        Assert.EndsWith(
            $"Иванов Иван Иванович: ivan@example.com, +7 999 123 45 67{Environment.NewLine}Петров Пётр Петрович",
            text);
        Assert.DoesNotContain("unrelated@example.com", text);
    }

    private static ContractEditState CreateContractState(string? signedAt)
    {
        return ContractEditState.FromRow(CreateRow(
            ("id", 77L),
            ("name", "26/001/20"),
            ("status_id", 1L),
            ("status.name", "Подписан"),
            ("contragent.name", "ООО Ромашка"),
            ("task_kind.name", "Ошибочный тип"),
            ("external_number", "EXT-77"),
            ("signed_at", signedAt),
            ("contract_responsibles", new object[]
            {
                new
                {
                    id = 41L,
                    employee_id = 101L,
                    employee = new { used = true, full_name = "Иванов Иван Иванович" }
                },
                new
                {
                    id = 42L,
                    employee_id = 102L,
                    employee = new { used = true, full_name = "Петров Пётр Петрович" }
                }
            })))!;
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
        return new TableDataRow { Values = rowValues };
    }
}
