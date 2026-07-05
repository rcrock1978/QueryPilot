"""Unit tests for the per-role tool allowlist.

REQ-NL2SQL-III (Constitution III): the model MUST only call tools
registered for the caller's role.
"""

from __future__ import annotations

import pytest

from querypilot_agent.agent.tool_allowlist import Role, ToolAllowlist


@pytest.fixture
def allowlist() -> ToolAllowlist:
    return ToolAllowlist()


def test_reader_cannot_execute(allowlist: ToolAllowlist) -> None:
    assert not allowlist.is_allowed(Role.READER, "execute_sql")
    with pytest.raises(PermissionError):
        allowlist.assert_allowed(Role.READER, "execute_sql")


def test_analyst_can_execute(allowlist: ToolAllowlist) -> None:
    assert allowlist.is_allowed(Role.ANALYST, "execute_sql")
    allowlist.assert_allowed(Role.ANALYST, "execute_sql")


def test_admin_inherits_analyst(allowlist: ToolAllowlist) -> None:
    for tool in ("list_schemas", "validate_sql", "execute_sql"):
        assert allowlist.is_allowed(Role.ADMIN, tool)


def test_unknown_tool_rejected(allowlist: ToolAllowlist) -> None:
    assert not allowlist.is_allowed(Role.ADMIN, "drop_database")


def test_allowed_tools_isolated_per_role(allowlist: ToolAllowlist) -> None:
    reader = allowlist.allowed_tools(Role.READER)
    analyst = allowlist.allowed_tools(Role.ANALYST)
    assert "execute_sql" not in reader
    assert "execute_sql" in analyst
