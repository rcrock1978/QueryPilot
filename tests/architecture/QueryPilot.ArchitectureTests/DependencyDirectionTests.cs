using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace QueryPilot.ArchitectureTests;

/// <summary>
/// Enforces the dependency direction mandated by Constitution II:
/// Domain ← Application ← Infrastructure ← Presentation. Direct
/// references that bypass these layers (e.g., Infrastructure importing
/// the API project, Domain importing vendor SDKs) fail the build.
/// </summary>
public class DependencyDirectionTests
{
  private static readonly Architecture Architecture = new ArchLoader()
    .LoadAssemblies(
      typeof(QueryPilot.Domain.Tenants.Tenant).Assembly,
      typeof(QueryPilot.Application.Policies.PolicyResolver).Assembly,
      typeof(QueryPilot.Infrastructure.Persistence.QueryPilotDbContext).Assembly,
      typeof(QueryPilot.Execution.QueryExecutionService).Assembly,
      typeof(QueryPilot.Api.Auth.PolicyNames).Assembly)
    .Build();

  [Fact]
  public void Domain_Must_Not_Depend_On_Application()
  {
    Types().That().ResideInNamespace("QueryPilot.Domain", true)
      .ShouldNot().DependOnAny(
        Types().That().ResideInNamespace("QueryPilot.Application", true))
      .Check(Architecture);
  }

  [Fact]
  public void Domain_Must_Not_Depend_On_Infrastructure()
  {
    Types().That().ResideInNamespace("QueryPilot.Domain", true)
      .ShouldNot().DependOnAny(
        Types().That().ResideInNamespace("QueryPilot.Infrastructure", true))
      .Check(Architecture);
  }

  [Fact]
  public void Domain_Must_Not_Depend_On_Api()
  {
    Types().That().ResideInNamespace("QueryPilot.Domain", true)
      .ShouldNot().DependOnAny(
        Types().That().ResideInNamespace("QueryPilot.Api", true))
      .Check(Architecture);
  }

  [Fact]
  public void Application_Must_Not_Depend_On_Infrastructure_Or_Api()
  {
    Types().That().ResideInNamespace("QueryPilot.Application", true)
      .ShouldNot().DependOnAny(
        Types().That().ResideInNamespace("QueryPilot.Infrastructure", true),
        Types().That().ResideInNamespace("QueryPilot.Api", true))
      .Check(Architecture);
  }

  [Fact]
  public void Infrastructure_May_Depend_On_Application_And_Domain()
  {
    Types().That().ResideInNamespace("QueryPilot.Infrastructure", true)
      .ShouldNot().DependOnAny(
        Types().That().ResideInNamespace("QueryPilot.Api", true))
      .Check(Architecture);
  }

  [Fact]
  public void Domain_Must_Not_Reference_Vendor_Sdks_Directly()
  {
    // Per Constitution III, model providers live behind IModelProvider.
    // The Domain layer must not import vendor SDKs.
    var forbidden = new[]
    {
      "OpenAI",
      "Anthropic",
      "Google.Cloud.BigQuery.V2",
    };
    foreach (var ns in forbidden)
    {
      Types().That().ResideInNamespace("QueryPilot.Domain", true)
        .ShouldNot().DependOnAny(
          Types().That().ResideInNamespace(ns, true))
        .Check(Architecture);
    }
  }
}
