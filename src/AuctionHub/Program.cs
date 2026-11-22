using AuctionHub.Consumers;
using AuctionHub.Hubs;
using MassTransit;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.SetIsOriginAllowed(_ => true)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

var useInMemoryBus = builder.Configuration.GetValue<bool>("UseInMemoryBus");
builder.Services.AddMassTransit(x =>
{
    x.AddConsumersFromNamespaceContaining<BidAcceptedConsumer>();
    x.SetEndpointNameFormatter(new KebabCaseEndpointNameFormatter("auction-hub", false));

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

var app = builder.Build();

app.UseCors();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", service = "AuctionHub" }));
app.MapHub<AuctionSignalRHub>("/hubs/auction");

app.Run();

namespace AuctionHub
{
    public class AuctionHubEntryPoint { }
}
