using System.Text.Json.Serialization;
using AuctionApi.Data;
using AuctionApi.Services;
using Contracts.Grpc;
using MassTransit;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddOpenApi();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var dbProvider = builder.Configuration["DatabaseProvider"] ?? "Postgres";
if (dbProvider.Equals("InMemory", StringComparison.OrdinalIgnoreCase))
{
    var dbName = builder.Configuration["InMemoryDatabaseName"] ?? "AuctionDb";
    builder.Services.AddDbContext<AuctionDbContext>(options =>
        options.UseInMemoryDatabase(dbName));
}
else
{
    builder.Services.AddDbContext<AuctionDbContext>(options =>
        options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));
}

var useLocalValidation = builder.Configuration.GetValue<bool>("UseLocalBidValidation");
if (useLocalValidation)
{
    builder.Services.AddScoped<IBidValidationClient, LocalBidValidationClient>();
}
else
{
    AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);
    var grpcUrl = builder.Configuration["GrpcSettings:BidValidationUrl"] ?? "http://localhost:5102";
    builder.Services.AddGrpcClient<BidValidationGrpc.BidValidationGrpcClient>(o =>
    {
        o.Address = new Uri(grpcUrl);
    });
    builder.Services.AddScoped<IBidValidationClient, GrpcBidValidationClient>();
}

var useInMemoryBus = builder.Configuration.GetValue<bool>("UseInMemoryBus");
builder.Services.AddMassTransit(x =>
{
    x.SetEndpointNameFormatter(new KebabCaseEndpointNameFormatter("auction-api", false));

    if (useInMemoryBus)
    {
        x.UsingInMemory((context, cfg) => cfg.ConfigureEndpoints(context));
    }
    else
    {
        x.UsingRabbitMq((context, cfg) =>
        {
            cfg.Host(builder.Configuration["RabbitMq:Host"] ?? "localhost", "/", h =>
            {
                h.Username(builder.Configuration["RabbitMq:Username"] ?? "guest");
                h.Password(builder.Configuration["RabbitMq:Password"] ?? "guest");
            });
            cfg.ConfigureEndpoints(context);
        });
    }
});

builder.Services.AddScoped<IAuctionClosingService, AuctionClosingService>();
if (builder.Configuration.GetValue("EnableAuctionClosingWorker", true))
{
    builder.Services.AddHostedService<AuctionClosingBackgroundService>();
}

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors();
app.UseAuthorization();
app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "AuctionApi" }));
app.MapControllers();

await DbInitializer.InitializeAsync(app.Services);

app.Run();

namespace AuctionApi
{
    public class AuctionApiEntryPoint { }
}
