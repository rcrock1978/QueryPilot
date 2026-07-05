using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace QueryPilot.Api.Middleware;

/// <summary>
/// Per-user rate limit middleware. The limits are documented in
/// contracts/api.md §1: 60 rpm read; 10 rpm LLM-backed. Returns
/// <c>429 Retry-After</c> on exceed.
/// </summary>
public sealed class RateLimitMiddleware(
  RequestDelegate next,
  IRateLimitStore store,
  ILogger<RateLimitMiddleware> logger)
{
  private static readonly (string prefix, int limitPerMinute) ReadLimits =
    ("v1.datasources.list", 60);

  public async Task InvokeAsync(HttpContext context)
  {
    var userId = context.User.Identity?.Name ?? "anonymous";
    var path = context.Request.Path.Value ?? string.Empty;
    var (prefix, limit) = Classify(path);
    if (prefix is null)
    {
      await next(context).ConfigureAwait(false);
      return;
    }

    var bucket = $"{userId}:{prefix}";
    var count = await store.IncrementAsync(bucket, TimeSpan.FromMinutes(1), context.RequestAborted)
      .ConfigureAwait(false);
    if (count > limit)
    {
      context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
      context.Response.Headers["Retry-After"] = "60";
      await context.Response.WriteAsync("rate_limited").ConfigureAwait(false);
      return;
    }

    await next(context).ConfigureAwait(false);
  }

  private static (string? prefix, int limit) Classify(string path)
  {
    if (path.StartsWith("/v1/queries", StringComparison.OrdinalIgnoreCase)) return ("v1.queries", 10);
    if (path.StartsWith("/v1/datasources", StringComparison.OrdinalIgnoreCase)) return (ReadLimits.prefix, ReadLimits.limitPerMinute);
    return (null, 0);
  }
}

public interface IRateLimitStore
{
  Task<long> IncrementAsync(string bucket, TimeSpan window, CancellationToken ct);
}
