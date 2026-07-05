using Aspire.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder
  .AddPostgres("postgres", password: builder.AddParameter("pg-password", secret: true))
  .WithImage("pgvector/pgvector:pg16")
  .WithDataVolume("pgdata")
  .AddDatabase("querypilot");

var redis = builder.AddRedis("redis").WithDataVolume("redisdata");

var serviceBus = builder.AddAzureServiceBusEmulator("servicebus");

var vault = builder.AddVault("vault", token: builder.AddParameter("vault-token", secret: true))
  .WithDataVolume("vaultdata");

var api = builder.AddProject<Projects.QueryPilot_Api>("api")
  .WithReference(postgres)
  .WithReference(redis)
  .WithReference(serviceBus)
  .WithReference(vault)
  .WithEnvironment("OTEL_EXPORTER_OTLP_ENDPOINT", "http://otel-collector:4317");

builder.AddProject<Projects.QueryPilot_AppHost>(); // placeholder for self-reference

builder.Build().Run();
