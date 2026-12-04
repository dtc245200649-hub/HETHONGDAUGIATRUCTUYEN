using BidValidationService.Data;
using BidValidationService.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();

var dbProvider = builder.Configuration["DatabaseProvider"] ?? "Postgres";
if (dbProvider.Equals("InMemory", StringComparison.OrdinalIgnoreCase))
{
    var dbName = builder.Configuration["InMemoryDatabaseName"] ?? "ValidationTestDb";
    builder.Services.AddDbContext<ValidationDbContext>(options =>
        options.UseInMemoryDatabase(dbName));
}
else
{
    builder.Services.AddDbContext<ValidationDbContext>(options =>
        options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));
}

var app = builder.Build();

app.MapGrpcService<BidValidationGrpcService>();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "BidValidationService" }));

app.Run();

namespace BidValidationService
{
    public class BidValidationEntryPoint { }
}
