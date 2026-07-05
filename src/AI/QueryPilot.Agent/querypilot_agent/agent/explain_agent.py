"""Explain agent.

Generates a natural-language summary, citations, and a chart hint for a
typed result set. The agent is invoked by the .NET API gateway after a
successful execution; the gateway attaches the result to the response
in contracts/api.md §2.
"""

from __future__ import annotations

import json
from collections.abc import Sequence
from dataclasses import dataclass
from typing import Any

from ..guardrails.output_classifier import OutputClassifier
from ..models import (
    IModelProvider,
    ModelMessage,
    ModelRequest,
)
from .chart_selector import ChartHint, ChartType, select_chart


@dataclass(frozen=True, slots=True)
class ExplainInput:
    columns: Sequence[dict[str, object]]
    rows: Sequence[Sequence[object]]
    chart_hint_json: str | None = None


@dataclass(frozen=True, slots=True)
class ExplainResult:
    summary: str
    citations: list[dict[str, object]]
    chart_hint: ChartHint


class ExplainAgent:
    def __init__(
        self,
        *,
        provider: IModelProvider,
        output_classifier: OutputClassifier | None = None,
    ) -> None:
        self._provider = provider
        self._classifier = output_classifier or OutputClassifier()

    async def run(self, input: ExplainInput) -> ExplainResult:
        chart_hint = select_chart(input.columns, input.rows)
        request = ModelRequest(
            system_prompt=(
                "You are QueryPilot. Given a typed query result, write a "
                "one-paragraph plain-English summary that highlights the "
                "most important pattern, then list citations for each "
                "non-trivial claim. Output JSON with keys: summary, "
                "citations: [{row, field, claim}]. Do not invent data; "
                "every claim must reference a row."
            ),
            messages=[
                ModelMessage(
                    "user",
                    "Columns: "
                    + json.dumps([c.get("name") for c in input.columns])
                    + "\nRows: "
                    + json.dumps([list(r) for r in input.rows[:50]]),
                ),
            ],
            tools=(),
            temperature=0.0,
        )
        try:
            completion = await self._provider.complete(request)
        except Exception:
            return ExplainResult(
                summary=self._fallback_summary(input),
                citations=[],
                chart_hint=chart_hint,
            )
        content = (completion.content or "").strip()
        if not self._classifier.is_safe(content):
            return ExplainResult(
                summary=self._fallback_summary(input),
                citations=[],
                chart_hint=chart_hint,
            )
        try:
            data = json.loads(content)
        except json.JSONDecodeError:
            return ExplainResult(
                summary=content[:500],
                citations=[],
                chart_hint=chart_hint,
            )
        return ExplainResult(
            summary=str(data.get("summary", self._fallback_summary(input))),
            citations=list(data.get("citations", [])),
            chart_hint=chart_hint,
        )

    def _fallback_summary(self, input: ExplainInput) -> str:
        n = len(input.rows)
        if n == 0:
            return "No rows matched the query."
        return f"{n} row{'s' if n != 1 else ''} returned. See the chart for the distribution."
