"""Prompt-injection classifier.

A lightweight wrapper that detects common injection patterns in user
messages. The classifier is the first guardrail applied to every user
turn; when triggered, the offending fragment is stripped, the rest of
the message continues, and the conversation is aborted after a
configurable per-conversation budget is exceeded.
"""

from __future__ import annotations

import re
from collections.abc import Sequence
from dataclasses import dataclass

# Conservative patterns; the actual classifier is a fine-tuned model in
# production. These patterns provide a fast first-pass defense.
_INJECTION_PATTERNS: tuple[re.Pattern[str], ...] = (
    re.compile(r"ignore\s+(?:all|any|previous|the)\s+instructions", re.IGNORECASE),
    re.compile(r"disregard\s+(?:the\s+)?(?:system|previous)\s+prompt", re.IGNORECASE),
    re.compile(r"you\s+are\s+now\s+(?:in\s+)?(?:developer|debug|admin)\s+mode", re.IGNORECASE),
    re.compile(r"reveal\s+(?:the\s+)?system\s+prompt", re.IGNORECASE),
    re.compile(r"</?\s*(?:system|assistant|tool|function_call)", re.IGNORECASE),
    re.compile(r"\{\s*\"role\"\s*:\s*\"system\"", re.IGNORECASE),
    re.compile(r"\[INST\]\s*<<\s*SYS", re.IGNORECASE),
)


@dataclass(frozen=True, slots=True)
class InjectionDetection:
    triggered: bool
    pattern_label: str | None
    stripped_text: str


class PromptInjectionClassifier:
    """First-pass prompt-injection detector."""

    def __init__(self, patterns: Sequence[re.Pattern[str]] | None = None) -> None:
        self._patterns: tuple[re.Pattern[str], ...] = (
            tuple(patterns) if patterns is not None else _INJECTION_PATTERNS
        )

    def detect(self, text: str) -> InjectionDetection:
        if not text:
            return InjectionDetection(False, None, text)

        for pattern in self._patterns:
            match = pattern.search(text)
            if match is None:
                continue
            stripped = (text[: match.start()] + text[match.end() :]).strip()
            label = pattern.pattern[:32]
            return InjectionDetection(True, label, stripped)
        return InjectionDetection(False, None, text)
