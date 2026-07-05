using System;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using QueryPilot.Api.Auth;

namespace QueryPilot.Api.Controllers;

public sealed class HttpTenantContextProvider : ITenantContextProvider
{
  private readonly IHttpContextAccessor _accessor;

  public HttpTenantContextProvider(IHttpContextAccessor accessor)
  {
    _accessor = accessor;
  }

  public Guid? TenantId
  {
    get
    {
      var raw = _accessor.HttpContext?.User.FindFirst(EntraIdAuthExtensions.TenantClaim)?.Value;
      return Guid.TryParse(raw, out var id) ? id : null;
    }
  }

  public Guid? UserId
  {
    get
    {
      var raw = _accessor.HttpContext?.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
      return Guid.TryParse(raw, out var id) ? id : null;
    }
  }

  public string CorrelationId
  {
    get
    {
      var ctx = _accessor.HttpContext;
      if (ctx is null) return string.Empty;
      if (ctx.Request.Headers.TryGetValue("X-Correlation-Id", out var v) && !string.IsNullOrEmpty(v))
      {
        return v.ToString();
      }
      return ctx.TraceIdentifier;
    }
  }

  public string Role
  {
    get
    {
      var ctx = _accessor.HttpContext;
      return ctx?.User.FindFirst(EntraIdAuthExtensions.MembershipRoleClaim)?.Value
             ?? Roles.Reader;
    }
  }
}
