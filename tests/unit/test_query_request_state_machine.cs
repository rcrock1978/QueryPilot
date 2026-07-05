using System;
using QueryPilot.Domain.Queries;
using Xunit;

namespace QueryPilot.UnitTests;

public sealed class QueryRequestStateMachineTests
{
  [Fact]
  public void Fresh_Query_Starts_Pending()
  {
    var r = QueryRequest.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "q");
    Assert.Equal(QueryStatus.Pending, r.Status);
  }

  [Fact]
  public void Pending_To_Clarifying_Is_Allowed()
  {
    var r = QueryRequest.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "q");
    r.MoveToClarifying();
    Assert.Equal(QueryStatus.Clarifying, r.Status);
  }

  [Fact]
  public void Clarifying_To_Pending_Is_Allowed()
  {
    var r = QueryRequest.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "q");
    r.MoveToClarifying();
    r.MoveToPending();
    Assert.Equal(QueryStatus.Pending, r.Status);
  }

  [Fact]
  public void Pending_To_Generated_Is_Allowed()
  {
    var r = QueryRequest.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "q");
    r.MoveToGenerated();
    Assert.Equal(QueryStatus.Generated, r.Status);
  }

  [Fact]
  public void Generated_To_Executed_Is_Allowed()
  {
    var r = QueryRequest.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "q");
    r.MoveToGenerated();
    r.MoveToExecuted();
    Assert.Equal(QueryStatus.Executed, r.Status);
  }

  [Fact]
  public void Generated_To_Clarifying_Is_Rejected()
  {
    var r = QueryRequest.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "q");
    r.MoveToGenerated();
    Assert.Throws<InvalidOperationException>(() => r.MoveToClarifying());
  }

  [Fact]
  public void Empty_Question_Throws()
  {
    Assert.Throws<ArgumentException>(() =>
      QueryRequest.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), " "));
  }
}
