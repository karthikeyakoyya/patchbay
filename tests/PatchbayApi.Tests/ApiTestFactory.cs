using PatchbayApi.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace PatchbayApi.Tests;

/// <summary>
/// Hosts the real API in-process (real controllers, real routing, real JSON settings) on one
/// shared in-memory SQLite connection. The app's own startup seeds the demo data, so ids are
/// stable: equipment 1-5 (1 Shure, 2 Rode, 3 Xenyx, 4 Sony, 5 XLR) and members 1-3
/// (1 Aditi ShowHost, 2 Farhan Member with cap 2, 3 Karthikeya EditorInChief).
/// </summary>
public class ApiTestFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public ApiTestFactory()
    {
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var existing = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (existing is not null) services.Remove(existing);

            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }
}
