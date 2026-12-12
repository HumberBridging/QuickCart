using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Sockets;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Playwright;
using QuickCart.Infrastructure.Persistence;

namespace QuickCart.E2ETests;

/// <summary>
/// Hosts the REAL QuickCart.Web app on a real TCP port (Kestrel, over HTTP) against a
/// uniquely-named throwaway SQL Server database, then drives it with headless Chromium.
/// Unlike the integration tests' in-memory server, a browser can actually connect here.
///
/// Hosting approach: the built QuickCart.Web.dll is launched as a CHILD PROCESS with
/// ASPNETCORE_URLS + ConnectionStrings__Default env vars — so the real app (its own
/// startup Migrate() + seed, real EF repositories, real FakePaymentGateway, real
/// LoggingEmailSender) runs exactly as in production.
/// </summary>
public sealed class QuickCartAppFixture : IAsyncLifetime
{
    private readonly string _dbName = $"QuickCart_E2E_{Guid.NewGuid():N}";
    private readonly string _appConnString;
    private readonly string _masterConnString;
    private readonly string _server;
    private readonly bool _fromEnv;

    private Process? _server_process;
    private readonly ConcurrentQueue<string> _serverLog = new();
    private IPlaywright? _playwright;

    public string BaseUrl { get; private set; } = "";
    public IBrowser Browser { get; private set; } = null!;

    public QuickCartAppFixture()
    {
        var envBase = Environment.GetEnvironmentVariable("QUICKCART_TEST_SQL");
        _fromEnv = !string.IsNullOrWhiteSpace(envBase);
        var baseConn = _fromEnv
            ? envBase!
            : "Server=localhost;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False;" +
              "MultipleActiveResultSets=true;Connect Timeout=30";

        var appBuilder = new SqlConnectionStringBuilder(baseConn) { InitialCatalog = _dbName };
        var masterBuilder = new SqlConnectionStringBuilder(baseConn) { InitialCatalog = "master" };
        _appConnString = appBuilder.ConnectionString;
        _masterConnString = masterBuilder.ConnectionString;
        _server = appBuilder.DataSource;
    }

    // ---- Lifecycle -----------------------------------------------------

    public async ValueTask InitializeAsync()
    {
        Console.WriteLine(
            $"[QuickCartAppFixture] SQL Server: '{_server}' (standing instance; base from " +
            $"{(_fromEnv ? "env var QUICKCART_TEST_SQL" : "default")}). Test database: {_dbName}");

        // 1. Create the empty throwaway DB on master (idempotent, retry a few times).
        await WithMasterConnectionAsync(async cmd =>
        {
            cmd.CommandText = $"IF DB_ID('{_dbName}') IS NULL CREATE DATABASE [{_dbName}];";
            await cmd.ExecuteNonQueryAsync();
        });

        // 2. Launch the real app on a free port; its own startup applies Migrate() + seeds.
        var port = GetFreePort();
        BaseUrl = $"http://127.0.0.1:{port}";
        StartServerProcess(BaseUrl);

        // 3. Wait until the server actually answers before any browser step.
        await WaitForReadyAsync(TimeSpan.FromSeconds(90));
        Console.WriteLine($"[QuickCartAppFixture] Server ready at {BaseUrl}");

        // 4. Ensure the Chromium binaries exist, then launch headless. This self-provisions the
        //    browser on first run (no pwsh / no manual playwright.ps1 step); it's a fast no-op
        //    once installed.
        var installExit = Microsoft.Playwright.Program.Main(new[] { "install", "chromium" });
        if (installExit != 0)
            throw new InvalidOperationException($"Playwright browser install failed (exit {installExit}).");

        _playwright = await Playwright.CreateAsync();
        Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions 
        { 
            Headless = false,
            SlowMo = 50, // slow down for human observation; remove for CI speed
        });
    }

    public async ValueTask DisposeAsync()
    {
        if (Browser is not null) await Browser.CloseAsync();
        _playwright?.Dispose();

        // Kill the whole process tree so the app releases its DB connections.
        try
        {
            if (_server_process is { HasExited: false })
            {
                _server_process.Kill(entireProcessTree: true);
                await _server_process.WaitForExitAsync();
            }
        }
        catch { /* best effort */ }
        _server_process?.Dispose();

        SqlConnection.ClearAllPools();

        // Best-effort, idempotent drop — never fail the run on cleanup.
        try
        {
            await WithMasterConnectionAsync(async cmd =>
            {
                cmd.CommandText = $"""
                    IF DB_ID('{_dbName}') IS NOT NULL
                    BEGIN
                        ALTER DATABASE [{_dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                        DROP DATABASE [{_dbName}];
                    END
                    """;
                await cmd.ExecuteNonQueryAsync();
            });
            Console.WriteLine($"[QuickCartAppFixture] Dropped test database: {_dbName}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[QuickCartAppFixture] WARNING: could not drop {_dbName}: {ex.Message}");
        }
    }

    // ---- Helpers for tests ---------------------------------------------

    /// <summary>A fresh browser context + page (clean cookies/session) for one test.</summary>
    public async Task<IPage> NewPageAsync()
    {
        var context = await Browser.NewContextAsync(new BrowserNewContextOptions { BaseURL = BaseUrl });
        return await context.NewPageAsync();
    }

    /// <summary>Reset to the known baseline: no orders, both SKUs back to stock 10.</summary>
    public async Task ResetAsync()
    {
        await using var db = new QuickCartDbContext(BuildAppOptions());
        await db.Database.ExecuteSqlRawAsync("DELETE FROM [OrderLineRecord]; DELETE FROM [Orders];");
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE [Products] SET [Stock] = 10 WHERE [Sku] IN ('SKU-A', 'SKU-B');");
    }

    // ---- Internals -----------------------------------------------------

    private DbContextOptions<QuickCartDbContext> BuildAppOptions() =>
        new DbContextOptionsBuilder<QuickCartDbContext>()
            .UseSqlServer(_appConnString, o => o.EnableRetryOnFailure())
            .Options;

    private void StartServerProcess(string baseUrl)
    {
        // The E2E output dir mirrors the Web output dir (same config/TFM) — swap the project name.
        var webBinDir = AppContext.BaseDirectory.Replace("QuickCart.E2ETests", "QuickCart.Web");
        var webDll = Path.Combine(webBinDir, "QuickCart.Web.dll");
        if (!File.Exists(webDll))
            throw new FileNotFoundException($"Could not find the built Web app to host: {webDll}");

        var psi = new ProcessStartInfo("dotnet", $"\"{webDll}\"")
        {
            WorkingDirectory = webBinDir, // content root -> appsettings.json, wwwroot, static-asset manifest
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        psi.Environment["ASPNETCORE_URLS"] = baseUrl;
        psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development"; // HTTP only, no HSTS
        psi.Environment["ConnectionStrings__Default"] = _appConnString;

        _server_process = new Process { StartInfo = psi, EnableRaisingEvents = true };
        _server_process.OutputDataReceived += (_, e) => { if (e.Data is not null) _serverLog.Enqueue(e.Data); };
        _server_process.ErrorDataReceived += (_, e) => { if (e.Data is not null) _serverLog.Enqueue(e.Data); };
        _server_process.Start();
        _server_process.BeginOutputReadLine();
        _server_process.BeginErrorReadLine();
    }

    private async Task WaitForReadyAsync(TimeSpan timeout)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        var deadline = DateTime.UtcNow + timeout;

        while (DateTime.UtcNow < deadline)
        {
            if (_server_process is { HasExited: true })
                throw new InvalidOperationException(
                    $"Server process exited early (code {_server_process.ExitCode}).\n{ServerLogDump()}");

            try
            {
                var resp = await http.GetAsync(BaseUrl + "/");
                if (resp.IsSuccessStatusCode) return;
            }
            catch { /* not up yet */ }

            await Task.Delay(250);
        }

        throw new TimeoutException($"Server did not become ready at {BaseUrl} within {timeout}.\n{ServerLogDump()}");
    }

    private string ServerLogDump() => "--- server output ---\n" + string.Join("\n", _serverLog);

    private static int GetFreePort()
    {
        var listener = new TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private async Task WithMasterConnectionAsync(Func<SqlCommand, Task> action)
    {
        const int maxAttempts = 5;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var conn = new SqlConnection(_masterConnString);
                await conn.OpenAsync();
                await using var cmd = conn.CreateCommand();
                await action(cmd);
                return;
            }
            catch (SqlException) when (attempt < maxAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(400 * attempt));
            }
        }
    }
}
