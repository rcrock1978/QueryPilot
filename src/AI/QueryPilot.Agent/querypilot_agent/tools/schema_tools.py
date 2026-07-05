"""Schema tools exposed to the agent.

These are the ACL layer between the model and the .NET API. The agent
invokes them through the gateway; the gateway enforces the tool
allowlist (per-role) and the tenant filter.
"""

from __future__ import annotations

from collections.abc import Mapping
from dataclasses import dataclass

from ..models import ModelToolDescriptor


@dataclass(frozen=True, slots=True)
class SchemaToolResult:
    ok: bool
    payload: Mapping[str, object] | None
    error: str | None = None


def list_schemas_tool() -> ModelToolDescriptor:
    return ModelToolDescriptor(
        name="list_schemas",
        description=(
            "List the datasources and tables visible to the caller within their tenant."
        ),
        parameters={
            "type": "object",
            "properties": {
                "datasource_id": {
                    "type": "string",
                    "format": "uuid",
                    "description": "Optional datasource id; if omitted, lists all.",
                }
            },
        },
    )


def get_table_ddl_tool() -> ModelToolDescriptor:
    return ModelToolDescriptor(
        name="get_table_ddl",
        description=(
            "Return the DDL for a single table (column names, types, comments)."
        ),
        parameters={
            "type": "object",
            "required": ["datasource_id", "table"],
            "properties": {
                "datasource_id": {"type": "string", "format": "uuid"},
                "table": {"type": "string"},
            },
        },
    )


def sample_rows_tool() -> ModelToolDescriptor:
    return ModelToolDescriptor(
        name="sample_rows",
        description=(
            "Return up to 5 sample rows for a table. Use this to verify "
            "value domains (e.g., 'amount' is numeric)."
        ),
        parameters={
            "type": "object",
            "required": ["datasource_id", "table"],
            "properties": {
                "datasource_id": {"type": "string", "format": "uuid"},
                "table": {"type": "string"},
                "limit": {"type": "integer", "minimum": 1, "maximum": 100, "default": 5},
            },
        },
    )


def validate_sql_tool() -> ModelToolDescriptor:
    return ModelToolDescriptor(
        name="validate_sql",
        description=(
            "Validate a generated SQL against access policies and safety rules "
            "(no DDL/DML outside SELECT in v1). Returns pass/fail with reasons."
        ),
        parameters={
            "type": "object",
            "required": ["datasource_id", "sql"],
            "properties": {
                "datasource_id": {"type": "string", "format": "uuid"},
                "sql": {"type": "string"},
            },
        },
    )


def dry_run_tool() -> ModelToolDescriptor:
    return ModelToolDescriptor(
        name="dry_run",
        description=(
            "Run EXPLAIN against the datasource to estimate cost and row count. "
            "No rows are materialized."
        ),
        parameters={
            "type": "object",
            "required": ["datasource_id", "sql"],
            "properties": {
                "datasource_id": {"type": "string", "format": "uuid"},
                "sql": {"type": "string"},
            },
        },
    )


def execute_sql_tool() -> ModelToolDescriptor:
    return ModelToolDescriptor(
        name="execute_sql",
        description=(
            "Execute a previously validated SQL against the datasource through the "
            "governed execution path. Returns typed rows. Requires validation to "
            "have been run and passed in the same agent loop."
        ),
        parameters={
            "type": "object",
            "required": ["datasource_id", "sql"],
            "properties": {
                "datasource_id": {"type": "string", "format": "uuid"},
                "sql": {"type": "string"},
                "parameters": {
                    "type": "object",
                    "additionalProperties": True,
                },
            },
        },
    )


def all_schema_tool_descriptors() -> list[ModelToolDescriptor]:
    return [
        list_schemas_tool(),
        get_table_ddl_tool(),
        sample_rows_tool(),
        validate_sql_tool(),
        dry_run_tool(),
        execute_sql_tool(),
    ]
