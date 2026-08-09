using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using QuickCart.Application;
using QuickCart.Domain;
using QuickCart.Infrastructure.Persistence;

namespace QuickCart.IntegrationTests;

/// <summary>
/// Boots the real QuickCart.Web app in-memory and points it at a UNIQUELY-NAMED, THROWAWAY
/// SQL Server database on a standing (always-warm) instance. Everything runs for real —
/// EF repositories, the OrderPricer, and the FakePaymentGateway — except <see cref="IEmailSender"/>,
/// which is the only mocked dependency (so we can Verify it without sending mail).
/// </summary>
public sealed class QuickCartWebFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _dbName = $"QuickCart_Test_{Guid.NewGuid():N}";
    private readonly string _appConnString;
    private readonly string _masterConnString;
    private readonly string _server;
    private readonly bool _fromEnv;

    /// <summary>The ONLY mocked dependency — exposed so tests can Verify confirmation emails.</summary>
    public Mock<IEmailSender> EmailMock { get; } = new();

    /// <summary>One-line reproducibility banner: which standing server and throwaway DB this run used.</summary>
    public string Description =>
        $"SQL Server '{_server}' (standing instance — no cold start; base from " +
        $"{(_fromEnv ? "env var QUICKCART_TEST_SQL" : "default")}). Test database: {_dbName}";

    public QuickCartWebFactory()
    {
        var envBase = Environment.GetEnvironmentVariable("QUICKCART_TEST_SQL");
        _fromEnv = !string.IsNullOrWhiteSpace(envBase);

        // BASE points at the SERVER (no database) — used to reach master for create/drop.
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
            $"[QuickCartWebFactory] SQL Server: '{_server}' (standing instance, base from " +
            $"{(_fromEnv ? "env var QUICKCART_TEST_SQL" : "default")}).");
        Console.WriteLine($"[QuickCartWebFactory] Test database: {_dbName}");

        // Warm-up + create the throwaway DB on master, resilient to a momentary blip.
        await WithMasterConnectionAsync(async cmd =>
        {
            cmd.CommandText = $"IF DB_ID('{_dbName}') IS NULL CREATE DATABASE [{_dbName}];";
            await cmd.ExecuteNonQueryAsync();
        });

        // Build the schema on the per-run DB. Migrate() matches production (stage 04 migrations),
        // then seed the standard catalogue.
        await using var db = new QuickCartDbContext(BuildAppOptions());
        await db.Database.MigrateAsync();

        if (!await db.Products.AnyAsync())
        {
            db.Products.Add(new Product("SKU-A", "Widget", 25.00m, 10));
            db.Products.Add(new Product("SKU-B", "Gadget", 10.00m, 10));
            await db.SaveChangesAsync();
        }
    }

    public override async ValueTask DisposeAsync()
    {
        SqlConnection.ClearAllPools();

        // Best-effort, idempotent drop. Never fail the run if cleanup hiccups — just log it.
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
            Console.WriteLine($"[QuickCartWebFactory] Dropped test database: {_dbName}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[QuickCartWebFactory] WARNING: could not drop {_dbName}: {ex.Message}");
        }

        await base.DisposeAsync();
    }

    // ---- Test-service wiring -------------------------------------------

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            // Repoint the DbContext at the throwaway test database (retry-resilient).
            services.RemoveAll<DbContextOptions<QuickCartDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<QuickCartDbContext>();
            services.RemoveAll<DbConnection>();
            services.AddDbContext<QuickCartDbContext>(o =>
                o.UseSqlServer(_appConnString, sql => sql.EnableRetryOnFailure()));

            // Mock ONLY the email sender. Everything else (repos, pricing, gateway) stays real.
            services.RemoveAll<IEmailSender>();
            services.AddScoped(_ => EmailMock.Object);
        });
    }

    // ---- Helpers for tests ---------------------------------------------

    /// <summary>A fresh DbContext (no identity-map carryover) for straight-from-the-DB assertions.</summary>
    public QuickCartDbContext NewDbContext() => new(BuildAppOptions());

    /// <summary>
    /// Reset to a known baseline so tests are order-independent (FIRST: Isolated):
    /// no orders, both SKUs back to stock 10, and the email mock's recorded calls cleared.
    /// </summary>
    public async Task ResetAsync()
    {
        await using var db = NewDbContext();
        await db.Database.ExecuteSqlRawAsync("DELETE FROM [OrderLineRecord]; DELETE FROM [Orders];");
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE [Products] SET [Stock] = 10 WHERE [Sku] IN ('SKU-A', 'SKU-B');");

        EmailMock.Invocations.Clear();
    }

    private DbContextOptions<QuickCartDbContext> BuildAppOptions() =>
        new DbContextOptionsBuilder<QuickCartDbContext>()
            .UseSqlServer(_appConnString, o => o.EnableRetryOnFailure())
            .Options;

    /// <summary>Open a master connection with a few short retries, then run <paramref name="action"/>.</summary>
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
