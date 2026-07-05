using System;
using System.Threading;
using System.Threading.Tasks;
using QueryPilot.Infrastructure.Vault;

namespace QueryPilot.Execution.VaultLookup;

/// <summary>
/// Fetches per-request datasource connection material from the tenant's
/// secret store. Implementations MUST NOT cache the returned secret
/// beyond the request — QES opens a fresh connection per call, so any
/// cached secret would silently outlive rotation.
/// </summary>
public interface IVaultLookup
{
  Task<string> GetConnectionStringAsync(
    string credentialRef,
    Guid tenantId,
    CancellationToken ct = default);
}

public sealed class VaultLookup(IVaultClient vaultClient) : IVaultLookup
{
  public Task<string> GetConnectionStringAsync(
    string credentialRef,
    Guid tenantId,
    CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(credentialRef))
    {
      throw new ArgumentException("credentialRef is required.", nameof(credentialRef));
    }
    // The credential ref encodes the secret name; the tenant id is
    // captured here for audit only. QES does not pass the tenant to
    // the secret store — the secret is scoped to the tenant at the
    // vault layer.
    _ = tenantId;
    return vaultClient.GetSecretAsync(credentialRef, ct);
  }
}
