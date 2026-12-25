using AuditWorker.Consumers;
using AuditWorker.Data;
using MassTransit;
using Microsoft.EntityFrameworkCore;

var builder = Host.CreateApplicationBuilder(args);

var dbProvider = builder.Configuration["DatabaseProvider"] ?? "Postgres";
if (dbProvider.Equals("InMemory", StringComparison.OrdinalIgnoreCase))
{
    var dbName = builder.Configuration["InMemoryDatabaseName"] ?? "AuditDb";
    builder.Services.AddDbContext<AuditDbContext>(options =>
        options.UseInMemoryDatabase(dbName));
}
else
{
    builder.Services.AddDbContext<AuditDbContext>(options =>
        options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));
}

var useInMemoryBus = builder.Configuration.GetValue<bool>("UseInMemoryBus");
builder.Services.AddMassTransit(x =>
{
    x.AddConsumersFromNamespaceContaining<BidAcceptedAuditConsumer>();
    x.SetEndpointNameFormatter(new KebabCaseEndpointNameFormatter("audit-worker", false));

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

var host = builder.Build();

if (dbProvider.Equals("InMemory", StringComparison.OrdinalIgnoreCase))
{
    using var scope = host.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
    await db.Database.EnsureCreatedAsync();
}

await host.RunAsync();
