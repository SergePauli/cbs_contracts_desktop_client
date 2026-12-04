using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Pauli.WinUiKit.Controls;

namespace CbsContractsDesktopClient.Views.Functional;

public sealed partial class ContractStageEditorView : UserControl
{
    public ContractStageEditorView() => InitializeComponent();
    public void SetPaymentVisibility(bool stagePayment)
    {
        var visibility = stagePayment ? Visibility.Visible : Visibility.Collapsed;
        FundedPanel.Visibility = visibility;
        PaymentKindPanel.Visibility = visibility;
        PaymentDurationPanel.Visibility = visibility;
        PaymentDeadlinePanel.Visibility = visibility;
        PaymentKindColumn.Width = new GridLength(stagePayment ? 159 : 0);
        PaymentDurationColumn.Width = new GridLength(stagePayment ? 48 : 0);
        PaymentDeadlineColumn.Width = new GridLength(stagePayment ? 106 : 0);
    }
    public CalendarInput Start => StartEditor;
    public Dropdown TaskKind => TaskKindEditor;
    public Dropdown Status => StatusEditor;
    public Dropdown DeadlineKind => DeadlineKindEditor;
    public TextBox Duration => DurationEditor;
    public CalendarInput Deadline => DeadlineEditor;
    public TextBox Cost => CostEditor;
    public CalendarInput Funded => FundedEditor;
    public Dropdown PaymentKind => PaymentKindEditor;
    public TextBox PaymentDuration => PaymentDurationEditor;
    public CalendarInput PaymentDeadline => PaymentDeadlineEditor;
    public TextBox RideOut => RideOutEditor;
    public TextBox Completed => CompletedEditor;
    public TextBox Sended => SendedEditor;
    public TextBox Comment => CommentEditor;
    public Button AddStage => AddStageButton;
    public Button DeleteStage => DeleteStageButton;
}
