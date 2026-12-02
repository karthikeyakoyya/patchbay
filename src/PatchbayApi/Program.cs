using System.Text.Json.Serialization;
using PatchbayApi.Data;
using PatchbayApi.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Local runs pin port 5080 so the Vite dev proxy (web/vite.config.ts) always finds the API.
// Inside Docker, ASPNETCORE_URLS is set by the image, so the pin is skipped there.
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    builder.WebHost.UseUrls("http://localhost:5080");
}

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        // Enums travel as names ("Microphone", "Overdue"), not integers, because the
        // React client matches on those strings.
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Database provider is configuration, not code:
//   Database:Provider = Sqlite (default, zero setup) or SqlServer
//   ConnectionStrings:Default = the connection string for the chosen provider
// As environment variables: Database__Provider, ConnectionStrings__Default.
var provider = builder.Configuration["Database:Provider"] ?? "Sqlite";
var connectionString = builder.Configuration.GetConnectionString("Default");

builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlServer(connectionString
            ?? throw new InvalidOperationException("ConnectionStrings:Default is required when Database:Provider is SqlServer."));
    }
    else
    {
        options.UseSqlite(connectionString ?? "Data Source=patchbay.db");
    }
});

builder.Services.AddScoped<ICheckoutService, CheckoutService>();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    // SQL Server in a container can accept connections a few seconds after the API starts,
    // so creating the schema is retried instead of crashing on the first refused connection.
    for (var attempt = 1; ; attempt++)
    {
        try
        {
            db.Database.EnsureCreated();
            break;
        }
        catch (Exception) when (attempt < 10)
        {
            Thread.Sleep(TimeSpan.FromSeconds(3));
        }
    }

    // Seed:DataDirectory (equipment.csv, members.csv) loads the station's real gear list.
    // Without it, a small demo data set is used.
    DbSeeder.Seed(db, builder.Configuration["Seed:DataDirectory"]);
}

app.UseSwagger();
app.UseSwaggerUI();

app.UseCors();
app.MapControllers();

app.Run();

// Exposed so the test project's WebApplicationFactory<Program> can host this app in-process.
public partial class Program { }
