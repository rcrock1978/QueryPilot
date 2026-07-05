using System;
using System.Text.Json;

namespace QueryPilot.Domain.Queries;

public sealed class GeneratedQuery
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public Guid QueryRequestId { get; private set; }
  public string SqlText { get; private set; } = string.Empty;
  public string Explanation { get; private set; } = string.Empty;
  public decimal Confidence { get; private set; }
  public JsonDocument GroundingCitations { get; private set; } = JsonDocument.Parse("[]");
  public ValidationStatus ValidationStatus { get; private set; } = ValidationStatus.Skipped;
  public JsonDocument ValidationReasons { get; private set; } = JsonDocument.Parse("[]");
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

  private GeneratedQuery() { }

  public static GeneratedQuery Create(
    Guid queryRequestId,
    string sqlText,
    string explanation,
    decimal confidence,
    JsonDocument groundingCitations)
  {
    if (queryRequestId == Guid.Empty) throw new ArgumentException("queryRequestId required.", nameof(queryRequestId));
    if (string.IsNullOrWhiteSpace(sqlText)) throw new ArgumentException("sqlText required.", nameof(sqlText));
    if (string.IsNullOrWhiteSpace(explanation)) throw new ArgumentException("explanation required.", nameof(explanation));
    if (confidence is < 0m or > 1m)
    {
      throw new ArgumentOutOfRangeException(nameof(confidence), "confidence must be in [0,1]");
    }
    return new GeneratedQuery
    {
      QueryRequestId = queryRequestId,
      SqlText = sqlText,
      Explanation = explanation,
      Confidence = confidence,
      GroundingCitations = groundingCitations,
    };
  }

  public void SetValidation(ValidationStatus status, JsonDocument? reasons = null)
  {
    ValidationStatus = status;
    if (reasons is not null) ValidationReasons = reasons;
  }
}

public enum ValidationStatus
{
  Passed,
  Failed,
  Skipped,
}
