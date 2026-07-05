using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using QueryPilot.Domain.AuditLog;
using QueryPilot.Domain.Datasources;
using QueryPilot.Domain.Policies;
using QueryPilot.Domain.Tenants;
using QueryPilot.Infrastructure.Persistence;
using Testcontainers.PostgreSql;
using Xunit;

namespace QueryPilot.TenantIsolationTests;

/// <summary>
/// Cross-tenant isolation tests. Every test attempts a cross-tenant
/// read or write and asserts that the system rejects it. These tests
/// back REQ-NL2SQL-FR-015 and SC-003.
/// </summary>
public sealed class CrossTenantTests : IAsyncLifetime
{
  private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
    .WithImage("pgvector/pgvector:pg16")
    .Build();

  private QueryPilotDbContext _tenantA = null!;
  private QueryPilotDbContext _tenantB = null!;
  private Guid _tenantAId;
  private Guid _tenantBId;

  public async Task InitializeAsync()
  {
    await _postgres.StartAsync();
    var options = new DbContextOptionsBuilder<QueryPilotDbContext>()
      .UseNpgsql(_postgres.GetConnectionString())
      .Options;

    // Initialize schema (in production, EF migrations + the embedded RLS
    // SQL run during app startup; the test container is created here).
    await using (var setup = new QueryPilotDbContext(options, new FixedTenantContext(null, null, "init")))
    {
      await setup.Database.EnsureCreatedAsync();
    }

    var tenantA = Tenant.Create("Tenant A", "tenant-a");
    var tenantB = Tenant.Create("Tenant B", "tenant-b");
    _tenantAId = tenantA.Id;
    _tenantBId = tenantB.Id;

    _tenantA = new QueryPilotDbContext(options, new FixedTenantContext(_tenantAId, null, "test"));
    _tenantB = new QueryPilotDbContext(options, new FixedTenantContext(_tenantBId, null, "test"));

    _tenantA.Tenants.Add(tenantA);
    _tenantA.Tenants.Add(tenantB);
    await _tenantA.SaveChangesAsync();
  }

  public async Task DisposeAsync()
  {
    await _tenantA.DisposeAsync();
    await _tenantB.DisposeAsync();
    await _postgres.DisposeAsync();
  }

  [Fact]
  public async Task Datasource_From_Other_Tenant_Is_Not_Visible()
  {
    // Arrange: tenant A registers a datasource.
    var ds = Datasource.Create(_tenantAId, "orders-db", DatasourceEngine.Postgres, "vault://test/x");
    _tenantA.Datasources.Add(ds);
    await _tenantA.SaveChangesAsync();

    // Act + Assert: tenant B cannot find it (RLS or app filter).
    var fromB = await _tenantB.Datasources
      .Where(d => d.Id == ds.Id)
      .CountAsync();
    Assert.Equal(0, fromB);
  }

  [Fact]
  public async Task Cross_Tenant_Write_Is_Rejected_By_DbContext()
  {
    var ds = Datasource.Create(_tenantAId, "secret", DatasourceEngine.Postgres, "vault://test/y");

    // Attempt to insert via tenant B's context — DbContext guard catches it.
    _tenantB.Datasources.Add(ds);
    await Assert.ThrowsAsync<InvalidOperationException>(
      async () => await _tenantB.SaveChangesAsync());
  }

  [Fact]
  public async Task AccessPolicy_Respects_Tenant_Boundary()
  {
    var ds = Datasource.Create(_tenantAId, "ds", DatasourceEngine.Postgres, "vault://test/z");
    _tenantA.Datasources.Add(ds);
    var policy = AccessPolicy.Create(_tenantAId, ds.Id, "Analyst", "region = 'WEST'", null, null, 100);
    _tenantA.AccessPolicies.Add(policy);
    await _tenantA.SaveChangesAsync();

    var fromB = await _tenantB.AccessPolicies
      .Where(p => p.Id == policy.Id)
      .CountAsync();
    Assert.Equal(0, fromB);
  }

  private sealed class FixedTenantContext(Guid? tenantId, Guid? userId, string correlationId) : ITenantContext
  {
    public Guid? TenantId => tenantId;
    public Guid? UserId => userId;
    public string CorrelationId => correlationId;
  }
}
