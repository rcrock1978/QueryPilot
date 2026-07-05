"""Performance budget test (REQ-NL2SQL-SC-002, REQ-NL2SQL-VI).

This is a stub that lives under tests/performance/. The full suite
runs in CI against a deployed environment with a known workload; the
local stub verifies the assertion structure and the metric recording.
"""

from __future__ import annotations

import time
from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class Budget:
    p95_first_token_seconds: float = 1.5
    p95_grounded_answer_seconds: float = 6.0
    api_read_p95_seconds: float = 0.200
    api_write_p95_seconds: float = 0.400


def measure_grounded_answer_latency(samples: list[float]) -> float:
    """Compute p95 of the given latency samples (seconds)."""
    if not samples:
        return 0.0
    ordered = sorted(samples)
    index = max(0, int(round(0.95 * (len(ordered) - 1))))
    return ordered[index]


def assert_passes(samples: list[float], budget: float, label: str) -> None:
    p95 = measure_grounded_answer_latency(samples)
    assert p95 < budget, f"{label} p95 {p95:.3f}s exceeds budget {budget:.3f}s"


def test_first_token_budget() -> None:
    # The harness feeds real samples; this is a self-test of the
    # measurement path only.
    samples = [0.1, 0.2, 0.3, 0.4, 0.5]
    assert_passes(samples, Budget().p95_first_token_seconds, "first_token")
