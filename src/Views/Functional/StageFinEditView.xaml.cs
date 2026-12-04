using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Documents;
using Pauli.WinUiKit.Controls;

namespace CbsContractsDesktopClient.Views.Functional;

public sealed partial class StageFinEditView : UserControl
{
    public StageFinEditView()
    {
        InitializeComponent();
    }

    public TextBlock ContractTitleValue => ContractTitleText;
    public TextBlock ContragentValue => ContragentText;
    public TextBlock ContractCostValue => ContractCostText;
    public Border ContractStatusBadgeValue => ContractStatusBadge;
    public TextBlock ContractStatusValue => ContractStatusText;
    public TextBlock SignedAtValue => SignedAtText;

    public Button PreviousButton => PreviousStageButton;
    public Button NextButton => NextStageButton;
    public Run StageTitleMain => StageTitleMainRun;
    public Run StageTitleAmount => StageTitleAmountRun;
    public Border StatusBadge => StageStatusBadge;
    public TextBlock StatusText => StageStatusText;
    public TextBlock StartAtValue => StartAtText;
    public void RenderPaymentSummary(bool stagePayment, string kind, string deadline)
    {
        ContractPaymentKindRow.Visibility = stagePayment ? Visibility.Collapsed : Visibility.Visible;
        ContractPaymentDeadlineRow.Visibility = stagePayment ? Visibility.Collapsed : Visibility.Visible;
        StagePaymentKindRow.Visibility = stagePayment ? Visibility.Visible : Visibility.Collapsed;
        StagePaymentDeadlineRow.Visibility = stagePayment ? Visibility.Visible : Visibility.Collapsed;
        StagePaymentSummaryRow.Visibility = stagePayment ? Visibility.Visible : Visibility.Collapsed;
        ContractPaymentKindText.Text = PaymentKindText.Text = kind;
        ContractPaymentDeadlineAtText.Text = PaymentDeadlineAtText.Text = deadline;
    }
    public TextBlock DeadlineAtValue => DeadlineAtText;
    public TextBlock CompletedAtValue => CompletedAtText;
    public TextBlock RideOutValue => RideOutText;
    public TextBlock SendedValue => SendedText;

    public TextBox ExternalNumberInput => ExternalNumberEditor;
    public CalendarInput InvoiceAtInput => InvoiceAtEditor;
    public CalendarInput PaymentAtInput => PaymentAtEditor;
    public CalendarInput PrepaymentAtInput => PrepaymentAtEditor;
    public CalendarInput FundedAtInput => FundedAtEditor;
    public TextBox CommentInput => CommentEditor;
    public CommentBox CommentsBox => StageCommentsList;
}
