using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace QueryPilot.Infrastructure.Telemetry;

/// <summary>
/// Wires Serilog (structured JSON, daily rotation) and OpenTelemetry
/// (traces + metrics) per Constitution VI. The OTLP endpoint is
/// supplied via configuration; in production this points at the
/// Application Insights / Azure Monitor exporter.
/// </summary>
public static class TelemetryServiceCollectionExtensions
{
  public static IServiceCollection AddQueryPilotTelemetry(
    this IServiceCollection services,
    IConfiguration config,
    string serviceName)
  {
    var otlpEndpoint = config["OpenTelemetry:OtlpEndpoint"];
    var environment = config["Environment"] ?? "development";

    Log.Logger = new LoggerConfiguration()
      .MinimumLevel.Information()
      .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
      .Enrich.FromLogContext()
      .Enrich.WithProperty("service.name", serviceName)
      .Enrich.WithProperty("deployment.environment", environment)
      .WriteTo.Console(new CompactJsonFormatter())
      .WriteTo.File(
        new CompactJsonFormatter(),
        path: "logs/yyyy-MM-dd.json",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30)
      .CreateLogger();

    services.AddSerilog();

    services.AddOpenTelemetry()
      .ConfigureResource(rb => rb
        .AddService(serviceName: serviceName, serviceNamespace: "querypilot")
        .AddAttributes(new KeyValuePair<string, object>[]
        {
          new("deployment.environment", environment),
        }))
      .WithTracing(tb =>
      {
        tb.AddAspNetCoreInstrumentation()
          .AddHttpClientInstrumentation()
          .AddSource("QueryPilot.*");
        if (!string.IsNullOrEmpty(otlpEndpoint))
        {
          tb.AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint));
        }
      })
      .WithMetrics(mb =>
      {
        mb.AddAspNetCoreInstrumentation()
          .AddHttpClientInstrumentation()
          .AddRuntimeInstrumentation()
          .AddMeter("QueryPilot.*");
        if (!string.IsNullOrEmpty(otlpEndpoint))
        {
          mb.AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint));
        }
      });

    return services;
  }
}
