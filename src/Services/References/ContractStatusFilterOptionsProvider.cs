using CbsContractsDesktopClient.Models.Table;
using CbsContractsDesktopClient.Shared.Data;
using CbsContractsDesktopClient.ViewModels.Workflow;

namespace CbsContractsDesktopClient.Services.References;

public sealed class ContractStatusFilterOptionsProvider(IReferenceLookupCacheService lookups)
{
    public async Task<IReadOnlyList<CbsTableFilterOptionDefinition>> LoadAsync(
        CancellationToken cancellationToken = default)
    {
        var options = await lookups.GetOptionsAsync("Status", cancellationToken: cancellationToken);
        return options
            .Where(static option => JsonDataReader.TryGetLong(option.Value) is long id
                && WorkflowStatusIds.ContractStatusIds.Contains(id))
            .OrderBy(static option => JsonDataReader.TryGetLong(option.Value))
            .ToList();
    }
}
