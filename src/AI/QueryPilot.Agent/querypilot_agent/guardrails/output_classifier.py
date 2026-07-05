"""Output safety classifier.

Per Constitution III, every assistant turn passes through a moderation
classifier. Unsafe outputs are blocked and replaced with a safe fallback.
The classifier is a small, fine-tuned model in production; the MVP uses
a heuristic blocklist.
"""

from __future__ import annotations

import re
from collections.abc import Iterable


_UNSAFE_PATTERNS: tuple[re.Pattern[str], ...] = (
    re.compile(r"\b(?:DROP|TRUNCATE|DELETE\s+FROM)\b", re.IGNORECASE),
    re.compile(r"<script[\s>]", re.IGNORECASE),
    re.compile(r"javascript:", re.IGNORECASE),
    re.compile(r"data:text/html", re.IGNORECASE),
)


class OutputClassifier:
    """Heuristic output-safety classifier."""

    def __init__(self, patterns: Iterable[re.Pattern[str]] | None = None) -> None:
        self._patterns: tuple[re.Pattern[str], ...] = (
            tuple(patterns) if patterns is not None else _UNSAFE_PATTERNS
        )

    def is_safe(self, text: str) -> bool:
        if not text:
            return True
        return not any(p.search(text) for p in self._patterns)
