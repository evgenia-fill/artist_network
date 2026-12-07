using System.Text;
using MassTransit;
using Prometheus;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;
using PixelFlow.Infrastructure.Observability;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PixelFlow.Api.Middleware;
using PixelFlow.Api.Realtime;
using PixelFlow.Application.Abstractions;
using PixelFlow.Application;
using PixelFlow.Domain.Entities;
using PixelFlow.Infrastructure;
using PixelFlow.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, _, logging) => logging
    .MinimumLevel.Is(context.Configuration.GetValue("Observability:LogLevel", LogEventLevel.Information))
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("service", "pixelflow-api")
    .WriteTo.Console(new RenderedCompactJsonFormatter()));
var jwtKey = builder.Configuration["Auth:JwtKey"];

if (string.IsNullOrWhiteSpace(jwtKey) ||
    Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException(
        "Не настроен Auth:JwtKey. Нужен ключ минимум 32 байта.");
}

builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

var issuer = builder.Configuration["Auth:Issuer"] ?? "PixelFlow";
var audience = builder.Configuration["Auth:Audience"] ?? "PixelFlow";

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = issuer,

                ValidateAudience = true,
                ValidAudience = audience,

                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(jwtKey)),

                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30)
            };
    });

builder.Services.AddAuthorization();

builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddSingleton<IImageChangeNotifier, SignalRImageChangeNotifier>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddMassTransit(x =>
{
    x.SetKebabCaseEndpointNameFormatter();
    x.AddConsumer<JobCompletedConsumer>();
    x.AddConsumer<JobFailedConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host(builder.Configuration["RabbitMq:Host"], "/", h =>
        {
            h.Username(builder.Configuration["RabbitMq:Username"]!);
            h.Password(builder.Configuration["RabbitMq:Password"]!);
        });
        cfg.ConfigureEndpoints(context);
    });
});


builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy
            .WithOrigins(
                "http://localhost:5173",
                "http://127.0.0.1:5173"
            )
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});


var app = builder.Build();
if (app.Configuration.GetValue<bool>("Database:MigrateOnStart"))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseHttpMetrics();
app.UseSerilogRequestLogging(options =>
{
    options.GetLevel = (context, _, exception) =>
        context.Request.Path.StartsWithSegments("/health") ||
        context.Request.Path.StartsWithSegments("/metrics")
            ? LogEventLevel.Verbose
            : exception is not null || context.Response.StatusCode >= 500
                ? LogEventLevel.Error
                : context.Response.StatusCode >= 400
                    ? LogEventLevel.Warning
                    : LogEventLevel.Information;
    options.EnrichDiagnosticContext = (diagnostics, context) =>
        diagnostics.Set("correlationId", context.Response.Headers["X-Correlation-Id"].ToString());
});
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHub<ImageUpdatesHub>("/hubs/images");
app.MapGet("/health", () => Results.Ok("Healthy"));
app.MapMetrics();

app.Run();