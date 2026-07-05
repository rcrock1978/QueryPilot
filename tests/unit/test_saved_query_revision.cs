using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using QueryPilot.Domain.SavedQueries;
using Xunit;

namespace QueryPilot.UnitTests;

public sealed class SavedQueryRevisionTests
{
  [Fact]
  public void New_Saved_Query_Has_One_Revision()
  {
    var rev = SavedQueryRevision.Create(Guid.NewGuid(), 1, "SELECT 1", null, Guid.NewGuid());
    var sq = SavedQuery.Create(Guid.NewGuid(), "x", null, Guid.NewGuid(), Guid.NewGuid(), rev);
    Assert.Single(sq.Revisions);
    Assert.Equal(rev.Id, sq.CurrentRevisionId);
  }

  [Fact]
  public void Adding_Revision_Updates_Current()
  {
    var rev1 = SavedQueryRevision.Create(Guid.NewGuid(), 1, "SELECT 1", null, Guid.NewGuid());
    var sq = SavedQuery.Create(Guid.NewGuid(), "x", null, Guid.NewGuid(), Guid.NewGuid(), rev1);
    var rev2 = SavedQueryRevision.Create(sq.Id, 2, "SELECT 2", null, Guid.NewGuid());
    sq.AddRevision(rev2);
    Assert.Equal(2, sq.Revisions.Count);
    Assert.Equal(rev2.Id, sq.CurrentRevisionId);
  }

  [Fact]
  public void Empty_Name_Throws()
  {
    var rev = SavedQueryRevision.Create(Guid.NewGuid(), 1, "SELECT 1", null, Guid.NewGuid());
    Assert.Throws<ArgumentException>(() =>
      SavedQuery.Create(Guid.NewGuid(), " ", null, Guid.NewGuid(), Guid.NewGuid(), rev));
  }

  [Fact]
  public void Empty_Sql_Throws()
  {
    Assert.Throws<ArgumentException>(() =>
      SavedQueryRevision.Create(Guid.NewGuid(), 1, "  ", null, Guid.NewGuid()));
  }

  [Fact]
  public void Set_Current_Revision_Rejects_Unknown_Id()
  {
    var rev = SavedQueryRevision.Create(Guid.NewGuid(), 1, "SELECT 1", null, Guid.NewGuid());
    var sq = SavedQuery.Create(Guid.NewGuid(), "x", null, Guid.NewGuid(), Guid.NewGuid(), rev);
    Assert.Throws<InvalidOperationException>(() => sq.SetCurrentRevision(Guid.NewGuid()));
  }
}
