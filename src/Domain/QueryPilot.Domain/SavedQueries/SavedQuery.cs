using System;
using System.Collections.Generic;
using System.Text.Json;

namespace QueryPilot.Domain.SavedQueries;

public sealed class SavedQuery
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public Guid TenantId { get; private set; }
  public Guid? CurrentRevisionId { get; private set; }
  public string Name { get; private set; } = string.Empty;
  public string? Description { get; private set; }
  public Guid DatasourceId { get; private set; }
  public Guid OwnerUserId { get; private set; }
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
  public DateTimeOffset UpdatedAt { get; private set; } = DateTimeOffset.UtcNow;

  private readonly List<SavedQueryRevision> _revisions = new();
  private readonly List<SavedQueryTag> _tags = new();

  public IReadOnlyList<SavedQueryRevision> Revisions => _revisions;
  public IReadOnlyList<SavedQueryTag> Tags => _tags;

  private SavedQuery() { }

  public static SavedQuery Create(
    Guid tenantId,
    string name,
    string? description,
    Guid datasourceId,
    Guid ownerUserId,
    SavedQueryRevision initialRevision)
  {
    if (string.IsNullOrWhiteSpace(name))
    {
      throw new ArgumentException("name required.", nameof(name));
    }
    if (initialRevision is null) throw new ArgumentNullException(nameof(initialRevision));

    var sq = new SavedQuery
    {
      TenantId = tenantId,
      Name = name.Trim(),
      Description = description?.Trim(),
      DatasourceId = datasourceId,
      OwnerUserId = ownerUserId,
    };
    sq._revisions.Add(initialRevision);
    sq.CurrentRevisionId = initialRevision.Id;
    return sq;
  }

  public void SetCurrentRevision(Guid revisionId)
  {
    if (_revisions.All(r => r.Id != revisionId))
    {
      throw new InvalidOperationException("Revision does not belong to this saved query.");
    }
    CurrentRevisionId = revisionId;
    UpdatedAt = DateTimeOffset.UtcNow;
  }

  public void AddRevision(SavedQueryRevision revision)
  {
    _revisions.Add(revision);
    CurrentRevisionId = revision.Id;
    UpdatedAt = DateTimeOffset.UtcNow;
  }

  public void AddTag(string tag)
  {
    if (string.IsNullOrWhiteSpace(tag)) return;
    if (_tags.Any(t => t.Tag == tag)) return;
    _tags.Add(SavedQueryTag.Create(Id, tag));
  }
}

public sealed class SavedQueryRevision
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public Guid SavedQueryId { get; private set; }
  public int RevisionNumber { get; private set; }
  public string SqlText { get; private set; } = string.Empty;
  public JsonDocument Parameters { get; private set; } = JsonDocument.Parse("[]");
  public Guid CreatedBy { get; private set; }
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
  public string? ChangeNote { get; private set; }

  private SavedQueryRevision() { }

  public static SavedQueryRevision Create(
    Guid savedQueryId,
    int revisionNumber,
    string sqlText,
    JsonDocument? parameters,
    Guid createdBy,
    string? changeNote = null)
  {
    if (string.IsNullOrWhiteSpace(sqlText))
    {
      throw new ArgumentException("sqlText required.", nameof(sqlText));
    }
    return new SavedQueryRevision
    {
      SavedQueryId = savedQueryId,
      RevisionNumber = revisionNumber,
      SqlText = sqlText,
      Parameters = parameters ?? JsonDocument.Parse("[]"),
      CreatedBy = createdBy,
      ChangeNote = changeNote,
    };
  }
}

public sealed class SavedQueryTag
{
  public Guid SavedQueryId { get; private set; }
  public string Tag { get; private set; } = string.Empty;

  private SavedQueryTag() { }

  public static SavedQueryTag Create(Guid savedQueryId, string tag) => new()
  {
    SavedQueryId = savedQueryId,
    Tag = tag,
  };
}
