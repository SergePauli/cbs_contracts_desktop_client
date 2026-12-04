using CbsContractsDesktopClient.Collections;
using CbsContractsDesktopClient.Models.Data;
using CbsContractsDesktopClient.Services;
using Xunit;

namespace CbsContractsDesktopClient.Tests;

public class LazyDataCollectionTests
{
    [Fact]
    public async Task InitializeAsync_LoadsCountAndFirstPage()
    {
        var service = new FakeDataQueryService(Enumerable.Range(0, 8).Select(i => new TestItem
        {
            Id = i,
            Name = $"Item {i}"
        }).ToList());

        var collection = new LazyDataCollection<TestItem>(
            service,
            new LazyDataQuery
            {
                Model = "Status",
                Preset = "item",
                PageSize = 3
            },
            static () => new TestItem());

        await collection.InitializeAsync();

        Assert.Equal(8, collection.TotalCount);
        Assert.Equal(8, collection.Count);
        Assert.Equal(3, collection.LoadedCount);
        Assert.True(collection.HasMoreItems);
        Assert.Equal(0, collection[0].Id);
        Assert.Equal(2, collection[2].Id);
        Assert.NotNull(collection[3]);
        Assert.True(collection[3].IsPlaceholder);
    }

    [Fact]
    public async Task LoadMoreItemsAsync_AppendsNextPageUntilCollectionIsExhausted()
    {
        var service = new FakeDataQueryService(Enumerable.Range(0, 5).Select(i => new TestItem
        {
            Id = i,
            Name = $"Item {i}"
        }).ToList());

        var collection = new LazyDataCollection<TestItem>(
            service,
            new LazyDataQuery
            {
                Model = "Status",
                Preset = "item",
                PageSize = 2
            },
            static () => new TestItem());

        await collection.InitializeAsync();
        await collection.LoadMoreItemsAsync(2);
        await collection.LoadMoreItemsAsync(2);

        Assert.Equal(5, collection.Count);
        Assert.Equal(5, collection.LoadedCount);
        Assert.False(collection.HasMoreItems);
        Assert.Equal(4, collection[^1].Id);
    }

    [Fact]
    public async Task ReleaseOutsideRange_KeepsTrailingPartialPage()
    {
        var collection = CreateCollection(114, pageSize: 50);

        await collection.InitializeAsync();
        await collection.EnsureRangeLoadedAsync(72, 114);

        var released = collection.ReleaseOutsideRange(0, 75);

        Assert.False(released);
        Assert.False(collection[100].IsPlaceholder);
        Assert.False(collection[113].IsPlaceholder);
        Assert.Equal(114, collection.ResidentCount);
    }

    [Fact]
    public async Task ReleaseOutsideRange_ReleasesOnlyFullPagesOutsideRange()
    {
        var collection = CreateCollection(150, pageSize: 50);

        await collection.InitializeAsync();
        await collection.EnsureRangeLoadedAsync(72, 150);

        var released = collection.ReleaseOutsideRange(0, 75);

        Assert.True(released);
        Assert.False(collection[0].IsPlaceholder);
        Assert.False(collection[74].IsPlaceholder);
        Assert.True(collection[100].IsPlaceholder);
        Assert.True(collection[149].IsPlaceholder);
        Assert.Equal(100, collection.ResidentCount);
    }

    [Fact]
    public async Task VirtualRows_DoNotReportItemsChangedWhenReleaseOnlyChangesResidentCount()
    {
        var collection = CreateCollection(150, pageSize: 50);
        var rows = new CbsVirtualTableRows<TestItem>(collection);
        var propertyNames = new List<string?>();
        rows.PropertyChanged += (_, e) => propertyNames.Add(e.PropertyName);

        await collection.InitializeAsync();
        await collection.EnsureRangeLoadedAsync(72, 150);
        propertyNames.Clear();

        collection.ReleaseOutsideRange(0, 75);

        Assert.Contains(nameof(rows.ResidentCount), propertyNames);
        Assert.DoesNotContain(nameof(rows.Items), propertyNames);
    }

    [Fact]
    public async Task VirtualRows_ReportItemsChangedWhenReleasedPageIsLoadedAgain()
    {
        var collection = CreateCollection(150, pageSize: 50);
        var rows = new CbsVirtualTableRows<TestItem>(collection);
        var propertyNames = new List<string?>();
        rows.PropertyChanged += (_, e) => propertyNames.Add(e.PropertyName);

        await collection.InitializeAsync();
        await collection.EnsureRangeLoadedAsync(72, 150);
        collection.ReleaseOutsideRange(0, 75);
        propertyNames.Clear();

        await collection.EnsureRangeLoadedAsync(100, 114);

        Assert.Equal(150, collection.LoadedCount);
        Assert.False(collection[100].IsPlaceholder);
        Assert.Contains(nameof(rows.Items), propertyNames);
        Assert.Contains(nameof(rows.ResidentCount), propertyNames);
    }

    [Fact]
    public async Task EnsureRangeLoadedAsync_CachedRangeDoesNotEnterLoadingState()
    {
        var collection = CreateCollection(150, pageSize: 50);
        await collection.InitializeAsync();
        await collection.EnsureRangeLoadedAsync(50, 100);
        var loadingChanges = new List<bool>();
        ((System.ComponentModel.INotifyPropertyChanged)collection).PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(collection.IsLoading))
                loadingChanges.Add(collection.IsLoading);
        };

        await collection.EnsureRangeLoadedAsync(0, 100);

        Assert.Empty(loadingChanges);
        Assert.False(collection.IsLoading);
        Assert.Equal(100, collection.ResidentCount);
    }
    private static LazyDataCollection<TestItem> CreateCollection(int count, int pageSize)
    {
        var service = new FakeDataQueryService(Enumerable.Range(0, count).Select(i => new TestItem
        {
            Id = i + 1,
            Name = $"Item {i + 1}"
        }).ToList());

        return new LazyDataCollection<TestItem>(
            service,
            new LazyDataQuery
            {
                Model = "Status",
                Preset = "item",
                PageSize = pageSize
            },
            static () => new TestItem());
    }

    private sealed class FakeDataQueryService : IDataQueryService
    {
        private readonly List<TestItem> _items;

        public FakeDataQueryService(List<TestItem> items)
        {
            _items = items;
        }

        public Task<IReadOnlyList<TItem>> GetDataAsync<TItem>(DataQueryRequest request, CancellationToken cancellationToken = default)
        {
            var offset = request.Offset ?? 0;
            var limit = request.Limit ?? _items.Count;

            var page = _items
                .Skip(offset)
                .Take(limit)
                .Cast<TItem>()
                .ToList();

            return Task.FromResult<IReadOnlyList<TItem>>(page);
        }

        public Task<int> GetCountAsync(DataQueryRequest request, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_items.Count);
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

        public string Name { get; set; } = string.Empty;

        public bool IsPlaceholder => Id == 0 && string.IsNullOrEmpty(Name);
    }
}
