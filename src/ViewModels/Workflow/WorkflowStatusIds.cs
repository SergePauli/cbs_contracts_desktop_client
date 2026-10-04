namespace CbsContractsDesktopClient.ViewModels.Workflow;

public static class WorkflowStatusIds
{
    public const long Draft = 0;
    public const long Signed = 1;
    public const long InProgress = 2;
    public const long Done = 4;
    public const long Closed = 5;
    public const long Annulled = 6;
    public const long Frozen = 7;

    public static readonly IReadOnlySet<long> StageStatusIds = new HashSet<long>
    {
        InProgress, Done, Closed, Annulled, Frozen
    };

    public static readonly IReadOnlySet<long> ContractStatusIds = new HashSet<long>
    {
        Draft, Signed, Closed, Annulled, Frozen
    };
}
