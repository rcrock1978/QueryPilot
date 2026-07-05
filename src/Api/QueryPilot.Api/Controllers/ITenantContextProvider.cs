using System;

namespace QueryPilot.Api.Controllers;

/// <summary>
/// Adapter that surfaces the request-scoped tenant context for
/// controllers. The real implementation reads claims populated by
/// <c>EntraIdAuthExtensions.AddQueryPilotAuth</c>.
/// </summary>
public interface ITenantContextProvider
{
  Guid? TenantId { get; }
  Guid? UserId { get; }
  string CorrelationId { get; }
  string Role { get; }
}
