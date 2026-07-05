using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pgvector.EntityFrameworkCore;
using QueryPilot.Domain.AuditLog;
using QueryPilot.Domain.Datasources;
using QueryPilot.Domain.Messaging;
using QueryPilot.Domain.Policies;
using QueryPilot.Domain.Queries;
using QueryPilot.Domain.SavedQueries;
using QueryPilot.Domain.Tenants;

namespace QueryPilot.Infrastructure.Persistence;

/// <summary>
/// Root DbContext for QueryPilot. Implements the tenant-scoped data access
/// pattern (REQ-NL2SQL-FR-015). All read paths apply the current tenant id
/// from <see cref="ITenantContext"/>; write paths assert tenant ownership
/// of every entity. Defense-in-depth RLS is enabled at the database layer.
/// </summary>
public sealed class QueryPilotDbContext(
  DbContextOptions<QueryPilotDbContext> options,
  ITenantContext tenantContext) : DbContext(options)
{
  public ITenantContext TenantContext => tenantContext;

  public DbSet<Tenant> Tenants => Set<Tenant>();
  public DbSet<User> Users => Set<User>();
  public DbSet<UserTenantMembership> Memberships => Set<UserTenantMembership>();
  public DbSet<Datasource> Datasources => Set<Datasource>();
  public DbSet<SchemaMetadata> SchemaMetadata => Set<SchemaMetadata>();
  public DbSet<SchemaEmbedding> SchemaEmbeddings => Set<SchemaEmbedding>();
  public DbSet<QueryRequest> QueryRequests => Set<QueryRequest>();
  public DbSet<GeneratedQuery> GeneratedQueries => Set<GeneratedQuery>();
  public DbSet<DisambiguationPrompt> Disambiguations => Set<DisambiguationPrompt>();
  public DbSet<RedactionMap> RedactionMaps => Set<RedactionMap>();
  public DbSet<AccessPolicy> AccessPolicies => Set<AccessPolicy>();
  public DbSet<SavedQuery> SavedQueries => Set<SavedQuery>();
  public DbSet<SavedQueryRevision> SavedQueryRevisions => Set<SavedQueryRevision>();
  public DbSet<SavedQueryTag> SavedQueryTags => Set<SavedQueryTag>();
  public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();
  public DbSet<OutboxEvent> OutboxEvents => Set<OutboxEvent>();

  protected override void OnModelCreating(ModelBuilder modelBuilder)
  {
    modelBuilder.HasPostgresExtension("vector");
    modelBuilder.HasPostgresExtension("pgcrypto");

    modelBuilder.ApplyConfigurationsFromAssembly(
      typeof(QueryPilotDbContext).Assembly,
      t => t.Namespace?.Contains("Persistence.Configurations") ?? false);
  }

  /// <summary>
  /// Saves changes with a guard: any entity carrying a <c>tenant_id</c>
  /// must match <see cref="ITenantContext.TenantId"/>, with the documented
  /// exception of the audit-log writer.
  /// </summary>
  public override int SaveChanges()
  {
    EnforceTenantBoundaries();
    return base.SaveChanges();
  }

  public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
  {
    EnforceTenantBoundaries();
    return base.SaveChangesAsync(cancellationToken);
  }

  private void EnforceTenantBoundaries()
  {
    var currentTenant = tenantContext.TenantId;
    if (currentTenant is null)
    {
      // Background/system work that explicitly bypasses tenant context.
      return;
    }

    foreach (var entry in ChangeTracker.Entries())
    {
      if (entry.State is not (EntityState.Added or EntityState.Modified))
      {
        continue;
      }

      var tenantProp = entry.Property("TenantId");
      if (tenantProp is null || tenantProp.CurrentValue is null)
      {
        continue;
      }

      if (entry.Entity is AuditLogEntry)
      {
        // AuditLogEntry writes are routed through the audit-log writer
        // which uses a dedicated connection role bypassing RLS.
        continue;
      }

      var value = (Guid)tenantProp.CurrentValue;
      if (value != currentTenant.Value)
      {
        throw new InvalidOperationException(
          $"Cross-tenant write rejected: entity {entry.Entity.GetType().Name} " +
          $"has tenant_id={value}, current tenant={currentTenant.Value}.");
      }
    }
  }
}

/// <summary>Provides the current tenant id from the request scope.</summary>
public interface ITenantContext
{
  Guid? TenantId { get; }
  Guid? UserId { get; }
  string CorrelationId { get; }
}
