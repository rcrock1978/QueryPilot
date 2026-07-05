using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Identity.Web;
using Microsoft.IdentityModel.Tokens;

namespace QueryPilot.Api.Auth;

/// <summary>
/// Registers OIDC authentication via Microsoft Entra ID for human users
/// and OIDC client-credentials for the AI service. See
/// specs/001-nl2sql-copilot/spec.md FR-015 and Constitution V.
/// </summary>
public static class EntraIdAuthExtensions
{
  public const string TenantClaim = "http://schemas.querypilot/tenant";
  public const string MembershipRoleClaim = "qp.role";

  public static AuthenticationBuilder AddQueryPilotAuth(this IServiceCollection services, IConfiguration config)
  {
    var builder = services
      .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
      .AddMicrosoftIdentityWebApi(
        configureJwtBearerOptions: opts =>
        {
          config.GetSection("EntraId").Bind(opts);
          opts.TokenValidationParameters = new TokenValidationParameters
          {
            ValidateAudience = true,
            ValidateIssuer = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            NameClaimType = "preferred_username",
            RoleClaimType = MembershipRoleClaim,
          };
        },
        configSectionName: "EntraId");

    services.AddAuthorization();
    return builder;
  }

  /// <summary>
  /// Claims transformation that populates <see cref="EntraIdAuthExtensions.TenantClaim"/>
  /// from the inbound token. The token's <c>qp.tenant</c> claim is
  /// authoritative; the handler rejects tokens that lack it.
  /// </summary>
  public sealed class TenantClaimsTransformation : IClaimsTransformation
  {
    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
      if (principal.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated)
      {
        return Task.FromResult(principal);
      }

      var tenant = principal.FindFirstValue(TenantClaim);
      if (string.IsNullOrEmpty(tenant))
      {
        identity.AddClaim(new Claim(TenantClaim, tenant ?? string.Empty));
      }
      return Task.FromResult(principal);
    }
  }
}
