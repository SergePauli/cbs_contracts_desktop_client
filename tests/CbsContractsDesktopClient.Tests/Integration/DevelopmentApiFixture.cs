using System.Net.Http;
using System.Net.Http.Headers;
using CbsContractsDesktopClient.Services;
using CbsContractsDesktopClient.Services.Mutations;
using Xunit;

namespace CbsContractsDesktopClient.Tests.Integration;

public sealed class DevelopmentApiFactAttribute : FactAttribute
{
    public DevelopmentApiFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("CBS_RUN_DEVELOPMENT_API_TESTS") != "1")
        {
            Skip = "Set CBS_RUN_DEVELOPMENT_API_TESTS=1 to explicitly enable development API reads.";
        }
    }
}

public sealed class DevelopmentApiFixture : IAsyncLifetime
{
    private readonly HttpClient _authClient = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly HttpClient _queryClient = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly UserService _users = new();

    public DataQueryService Queries { get; private set; } = null!;
    public ModelMutationService Mutations { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable("CBS_RUN_DEVELOPMENT_API_TESTS") != "1")
        {
            return;
        }

        _authClient.BaseAddress = new Uri(Required("CBS_TEST_AUTH_URL"));
        _queryClient.BaseAddress = new Uri(Required("CBS_TEST_QUERY_URL"));
        _authClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        _queryClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        var auth = new AuthService(_authClient, _users);
        var login = await auth.LoginAsync(Required("CBS_TEST_LOGIN"), Required("CBS_TEST_PASSWORD"));
        Assert.True(login.Success, $"Development API authorization failed: {login.Message}");
        Assert.NotNull(login.User);
        Assert.False(string.IsNullOrWhiteSpace(login.User.Token), "Authorization returned no access token.");
        Assert.False(string.IsNullOrWhiteSpace(login.User.RefreshToken), "Authorization returned no refresh token.");
        _users.SetCurrentUser(login.User);
        Queries = new DataQueryService(_queryClient, _users, auth);
        Mutations = new ModelMutationService(_authClient, _users, auth);
    }

    public Task DisposeAsync()
    {
        _users.ClearCurrentUser();
        _queryClient.Dispose();
        _authClient.Dispose();
        return Task.CompletedTask;
    }

    private static string Required(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return !string.IsNullOrWhiteSpace(value) ? value
            : throw new InvalidOperationException($"Development API test requires environment variable {name}.");
    }
}
