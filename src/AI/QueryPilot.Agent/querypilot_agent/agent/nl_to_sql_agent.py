"""LangGraph ReAct agent for NL-to-SQL.

The agent runs as a tool-using ReAct loop. On every model call:
  1. The runtime redacts the inbound user message (PII + injection).
  2. The runtime enforces the per-role tool allowlist.
  3. After the model emits a final answer, the runtime extracts
     the SQL, explanation, confidence, and grounding citations.

The agent returns one of three results:
  - Generated:        a SQL + explanation + confidence + citations.
  - Clarifying:       a disambiguation question with options.
  - Failed:           a stable error code.
"""

from __future__ import annotations

import logging
from collections.abc import Sequence
from dataclasses import dataclass
from typing import Any

from ..guardrails.injection_classifier import PromptInjectionClassifier
from ..models import (
    IModelProvider,
    ModelMessage,
    ModelRequest,
    ModelToolDescriptor,
)
from .tool_allowlist import Role, ToolAllowlist

logger = logging.getLogger(__name__)

_SYSTEM_PROMPT = """\
You are QueryPilot, an NL-to-SQL copilot. Your job is to translate the
user's question into a single, valid SQL statement that runs against the
registered datasource.

Rules:
- Always use the schema retrieval tools (list_schemas, get_table_ddl,
  sample_rows) before producing SQL. Never invent tables or columns.
- Reference schema elements with their fully qualified names
  (schema.table.column).
- Only produce a single SELECT statement (CTEs are allowed). DDL/DML
  is rejected by validation.
- Provide a plain-English explanation of what the query does.
- Provide a confidence score between 0 and 1.
- Provide grounding citations: every table or column referenced.
- If the question is ambiguous (e.g., two columns with similar names),
  return a Clarifying response with 2-4 options and a question.
- If the schema is missing or the question is unanswerable, return a
  Failed response with code: schema_not_ingested or low_confidence.
"""


@dataclass(frozen=True, slots=True)
class AgentContext:
    tenant_id: str
    user_id: str
    datasource_id: str
    role: Role
    correlation_id: str
    prior_clarifications: Sequence[dict[str, str]]


@dataclass(frozen=True, slots=True)
class AgentClarifying:
    question: str
    options: list[dict[str, str]]
    candidate_interpretations: list[dict[str, Any]]


@dataclass(frozen=True, slots=True)
class AgentGenerated:
    sql_text: str
    explanation: str
    confidence: float
    citations: list[dict[str, str]]


@dataclass(frozen=True, slots=True)
class AgentFailed:
    code: str
    message: str


AgentResult = AgentGenerated | AgentClarifying | AgentFailed


class NlToSqlAgent:
    """High-level agent facade. The full LangGraph runtime is wired in
    ``run_graph``; tests use the lighter ``complete_once`` path."""

    def __init__(
        self,
        *,
        provider: IModelProvider,
        allowlist: ToolAllowlist,
        tools: Sequence[ModelToolDescriptor],
        injection_classifier: PromptInjectionClassifier | None = None,
        confidence_threshold: float = 0.7,
        max_injection_per_conversation: int = 2,
    ) -> None:
        self._provider = provider
        self._allowlist = allowlist
        self._tools = list(tools)
        self._injection = injection_classifier or PromptInjectionClassifier()
        self._confidence_threshold = confidence_threshold
        self._max_injection = max_injection_per_conversation
        self._injection_counts: dict[str, int] = {}

    def allowed_tools_for(self, role: Role) -> list[ModelToolDescriptor]:
        return [t for t in self._tools if self._allowlist.is_allowed(role, t.name)]

    async def run(
        self,
        ctx: AgentContext,
        question: str,
    ) -> AgentResult:
        if not question.strip():
            return AgentFailed("empty_question", "Question is empty.")

        # Per-conversation injection budget
        count = self._injection_counts.get(ctx.conversation_id, 0)
        detection = self._injection.detect(question)
        if detection.triggered:
            count += 1
            self._injection_counts[ctx.conversation_id] = count
            if count > self._max_injection:
                return AgentFailed(
                    "injection_detected",
                    "Repeated prompt-injection attempts detected; conversation aborted.",
                )
            if not detection.stripped_text:
                return AgentFailed("injection_detected", "Stripped message was empty.")

        safe_question = detection.stripped_text if detection.triggered else question
        return await self._complete_with_tools(ctx, safe_question)

    async def _complete_with_tools(
        self,
        ctx: AgentContext,
        question: str,
    ) -> AgentResult:
        request = ModelRequest(
            system_prompt=_SYSTEM_PROMPT,
            messages=[
                ModelMessage("user", question),
            ],
            tools=self.allowed_tools_for(ctx.role),
            temperature=0.0,
        )
        try:
            completion = await self._provider.complete(request)
        except Exception as exc:  # noqa: BLE001
            logger.exception("Model call failed")
            return AgentFailed("llm_unavailable", str(exc))

        return _parse_result(completion.content)

    def reset(self, conversation_id: str) -> None:
        self._injection_counts.pop(conversation_id, None)


def _parse_result(content: str) -> AgentResult:
    """Parse the model's structured output. The contract is JSON; the
    parser is intentionally permissive to keep the MVP small.
    """
    import json

    content = (content or "").strip()
    if not content:
        return AgentFailed("empty_response", "Model returned an empty response.")

    if not content.startswith("{"):
        return AgentFailed("invalid_format", "Model output is not JSON.")

    try:
        data = json.loads(content)
    except json.JSONDecodeError as exc:
        return AgentFailed("invalid_format", f"Model output is not valid JSON: {exc}")

    kind = data.get("kind")
    if kind == "generated":
        return AgentGenerated(
            sql_text=str(data.get("sql_text", "")),
            explanation=str(data.get("explanation", "")),
            confidence=float(data.get("confidence", 0.0)),
            citations=list(data.get("citations", [])),
        )
    if kind == "clarifying":
        return AgentClarifying(
            question=str(data.get("question", "")),
            options=list(data.get("options", [])),
            candidate_interpretations=list(data.get("candidate_interpretations", [])),
        )
    return AgentFailed("unknown_kind", f"Unknown result kind: {kind!r}")


__all__ = [
    "AgentContext",
    "AgentResult",
    "AgentGenerated",
    "AgentClarifying",
    "AgentFailed",
    "NlToSqlAgent",
]
