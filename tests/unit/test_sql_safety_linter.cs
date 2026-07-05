using QueryPilot.Application.Validation;
using Xunit;

namespace QueryPilot.UnitTests;

public sealed class SqlSafetyLinterTests
{
  private readonly SqlSafetyLinter _linter = new();

  [Fact]
  public void Select_Only_Passes()
  {
    var result = _linter.Lint("SELECT id, name FROM users");
    Assert.True(result.Passed);
    Assert.Empty(result.Reasons);
  }

  [Fact]
  public void With_Cte_Passes()
  {
    var result = _linter.Lint("WITH q AS (SELECT id FROM users) SELECT * FROM q");
    Assert.True(result.Passed);
  }

  [Fact]
  public void Drop_Rejected()
  {
    var result = _linter.Lint("DROP TABLE users");
    Assert.False(result.Passed);
    Assert.Contains(result.Reasons, r => r.Contains("DROP"));
  }

  [Fact]
  public void Delete_Rejected()
  {
    var result = _linter.Lint("DELETE FROM users");
    Assert.False(result.Passed);
  }

  [Fact]
  public void Update_Rejected()
  {
    var result = _linter.Lint("UPDATE users SET name = 'x'");
    Assert.False(result.Passed);
  }

  [Fact]
  public void Insert_Rejected()
  {
    var result = _linter.Lint("INSERT INTO users VALUES (1)");
    Assert.False(result.Passed);
  }

  [Fact]
  public void Multiple_Statements_Rejected()
  {
    var result = _linter.Lint("SELECT 1; DROP TABLE users");
    Assert.False(result.Passed);
  }

  [Fact]
  public void Empty_Rejected()
  {
    var result = _linter.Lint("   ");
    Assert.False(result.Passed);
  }

  [Fact]
  public void String_Literal_With_Drop_Does_Not_Trip()
  {
    // The linter must strip string literals before checking.
    var result = _linter.Lint("SELECT 'DROP TABLE users' AS note FROM t");
    Assert.True(result.Passed);
  }
}
