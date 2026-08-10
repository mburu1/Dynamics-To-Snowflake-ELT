using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using MockDynamicsApi.Data;
using MockDynamicsApi.Middleware;
using MockDynamicsApi.Services;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Exceptions;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, loggerConfiguration) => loggerConfiguration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithThreadId()
    .Enrich.WithProcessId()
    .Enrich.WithExceptionDetails());

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var activeConnectionName = builder.Configuration["Database:ActiveConnection"] ?? "DefaultConnection";

// The "Testing" environment (WebApplicationFactory-driven integration tests) registers its own
// in-memory AppDbContext instead - registering SqlServer here too would leave two competing
// EF Core providers in the same service collection.
if (!builder.Environment.IsEnvironment("Testing"))
{
    var connectionString = builder.Configuration.GetConnectionString(activeConnectionName)
        ?? throw new InvalidOperationException(
            $"Connection string '{activeConnectionName}' (from Database:ActiveConnection) is not configured.");

    builder.Services.AddDbContext<AppDbContext>(options =>
        options.UseSqlServer(connectionString));
}

builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<IOrderService, OrderService>();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>();

var app = builder.Build();

app.Logger.LogInformation("Using database connection '{ConnectionName}'", activeConnectionName);

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseSerilogRequestLogging();

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program;
