using System.Threading;
using System.Threading.Tasks;
using Azure;
using Azure.Security.KeyVault.Secrets;

namespace QueryPilot.Infrastructure.Vault;

/// <summary>
/// ACL for accessing the tenant secret store. Implementations MUST NOT
/// log or persist the returned secret material. See
/// <c>specs/001-nl2sql-copilot/contracts/api.md</c> §1 — credentials
/// are received on datasource registration, written to the vault, and
/// never echoed back (REQ-NL2SQL-FR-017).
/// </summary>
public interface IVaultClient
{
  /// <summary>Store a secret at the given vault URI. Returns the URI.</summary>
  Task<string> SetSecretAsync(string vaultUri, string secretName, string value, CancellationToken ct = default);

  /// <summary>
  /// Retrieve a secret by vault URI. The returned value is sensitive and
  /// MUST NOT be logged, stored, or returned to API clients.
  /// </summary>
  Task<string> GetSecretAsync(string vaultUri, CancellationToken ct = default);

  /// <summary>Rotate the secret at the given URI. Returns the new URI.</summary>
  Task<string> RotateSecretAsync(string vaultUri, string newValue, CancellationToken ct = default);

  /// <summary>Delete (soft) the secret. Idempotent.</summary>
  Task DeleteSecretAsync(string vaultUri, CancellationToken ct = default);
}

/// <summary>
/// Default <see cref="IVaultClient"/> backed by Azure Key Vault. The
/// connection string is built from workload-identity credentials; no
/// application-managed secrets are required.
/// </summary>
public sealed class KeyVaultVaultClient(SecretClientFactory factory) : IVaultClient
{
  private readonly SecretClientFactory _factory = factory;

  public async Task<string> SetSecretAsync(
    string vaultUri, string secretName, string value, CancellationToken ct = default)
  {
    var (vaultUrl, _) = ParseUri(vaultUri);
    var client = _factory.Create(vaultUrl);
    var response = await client.SetSecretAsync(secretName, value, ct).ConfigureAwait(false);
    return $"{vaultUrl}/secrets/{response.Value.Name}";
  }

  public async Task<string> GetSecretAsync(string vaultUri, CancellationToken ct = default)
  {
    var (vaultUrl, secretName) = ParseUri(vaultUri);
    var client = _factory.Create(vaultUrl);
    var response = await client.GetSecretAsync(secretName, ct).ConfigureAwait(false);
    return response.Value.Value;
  }

  public async Task<string> RotateSecretAsync(
    string vaultUri, string newValue, CancellationToken ct = default)
  {
    var (vaultUrl, secretName) = ParseUri(vaultUri);
    var client = _factory.Create(vaultUrl);
    var response = await client.SetSecretAsync(secretName, newValue, ct).ConfigureAwait(false);
    return $"{vaultUrl}/secrets/{response.Value.Name}";
  }

  public async Task DeleteSecretAsync(string vaultUri, CancellationToken ct = default)
  {
    var (vaultUrl, secretName) = ParseUri(vaultUri);
    var client = _factory.Create(vaultUrl);
    await client.StartDeleteSecretAsync(secretName, ct).ConfigureAwait(false);
  }

  private static (Uri vaultUrl, string secretName) ParseUri(string vaultUri)
  {
    if (!Uri.TryCreate(vaultUri, UriKind.Absolute, out var uri))
    {
      throw new ArgumentException($"Invalid vault URI: {vaultUri}", nameof(vaultUri));
    }

    // Accepted shapes:
    //   https://<vault>.vault.azure.net/secrets/<name>
    //   vault://<vault>.vault.azure.net/secrets/<name>
    var path = uri.AbsolutePath.TrimStart('/');
    var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
    if (parts.Length < 2 || !string.Equals(parts[0], "secrets", StringComparison.OrdinalIgnoreCase))
    {
      throw new ArgumentException(
        $"Vault URI must be of the form <vault>/secrets/<name>, got: {vaultUri}",
        nameof(vaultUri));
    }

    var vaultUrl = new Uri($"{uri.Scheme}://{uri.Host}");
    var secretName = parts[1];
    return (vaultUrl, secretName);
  }
}

/// <summary>Factory for <see cref="SecretClient"/> instances.</summary>
public sealed class SecretClientFactory(Func<Uri, SecretClient> creator)
{
  public SecretClient Create(Uri vaultUrl) => creator(vaultUrl);
}
