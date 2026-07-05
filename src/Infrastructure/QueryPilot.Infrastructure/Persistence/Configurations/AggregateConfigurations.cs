using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using QueryPilot.Domain.Datasources;
using QueryPilot.Domain.Tenants;
using QueryPilot.Domain.AuditLog;
using QueryPilot.Domain.Policies;

namespace QueryPilot.Infrastructure.Persistence.Configurations;

internal sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
  public void Configure(EntityTypeBuilder<Tenant> b)
  {
    b.ToTable("tenant");
    b.HasKey(x => x.Id);
    b.Property(x => x.Id).HasColumnName("id");
    b.Property(x => x.Name).HasColumnName("name").IsRequired();
    b.Property(x => x.Slug).HasColumnName("slug").IsRequired();
    b.Property(x => x.CreatedAt).HasColumnName("created_at");
    b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
    b.Property(x => x.Status)
      .HasColumnName("status")
      .HasConversion(new EnumToStringConverter<TenantStatus>())
      .HasMaxLength(32);
    b.HasIndex(x => x.Slug).IsUnique();
  }
}

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
  public void Configure(EntityTypeBuilder<User> b)
  {
    b.ToTable("app_user");
    b.HasKey(x => x.Id);
    b.Property(x => x.Id).HasColumnName("id");
    b.Property(x => x.ExternalSubject).HasColumnName("external_subject").IsRequired();
    b.Property(x => x.Email).HasColumnName("email").IsRequired();
    b.Property(x => x.DisplayName).HasColumnName("display_name");
    b.Property(x => x.CreatedAt).HasColumnName("created_at");
    b.HasIndex(x => x.ExternalSubject).IsUnique();
  }
}

internal sealed class UserTenantMembershipConfiguration : IEntityTypeConfiguration<UserTenantMembership>
{
  public void Configure(EntityTypeBuilder<UserTenantMembership> b)
  {
    b.ToTable("user_tenant_membership");
    b.HasKey(x => new { x.TenantId, x.UserId });
    b.Property(x => x.TenantId).HasColumnName("tenant_id");
    b.Property(x => x.UserId).HasColumnName("user_id");
    b.Property(x => x.Role)
      .HasColumnName("role")
      .HasConversion(new EnumToStringConverter<MembershipRole>())
      .HasMaxLength(32);
    b.Property(x => x.Status)
      .HasColumnName("status")
      .HasConversion(new EnumToStringConverter<MembershipStatus>())
      .HasMaxLength(32);
    b.Property(x => x.CreatedAt).HasColumnName("created_at");
  }
}

internal sealed class DatasourceConfiguration : IEntityTypeConfiguration<Datasource>
{
  public void Configure(EntityTypeBuilder<Datasource> b)
  {
    b.ToTable("datasource");
    b.HasKey(x => x.Id);
    b.Property(x => x.Id).HasColumnName("id");
    b.Property(x => x.TenantId).HasColumnName("tenant_id");
    b.Property(x => x.Name).HasColumnName("name").IsRequired();
    b.Property(x => x.Engine)
      .HasColumnName("engine")
      .HasConversion(new EnumToStringConverter<DatasourceEngine>())
      .HasMaxLength(16);
    b.Property(x => x.Host).HasColumnName("host");
    b.Property(x => x.Port).HasColumnName("port");
    b.Property(x => x.DatabaseName).HasColumnName("database_name");
    b.Property(x => x.CredentialRef).HasColumnName("credential_ref").IsRequired();
    b.Property(x => x.Status)
      .HasColumnName("status")
      .HasConversion(new EnumToStringConverter<DatasourceStatus>())
      .HasMaxLength(32);
    b.Property(x => x.SchemaIngestedAt).HasColumnName("schema_ingested_at");
    b.Property(x => x.CreatedAt).HasColumnName("created_at");
    b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
    b.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
  }
}

internal sealed class AccessPolicyConfiguration : IEntityTypeConfiguration<AccessPolicy>
{
  public void Configure(EntityTypeBuilder<AccessPolicy> b)
  {
    b.ToTable("access_policy");
    b.HasKey(x => x.Id);
    b.Property(x => x.Id).HasColumnName("id");
    b.Property(x => x.TenantId).HasColumnName("tenant_id");
    b.Property(x => x.DatasourceId).HasColumnName("datasource_id");
    b.Property(x => x.SubjectRole).HasColumnName("subject_role");
    b.Property(x => x.RowPredicate).HasColumnName("row_predicate");
    b.Property(x => x.ColumnAllowlist).HasColumnName("column_allowlist");
    b.Property(x => x.ColumnDenylist).HasColumnName("column_denylist");
    b.Property(x => x.Priority).HasColumnName("priority");
    b.Property(x => x.Enabled).HasColumnName("enabled");
    b.Property(x => x.CreatedAt).HasColumnName("created_at");
    b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
    b.HasIndex(x => new { x.TenantId, x.DatasourceId, x.Priority });
  }
}

internal sealed class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
  public void Configure(EntityTypeBuilder<AuditLogEntry> b)
  {
    b.ToTable("audit_log_entry");
    b.HasKey(x => x.Id);
    b.Property(x => x.Id).HasColumnName("id");
    b.Property(x => x.TenantId).HasColumnName("tenant_id");
    b.Property(x => x.ActorUserId).HasColumnName("actor_user_id");
    b.Property(x => x.Action).HasColumnName("action").IsRequired();
    b.Property(x => x.ResourceType).HasColumnName("resource_type");
    b.Property(x => x.ResourceId).HasColumnName("resource_id");
    b.Property(x => x.Outcome)
      .HasColumnName("outcome")
      .HasConversion(new EnumToStringConverter<AuditOutcome>())
      .HasMaxLength(16);
    b.Property(x => x.Details).HasColumnName("details").HasColumnType("jsonb");
    b.Property(x => x.CorrelationId).HasColumnName("correlation_id");
    b.Property(x => x.CreatedAt).HasColumnName("created_at");
    b.HasIndex(x => new { x.TenantId, x.CreatedAt });
  }
}
