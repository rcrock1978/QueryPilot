"""Per-role tool allowlist.

Per Constitution III, the model can only call tools registered for the
caller's role. The runtime enforces this regardless of what the model
emits in its tool_calls output. The contract is described in
specs/001-nl2sql-copilot/contracts/agent.md.
"""

from __future__ import annotations

from collections.abc import Mapping, Sequence
from dataclasses import dataclass
from enum import StrEnum


class Role(StrEnum):
    READER = "Reader"
    ANALYST = "Analyst"
    AUTHOR = "Author"
    ADMIN = "Admin"
    TENANT_OWNER = "TenantOwner"


# Tools grouped by what the role needs to do.
# - READER: can list schemas and sample rows for browsing.
# - ANALYST: can additionally validate SQL, dry-run, and execute.
# - AUTHOR: same as ANALYST (saved queries are managed via separate API).
# - ADMIN: all tools, including policy-aware wrappers.
# - TENANT_OWNER: same as ADMIN.
_ROLE_TOOLS: Mapping[Role, frozenset[str]] = {
    Role.READER: frozenset({"list_schemas", "get_table_ddl", "sample_rows"}),
    Role.ANALYST: frozenset(
        {"list_schemas", "get_table_ddl", "sample_rows", "validate_sql", "dry_run", "execute_sql"}
    ),
    Role.AUTHOR: frozenset(
        {"list_schemas", "get_table_ddl", "sample_rows", "validate_sql", "dry_run", "execute_sql"}
    ),
    Role.ADMIN: frozenset(
        {
            "list_schemas",
            "get_table_ddl",
            "sample_rows",
            "validate_sql",
            "dry_run",
            "execute_sql",
            "manage_policies",
        }
    ),
    Role.TENANT_OWNER: frozenset(
        {
            "list_schemas",
            "get_table_ddl",
            "sample_rows",
            "validate_sql",
            "dry_run",
            "execute_sql",
            "manage_policies",
        }
    ),
}


@dataclass(frozen=True, slots=True)
class ToolAllowlist:
    """Per-role enforcement of model tool calls."""

    _by_role: Mapping[Role, frozenset[str]] = None  # type: ignore[assignment]

    def __init__(
        self,
        role_to_tools: Mapping[Role, Sequence[str]] | None = None,
    ) -> None:
        if role_to_tools is None:
            object.__setattr__(self, "_by_role", _ROLE_TOOLS)
        else:
            object.__setattr__(
                self,
                "_by_role",
                {role: frozenset(tools) for role, tools in role_to_tools.items()},
            )

    def is_allowed(self, role: Role, tool_name: str) -> bool:
        return tool_name in self._by_role.get(role, frozenset())

    def assert_allowed(self, role: Role, tool_name: str) -> None:
        if not self.is_allowed(role, tool_name):
            raise PermissionError(
                f"Tool {tool_name!r} is not allowed for role {role!r}."
            )

    def allowed_tools(self, role: Role) -> frozenset[str]:
        return self._by_role.get(role, frozenset())
