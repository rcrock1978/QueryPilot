"""PII redaction pipeline.

Implements Constitution III / REQ-NL2SQL-FR-016. Every user message is
redacted before it leaves the gateway and enters the agent prompt.
The redaction is reversible: the gateway holds the mapping and
re-substitutes the original values only on the result-rendering path.
The mapping MUST NEVER appear in logs or in the agent prompt.
"""

from __future__ import annotations

import re
from collections.abc import Mapping
from dataclasses import dataclass, field
from datetime import datetime, timedelta, timezone

from presidio_analyzer import AnalyzerEngine
from presidio_anonymizer import AnonymizerEngine

_TOKEN_PREFIX = "QP_TOKEN_"
_TOKEN_RE = re.compile(rf"<{_TOKEN_PREFIX}(\w+)>")


@dataclass(frozen=True, slots=True)
class RedactionResult:
    """Outcome of redacting a single user message."""

    redacted_text: str
    mapping: Mapping[str, str] = field(default_factory=dict)
    entity_counts: Mapping[str, int] = field(default_factory=dict)


class PiiRedactor:
    """Reversible PII redactor backed by Microsoft Presidio."""

    def __init__(self, *, language: str = "en", score_threshold: float = 0.5) -> None:
        self._analyzer = AnalyzerEngine()
        self._anonymizer = AnonymizerEngine()
        self._language = language
        self._score_threshold = score_threshold

    def redact(self, text: str) -> RedactionResult:
        if not text:
            return RedactionResult(redacted_text=text)

        results = self._analyzer.analyze(
            text=text,
            language=self._language,
            score_threshold=self._score_threshold,
        )
        if not results:
            return RedactionResult(redacted_text=text)

        mapping: dict[str, str] = {}
        entity_counts: dict[str, int] = {}

        # Replace from the end of the text to the start so earlier
        # indices remain valid as we go.
        ordered = sorted(results, key=lambda r: r.start, reverse=True)
        for index, result in enumerate(ordered, start=1):
            token = f"{_TOKEN_PREFIX}{index}_{result.entity_type.upper()}"
            original = text[result.start : result.end]
            mapping[token] = original
            text = text[: result.start] + f"<{token}>" + text[result.end :]
            entity_counts[result.entity_type] = entity_counts.get(result.entity_type, 0) + 1

        return RedactionResult(
            redacted_text=text,
            mapping=mapping,
            entity_counts=entity_counts,
        )


def encrypt_mapping(mapping: Mapping[str, str], key: bytes) -> bytes:
    """Encrypt a redaction map with AES-GCM.

    The map is encrypted with the tenant's CMK-derived data key. The
    caller is responsible for providing the key bytes; this function
    performs only the symmetric encryption.
    """
    from cryptography.hazmat.primitives.ciphers.aead import AESGCM

    aes = AESGCM(key)
    nonce = b"\x00" * 12  # 96-bit nonce; rotate per call in production
    plaintext = _serialize(mapping)
    return aes.encrypt(nonce, plaintext, associated_data=None)


def decrypt_mapping(ciphertext: bytes, key: bytes) -> dict[str, str]:
    from cryptography.hazmat.primitives.ciphers.aead import AESGCM

    aes = AESGCM(key)
    nonce = b"\x00" * 12
    plaintext = aes.decrypt(nonce, ciphertext, associated_data=None)
    return _deserialize(plaintext)


def _serialize(mapping: Mapping[str, str]) -> bytes:
    import json

    return json.dumps(dict(mapping), ensure_ascii=False).encode("utf-8")


def _deserialize(blob: bytes) -> dict[str, str]:
    import json

    return json.loads(blob.decode("utf-8"))


def rehydrate(text: str, mapping: Mapping[str, str]) -> str:
    """Restore redacted tokens in a final result. Reverse of :meth:`PiiRedactor.redact`."""

    def _replace(match: re.Match[str]) -> str:
        token = match.group(0)
        return mapping.get(token, token)

    return _TOKEN_RE.sub(_replace, text)


def default_expiry(now: datetime | None = None) -> datetime:
    now = now or datetime.now(timezone.utc)
    return now + timedelta(hours=24)
