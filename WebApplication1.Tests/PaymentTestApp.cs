using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WebApplication1.Controllers;
using WebApplication1.Data;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Tests;

// xUnit creates a new instance for every test case. The database lives only
// while this instance holds its private SQLite connection open.
public abstract class PaymentTestApp : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private WebApplication app = null!;
    protected HttpClient Client { get; private set; } = null!;
    protected FakeProvider Provider { get; } = new();

    protected AppDbContext OpenDatabase() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseSqlite(connection).Options);

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        await using var db = OpenDatabase();
        await db.Database.EnsureCreatedAsync();

        // Host the real MVC controller and Razor views without running Program.cs.
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddLocalization();
        builder.Services.Configure<RequestLocalizationOptions>(Shared.Configure);
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(PaymentController).Assembly);
        builder.Services.AddScoped(_ =>
        {
            var db = OpenDatabase();
            Provider.Database = db;
            return db;
        });
        builder.Services.AddScoped<CardValidator>();
        builder.Services.AddScoped<ReceiptService>();
        builder.Services.AddHttpClient("mock", client => client.BaseAddress = new Uri("http://provider.test"))
            .ConfigurePrimaryHttpMessageHandler(() => Provider);

        app = builder.Build();
        app.UseRequestLocalization();
        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        await app.StartAsync();
        Client = app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await app.DisposeAsync();
        await connection.DisposeAsync();
    }

    protected sealed class FakeProvider : HttpMessageHandler
    {
        public AppDbContext Database { private get; set; } = null!;
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public HttpStatusCode PostStatus { get; set; } = HttpStatusCode.OK;
        public bool DisconnectOnPost { get; set; }
        public bool Disconnect { get; set; }
        public bool SimulateTimeout { get; set; }
        public List<Bill> Bills { get; set; } = [];
        public List<string> Requests { get; } = [];
        public bool SawPendingPayment { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add($"{request.Method} {request.RequestUri!.AbsolutePath}");
            // Read SQLite inside the application's transaction, before responding.
            SawPendingPayment = request.Method == HttpMethod.Post &&
                Database.Database.CurrentTransaction != null &&
                await Database.Payments.AsNoTracking().AnyAsync(cancellationToken);

            if (Disconnect || (request.Method == HttpMethod.Post && DisconnectOnPost))
                throw new HttpRequestException("Simulated connection failure");

            if (SimulateTimeout)
                throw new TaskCanceledException("Simulated provider timeout", new TimeoutException());

            var response = new HttpResponseMessage(request.Method == HttpMethod.Post ? PostStatus : Status);
            if (request.Method == HttpMethod.Get && Status == HttpStatusCode.OK)
                response.Content = JsonContent.Create(Bills);
            return response;
        }
    }
}
