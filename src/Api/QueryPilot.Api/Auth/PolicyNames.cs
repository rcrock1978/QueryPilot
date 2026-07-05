namespace QueryPilot.Api.Auth;

/// <summary>
/// Centralized authorization policy names. Reference these in
/// <c>[Authorize(Policy = PolicyNames.CanManagePolicies)]</c> rather than
/// hardcoding strings. See specs/001-nl2sql-copilot/data-model.md §AccessPolicy.
/// </summary>
public static class PolicyNames
{
  public const string CanReadDatasources = "qp.datasource.read";
  public const string CanRegisterDatasource = "qp.datasource.register";
  public const string CanSubmitQuery = "qp.query.submit";
  public const string CanExecuteQuery = "qp.query.execute";
  public const string CanValidateQuery = "qp.query.validate";
  public const string CanManageSavedQueries = "qp.saved_query.manage";
  public const string CanManagePolicies = "qp.policy.manage";
  public const string CanReadAuditLog = "qp.audit.read";
  public const string IsTenantOwner = "qp.tenant.owner";
}

public static class Roles
{
  public const string Reader = "Reader";
  public const string Analyst = "Analyst";
  public const string Author = "Author";
  public const string Admin = "Admin";
  public const string TenantOwner = "TenantOwner";
}
