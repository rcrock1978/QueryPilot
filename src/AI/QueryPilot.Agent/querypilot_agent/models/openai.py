"""OpenAI provider implementation of :class:`IModelProvider`."""

from __future__ import annotations

import logging
import os
from typing import Any

from langchain_openai import ChatOpenAI, OpenAIEmbeddings
from pydantic import SecretStr

from .provider import (
    IModelProvider,
    ModelCompletion,
    ModelMessage,
    ModelRequest,
    ModelToolCall,
    ModelToolDescriptor,
)

logger = logging.getLogger(__name__)


class OpenAIModelProvider:
    """OpenAI-backed implementation.

    Reads ``OPENAI_API_KEY`` from the environment at construction. The
    key is held in a ``SecretStr`` to discourage accidental logging.
    """

    def __init__(
        self,
        *,
        model_name: str = "gpt-4o",
        embedding_model: str = "text-embedding-3-large",
        api_key: str | None = None,
        base_url: str | None = None,
        temperature: float = 0.0,
    ) -> None:
        key = api_key or os.environ.get("OPENAI_API_KEY")
        if not key:
            raise ValueError("OPENAI_API_KEY is required for OpenAIModelProvider")
        self._api_key = SecretStr(key)
        self._base_url = base_url
        self.name = "openai"
        self._chat = ChatOpenAI(
            model=model_name,
            temperature=temperature,
            api_key=self._api_key,
            base_url=base_url,
        )
        self._embeddings = OpenAIEmbeddings(
            model=embedding_model,
            api_key=self._api_key,
            base_url=base_url,
        )
        self._temperature = temperature

    async def complete(self, request: ModelRequest) -> ModelCompletion:
        # Local import keeps unit tests free of network deps at import time.
        from langchain_core.messages import (
            AIMessage,
            HumanMessage,
            SystemMessage,
            ToolMessage,
        )
        from langchain_core.utils.function_calling import convert_to_openai_tool

        messages: list[Any] = [SystemMessage(content=request.system_prompt)]
        for m in request.messages:
            messages.append(_to_langchain_message(m))
        tools = [convert_to_openai_tool(_descriptor_to_dict(t)) for t in request.tools]
        bound = self._chat.bind_tools(tools) if tools else self._chat
        result = await bound.ainvoke(messages)
        tool_calls: list[ModelToolCall] = []
        if isinstance(result, AIMessage) and result.tool_calls:
            for tc in result.tool_calls:
                tool_calls.append(
                    ModelToolCall(
                        name=tc["name"],
                        arguments=dict(tc.get("args") or {}),
                    )
                )
        usage = getattr(result, "usage_metadata", None) or {}
        return ModelCompletion(
            content=getattr(result, "content", "") or "",
            tool_calls=tuple(tool_calls),
            prompt_tokens=int(usage.get("input_tokens", 0) or 0),
            completion_tokens=int(usage.get("output_tokens", 0) or 0),
        )

    async def embed(self, text: str) -> list[float]:
        result = await self._embeddings.aembed_query(text)
        return [float(x) for x in result]


def _to_langchain_message(m: ModelMessage) -> Any:
    if m.role == "system":
        from langchain_core.messages import SystemMessage
        return SystemMessage(content=m.content)
    if m.role == "user":
        from langchain_core.messages import HumanMessage
        return HumanMessage(content=m.content)
    if m.role == "assistant":
        from langchain_core.messages import AIMessage
        return AIMessage(content=m.content)
    if m.role == "tool":
        from langchain_core.messages import ToolMessage
        return ToolMessage(content=m.content, tool_call_id="")
    raise ValueError(f"Unknown message role: {m.role}")


def _descriptor_to_dict(t: ModelToolDescriptor) -> dict[str, Any]:
    return {
        "name": t.name,
        "description": t.description,
        "parameters": dict(t.parameters),
    }
