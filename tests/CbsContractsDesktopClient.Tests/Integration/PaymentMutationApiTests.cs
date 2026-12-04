using System.Text;
using System.Text.Json;
using CbsContractsDesktopClient.Models.Data;
using CbsContractsDesktopClient.Models.Table;
using CbsContractsDesktopClient.Shared.Data;
using CbsContractsDesktopClient.ViewModels.Workflow;
using CbsContractsDesktopClient.ViewModels.Workflow.EditStates;
using Xunit;
using Xunit.Abstractions;

namespace CbsContractsDesktopClient.Tests.Integration;

public sealed class DevelopmentApiMutationFactAttribute : FactAttribute
{
    public DevelopmentApiMutationFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("CBS_RUN_DEVELOPMENT_API_TESTS") != "1"
            || Environment.GetEnvironmentVariable("CBS_RUN_DEVELOPMENT_API_MUTATIONS") != "1")
        {
            Skip = "Set CBS_RUN_DEVELOPMENT_API_MUTATIONS=1 to enable payment writes and restoration.";
        }
    }
}

[CollectionDefinition("Development API writes", DisableParallelization = true)]
public sealed class DevelopmentApiWriteCollection;

[Collection("Development API writes")]
[Trait("Category", "DevelopmentApiMutation")]
public sealed class PaymentMutationApiTests(DevelopmentApiFixture api, ITestOutputHelper output)
    : IClassFixture<DevelopmentApiFixture>
{
    private static readonly string[] FinancialFields =
    [
        "payment_at", "prepayment_at", "invoice_at", "payment_deadline_kind",
        "payment_duration", "payment_deadline_at", "is_funded", "funded_at", "description"
    ];

    private sealed record PaymentTarget(long ContractId, string Model, long OwnerId, PaymentEditStateSnapshot Original);

    [DevelopmentApiMutationFact]
    public Task NewContract_CommonPayment_IsCreatedWithoutPaymentDate_AndDeleted() => CreateAndDeleteAsync(false);

    [DevelopmentApiMutationFact]
    public Task NewContract_StagePayment_IsCreatedWithoutPaymentDate_AndDeleted() => CreateAndDeleteAsync(true);

    private async Task CreateAndDeleteAsync(bool stagePayment)
    {
        var templateTarget = await SelectTargetAsync(false);
        var templateRow = await ReadContractAsync(templateTarget.ContractId);
        var template = ContractEditState.FromRow(templateRow)!;
        var contract = ContractEditState.CreateNew();
        contract.StagePayment = stagePayment;
        var stage = StageEditState.CreateNew(0, used: true);
        stage.TaskKind = template.TaskKind;
        stage.Cost = 1m;
        stage.Duration = 1;
        var payment = contract.GetPayment(stage);
        Assert.False(payment.HasPersistedRecord);
        Assert.Empty(PaymentEditPayloadBuilder.Build(payment));
        var expected = ChangedValues(payment.Original) with
        {
            PaymentAt = null, PrepaymentAt = null, FundedAt = null, IsFunded = false
        };
        SetValues(payment, expected);
        var marker = $"API-PAY-{Guid.NewGuid():N}";
        var input = new ContractCommerEditPayloadInput(
            IsCreateMode: true, Id: null, ListKey: null,
            TaskKindId: template.TaskKind.Id,
            Code: template.TaskKind.Code,
            Year: DateTime.Now.Year, Order: null,
            ContragentId: JsonDataReader.TryGetLong(templateRow.GetValue("contragent.id"))
                ?? throw new InvalidOperationException("Creation template must contain contragent.id."),
            StatusId: WorkflowStatusIds.Draft,
            SignedAt: null, Comment: null, Governmental: false,
            ExternalNumber: marker, DeadlineAt: null, ClosedAt: null, ProfileId: null);
        var payload = ContractCommerEditPayloadBuilder.BuildContractPayload(
            new TableDataRow(), contract, input, [stage], [RevisionEditState.CreateNew(0, "Payment API integration")]);
        Assert.Equal(stagePayment, payload["stage_payment"]);
        Assert.Equal(!stagePayment, payload.ContainsKey("payment_attributes"));
        var childPayload = Assert.Single(Assert.IsType<List<Dictionary<string, object?>>>(payload["stages_attributes"]));
        Assert.Equal(stagePayment, childPayload.ContainsKey("payment_attributes"));
        var nested = Assert.IsType<Dictionary<string, object?>>(
            stagePayment ? childPayload["payment_attributes"] : payload["payment_attributes"]);
        Assert.DoesNotContain("id", nested.Keys);
        Assert.DoesNotContain("payment_at", nested.Keys);
        Assert.Equal(false, nested["is_funded"]);
        Assert.Equal(payment.ListKey, nested["list_key"]);
        output.WriteLine($"Creating temporary Contract marker={marker}, stage_payment={stagePayment}; reference ids only from Contract {template.Id}.");

        long? contractId = null;
        long? paymentId = null;
        var stageIds = Array.Empty<long>();
        var failures = new List<Exception>();
        try
        {
            var acknowledgement = await api.Mutations.CreateAsync("Contract", payload);
            contractId = acknowledgement.Values["id"].GetInt64();
            output.WriteLine($"Created Contract {contractId}, marker={marker}.");
            var createdRow = await ReadContractAsync(contractId.Value);
            var rawStages = JsonDataReader.EnumerateObjectArray(createdRow, "stages").ToArray();
            stageIds = rawStages.Select(item => item.GetProperty("id").GetInt64()).ToArray();
            var rawPayment = stagePayment ? Assert.Single(rawStages).GetProperty("payment") : createdRow.Values["payment"];
            paymentId = rawPayment.GetProperty("id").GetInt64();
            var created = ContractEditState.FromRow(createdRow)!;
            Assert.Equal(stagePayment, created.StagePayment);
            Assert.Equal(marker, created.ExternalNumber);
            var createdStage = StageEditState.FromRow(JsonDataReader.ToTableDataRow(
                Assert.Single(JsonDataReader.EnumerateObjectArray(createdRow, "stages"))), stagePayment);
            var actual = created.GetPayment(createdStage);
            Assert.Equal(paymentId, actual.Id);
            Assert.True(actual.HasPersistedRecord);
            Assert.True(paymentId > 0);
            AssertPayment(expected with { Id = paymentId, ListKey = payment.ListKey }, actual.Original);
            Assert.False(actual.HasChanges);
            Assert.Empty(PaymentEditPayloadBuilder.Build(actual));
            Assert.False(stagePayment ? created.Payment.HasPersistedRecord : createdStage.Payment.HasPersistedRecord);
            output.WriteLine($"Verified new Payment {paymentId} for Contract {contractId}: invoice/terms/note saved, payment_at remains null.");
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }
        finally
        {
            try
            {
                // Always locate by the unique creation marker, including a missing/failed acknowledgement.
                var rows = await api.Queries.GetDataAsync<TableDataRow>(new DataQueryRequest
                {
                    Model = "Contract", Preset = "item", Limit = 2,
                    Filters = new Dictionary<string, object?> { ["external_number__eq"] = marker }
                });
                Assert.InRange(rows.Count, 0, 1);
                foreach (var row in rows)
                {
                    var id = row.Values["id"].GetInt64();
                    if (contractId is not null)
                    {
                        Assert.Equal(contractId.Value, id);
                    }
                    await api.Mutations.DeleteAsync("Contract", id);
                    await AssertDeletedAsync("Contract", id);
                    output.WriteLine($"Deleted and verified temporary Contract {id}, marker={marker}.");
                }
                if (contractId is not null)
                {
                    await AssertDeletedAsync("Contract", contractId.Value);
                }
                foreach (var id in stageIds)
                {
                    await AssertDeletedAsync("Stage", id);
                }
                if (paymentId is not null)
                {
                    await AssertDeletedAsync("Payment", paymentId.Value);
                    output.WriteLine($"Verified cascade removal of Payment {paymentId} and {stageIds.Length} stage(s).");
                }
            }
            catch (Exception exception)
            {
                failures.Add(new InvalidOperationException($"Temporary Contract cleanup failed: id={contractId}, marker={marker}.", exception));
            }
        }
        if (failures.Count > 0)
        {
            throw new AggregateException("Payment creation/verification/cleanup failed.", failures);
        }
    }

    private async Task AssertDeletedAsync(string model, long id)
    {
        var rows = await api.Queries.GetDataAsync<TableDataRow>(new DataQueryRequest
        {
            Model = model, Preset = "item", Limit = 1,
            Filters = new Dictionary<string, object?> { ["id__eq"] = id }
        });
        Assert.Empty(rows);
    }

    [DevelopmentApiMutationFact]
    public async Task ContractAndStage_AllPaymentFields_ArePersistedAndRestored()
    {
        var targets = new[] { await SelectTargetAsync(false), await SelectTargetAsync(true) };
        Assert.All(targets, target => Assert.True(
            target.Original.PaymentDeadlineKind is null or "c_plan" or "c_days" or "w_days",
            $"Cannot round-trip enum value '{target.Original.PaymentDeadlineKind}' for Payment {target.Original.Id} without an explicit API mapping."));
        var originalsPath = TestProjectPaths.FromRepositoryRoot("artifacts", $"payment-originals-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.json");
        Directory.CreateDirectory(Path.GetDirectoryName(originalsPath)!);
        await File.WriteAllTextAsync(originalsPath, JsonSerializer.Serialize(targets,
            new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        output.WriteLine($"Original payment values saved: {originalsPath}");

        var expected = targets.Select(target => ChangedValues(target.Original)).ToArray();
        var failures = new List<Exception>();
        try
        {
            for (var index = 0; index < targets.Length; index++)
            {
                var target = targets[index];
                var contract = await ReadContractAsync(target.ContractId);
                AssertPayment(target.Original, ReadPayment(target, contract));
                var payload = BuildOwnerPayload(target, contract, expected[index]);
                AssertPayload(payload, allFields: true);
                output.WriteLine($"Updating {target.Model} {target.OwnerId}, Contract {target.ContractId}, Payment {target.Original.Id}: all 9 financial fields.");
                await api.Mutations.UpdateAsync(target.Model, payload);
            }

            for (var index = 0; index < targets.Length; index++)
            {
                var contract = await ReadContractAsync(targets[index].ContractId);
                AssertPayment(expected[index], ReadPayment(targets[index], contract));
                output.WriteLine($"Verified changed fields: {targets[index].Model} {targets[index].OwnerId}.");
            }
        }
        catch (Exception exception)
        {
            failures.Add(exception);
        }
        finally
        {
            // Attempt both restorations even when a mutation, assertion or the other restoration fails.
            foreach (var target in targets)
            {
                try
                {
                    await RestoreAsync(target);
                }
                catch (Exception exception)
                {
                    failures.Add(new InvalidOperationException(
                        $"Restoration failed for {target.Model} {target.OwnerId}, Contract {target.ContractId}, Payment {target.Original.Id}. Original values: {originalsPath}", exception));
                }
            }
        }

        if (failures.Count > 0)
        {
            throw new AggregateException("Payment mutation/verification/restoration failed.", failures);
        }
    }

    private async Task<PaymentTarget> SelectTargetAsync(bool stagePayment)
    {
        var contracts = await api.Queries.GetDataAsync<TableDataRow>(new DataQueryRequest
        {
            Model = "Contract", Preset = "edit", Limit = 50, Offset = 0, Sorts = ["id desc"],
            Filters = new Dictionary<string, object?> { ["stage_payment__eq"] = stagePayment }
        });
        foreach (var row in contracts)
        {
            var state = ContractEditState.FromRow(row)!;
            Assert.Equal(stagePayment, state.StagePayment);
            if (!stagePayment && state.Payment.HasPersistedRecord)
            {
                return new PaymentTarget(state.Id, "Contract", state.Id, state.Payment.Original);
            }
            if (stagePayment)
            {
                var stage = state.Stages.FirstOrDefault(stage => stage.Payment is not null);
                if (stage is not null)
                {
                    return new PaymentTarget(state.Id, "Stage", stage.Id!.Value, stage.Payment!);
                }
            }
        }
        throw new InvalidOperationException($"No existing Payment found in first 50 contracts filtered by stage_payment={stagePayment}.");
    }

    private async Task<TableDataRow> ReadContractAsync(long id)
    {
        var rows = await api.Queries.GetDataAsync<TableDataRow>(new DataQueryRequest
        {
            Model = "Contract", Preset = "edit", Limit = 1,
            Filters = new Dictionary<string, object?> { ["id__eq"] = id }
        });
        return Assert.Single(rows);
    }

    private static TableDataRow StageRow(PaymentTarget target, TableDataRow contract) =>
        JsonDataReader.ToTableDataRow(Assert.Single(JsonDataReader.EnumerateObjectArray(contract, "stages"),
            stage => stage.GetProperty("id").GetInt64() == target.OwnerId));

    private static PaymentEditStateSnapshot ReadPayment(PaymentTarget target, TableDataRow contract)
    {
        var state = ContractEditState.FromRow(contract)!;
        Assert.Equal(target.Model == "Stage", state.StagePayment);
        return target.Model == "Contract" ? state.Payment.Original
            : Assert.IsType<PaymentEditStateSnapshot>(PaymentEditStateSnapshot.Read(StageRow(target, contract), "Stage", true));
    }

    private static IReadOnlyDictionary<string, object?> BuildOwnerPayload(
        PaymentTarget target, TableDataRow row, PaymentEditStateSnapshot values)
    {
        if (target.Model == "Contract")
        {
            var contract = ContractEditState.FromRow(row)!;
            SetValues(contract.Payment, values);
            return contract.BuildFinancialPayload(contract.ExternalNumber);
        }

        var stage = StageEditState.FromRow(StageRow(target, row), stagePayment: true);
        SetValues(stage.Payment, values);
        return StageFinEditPayloadBuilder.BuildForUpdate(stage, comment: null, profileId: null);
    }

    private async Task RestoreAsync(PaymentTarget target)
    {
        var current = await ReadContractAsync(target.ContractId);
        Assert.Equal(target.Original.Id, ReadPayment(target, current).Id);
        var payload = BuildOwnerPayload(target, current, target.Original);
        if (payload.ContainsKey("payment_attributes"))
        {
            AssertPayload(payload, allFields: false);
            await api.Mutations.UpdateAsync(target.Model, payload);
        }
        AssertPayment(target.Original, ReadPayment(target, await ReadContractAsync(target.ContractId)));
        output.WriteLine($"Restored and verified: {target.Model} {target.OwnerId}, Payment {target.Original.Id}.");
    }

    private static PaymentEditStateSnapshot ChangedValues(PaymentEditStateSnapshot original)
    {
        var date = new DateTimeOffset(DateTime.SpecifyKind(DateTime.Today, DateTimeKind.Unspecified), TimeSpan.Zero);
        var duration = original.PaymentDuration == 17 ? 18 : 17;
        while (original.InvoiceAt?.Date == date.AddDays(-4).Date
            || original.PrepaymentAt?.Date == date.AddDays(-3).Date
            || original.FundedAt?.Date == date.AddDays(-2).Date
            || original.PaymentAt?.Date == date.AddDays(-1).Date
            || original.PaymentDeadlineAt?.Date == date.AddDays(duration).Date)
        {
            date = date.AddDays(-7);
        }
        return original with
        {
            InvoiceAt = date.AddDays(-4), PrepaymentAt = date.AddDays(-3),
            FundedAt = date.AddDays(-2), PaymentAt = date.AddDays(-1),
            PaymentDeadlineKind = original.PaymentDeadlineKind == "c_days" ? "w_days" : "c_days",
            PaymentDuration = duration, PaymentDeadlineAt = date.AddDays(duration),
            IsFunded = !original.IsFunded, Description = $"Payment API integration {Guid.NewGuid():N}"
        };
    }

    private static void SetValues(PaymentEditState state, PaymentEditStateSnapshot values)
    {
        state.PaymentAt = values.PaymentAt;
        state.PrepaymentAt = values.PrepaymentAt;
        state.InvoiceAt = values.InvoiceAt;
        state.PaymentDeadlineKind = values.PaymentDeadlineKind;
        state.PaymentDuration = values.PaymentDuration;
        state.PaymentDeadlineAt = values.PaymentDeadlineAt;
        state.IsFunded = values.IsFunded;
        state.FundedAt = values.FundedAt;
        state.Description = values.Description;
    }

    private static void AssertPayload(IReadOnlyDictionary<string, object?> payload, bool allFields)
    {
        Assert.All(payload.Keys, key => Assert.Contains(key, new[] { "id", "list_key", "payment_attributes" }));
        var payment = Assert.IsType<Dictionary<string, object?>>(payload["payment_attributes"]);
        Assert.True(payment.ContainsKey("id"), "Mutation test must update an existing Payment.");
        Assert.All(payment.Keys, key => Assert.Contains(key, FinancialFields.Concat(["id", "list_key"])));
        if (allFields)
        {
            Assert.All(FinancialFields, field => Assert.True(payment.ContainsKey(field), $"Field {field} did not change."));
        }
    }

    private static void AssertPayment(PaymentEditStateSnapshot expected, PaymentEditStateSnapshot actual)
    {
        Assert.Equal(expected.Id, actual.Id);
        Assert.Equal(expected.ListKey, actual.ListKey);
        Assert.Equal(expected.PaymentAt?.Date, actual.PaymentAt?.Date);
        Assert.Equal(expected.PrepaymentAt?.Date, actual.PrepaymentAt?.Date);
        Assert.Equal(expected.InvoiceAt?.Date, actual.InvoiceAt?.Date);
        Assert.Equal(expected.PaymentDeadlineKind, actual.PaymentDeadlineKind);
        Assert.Equal(expected.PaymentDuration, actual.PaymentDuration);
        Assert.Equal(expected.PaymentDeadlineAt?.Date, actual.PaymentDeadlineAt?.Date);
        Assert.Equal(expected.IsFunded, actual.IsFunded);
        Assert.Equal(expected.FundedAt?.Date, actual.FundedAt?.Date);
        Assert.Equal(expected.Description, actual.Description);
    }
}
