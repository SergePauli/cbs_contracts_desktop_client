using System.Text.Json;
using CbsContractsDesktopClient.Models.Data;
using CbsContractsDesktopClient.Models.Table;
using CbsContractsDesktopClient.Shared.Data;
using CbsContractsDesktopClient.ViewModels.Workflow.EditStates;
using Xunit;
using Xunit.Abstractions;

namespace CbsContractsDesktopClient.Tests.Integration;

[Trait("Category", "DevelopmentApi")]
public sealed class PaymentReadApiTests(DevelopmentApiFixture api, ITestOutputHelper output)
    : IClassFixture<DevelopmentApiFixture>
{
    private const int PageSize = 50;
    private static readonly string[] RemovedStageFields =
    [
        "payment_at", "prepayment_at", "invoice_at", "payment_deadline_kind",
        "payment_duration", "payment_deadline_at", "is_funded", "funded_at"
    ];

    [DevelopmentApiFact]
    public async Task Contracts_FirstLazyPage_MatchesStageListAndEditPaymentContract()
    {
        var page = await api.Queries.GetPageAsync<TableDataRow>(FirstPage("Contract", "list"));
        AssertFirstPage(page);
        var ids = page.Items.Select(Id).ToArray();
        var modes = new Dictionary<long, bool>();
        var paymentCount = 0;
        foreach (var row in page.Items)
        {
            var mode = ReadMode(row);
            modes.Add(Id(row), mode);
            Assert.True(row.Values.TryGetValue("is_funded", out var funded), $"Contract {Id(row)} missing is_funded.");
            Assert.True(funded.ValueKind is JsonValueKind.True or JsonValueKind.False
                || (mode && funded.ValueKind == JsonValueKind.Null), $"Contract {Id(row)} invalid is_funded for stage_payment={mode}.");
            Assert.True(row.Values.ContainsKey("funded_at"), $"Contract {Id(row)} missing funded_at.");
            if (PaymentEditStateSnapshot.Read(row, "Contract", mode) is not null)
            {
                paymentCount++;
            }
        }

        foreach (var preset in new[] { "stage", "edit" })
        {
            var rows = await api.Queries.GetDataAsync<TableDataRow>(SameBatch("Contract", preset, ids));
            Assert.Equal(ids.Order(), rows.Select(Id).Order());
            foreach (var row in rows)
            {
                var mode = ReadMode(row);
                Assert.Equal(modes[Id(row)], mode);
                PaymentEditStateSnapshot.Read(row, "Contract", mode);
                if (preset == "edit")
                {
                    var state = ContractEditState.FromRow(row);
                    Assert.NotNull(state);
                    Assert.Equal(mode, state.StagePayment);
                    foreach (var stage in JsonDataReader.EnumerateObjectArray(row, "stages"))
                    {
                        var stageRow = JsonDataReader.ToTableDataRow(stage);
                        AssertStageFields(stageRow);
                        StageEditState.FromRow(stageRow, mode);
                    }
                }
            }
            output.WriteLine($"Contract.{preset}: validated {rows.Count} records from first list batch.");
        }

        output.WriteLine($"Contract.list: count={page.TotalCount}; first batch={ids.Length}; common={modes.Values.Count(m => !m)}; stage={modes.Values.Count(m => m)}; contract payments={paymentCount}.");
        // Other modes/data cases require dedicated fixtures; do not claim coverage if absent.
    }

    [DevelopmentApiFact]
    public async Task Stages_FirstLazyPage_MatchesListAndCardPaymentContract()
    {
        var page = await api.Queries.GetPageAsync<TableDataRow>(FirstPage("Stage", "list"));
        AssertFirstPage(page);
        var modes = new Dictionary<long, bool>();
        var paymentCount = 0;
        foreach (var row in page.Items)
        {
            AssertStageFields(row);
            Assert.True(row.Values.TryGetValue("contract", out var contract)
                && contract.ValueKind == JsonValueKind.Object, $"Stage {Id(row)} missing contract object.");
            var contractRow = JsonDataReader.ToTableDataRow(contract);
            var mode = ReadMode(contractRow);
            modes.Add(Id(row), mode);
            PaymentEditStateSnapshot.Read(contractRow, "Contract", mode);
            var state = StageEditState.FromRow(row, mode);
            if (state.Original.Payment is not null)
            {
                paymentCount++;
            }
        }

        var ids = page.Items.Select(Id).ToArray();
        var cards = await api.Queries.GetDataAsync<TableDataRow>(SameBatch("Stage", "card", ids));
        Assert.Equal(ids.Order(), cards.Select(Id).Order());
        foreach (var row in cards)
        {
            AssertStageFields(row);
            StageEditState.FromRow(row, modes[Id(row)]);
        }
        output.WriteLine($"Stage.list/card: count={page.TotalCount}; first batch={ids.Length}; stage payments={paymentCount}; all records validated.");
    }

    private static DataQueryRequest FirstPage(string model, string preset) => new()
    {
        Model = model, Preset = preset, Offset = 0, Limit = PageSize, Sorts = ["id desc"]
    };

    private static DataQueryRequest SameBatch(string model, string preset, long[] ids) => new()
    {
        Model = model, Preset = preset, Offset = 0, Limit = PageSize, Sorts = ["id desc"],
        Filters = new Dictionary<string, object?> { ["id__in"] = ids }
    };

    private static void AssertFirstPage(DataQueryPage<TableDataRow> page)
    {
        Assert.True(page.TotalCount > 0, "Development dataset is empty; cannot verify the new read format.");
        Assert.Equal(Math.Min(PageSize, page.TotalCount), page.Items.Count);
        Assert.Equal(page.Items.Count, page.Items.Select(Id).Distinct().Count());
    }

    private static bool ReadMode(TableDataRow contract)
    {
        Assert.True(contract.Values.TryGetValue("stage_payment", out var mode)
            && mode.ValueKind is JsonValueKind.True or JsonValueKind.False,
            $"Contract {Id(contract)} missing boolean stage_payment.");
        return mode.GetBoolean();
    }

    private static long Id(TableDataRow row) => row.Values["id"].GetInt64();

    private static void AssertStageFields(TableDataRow row)
    {
        foreach (var field in RemovedStageFields)
        {
            Assert.False(row.Values.ContainsKey(field), $"Stage {Id(row)} still contains removed flat field {field}.");
        }
    }
}
