using CbsContractsDesktopClient.Models.Data;
using CbsContractsDesktopClient.Services;
using CbsContractsDesktopClient.ViewModels.Data;
using Xunit;

namespace CbsContractsDesktopClient.Tests;

public class LazyDataViewStateTests
{
    [Fact]
    public async Task SetFilterAsync_RebuildsQueryAndRefreshesCollection()
    {
        var service = new RecordingDataQueryService();
        var state = new LazyDataViewState<TestItem>(
            service,
            model: "Status",
            preset: "item",
            pageSize: 5,
            filterFieldMap: new Dictionary<string, string>
            {
                ["name"] = "name"
            },
            sortFieldMap: null,
            placeholderFactory: static () => new TestItem());

        await state.SetFilterAsync("name", DataFilterMode.Text, DataFilterMatchMode.Contains, "проект");

        Assert.NotNull(service.LastCountRequest);
        var filters = Assert.IsType<Dictionary<string, object?>>(service.LastCountRequest!.Filters);
        Assert.Equal("проект", filters["name__cnt"]);
    }

    [Fact]
    public async Task SetFilterAsync_UsesNumericModeForNumericFilters()
    {
        var service = new RecordingDataQueryService();
        var state = new LazyDataViewState<TestItem>(
            service,
            model: "Status",
            preset: "item",
            pageSize: 5,
            filterFieldMap: new Dictionary<string, string>
            {
                ["id"] = "id"
            },
            sortFieldMap: null,
            placeholderFactory: static () => new TestItem());

        await state.SetFilterAsync("id", DataFilterMode.Numeric, DataFilterMatchMode.GreaterThanOrEqual, "10");

        Assert.NotNull(service.LastCountRequest);
        var filters = Assert.IsType<Dictionary<string, object?>>(service.LastCountRequest!.Filters);
        Assert.Equal(10m, filters["id__gte"]);
    }

    [Fact]
    public async Task SetSortAsync_RebuildsSortsAndRefreshesCollection()
    {
        var service = new RecordingDataQueryService(totalCount: 1);
        var state = new LazyDataViewState<TestItem>(
            service,
            model: "Status",
            preset: "item",
            pageSize: 5,
            filterFieldMap: new Dictionary<string, string>
            {
                ["id"] = "id"
            },
            sortFieldMap: null,
            placeholderFactory: static () => new TestItem());

        await state.SetSortAsync("id", DataSortDirection.Ascending);

        Assert.NotNull(service.LastDataRequest);
        Assert.Equal(["id asc"], service.LastDataRequest!.Sorts);
    }

    [Fact]
    public async Task SetSortAsync_UsesDedicatedSortFieldMap()
    {
        var service = new RecordingDataQueryService(totalCount: 1);
        var state = new LazyDataViewState<TestItem>(
            service,
            model: "Profile",
            preset: "edit",
            pageSize: 5,
            filterFieldMap: new Dictionary<string, string>
            {
                ["department"] = "department_id"
            },
            sortFieldMap: new Dictionary<string, string>
            {
                ["department"] = "department"
            },
            placeholderFactory: static () => new TestItem());

        await state.SetSortAsync("department", DataSortDirection.Descending);

        Assert.NotNull(service.LastDataRequest);
        Assert.Equal(["department desc"], service.LastDataRequest!.Sorts);
    }

    [Fact]
    public async Task SetFilterAsync_UsesDedicatedFilterFieldMapForDepartmentInPayload()
    {
        var service = new RecordingDataQueryService();
        var state = new LazyDataViewState<TestItem>(
            service,
            model: "Profile",
            preset: "edit",
            pageSize: 5,
            filterFieldMap: new Dictionary<string, string>
            {
                ["department"] = "department_id"
            },
            sortFieldMap: null,
            placeholderFactory: static () => new TestItem());

        await state.SetFilterAsync(
            "department",
            DataFilterMode.Text,
            DataFilterMatchMode.In,
            new List<int> { 2, 5, 7 });

        Assert.NotNull(service.LastCountRequest);
        var filters = Assert.IsType<Dictionary<string, object?>>(service.LastCountRequest!.Filters);
        Assert.Equal(new object?[] { 2, 5, 7 }, filters["department_id__in"]);
    }

    [Fact]
    public async Task SetFilterAsync_PropagatesErrorAndStopsLoading_WhenCountRequestFails()
    {
        var service = new RecordingDataQueryService
        {
            CountException = new HttpRequestException("HTTP 500 (InternalServerError).")
        };
        var state = new LazyDataViewState<TestItem>(
            service,
            model: "StageOrder",
            preset: "card",
            pageSize: 5,
            filterFieldMap: new Dictionary<string, string>
            {
                ["supplier"] = "order.supplier.name"
            },
            sortFieldMap: null,
            placeholderFactory: static () => new TestItem());

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => state.SetFilterAsync(
            "supplier",
            DataFilterMode.Text,
            DataFilterMatchMode.Contains,
            "F"));

        Assert.Same(service.CountException, error);
        Assert.False(state.Items.IsLoading);
        Assert.Equal("HTTP 500 (InternalServerError).", state.Items.ErrorMessage);
    }

    private sealed class RecordingDataQueryService : IDataQueryService
    {
        private readonly int _totalCount;

        public RecordingDataQueryService(int totalCount = 0)
        {
            _totalCount = totalCount;
        }

        public DataQueryRequest? LastDataRequest { get; private set; }

        public DataQueryRequest? LastCountRequest { get; private set; }

        public Exception? CountException { get; set; }

        public Task<IReadOnlyList<TItem>> GetDataAsync<TItem>(DataQueryRequest request, CancellationToken cancellationToken = default)
        {
            LastDataRequest = request;
            return Task.FromResult<IReadOnlyList<TItem>>([]);
        }

        public Task<int> GetCountAsync(DataQueryRequest request, CancellationToken cancellationToken = default)
        {
            LastCountRequest = request;
            if (CountException is not null)
            {
                throw CountException;
            }

            return Task.FromResult(_totalCount);
        }

        public async Task<DataQueryPage<TItem>> GetPageAsync<TItem>(DataQueryRequest request, CancellationToken cancellationToken = default)
        {
            return new DataQueryPage<TItem>
            {
                Items = await GetDataAsync<TItem>(request, cancellationToken),
                TotalCount = await GetCountAsync(request, cancellationToken)
            };
        }
    }

    private sealed class TestItem
    {
        public int Id { get; set; }
    }
}
