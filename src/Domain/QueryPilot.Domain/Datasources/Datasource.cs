using System;

namespace QueryPilot.Domain.Datasources;

public sealed class Datasource
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public Guid TenantId { get; private set; }
  public string Name { get; private set; } = string.Empty;
  public DatasourceEngine Engine { get; private set; }
  public string? Host { get; private set; }
  public int? Port { get; private set; }
  public string? DatabaseName { get; private set; }
  public string CredentialRef { get; private set; } = string.Empty;
  public DatasourceStatus Status { get; private set; } = DatasourceStatus.Active;
  public DateTimeOffset? SchemaIngestedAt { get; private set; }
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
  public DateTimeOffset UpdatedAt { get; private set; } = DateTimeOffset.UtcNow;

  private Datasource() { }

  public static Datasource Create(
    Guid tenantId,
    string name,
    DatasourceEngine engine,
    string credentialRef,
    string? host = null,
    int? port = null,
    string? databaseName = null)
  {
    if (tenantId == Guid.Empty) throw new ArgumentException("tenantId required.", nameof(tenantId));
    if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("name required.", nameof(name));
    if (string.IsNullOrWhiteSpace(credentialRef)) throw new ArgumentException("credentialRef required.", nameof(credentialRef));
    if (!credentialRef.StartsWith("vault://", StringComparison.OrdinalIgnoreCase)
        && !credentialRef.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
    {
      throw new ArgumentException("credentialRef must be a vault URI.", nameof(credentialRef));
    }

    return new Datasource
    {
      TenantId = tenantId,
      Name = name.Trim(),
      Engine = engine,
      Host = host,
      Port = port,
      DatabaseName = databaseName,
      CredentialRef = credentialRef,
    };
  }

  public void MarkSchemaIngested()
  {
    SchemaIngestedAt = DateTimeOffset.UtcNow;
    UpdatedAt = SchemaIngestedAt.Value;
  }

  public void RotateCredential(string newCredentialRef)
  {
    if (string.IsNullOrWhiteSpace(newCredentialRef))
    {
      throw new ArgumentException("newCredentialRef required.", nameof(newCredentialRef));
    }
    CredentialRef = newCredentialRef;
    UpdatedAt = DateTimeOffset.UtcNow;
  }

  public void Disconnect()
  {
    if (Status == DatasourceStatus.Disabled) return;
    Status = DatasourceStatus.Disconnected;
    UpdatedAt = DateTimeOffset.UtcNow;
  }

  public void Disable()
  {
    Status = DatasourceStatus.Disabled;
    UpdatedAt = DateTimeOffset.UtcNow;
  }
}

public enum DatasourceEngine
{
  Postgres,
  Snowflake,
  BigQuery,
  SqlServer,
}

public enum DatasourceStatus
{
  Active,
  Disconnected,
  Disabled,
}
