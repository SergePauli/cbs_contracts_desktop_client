using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;

namespace CbsContractsDesktopClient.Views.Functional;

public sealed partial class ContractInfoView : UserControl
{
    public ContractInfoView()
    {
        InitializeComponent();
    }

    public TextBlock ContractTitleValue => ContractTitleText;
    public TextBlock ContractPaymentKindValue => ContractPaymentKindText;
    public TextBlock ContractPaymentDurationValue => ContractPaymentDurationText;
    public TextBlock ContractPaymentDeadlineValue => ContractPaymentDeadlineText;
    public TextBlock ContractInvoiceValue => ContractInvoiceText;
    public TextBlock ContractPrepaymentValue => ContractPrepaymentText;
    public TextBlock ContractPaymentValue => ContractPaymentText;
    public TextBlock ContractPaymentFundedFlagValue => ContractPaymentFundedFlagText;
    public TextBlock ContractPaymentFundedValue => ContractPaymentFundedText;
    public TextBlock ContractPaymentDescriptionValue => ContractPaymentDescriptionText;

    public void SetPaymentMode(bool stagePayment)
    {
        ContractPaymentPanel.Visibility = stagePayment ? Visibility.Collapsed : Visibility.Visible;
        var stageVisibility = stagePayment ? Visibility.Visible : Visibility.Collapsed;
        StagePaymentPanel.Visibility = stageVisibility;
        PrepaymentTextRow.Visibility = stageVisibility;
        PaymentTextRow.Visibility = stageVisibility;
        InvoiceTextRow.Visibility = stageVisibility;
        FundedTextRow.Visibility = stageVisibility;
    }
    public TextBlock ExternalNumberValue => ExternalNumberText;
    public TextBlock ContragentValue => ContragentText;
    public TextBlock ContractCostValue => ContractCostText;
    public ContentControl ContractStatusSlot => ContractStatusHost;
    public TextBlock SignedAtValue => SignedAtText;
    public TextBlock ContractClosedAtValue => ContractClosedAtText;
    public TextBlock GovernmentalValue => GovernmentalText;
    public TextBlock MultiStageValue => MultiStageText;
    public TextBlock ContractRevisionPresentValue => ContractRevisionPresentText;
    public Grid ContractCreatedAtRow => ContractCreatedAtGrid;
    public TextBlock ContractCreatedAtLabel => ContractCreatedAtLabelText;
    public TextBlock ContractCreatedAtValue => ContractCreatedAtText;
    public TextBlock ContractCreatedByLabel => ContractCreatedByLabelText;
    public TextBlock ContractCreatedByValue => ContractCreatedByText;
    public TextBlock ContractClosedByValue => ContractClosedByText;

    public Button PreviousButton => PreviousStageButton;
    public Button NextButton => NextStageButton;
    public TextBlock StageTitleValue => StageTitleText;
    public TextBlock PrepaymentValue => PrepaymentText;
    public TextBlock PaymentValue => PaymentText;
    public TextBlock InvoiceValue => InvoiceText;
    public TextBlock FundedValue => FundedText;
    public TextBlock CompletedValue => CompletedText;
    public TextBlock RideOutValue => RideOutText;
    public TextBlock SendedValue => SendedText;

    public ContentControl StageStatusSlot => StageStatusHost;
    public TextBlock StageTaskKindValue => StageTaskKindText;
    public TextBlock StartAtValue => StartAtText;
    public TextBlock DeadlineKindValue => DeadlineKindText;
    public TextBlock DurationValue => DurationText;
    public TextBlock DeadlineAtValue => DeadlineAtText;
    public TextBlock PaymentDeadlineKindValue => PaymentDeadlineKindText;
    public TextBlock PaymentDurationValue => PaymentDurationText;
    public TextBlock PaymentDeadlineAtValue => PaymentDeadlineAtText;
    public TextBlock ClosedAtValue => ClosedAtText;
    public TextBlock PerformersValue => PerformersText;
    public TextBlock RegistryValue => RegistryText;
    public TextBlock TasksValue => TasksText;
    public TextBlock ErrorValue => ErrorText;
}
