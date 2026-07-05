using System;
using System.Text.Json;

namespace QueryPilot.Domain.Queries;

public sealed class DisambiguationPrompt
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public Guid QueryRequestId { get; private set; }
  public string Question { get; private set; } = string.Empty;
  public JsonDocument Options { get; private set; } = JsonDocument.Parse("[]");
  public JsonDocument CandidateInterpretations { get; private set; } = JsonDocument.Parse("[]");
  public string? AnsweredOptionKey { get; private set; }
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
  public DateTimeOffset? AnsweredAt { get; private set; }

  private DisambiguationPrompt() { }

  public static DisambiguationPrompt Create(
    Guid queryRequestId,
    string question,
    JsonDocument options,
    JsonDocument? candidateInterpretations = null)
  {
    if (string.IsNullOrWhiteSpace(question))
    {
      throw new ArgumentException("question required.", nameof(question));
    }
    return new DisambiguationPrompt
    {
      QueryRequestId = queryRequestId,
      Question = question,
      Options = options,
      CandidateInterpretations = candidateInterpretations ?? JsonDocument.Parse("[]"),
    };
  }

  public void Answer(string optionKey)
  {
    if (string.IsNullOrWhiteSpace(optionKey))
    {
      throw new ArgumentException("optionKey required.", nameof(optionKey));
    }
    if (AnsweredOptionKey is not null)
    {
      throw new InvalidOperationException("Disambiguation prompt already answered.");
    }
    AnsweredOptionKey = optionKey;
    AnsweredAt = DateTimeOffset.UtcNow;
  }
}
