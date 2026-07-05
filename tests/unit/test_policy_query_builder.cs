using System.Collections.Generic;
using System.Linq;
using QueryPilot.Domain.Policies;
using QueryPilot.Execution.Policy;
using Xunit;

namespace QueryPilot.UnitTests;

public sealed class PolicyQueryBuilderTests
{
  [Fact]
  public void Empty_Policies_Returns_Empty_Wrapper()
  {
    var builder = new PolicyQueryBuilder();
    var wrapper = builder.Build(System.ReadOnlySpan<AccessPolicy>.Empty, new[] { "id", "name" });
    Assert.Equal(string.Empty, wrapper.WrapperSql);
    Assert.Equal(new[] { "id", "name" }, wrapper.ProjectedColumns);
  }

  [Fact]
  public void Row_Predicates_Are_Combined_With_And()
  {
    var p1 = AccessPolicy.Create(Guid.NewGuid(), Guid.NewGuid(), "Analyst", "region = 'WEST'", null, null, 100);
    var p2 = AccessPolicy.Create(Guid.NewGuid(), Guid.NewGuid(), "Analyst", "tenant_id = 1", null, null, 50);
    var builder = new PolicyQueryBuilder();
    var wrapper = builder.Build(new[] { p1, p2 }, new[] { "id" });
    Assert.Contains("region = 'WEST'", wrapper.WrapperSql);
    Assert.Contains("tenant_id = 1", wrapper.WrapperSql);
    Assert.Contains(" AND ", wrapper.WrapperSql);
  }

  [Fact]
  public void Column_Denylist_Filters_Projection()
  {
    var p = AccessPolicy.Create(Guid.NewGuid(), Guid.NewGuid(), "Analyst", null, null,
      new[] { "public.users.ssn" }, 100);
    var builder = new PolicyQueryBuilder();
    var wrapper = builder.Build(new[] { p }, new[] { "id", "public.users.ssn", "name" });
    Assert.DoesNotContain("public.users.ssn", wrapper.ProjectedColumns);
    Assert.Contains("id", wrapper.ProjectedColumns);
    Assert.Contains("name", wrapper.ProjectedColumns);
  }

  [Fact]
  public void Column_Allowlist_Intersects()
  {
    var p1 = AccessPolicy.Create(Guid.NewGuid(), Guid.NewGuid(), "Analyst", null,
      new[] { "id", "name", "email" }, null, 100);
    var p2 = AccessPolicy.Create(Guid.NewGuid(), Guid.NewGuid(), "Analyst", null,
      new[] { "name", "email" }, null, 50);
    var builder = new PolicyQueryBuilder();
    var wrapper = builder.Build(new[] { p1, p2 }, new[] { "id", "name", "email" });
    Assert.DoesNotContain("id", wrapper.ProjectedColumns);
    Assert.Contains("name", wrapper.ProjectedColumns);
    Assert.Contains("email", wrapper.ProjectedColumns);
  }

  [Fact]
  public void Unsafe_Column_Reference_Throws()
  {
    var p = AccessPolicy.Create(Guid.NewGuid(), Guid.NewGuid(), "Analyst", null, null, null, 100);
    var builder = new PolicyQueryBuilder();
    Assert.Throws<System.InvalidOperationException>(() =>
      builder.Build(new[] { p }, new[] { "id; DROP TABLE users" }));
  }
}
