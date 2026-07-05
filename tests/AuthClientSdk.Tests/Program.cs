using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cdemo.AuthClientSdk;

await TestStartupRequiresActivationWhenNoLocalCredential();
await TestActivationSavesCredential();
await TestStartupNetworkErrorIsDenied();
await TestHeartbeatServerDenialIsFatal();
await TestHeartbeatNetworkFailureHonorsTenHourWindow();

Console.WriteLine("All AuthClientSdk tests passed.");

static AuthorizationClientOptions TestOptions() => new()
{
    ServerBaseUri = new Uri("http://localhost:8000"),
    ClientVersion = "test-client",
    HeartbeatInterval = TimeSpan.FromMilliseconds(10),
    MaxHeartbeatOutage = TimeSpan.FromHours(10),
    RequestTimeout = TimeSpan.FromSeconds(2),
};

static async Task TestStartupRequiresActivationWhenNoLocalCredential()
{
    using AuthorizationManager manager = CreateManager(new MemoryCredentialStore(null), new QueueHandler(), new FakeClock(DateTimeOffset.UtcNow));
    StartupAuthorizationResult result = await manager.VerifyStartupAsync();
    Assert(result.RequiresActivation, "startup without credential should request activation");
}

static async Task TestActivationSavesCredential()
{
    var store = new MemoryCredentialStore(null);
    var handler = new QueueHandler();
    handler.Enqueue(async request =>
    {
        Assert(request.RequestUri?.AbsolutePath == "/api/v1/activate", "activation endpoint path");
        string json = await request.Content!.ReadAsStringAsync();
        Assert(json.Contains("DEMO-KEY", StringComparison.Ordinal), "activation should send card key");
        return JsonOk(new LicenseCheckResponse
        {
            Success = true,
            Valid = true,
            Message = "激活成功",
            LicenseId = 123,
            Status = "active",
            RemainingDays = 30,
            ServerTime = DateTime.UtcNow,
        });
    });

    using AuthorizationManager manager = CreateManager(store, handler, new FakeClock(DateTimeOffset.UtcNow));
    AuthorizationApiResult result = await manager.ActivateAsync("DEMO-KEY");

    Assert(result.IsAuthorized, "activation should be authorized");
    Assert(store.Credential?.LicenseKey == "DEMO-KEY", "activation should persist card key");
    Assert(store.Credential?.LicenseId == 123, "activation should persist license id");
}

static async Task TestStartupNetworkErrorIsDenied()
{
    var store = new MemoryCredentialStore(new StoredLicenseCredential { LicenseKey = "DEMO-KEY", LicenseId = 123 });
    var handler = new QueueHandler();
    handler.Enqueue(_ => Task.FromException<HttpResponseMessage>(new HttpRequestException("offline")));

    using AuthorizationManager manager = CreateManager(store, handler, new FakeClock(DateTimeOffset.UtcNow));
    StartupAuthorizationResult result = await manager.VerifyStartupAsync();

    Assert(!result.Allowed, "startup network failure must deny entry");
    Assert(!result.RequiresActivation, "startup network failure is not activation flow");
}

static async Task TestHeartbeatServerDenialIsFatal()
{
    var store = new MemoryCredentialStore(new StoredLicenseCredential
    {
        LicenseKey = "DEMO-KEY",
        LicenseId = 123,
        LastServerSuccessUtc = DateTimeOffset.UtcNow,
    });
    var handler = new QueueHandler();
    handler.Enqueue(_ => JsonOk(new LicenseCheckResponse
    {
        Success = false,
        Valid = false,
        Message = "授权已禁用",
        LicenseId = 123,
        Status = "disabled",
    }));

    using AuthorizationManager manager = CreateManager(store, handler, new FakeClock(DateTimeOffset.UtcNow));
    HeartbeatStatus status = await manager.HeartbeatOnceAsync();

    Assert(status.Fatal, "server denial heartbeat should be fatal");
    Assert(status.Message.Contains("禁用", StringComparison.Ordinal), "fatal message should keep server reason");
}

static async Task TestHeartbeatNetworkFailureHonorsTenHourWindow()
{
    DateTimeOffset firstSuccess = DateTimeOffset.UtcNow;
    var clock = new FakeClock(firstSuccess.AddHours(9).AddMinutes(59));
    var store = new MemoryCredentialStore(new StoredLicenseCredential
    {
        LicenseKey = "DEMO-KEY",
        LicenseId = 123,
        LastServerSuccessUtc = firstSuccess,
    });

    var handler = new QueueHandler();
    handler.Enqueue(_ => Task.FromException<HttpResponseMessage>(new HttpRequestException("offline")));
    handler.Enqueue(_ => Task.FromException<HttpResponseMessage>(new HttpRequestException("offline")));

    using AuthorizationManager manager = CreateManager(store, handler, clock);
    HeartbeatStatus first = await manager.HeartbeatOnceAsync();
    Assert(!first.Fatal, "network outage under ten hours should not be fatal");

    clock.UtcNow = firstSuccess.AddHours(10).AddSeconds(1);
    HeartbeatStatus second = await manager.HeartbeatOnceAsync();
    Assert(second.Fatal, "network outage over ten hours should be fatal");
}

static AuthorizationManager CreateManager(MemoryCredentialStore store, QueueHandler handler, FakeClock clock)
{
    HttpClient httpClient = new(handler);
    var options = TestOptions();
    var api = new AuthorizationApiClient(options, httpClient);
    return new AuthorizationManager(options, api, store, hardwareIdProvider: () => "test-hardware-id", clock);
}

static HttpResponseMessage JsonOk(LicenseCheckResponse response)
{
    return new HttpResponseMessage(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(response, options: new JsonSerializerOptions(JsonSerializerDefaults.Web)),
    };
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException("Assertion failed: " + message);
    }
}

private sealed class FakeClock : IAuthorizationClock
{
    public FakeClock(DateTimeOffset utcNow)
    {
        UtcNow = utcNow;
    }

    public DateTimeOffset UtcNow { get; set; }
}

private sealed class MemoryCredentialStore : ILicenseCredentialStore
{
    public MemoryCredentialStore(StoredLicenseCredential? credential)
    {
        Credential = credential;
    }

    public StoredLicenseCredential? Credential { get; private set; }

    public Task<StoredLicenseCredential?> LoadAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Credential);
    }

    public Task SaveAsync(StoredLicenseCredential credential, CancellationToken cancellationToken = default)
    {
        Credential = credential;
        return Task.CompletedTask;
    }

    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        Credential = null;
        return Task.CompletedTask;
    }
}

private sealed class QueueHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, Task<HttpResponseMessage>>> _queue = new();

    public void Enqueue(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        _queue.Enqueue(request => Task.FromResult(responder(request)));
    }

    public void Enqueue(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder)
    {
        _queue.Enqueue(responder);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_queue.Count == 0)
        {
            throw new InvalidOperationException("No queued HTTP response for " + request.RequestUri);
        }

        return _queue.Dequeue()(request);
    }
}
