// Owns audit timeline state and loading for the currently active table page context.
using System.Globalization;
using CbsContractsDesktopClient.Models.Data;
using CbsContractsDesktopClient.Models.Shell;
using CbsContractsDesktopClient.Services;
using CbsContractsDesktopClient.Services.Shell;
using CbsContractsDesktopClient.ViewModels.Shell;
using CbsContractsDesktopClient.ViewModels.Workflow;

namespace CbsContractsDesktopClient.Stores.Table
{
    public sealed class AuditStore
    {
        private const int AuditPageSize = 20;
        private readonly AppShellViewModel _shellViewModel;
        private readonly IDataQueryService _dataQueryService;
        private readonly ContractWorkflowStore _contractWorkflowStore;
        private CancellationTokenSource? _auditCts;
        private string _lastAuditPanelKey = string.Empty;
        private List<AuditRecord> _auditRecords = [];
        private int _auditOffset;
        private bool _hasPreviousAuditRecords;
        private bool _hasNextAuditRecords = true;
        private bool _isAuditLoading;
        private DateTimeOffset? _auditFromDate;
        private DateTimeOffset? _auditToDate;
        private IReadOnlyList<string> _auditActions = [];
        private string? _model;
        private long? _selectedRecordId;

        public AuditStore(
            AppShellViewModel shellViewModel,
            IDataQueryService dataQueryService,
            ContractWorkflowStore contractWorkflowStore)
        {
            _shellViewModel = shellViewModel;
            _dataQueryService = dataQueryService;
            _contractWorkflowStore = contractWorkflowStore;
            _contractWorkflowStore.DetailDataApplied += OnContractWorkflowDetailDataApplied;
        }

        private void OnContractWorkflowDetailDataApplied(object? sender, EventArgs e)
        {
            if (_selectedRecordId is not null
                && _model is "Contract" or "Stage")
            {
                _ = RefreshAsync(force: true);
            }
        }

        public void SetModel(string model)
        {
            CancelLoading();
            _model = model;
            _selectedRecordId = null;
            ResetPagingState();
        }

        public void SetSelectedRecord(long? id)
        {
            if (_selectedRecordId == id)
            {
                return;
            }

            CancelLoading();
            _selectedRecordId = id;
            ResetPagingState();
        }

        public void Reset()
        {
            CancelLoading();
            _model = null;
            _selectedRecordId = null;
            ResetPagingState();
            _shellViewModel.ResetAuditPanelState();
        }

        public async Task RefreshAsync(bool force = false)
        {
            if (!_shellViewModel.IsAuditPanelOpen)
            {
                return;
            }

            var scope = BuildAuditScope();
            if (scope is null)
            {
                CancelLoading();
                ResetPagingState();
                _shellViewModel.SetAuditPanelState(new AuditPanelState
                {
                    Title = "Аудит изменений",
                    Description = "Выберите таблицу, чтобы увидеть последние события.",
                    Entries =
                    [
                        BuildAuditPanelMessageEntry(
                            "Таблица не выбрана",
                            "Последние события появятся после выбора активной таблицы.")
                    ]
                });
                _shellViewModel.SetAuditPanelText("Таблица не выбрана.");
                return;
            }

            if (!force && string.Equals(_lastAuditPanelKey, scope.Key, StringComparison.Ordinal))
            {
                return;
            }

            CancelLoading();

            _shellViewModel.SetAuditPanelState(new AuditPanelState
            {
                Title = scope.Title,
                Description = scope.Description,
                Entries =
                [
                    BuildAuditPanelMessageEntry(
                        "Загрузка",
                        "Загрузка событий аудита...")
                ]
            });
            _shellViewModel.SetAuditPanelText("Загрузка событий аудита...");

            await LoadPageAsync(scope.Key, offset: 0);
        }

        public void CancelLoading()
        {
            var currentLoad = _auditCts;
            _auditCts = null;
            _isAuditLoading = false;
            _lastAuditPanelKey = string.Empty;
            currentLoad?.Cancel();
        }

        public async Task<bool> ShiftWindowAsync(int direction)
        {
            if (!_shellViewModel.IsAuditPanelOpen
                || _isAuditLoading
                || string.IsNullOrWhiteSpace(_lastAuditPanelKey))
            {
                return false;
            }

            if (direction > 0)
            {
                return _hasNextAuditRecords
                    && await LoadPageAsync(_lastAuditPanelKey, _auditOffset + AuditPageSize);
            }

            if (direction < 0)
            {
                return _hasPreviousAuditRecords
                    && await LoadPageAsync(_lastAuditPanelKey, Math.Max(0, _auditOffset - AuditPageSize));
            }

            return false;
        }

        public async Task SetDateRangeAsync(DateTimeOffset? fromDate, DateTimeOffset? toDate)
        {
            var normalizedFrom = fromDate?.Date;
            var normalizedTo = toDate?.Date;

            if (normalizedFrom is not null
                && normalizedTo is not null
                && normalizedFrom > normalizedTo)
            {
                (normalizedFrom, normalizedTo) = (normalizedTo, normalizedFrom);
            }

            if (_auditFromDate == normalizedFrom && _auditToDate == normalizedTo)
            {
                return;
            }

            _auditFromDate = normalizedFrom;
            _auditToDate = normalizedTo;
            await RefreshAsync(force: true);
        }

        public async Task SetActionFilterAsync(IReadOnlyList<string> actions)
        {
            var normalizedActions = actions
                .Select(AuditPanelFormatter.NormalizeAction)
                .Where(static action => !string.IsNullOrWhiteSpace(action))
                .Distinct()
                .Order()
                .ToList();

            if (_auditActions.SequenceEqual(normalizedActions))
            {
                return;
            }

            _auditActions = normalizedActions;
            await RefreshAsync(force: true);
        }

        private async Task<bool> LoadPageAsync(string auditKey, int offset)
        {
            var scope = BuildAuditScope();
            if (scope is null || !string.Equals(scope.Key, auditKey, StringComparison.Ordinal))
            {
                return false;
            }

            CancelLoading();
            using var currentLoad = new CancellationTokenSource();
            _auditCts = currentLoad;
            _lastAuditPanelKey = scope.Key;
            _isAuditLoading = true;
            var cancellationToken = currentLoad.Token;
            var requestedOffset = Math.Max(0, offset);

            try
            {
                var audits = await _dataQueryService.GetDataAsync<AuditRecord>(
                    new DataQueryRequest
                    {
                        Model = "Audit",
                        Filters = scope.Filters,
                        Sorts = ["created_at desc"],
                        Limit = AuditPageSize,
                        Offset = requestedOffset,
                        Preset = "card"
                    },
                    cancellationToken);

                if (cancellationToken.IsCancellationRequested
                    || !ReferenceEquals(_auditCts, currentLoad)
                    || !string.Equals(_lastAuditPanelKey, scope.Key, StringComparison.Ordinal))
                {
                    return false;
                }

                var records = audits
                    .OrderByDescending(GetAuditSortTimestamp)
                    .ThenByDescending(static audit => audit.Id)
                    .ToList();
                var panelState = new AuditPanelState
                {
                    Title = scope.Title,
                    Description = BuildAuditWindowDescription(scope, requestedOffset),
                    Entries = BuildAuditEntries(records)
                };
                var panelText = BuildAuditPanelText(records);

                _auditRecords = records;
                _auditOffset = requestedOffset;
                _hasPreviousAuditRecords = _auditOffset > 0;
                _hasNextAuditRecords = audits.Count == AuditPageSize;

                _shellViewModel.SetAuditPanelState(panelState);
                _shellViewModel.SetAuditPanelText(panelText);
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return false;
            }
            catch (Exception ex)
            {
                DiagnosticsFileLogger.AppendBlock(
                    "AUDIT LOAD FAILED",
                    $"scope={scope.Key}{Environment.NewLine}"
                    + $"offset={requestedOffset}{Environment.NewLine}"
                    + $"exception={ex}");
                if (ReferenceEquals(_auditCts, currentLoad)
                    && !cancellationToken.IsCancellationRequested)
                {
                    var message = ex is TimeoutException
                        ? "Превышено время ожидания ответа сервера. Повторите загрузку аудита."
                        : ex.Message;
                    if (requestedOffset == 0)
                    {
                        _lastAuditPanelKey = string.Empty;
                    }

                    _shellViewModel.SetAuditPanelState(new AuditPanelState
                    {
                        Title = scope.Title,
                        Description = $"{BuildAuditWindowDescription(scope, requestedOffset)} Не удалось загрузить страницу: {message}",
                        Entries = _auditRecords.Count == 0
                            ? [
                                BuildAuditPanelMessageEntry(
                                    "Не удалось загрузить аудит",
                                    message)
                            ]
                            : BuildAuditEntries(_auditRecords)
                    });
                    _shellViewModel.SetAuditPanelText($"Не удалось загрузить аудит: {message}");
                }

                return false;
            }
            finally
            {
                if (ReferenceEquals(_auditCts, currentLoad))
                {
                    _auditCts = null;
                    _isAuditLoading = false;
                }
            }
        }

        private void ResetPagingState()
        {
            _lastAuditPanelKey = string.Empty;
            _auditRecords = [];
            _auditOffset = 0;
            _hasPreviousAuditRecords = false;
            _hasNextAuditRecords = true;
            _isAuditLoading = false;
        }

        private AuditScope? BuildAuditScope()
        {
            if (_model is null)
            {
                return null;
            }

            var model = _model;
            var filters = new Dictionary<string, object?>();
            ApplyDateRangeFilters(filters);
            ApplyActionFilters(filters);
            var filterKey = BuildAuditFilterKey();

            if (_selectedRecordId is long selectedId)
            {
                ApplySelectedRecordFilters(filters, model, selectedId);
                return new AuditScope(
                    $"record:{model}:{selectedId}:{filterKey}",
                    "Аудит изменений",
                    $"{model}, ID: {selectedId}",
                    filters);
            }

            filters["auditable_type__eq"] = model;

            return new AuditScope(
                $"table:{model}:{filterKey}",
                "Последние события аудита",
                $"Модель: {model}",
                filters);
        }

        private void ApplySelectedRecordFilters(
            Dictionary<string, object?> filters,
            string model,
            long selectedId)
        {
            if (model is not "Contract" and not "Stage")
            {
                filters["auditable_type__eq"] = model;
                filters["auditable_id__eq"] = selectedId;
                return;
            }

            if (!_contractWorkflowStore.MatchesSelectedAuditRecord(model, selectedId))
            {
                filters["auditable_type__eq"] = model;
                filters["auditable_id__eq"] = selectedId;
                return;
            }

            var stageOrderIds = _contractWorkflowStore.GetSelectedStageOrderIds();
            if (stageOrderIds.Count == 0)
            {
                filters["auditable_type__eq"] = model;
                filters["auditable_id__eq"] = selectedId;
                return;
            }

            filters["or"] = new object[]
            {
                new Dictionary<string, object?>
                {
                    ["and"] = new Dictionary<string, object?>
                    {
                        ["auditable_type__eq"] = model,
                        ["auditable_id__eq"] = selectedId
                    }
                },
                new Dictionary<string, object?>
                {
                    ["and"] = new Dictionary<string, object?>
                    {
                        ["auditable_type__eq"] = "StageOrder",
                        ["auditable_id__in"] = stageOrderIds
                    }
                }
            };
        }

        private void ApplyDateRangeFilters(Dictionary<string, object?> filters)
        {
            if (_auditFromDate is DateTimeOffset fromDate)
            {
                filters["created_at__gte"] = fromDate
                    .Date
                    .ToString("yyyy-MM-dd'T'00:00:00", CultureInfo.InvariantCulture);
            }

            if (_auditToDate is DateTimeOffset toDate)
            {
                filters["created_at__lte"] = toDate
                    .Date
                    .ToString("yyyy-MM-dd'T'23:59:59", CultureInfo.InvariantCulture);
            }
        }

        private void ApplyActionFilters(Dictionary<string, object?> filters)
        {
            if (_auditActions.Count > 0)
            {
                filters["action__in"] = _auditActions
                    .Select(AuditPanelFormatter.GetActionFilterValue)
                    .Where(static action => action is not null)
                    .Select(static action => action!.Value)
                    .ToList();
            }
        }

        private string BuildAuditFilterKey()
        {
            var from = _auditFromDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "any";
            var to = _auditToDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "any";
            var actions = _auditActions.Count == 0
                ? "any"
                : string.Join(",", _auditActions);
            return $"{from}..{to}:{actions}";
        }

        private static string BuildAuditWindowDescription(AuditScope scope, int offset)
        {
            return offset == 0
                ? scope.Description
                : $"{scope.Description}. Позиция timeline: {offset + 1}";
        }

        private static IReadOnlyList<AuditEntry> BuildAuditEntries(IReadOnlyList<AuditRecord> audits)
        {
            if (audits.Count == 0)
            {
                return
                [
                    BuildAuditPanelMessageEntry(
                        "Событий не найдено",
                        "По текущему контексту нет событий аудита.")
                ];
            }

            return audits.Select(ToAuditEntry).ToList();
        }

        private static AuditEntry ToAuditEntry(AuditRecord audit)
        {
            return new AuditEntry
            {
                Timestamp = audit.When ?? string.Empty,
                Title = AuditPanelFormatter.GetActionTitle(audit.Action),
                Description = BuildAuditRecordText(audit),
                BackgroundBrushKey = AuditPanelFormatter.GetActionBrushKey(audit.Action)
            };
        }

        private static string BuildAuditPanelText(IReadOnlyList<AuditRecord> audits)
        {
            return audits.Count == 0
                ? "Событий не найдено."
                : string.Join(
                    $"{Environment.NewLine}{Environment.NewLine}",
                    audits.Select(BuildAuditRecordText));
        }

        private static AuditEntry BuildAuditPanelMessageEntry(string title, string description)
        {
            return new AuditEntry
            {
                Timestamp = "Статус",
                Title = title,
                Description = description,
                BackgroundBrushKey = "ShellMutedPanelBackgroundBrush",
                IsCopyEnabled = title.Contains("ошиб", StringComparison.OrdinalIgnoreCase)
                    || title.Contains("не удалось", StringComparison.OrdinalIgnoreCase)
            };
        }

        private static DateTimeOffset GetAuditSortTimestamp(AuditRecord audit)
        {
            return DateTimeOffset.TryParse(audit.When, out var timestamp)
                ? timestamp
                : DateTimeOffset.MinValue;
        }

        private static string BuildAuditRecordText(AuditRecord audit)
        {
            var lines = new List<string>();

            if (!string.IsNullOrWhiteSpace(audit.Where))
            {
                lines.Add($"где: {audit.Where}");
            }

            var what = !string.IsNullOrWhiteSpace(audit.What)
                ? audit.What
                : audit.Detail;
            if (!string.IsNullOrWhiteSpace(what))
            {
                lines.Add($"что: {what}");
            }

            if (!string.IsNullOrWhiteSpace(audit.Field))
            {
                lines.Add($"поле: {audit.Field}; изменено {audit.Before} на {audit.After}");
            }

            lines.Add($"кем: {audit.Who ?? string.Empty}");
            return lines.Count == 0
                ? "Детали события не переданы."
                : string.Join(Environment.NewLine, lines);
        }

        private sealed record AuditScope(
            string Key,
            string Title,
            string Description,
            Dictionary<string, object?> Filters);
    }
}
