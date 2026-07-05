using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using QueryPilot.Domain.Policies;

namespace QueryPilot.Execution.Policy;

/// <summary>
/// Builds a tenant- and policy-aware SQL wrapper for a given user SQL.
/// Per data-model.md §AccessPolicy and the QES contract, this is the
/// single point that injects row predicates and column allow/deny lists.
/// The output is appended to the caller's SQL — not concatenated into
/// user-controlled text — to avoid injection at the policy layer.
/// </summary>
public interface IPolicyQueryBuilder
{
  /// <summary>
  /// Compute a wrapper clause (CTE prefix + projected columns) that
  /// applies the resolved policies. Returns a tuple
  /// (wrapperSql, projectedColumns) where wrapperSql is prepended to
  /// the user SQL as a CTE.
  /// </summary>
  PolicyWrapper Build(ReadOnlySpan<AccessPolicy> policies, ReadOnlySpan<string> requestedColumns);
}

public sealed record PolicyWrapper(
  string WrapperSql,
  IReadOnlyList<string> ProjectedColumns,
  IReadOnlyList<string> AppliedRowPredicates,
  IReadOnlyList<string> AppliedColumnDeny);

public sealed class PolicyQueryBuilder : IPolicyQueryBuilder
{
  private static readonly Regex IdentifierRegex =
    new(@"^[A-Za-z_][A-Za-z0-9_""\[\]]*(\.[A-Za-z_][A-Za-z0-9_""\[\]]*)?$",
      RegexOptions.Compiled);

  public PolicyWrapper Build(ReadOnlySpan<AccessPolicy> policies, ReadOnlySpan<string> requestedColumns)
  {
    if (policies.Length == 0)
    {
      return new PolicyWrapper(
        WrapperSql: string.Empty,
        ProjectedColumns: requestedColumns.ToArray(),
        AppliedRowPredicates: Array.Empty<string>(),
        AppliedColumnDeny: Array.Empty<string>());
    }

    var ordered = policies.ToArray()
      .OrderByDescending(p => p.Priority)
      .ThenBy(p => p.Id)
      .ToArray();

    var predicates = new List<string>();
    foreach (var p in ordered)
    {
      if (!string.IsNullOrWhiteSpace(p.RowPredicate))
      {
        predicates.Add($"({p.RowPredicate})");
      }
    }

    var deny = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    string[]? allow = null;
    foreach (var p in ordered)
    {
      if (p.ColumnDenylist is { Count: > 0 })
      {
        foreach (var c in p.ColumnDenylist) deny.Add(c);
      }
      if (p.ColumnAllowlist is { Count: > 0 })
      {
        allow ??= new string[0];
        // intersect across all allowlists
        var current = allow is null
          ? new HashSet<string>(p.ColumnAllowlist, StringComparer.OrdinalIgnoreCase)
          : new HashSet<string>(
              allow.Intersect(p.ColumnAllowlist, StringComparer.OrdinalIgnoreCase),
              StringComparer.OrdinalIgnoreCase);
        allow = current.ToArray();
      }
    }

    var projected = new List<string>(requestedColumns.Length);
    foreach (var col in requestedColumns)
    {
      if (deny.Contains(col)) continue;
      if (allow is not null && !allow.Contains(col)) continue;
      if (!IsSafeIdentifier(col))
      {
        throw new InvalidOperationException($"Unsafe column reference in projection: {col}");
      }
      projected.Add(col);
    }

    var wrapper = new StringBuilder();
    if (predicates.Count > 0)
    {
      wrapper.Append("WITH __qp_enforced AS (SELECT * FROM (");
      wrapper.Append(predicates.Count == 1
        ? predicates[0]
        : string.Join(" AND ", predicates));
      wrapper.Append(") __qp_filter) ");
    }

    return new PolicyWrapper(
      WrapperSql: wrapper.ToString(),
      ProjectedColumns: projected,
      AppliedRowPredicates: predicates,
      AppliedColumnDeny: deny.ToArray());
  }

  private static bool IsSafeIdentifier(string s)
  {
    if (string.IsNullOrWhiteSpace(s)) return false;
    return IdentifierRegex.IsMatch(s.Trim());
  }
}
