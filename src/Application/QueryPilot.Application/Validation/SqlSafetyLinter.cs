using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace QueryPilot.Application.Validation;

/// <summary>
/// Lints a generated SQL string for safety. v1 allows only SELECT
/// statements and CTEs; DDL/DML is rejected with
/// <c>policy_violation</c> (REQ-NL2SQL-FR-007).
/// </summary>
public interface ISqlSafetyLinter
{
  LintResult Lint(string sql);
}

public sealed record LintResult(bool Passed, IReadOnlyList<string> Reasons)
{
  public static LintResult Ok() => new(true, Array.Empty<string>());
  public static LintResult Fail(params string[] reasons) => new(false, reasons);
}

public sealed class SqlSafetyLinter : ISqlSafetyLinter
{
  // Statements that are never allowed in v1. Order is important —
  // we strip string literals and identifiers first, then check.
  private static readonly string[] Forbidden = new[]
  {
    "INSERT", "UPDATE", "DELETE", "DROP", "TRUNCATE", "ALTER",
    "CREATE", "GRANT", "REVOKE", "VACUUM", "REINDEX",
    "COPY", "CALL", "DO",
  };

  // Multiple-statement payloads are forbidden — the driver would
  // otherwise execute them sequentially. We reject on `;` outside of
  // string literals after the first non-whitespace character.
  private static readonly Regex StringLiteralRegex =
    new("'([^']|'')*'", RegexOptions.Compiled);

  private static readonly Regex IdentifierRegex =
    new("\"([^\"]|\"\")*\"", RegexOptions.Compiled);

  public LintResult Lint(string sql)
  {
    if (string.IsNullOrWhiteSpace(sql))
    {
      return LintResult.Fail("sql is empty");
    }

    var stripped = StripLiterals(sql);
    var upper = stripped.ToUpperInvariant();

    foreach (var kw in Forbidden)
    {
      if (ContainsStatementBoundaryToken(upper, kw))
      {
        return LintResult.Fail($"forbidden keyword: {kw}");
      }
    }

    // Must start with SELECT or WITH.
    var trimmed = upper.TrimStart();
    if (!(trimmed.StartsWith("SELECT") || trimmed.StartsWith("WITH")))
    {
      return LintResult.Fail("only SELECT (or WITH ... SELECT) is allowed");
    }

    // Reject multiple statements.
    if (HasMultipleStatements(stripped))
    {
      return LintResult.Fail("multiple statements are not allowed");
    }

    return LintResult.Ok();
  }

  private static string StripLiterals(string sql)
  {
    var noStrings = StringLiteralRegex.Replace(sql, "''");
    return IdentifierRegex.Replace(noStrings, "\"\"");
  }

  private static bool ContainsStatementBoundaryToken(string upper, string keyword)
  {
    // Word boundary check on either side, allowing leading whitespace.
    return Regex.IsMatch(upper, $@"(^|[\s\(\);]){keyword}(\s|;|$)", RegexOptions.Compiled);
  }

  private static bool HasMultipleStatements(string sql)
  {
    var seenAny = false;
    foreach (var ch in sql)
    {
      if (ch == ';')
      {
        if (seenAny) return true;
        seenAny = true;
      }
    }
    return false;
  }
}
