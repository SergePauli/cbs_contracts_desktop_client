using CbsContractsDesktopClient.ViewModels.Workflow;
using CbsContractsDesktopClient.Models.Table;
using CbsContractsDesktopClient.Shared.Dialogs;
using Xunit;

namespace CbsContractsDesktopClient.Tests;

public sealed class StageContractStatusDialogControlsTests
{
    [Fact]
    public void BuildStatusOptions_KeepsOnlyAllowedStageStatuses()
    {
        var options = new[]
        {
            Option(0, "Draft"),
            Option(1, "Signed"),
            Option(2, "In progress"),
            Option(3, "Not allowed for stages"),
            Option(4, "Ready"),
            Option(5, "Closed"),
            Option(6, "Rejected"),
            Option(7, "Archived")
        };

        var result = StageContractStatusDialogControls.BuildStatusOptions(options, WorkflowStatusIds.StageStatusIds);

        Assert.Single(result, static item => item.Value is null);
        Assert.Contains(result, static item => item.Value is not null);
        Assert.All(result.Where(static item => item.Value is not null),
            item => Assert.Contains(item.Value!.Value, WorkflowStatusIds.StageStatusIds));
    }

    [Fact]
    public void FindStatusLabel_ReturnsLabelByNumericOptionValue()
    {
        var options = new[]
        {
            Option("2", "In progress")
        };

        Assert.Equal("In progress", StageContractStatusDialogControls.FindStatusLabel(options, 2));
    }

    [Fact]
    public void ResolveStatusBadgeColors_KeepsSharedPrimeSeverityPalette()
    {
        var success = StageContractStatusDialogControls.ResolveStatusBadgeColors(5);
        var info = StageContractStatusDialogControls.ResolveStatusBadgeColors(2);
        var warning = StageContractStatusDialogControls.ResolveStatusBadgeColors(3);
        var danger = StageContractStatusDialogControls.ResolveStatusBadgeColors(6);

        Assert.Equal(201, success.Background.R);
        Assert.Equal(194, info.Background.R);
        Assert.Equal(246, warning.Background.R);
        Assert.Equal(255, danger.Background.R);
    }

    private static CbsTableFilterOptionDefinition Option(object value, string label)
    {
        return new CbsTableFilterOptionDefinition
        {
            Value = value,
            Label = label
        };
    }
}
