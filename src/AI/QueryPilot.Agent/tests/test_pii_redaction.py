"""Unit tests for the PII redactor and reversible mapping.

REQ-NL2SQL-FR-016: PII MUST be redacted before reaching the LLM, and
the original values MUST be restored only in the result-rendering path.
"""

from __future__ import annotations

import pytest

from querypilot_agent.guardrails.pii_redaction import (
    PiiRedactor,
    rehydrate,
)


@pytest.fixture
def redactor() -> PiiRedactor:
    return PiiRedactor()


def test_empty_text_passes_through(redactor: PiiRedactor) -> None:
    result = redactor.redact("")
    assert result.redacted_text == ""
    assert result.mapping == {}


def test_redaction_replaces_email(redactor: PiiRedactor) -> None:
    text = "Find orders for john.doe@example.com last week"
    result = redactor.redact(text)
    assert "john.doe@example.com" not in result.redacted_text
    assert "QP_TOKEN_1_EMAIL" in result.redacted_text or "@" not in result.redacted_text


def test_rehydration_restores_original(redactor: PiiRedactor) -> None:
    text = "Find orders for john.doe@example.com last week"
    redacted = redactor.redact(text)
    restored = rehydrate(redacted.redacted_text, redacted.mapping)
    assert restored == text


def test_mapping_is_never_in_redacted_text(redactor: PiiRedactor) -> None:
    text = "Customer email jane@acme.io and SSN 123-45-6789"
    redacted = redactor.redact(text)
    for original in redacted.mapping.values():
        assert original not in redacted.redacted_text
