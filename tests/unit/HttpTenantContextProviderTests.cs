using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using QueryPilot.Api.Controllers;
using Xunit;

namespace QueryPilot.UnitTests;

public sealed class HttpTenantContextProviderTests
{
  [Fact]
  public void Returns_Defaults_When_No_HttpContext()
  {
    var accessor = new HttpContextAccessor { HttpContext = null };
    var provider = new HttpTenantContextProvider(accessor);
    Assert.Null(provider.TenantId);
    Assert.Null(provider.UserId);
    Assert.Equal(string.Empty, provider.CorrelationId);
  }

  [Fact]
  public void Reads_Tenant_From_Claims()
  {
    var ctx = new DefaultHttpContext();
    ctx.User = new System.Security.Claims.ClaimsPrincipal(
      new System.Security.Claims.ClaimsIdentity(
        new[]
        {
          new System.Security.Claims.Claim(
            QueryPilot.Api.Auth.EntraIdAuthExtensions.TenantClaim,
            "0190a3b4-7c2e-7abc-9def-0123456789ab"),
        },
        authenticationType: "test"));
    var accessor = new HttpContextAccessor { HttpContext = ctx };
    var provider = new HttpTenantContextProvider(accessor);
    Assert.Equal(System.Guid.Parse("0190a3b4-7c2e-7abc-9def-0123456789ab"), provider.TenantId);
  }
}
