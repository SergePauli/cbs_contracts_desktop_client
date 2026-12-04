using CbsContractsDesktopClient.Models.Shell;
using CbsContractsDesktopClient.Models.Table;
using CbsContractsDesktopClient.Services;
using CbsContractsDesktopClient.Services.References;
using CbsContractsDesktopClient.Shared.Dates;
using CbsContractsDesktopClient.Shared.Dialogs;
using CbsContractsDesktopClient.ViewModels.Workflow;
using CbsContractsDesktopClient.ViewModels.Workflow.EditStates;
using CbsContractsDesktopClient.Views.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Pauli.WinUiKit.Controls;
using Windows.System;
using static CbsContractsDesktopClient.Shared.Dialogs.AppDialogLayout;
using static CbsContractsDesktopClient.Shared.Dialogs.StageContractStatusDialogControls;
using static CbsContractsDesktopClient.Shared.Formatting.AppFormatters;

namespace CbsContractsDesktopClient.Views.Functional;

public sealed class StageFinEditDialog : AppEditDialog
{
    private PaymentEditState Payment =>
        (_contract ?? throw new InvalidOperationException("Payment display requires a contract edit state.")).GetPayment(_stage);

    private StageEditState _stage;
    private ContractEditState? _contract;
    private readonly IHolidayRecalculationService _holidayRecalculationService;
    private readonly ContractCommentWorkflow _commentWorkflow;
    private readonly ContractWorkflowStore _workflowStore;
    private StageEditDialogNavigationState? _navigationState;
    private readonly Func<StageEditDialogNavigationDirection, Task<StageEditDialogNavigationResult?>>? _navigateAsync;
    private readonly int? _profileId;
    private readonly StageFinEditView _view = new();
    private readonly CancellationTokenSource _lifetimeCts = new();
    private IReadOnlyList<HolidayCalendarDay> _holidays = [];
    private bool _isApplyingBusinessLogic;
    private bool _businessLogicHandlersAttached;

    public StageFinEditDialog(
        StageEditState stage,
        ContractEditState? contract,
        IReadOnlyList<CbsTableFilterOptionDefinition> statusOptions,
        int? profileId,
        StageEditDialogNavigationState? navigationState = null,
        Func<StageEditDialogNavigationDirection, Task<StageEditDialogNavigationResult?>>? navigateAsync = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(statusOptions);

        _stage = stage;
        _contract = contract;
        _profileId = profileId;
        _navigationState = navigationState;
        _navigateAsync = navigateAsync;
        _holidayRecalculationService = App.Services.GetRequiredService<IHolidayRecalculationService>();
        _commentWorkflow = App.Services.GetRequiredService<ContractCommentWorkflow>();
        _workflowStore = App.Services.GetRequiredService<ContractWorkflowStore>();
        _view.PreviousButton.Click += StageNavigationButton_Click;
        _view.NextButton.Click += StageNavigationButton_Click;
        Resources["ContentDialogMinWidth"] = 670d;
        Resources["ContentDialogMaxWidth"] = 770d;
        Content = BuildContent();
        DialogChrome.Apply(this, _stage.GetEditDialogTitle());
        Loaded += StageFinEditDialog_Loaded;
        Opened += StageFinEditDialog_Opened;
        Closed += StageFinEditDialog_Closed;
    }

    public long Id => _stage.Id;

    public IReadOnlyList<PendingAuditEntry> PendingAuditEntries => _workflowStore.ContractStageEditStates
        .SelectMany(stage => stage.PendingAuditEntries).Concat(RequireContract().PendingAuditEntries).ToList();

    public bool HasContractChanges()
    {
        var contract = _contract
            ?? throw new InvalidOperationException("Financial editing requires a contract edit state.");
        return contract.IsExternalNumberChanged(_view.ExternalNumberInput.Text)
            || (!contract.StagePayment && (contract.Payment.HasChanges || !string.IsNullOrWhiteSpace(_view.CommentInput.Text)));
    }

    public IReadOnlyDictionary<string, object?> BuildContractPayload()
    {
        if (_contract is null)
        {
            throw new InvalidOperationException("Не удалось определить контракт для сохранения внешнего номера.");
        }

        return _contract.BuildFinancialPayload(_view.ExternalNumberInput.Text,
            _contract.StagePayment ? null : _view.CommentInput.Text, _profileId);
    }

    public IReadOnlyList<IReadOnlyDictionary<string, object?>> BuildStagePayloads()
    {
        SyncStageStateFromEditors();
        return _workflowStore.ContractStageEditStates
            .Select(stage => StageFinEditPayloadBuilder.BuildForUpdate(stage, stage.Comment, _profileId))
            .ToList();
    }

    public override bool Validate()
    {
        ShowErrorInfo(string.Empty);
        return true;
    }

    private async void StageFinEditDialog_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= StageFinEditDialog_Loaded;

        try
        {
            _holidays = await _holidayRecalculationService.GetHolidayCalendarDaysAsync(_lifetimeCts.Token);
            _lifetimeCts.Token.ThrowIfCancellationRequested();
            foreach (var editor in new[] { _view.PaymentAtInput, _view.PrepaymentAtInput, _view.FundedAtInput })
                editor.IsReadOnly = false;
            UpdateCalculatedSummary();
        }
        catch (OperationCanceledException) when (_lifetimeCts.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            ShowErrorInfo(ex.Message);
        }
    }

    private void StageFinEditDialog_Opened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        Opened -= StageFinEditDialog_Opened;
        FocusExternalNumberBox();
    }

    private void StageFinEditDialog_Closed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        Closed -= StageFinEditDialog_Closed;
        _ = _lifetimeCts.CancelAsync();
        if (!WasSaved)
        {
            foreach (var stage in _workflowStore.ContractStageEditStates) stage.RestoreOriginal();
            RequireContract().RestoreOriginal();
        }
    }

    private UIElement BuildContent()
    {
        InitializeStaticView();
        RenderStageContent();
        return BuildEditContent(_view);
    }

    private void InitializeStaticView()
    {
        UpdateContractTitle();
        _view.ContragentValue.Text = FormatSummaryValue(_contract?.ContragentName ?? string.Empty);
        _view.ContractCostValue.Text = FormatSummaryValue(FormatMoney(_contract?.Cost));
        UpdateContractStatusBadge();
        _view.SignedAtValue.Text = FormatSummaryValue(FormatDisplayDate(_contract?.SignedAt));
        InitializeNavigationButton(_view.PreviousButton, "Предыдущий этап", StageEditDialogNavigationDirection.Previous);
        InitializeNavigationButton(_view.NextButton, "Следующий этап", StageEditDialogNavigationDirection.Next);
        InitializeEditors();
    }

    private static void InitializeNavigationButton(
        Button button,
        string tooltip,
        StageEditDialogNavigationDirection direction)
    {
        button.Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(255, 99, 102, 241));
        button.BorderBrush = button.Background;
        button.Foreground = new SolidColorBrush(Microsoft.UI.Colors.White);
        button.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(255, 79, 70, 229));
        button.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(255, 67, 56, 202));
        button.Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(255, 79, 70, 229));
        button.Resources["ButtonBorderBrushPressed"] = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(255, 67, 56, 202));
        ToolTipService.SetToolTip(button, tooltip);
        button.Tag = direction;
    }

    private void InitializeEditors()
    {
        _view.ExternalNumberInput.Text = RequireContract().ExternalNumber ?? string.Empty;
        foreach (var editor in new[] { _view.PaymentAtInput, _view.PrepaymentAtInput, _view.FundedAtInput })
            editor.IsReadOnly = true;
        _view.CommentInput.PlaceholderText = _profileId is null
            ? "Комментарий недоступен: не получен profile_id пользователя"
            : "Комментарий";
        _view.CommentInput.IsEnabled = _profileId is not null;
        _view.CommentInput.KeyDown += CommentBox_KeyDown;
        AttachBusinessLogicHandlers();
        ConfigureTabChain();
    }

    private void ConfigureTabChain()
    {
        _view.ExternalNumberInput.TabIndex = 0;
        _view.InvoiceAtInput.TabIndex = 1;
        _view.PaymentAtInput.TabIndex = 2;
        _view.PrepaymentAtInput.TabIndex = 3;
        _view.FundedAtInput.TabIndex = 4;
        _view.CommentInput.TabIndex = 5;

        _view.ExternalNumberInput.PreviewKeyDown += ExternalNumberBox_PreviewKeyDown;
        _view.InvoiceAtInput.OnTab = (_, args) => FocusDateEditor(_view.PaymentAtInput, args);
        _view.PaymentAtInput.OnTab = (_, args) => FocusDateEditor(_view.PrepaymentAtInput, args);
        _view.PrepaymentAtInput.OnTab = (_, args) => FocusDateEditor(_view.FundedAtInput, args);
        _view.FundedAtInput.OnTab = (_, args) => FocusTextBox(_view.CommentInput, args);
    }

    private void FocusExternalNumberBox()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_lifetimeCts.IsCancellationRequested)
            {
                return;
            }

            _view.ExternalNumberInput.Focus(FocusState.Programmatic);
            _view.ExternalNumberInput.Select(0, _view.ExternalNumberInput.Text.Length);
        });
    }

    private void ExternalNumberBox_PreviewKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key != VirtualKey.Tab)
        {
            return;
        }

        FocusDateEditor(_view.InvoiceAtInput, args);
    }

    private void FocusDateEditor(CalendarInput editor, KeyRoutedEventArgs args)
    {
        DispatcherQueue.TryEnqueue(() => editor.FocusInput(FocusState.Programmatic));
        args.Handled = true;
    }

    private void FocusTextBox(TextBox textBox, KeyRoutedEventArgs args)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            textBox.Focus(FocusState.Programmatic);
            textBox.Select(textBox.Text.Length, 0);
        });
        args.Handled = true;
    }

    private void RenderStageContent()
    {
        UpdateStageSummaryPanel();
        UpdateStageEditors();
        RenderComments();
    }

    private void RenderComments()
    {
        _view.CommentsBox.Comments = RequireContract().StagePayment
            ? _commentWorkflow.ReadStageComments(_stage.Id)
            : _commentWorkflow.ReadContractComments();
    }

    private async void CommentBox_KeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key != VirtualKey.Enter)
        {
            return;
        }

        args.Handled = true;
        if (string.IsNullOrWhiteSpace(_view.CommentInput.Text))
        {
            return;
        }

        _view.CommentInput.IsEnabled = false;
        try
        {
            var contract = RequireContract();
            var stage = _stage;
            var contractId = contract.Id;
            if (contractId <= 0)
            {
                throw new InvalidOperationException("Financial comment requires a persisted contract.");
            }

            if (contract.StagePayment)
                await _commentWorkflow.SaveStageCommentAsync(contractId, stage.Id, stage.ListKey, _view.CommentInput.Text);
            else
                await _commentWorkflow.SaveContractCommentAsync(contractId, contract.ListKey, _view.CommentInput.Text);
            _view.CommentInput.Text = string.Empty;
            if (contract.StagePayment) stage.Comment = string.Empty;
            RenderComments();
            ShowErrorInfo(string.Empty);
        }
        catch (Exception ex)
        {
            ShowErrorInfo(ex.Message);
        }
        finally
        {
            _view.CommentInput.IsEnabled = true;
        }
    }

    private void UpdateStageSummaryPanel()
    {
        UpdateStageTitle();
        UpdateStageNavigationButtons();
        UpdateStageStatusBadge();
        _view.CompletedAtValue.Text = FormatSummaryValue(FormatDisplayDate(_stage.CompletedAt));
        _view.RideOutValue.Text = FormatSummaryValue(FormatFlagDate(_stage.IsRideOut, _stage.RideOutAt));
        _view.SendedValue.Text = FormatSummaryValue(FormatFlagDate(_stage.IsSended, _stage.SendedAt));
        UpdateCalculatedSummary();
    }

    private void UpdateStageStatusBadge()
    {
        var colors = ResolveStatusBadgeColors(_stage.Status.Id);
        _view.StatusBadge.Background = new SolidColorBrush(colors.Background);
        _view.StatusText.Foreground = new SolidColorBrush(colors.Foreground);
        _view.StatusText.Text = string.IsNullOrWhiteSpace(_stage.Status.Name)
            ? "-"
            : _stage.Status.Name;
    }

    private void UpdateContractStatusBadge()
    {
        var contract = RequireContract();
        var colors = ResolveStatusBadgeColors(contract.Status.Id);
        _view.ContractStatusBadgeValue.Background = new SolidColorBrush(colors.Background);
        _view.ContractStatusValue.Foreground = new SolidColorBrush(colors.Foreground);
        _view.ContractStatusValue.Text = string.IsNullOrWhiteSpace(contract.Status.Name)
            ? "-"
            : contract.Status.Name;
    }

    private void UpdateStageTitle()
    {
        var title = _stage.GetSectionTitle(_contract);
        var accentText = _stage.GetSectionTitleAmount(_contract);
        _view.StageTitleMain.Text = string.IsNullOrWhiteSpace(accentText)
            ? title
            : title + " ";
        _view.StageTitleAmount.Text = accentText;
    }

    private void UpdateContractTitle()
    {
        var contract = RequireContract();
        _view.ContractTitleValue.Inlines.Clear();
        _view.ContractTitleValue.Inlines.Add(new Run { Text = contract.GetSectionTitle() });
        if (contract.StagePayment)
            _view.ContractTitleValue.Inlines.Add(new Run
            {
                Text = " - оплата поэтапная",
                FontStyle = Windows.UI.Text.FontStyle.Italic,
                FontWeight = Microsoft.UI.Text.FontWeights.Normal
            });
    }

    private void UpdateStageNavigationButtons()
    {
        var state = _navigationState ?? new StageEditDialogNavigationState(false, false);
        var hasNavigation = RequireContract().StagePayment && (state.CanPrevious || state.CanNext);
        _view.PreviousButton.Visibility = hasNavigation ? Visibility.Visible : Visibility.Collapsed;
        _view.NextButton.Visibility = hasNavigation ? Visibility.Visible : Visibility.Collapsed;
        _view.PreviousButton.IsEnabled = state.CanPrevious;
        _view.NextButton.IsEnabled = state.CanNext;
    }

    private void UpdateStageEditors()
    {
        _isApplyingBusinessLogic = true;
        try
        {
            _view.InvoiceAtInput.Date = Payment.InvoiceAt;
            _view.PrepaymentAtInput.Date = Payment.PrepaymentAt;
            _view.PaymentAtInput.Date = Payment.PaymentAt;
            _view.FundedAtInput.Date = Payment.FundedAt;
            _view.CommentInput.Text = RequireContract().StagePayment ? _stage.Comment : string.Empty;
        }
        finally
        {
            _isApplyingBusinessLogic = false;
        }

        UpdateCalculatedSummary();
    }

    private static string FormatSummaryValue(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? "-" : value;
    }

    private ContractEditState RequireContract()
    {
        return _contract
            ?? throw new InvalidOperationException("Stage edit dialog requires selected contract edit state.");
    }

    private async void RequestNavigation(StageEditDialogNavigationDirection direction)
    {
        try
        {
            if (_navigateAsync is null)
            {
                return;
            }

            SyncStageStateFromEditors();

            var result = await _navigateAsync(direction);
            if (result is null)
            {
                return;
            }

            ApplyNavigationResult(result);
        }
        catch (Exception ex)
        {
            ShowErrorInfo(ex.Message);
        }
    }

    private void ApplyNavigationResult(StageEditDialogNavigationResult result)
    {
        var oldStage = _stage;
        var oldContract = _contract;
        var oldNavigationState = _navigationState;

        try
        {
            _stage = result.Stage;
            _contract = result.Contract;
            _navigationState = result.NavigationState;
            UpdateContractTitle();
            RenderStageContent();
        }
        catch
        {
            _stage = oldStage;
            _contract = oldContract;
            _navigationState = oldNavigationState;
            UpdateContractTitle();
            RenderStageContent();
            throw;
        }
    }

    private void StageNavigationButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: StageEditDialogNavigationDirection direction })
        {
            RequestNavigation(direction);
        }
    }

    private void AttachBusinessLogicHandlers()
    {
        if (_businessLogicHandlersAttached) return;
        _businessLogicHandlersAttached = true;
        _view.InvoiceAtInput.DateChanged += (_, _) =>
        {
            if (!_isApplyingBusinessLogic) Payment.InvoiceAt = _view.InvoiceAtInput.Date;
        };
        _view.PaymentAtInput.DateChanged += (_, _) => ApplyPaymentDateChange("payment_at");
        _view.PrepaymentAtInput.DateChanged += (_, _) => ApplyPaymentDateChange("prepayment_at");
        _view.FundedAtInput.DateChanged += (_, _) =>
        {
            if (_isApplyingBusinessLogic) return;
            Payment.FundedAt = _view.FundedAtInput.Date;
            var restored = Payment.FundedAt?.Date == Payment.Original.FundedAt?.Date;
            Payment.IsFunded = restored ? Payment.Original.IsFunded : Payment.FundedAt is not null;
            if (restored)
                Payment.PaymentDeadlineAt = Payment.Original.PaymentDeadlineAt;
            else if (!StageDeadlineBusinessRules.IsPaymentDeadlineManualMode(Payment.PaymentDeadlineKind))
                Payment.PaymentDeadlineAt = StageDeadlineBusinessRules.CalculatePaymentDeadline(
                    Payment.PaymentDeadlineKind, Payment.FundedAt, Payment.PaymentDuration, _holidays);
            var detail = "Изменение даты бухгалтерского закрытия вызвало пересчёт срока оплаты";
            var before = FormatDisplayDate(Payment.Original.FundedAt);
            var after = FormatDisplayDate(Payment.FundedAt);
            var changed = Payment.PaymentDeadlineAt?.Date != Payment.Original.PaymentDeadlineAt?.Date;
            if (RequireContract().StagePayment)
            {
                _stage.RemoveAutomationCauseAudit("funded_at");
                if (changed) _stage.SetAutomationCauseAudit("funded_at", detail, before, after);
            }
            else
            {
                RequireContract().RemoveAutomationCauseAudit("funded_at");
                if (changed) RequireContract().SetAutomationCauseAudit("funded_at", detail, before, after);
            }
            UpdateCalculatedSummary();
        };
    }

    private IEnumerable<StageEditState> PaymentStages => RequireContract().StagePayment
        ? new[] { _stage }
        : _workflowStore.ContractStageEditStates;

    private void ApplyPaymentDateChange(string field)
    {
        if (_isApplyingBusinessLogic) return;
        Payment.PaymentAt = _view.PaymentAtInput.Date;
        Payment.PrepaymentAt = _view.PrepaymentAtInput.Date;
        foreach (var stage in PaymentStages)
        {
            if (!StageDeadlineBusinessRules.IsPaymentBasedDeadlineMode(stage.DeadlineKind)) continue;
            stage.UpdatePaymentDependencies(Payment, _holidays);
            stage.RemoveAutomationCauseAudit("payment_at");
            stage.RemoveAutomationCauseAudit("prepayment_at");
            if (stage.HasStatusChanges || stage.HasDeadlineRuleChanges)
                stage.SetAutomationCauseAudit(field,
                    "Изменение оплаты вызвало пересчёт начала, срока или статуса предоплатного этапа",
                    FormatDisplayDate(Payment.Original.PrepaymentAt ?? Payment.Original.PaymentAt),
                    FormatDisplayDate(Payment.BaseDate));
        }
        UpdateStageStatusBadge();
        UpdateCalculatedSummary();
    }

    private void UpdateCalculatedSummary()
    {
        _view.StartAtValue.Text = FormatSummaryValue(FormatDisplayDate(_stage.StartAt));
        _view.DeadlineAtValue.Text = FormatSummaryValue(FormatDisplayDate(_stage.DeadlineAt));
        _view.RenderPaymentSummary(RequireContract().StagePayment,
            FormatSummaryValue(ResolvePaymentDeadlineKindLabel()),
            FormatSummaryValue(FormatDisplayDate(Payment.PaymentDeadlineAt)));
    }

    private void SyncStageStateFromEditors()
    {
        if (RequireContract().StagePayment) _stage.Comment = _view.CommentInput.Text;
    }
    private string ResolvePaymentDeadlineKindLabel()
    {
        var key = Payment.PaymentDeadlineKind;
        var label = StageContractDeadlineDialogOptions.PaymentDeadlineKindOptions()
            .FirstOrDefault(option => string.Equals(option.Key, key, StringComparison.OrdinalIgnoreCase))
            ?.Label
            ?? "-";
        var duration = Payment.PaymentDuration;
        if (duration is int days
            && !string.IsNullOrWhiteSpace(key)
            && !string.Equals(key, "c_plan", StringComparison.OrdinalIgnoreCase))
        {
            return $"{label}, {days} дн.";
        }

        return label;
    }

}
