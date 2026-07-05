"""Model provider ACL.

Per Constitution III, all model access flows through this interface so
routing, failover, and cost controls are implementation-agnostic.
Implementations MUST NOT log prompts or responses beyond what the
guardrail pipeline already authorizes.
"""

from __future__ import annotations

from collections.abc import Mapping, Sequence
from dataclasses import dataclass, field
from typing import Any, Protocol


@dataclass(frozen=True, slots=True)
class ModelToolDescriptor:
    """Description of a tool the model can call."""

    name: str
    description: str
    parameters: Mapping[str, Any]


@dataclass(frozen=True, slots=True)
class ModelMessage:
    role: str  # "system" | "user" | "assistant" | "tool"
    content: str


@dataclass(frozen=True, slots=True)
class ModelRequest:
    system_prompt: str
    messages: Sequence[ModelMessage]
    tools: Sequence[ModelToolDescriptor]
    temperature: float = 0.0
    max_tokens: int | None = None


@dataclass(frozen=True, slots=True)
class ModelToolCall:
    name: str
    arguments: Mapping[str, Any]


@dataclass(frozen=True, slots=True)
class ModelCompletion:
    content: str
    tool_calls: Sequence[ModelToolCall] = field(default_factory=tuple)
    prompt_tokens: int = 0
    completion_tokens: int = 0


class IModelProvider(Protocol):
    """Adapter contract for LLM providers."""

    name: str

    async def complete(self, request: ModelRequest) -> ModelCompletion: ...

    async def embed(self, text: str) -> list[float]: ...
