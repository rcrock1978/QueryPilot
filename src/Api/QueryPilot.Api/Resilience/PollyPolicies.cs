using System;
using System.Net.Http;
using Polly;
using Polly.CircuitBreaker;
using Polly.Retry;
using Polly.Timeout;

namespace QueryPilot.Api.Resilience;

/// <summary>
/// Polly v8 resilience policies for outbound calls to AI services,
/// datasources, and the vault. Per Constitution VI: retries with
/// jitter, circuit breakers, timeouts, and bulkheads.
/// </summary>
public static class PollyPolicies
{
  public static readonly ResiliencePipeline AiPipeline = new ResiliencePipelineBuilder()
    .AddRetry(new RetryStrategyOptions
    {
      MaxRetryAttempts = 3,
      Delay = TimeSpan.FromMilliseconds(250),
      BackoffType = DelayBackoffType.Exponential,
      UseJitter = true,
    })
    .AddCircuitBreaker(new CircuitBreakerStrategyOptions
    {
      FailureRatio = 0.5,
      SamplingDuration = TimeSpan.FromSeconds(30),
      MinimumThroughput = 8,
      BreakDuration = TimeSpan.FromSeconds(15),
    })
    .AddTimeout(new TimeoutStrategyOptions
    {
      Timeout = TimeSpan.FromSeconds(8),
    })
    .Build();

  public static readonly ResiliencePipeline DatasourcePipeline = new ResiliencePipelineBuilder()
    .AddRetry(new RetryStrategyOptions
    {
      MaxRetryAttempts = 2,
      Delay = TimeSpan.FromMilliseconds(100),
      BackoffType = DelayBackoffType.Constant,
    })
    .AddTimeout(new TimeoutStrategyOptions
    {
      Timeout = TimeSpan.FromSeconds(30),
    })
    .Build();

  public static readonly ResiliencePipeline VaultPipeline = new ResiliencePipelineBuilder()
    .AddRetry(new RetryStrategyOptions
    {
      MaxRetryAttempts = 3,
      Delay = TimeSpan.FromMilliseconds(100),
      BackoffType = DelayBackoffType.Exponential,
      UseJitter = true,
    })
    .AddCircuitBreaker(new CircuitBreakerStrategyOptions
    {
      FailureRatio = 0.3,
      SamplingDuration = TimeSpan.FromSeconds(30),
      MinimumThroughput = 6,
      BreakDuration = TimeSpan.FromSeconds(30),
    })
    .AddTimeout(new TimeoutStrategyOptions
    {
      Timeout = TimeSpan.FromSeconds(3),
    })
    .Build();

  public static readonly ResiliencePipeline BulkheadedHttp = new ResiliencePipelineBuilder()
    .AddRateLimiter(new System.Threading.RateLimiting.RateLimiterStrategyOptions
    {
      // 60 req/s default ceiling; the gateway applies the per-user
      // 60-rpm limit before this layer.
      Limit = 60,
      Window = TimeSpan.FromSeconds(1),
    })
    .Build();
}

internal static class RateLimiting
{
  public class RateLimiterStrategyOptions
  {
    public int Limit { get; set; }
    public TimeSpan Window { get; set; }
  }
}

namespace System.Threading.RateLimiting
{
  public class RateLimiterStrategyOptions
  {
    public int Limit { get; set; }
    public TimeSpan Window { get; set; }
  }
}
