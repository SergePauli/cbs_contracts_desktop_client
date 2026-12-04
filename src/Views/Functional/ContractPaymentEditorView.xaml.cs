using Microsoft.UI.Xaml.Controls;
using Pauli.WinUiKit.Controls;

namespace CbsContractsDesktopClient.Views.Functional;

public sealed partial class ContractPaymentEditorView : UserControl
{
    public ContractPaymentEditorView() => InitializeComponent();
    public Dropdown Kind => KindEditor;
    public TextBox Duration => DurationEditor;
    public CalendarInput Deadline => DeadlineEditor;
    public TextBox Description => DescriptionEditor;
    public TextBlock Invoice => InvoiceValue;
    public TextBlock Prepayment => PrepaymentValue;
    public TextBlock Payment => PaymentValue;
    public TextBlock IsFunded => IsFundedValue;
    public TextBlock Funded => FundedValue;
}
