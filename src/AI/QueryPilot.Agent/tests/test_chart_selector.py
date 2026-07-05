"""Unit tests for the chart selector.

REQ-NL2SQL-FR-014: the system MUST automatically select an appropriate
chart type for query results.
"""

from __future__ import annotations

from querypilot_agent.agent.chart_selector import (
    ChartType,
    select_chart,
)


def _col(name: str, type_: str) -> dict[str, object]:
    return {"name": name, "type": type_}


def test_bar_when_categorical_and_numeric() -> None:
    columns = [_col("region", "text"), _col("total", "numeric")]
    rows = [["WEST", 100], ["EAST", 200]]
    hint = select_chart(columns, rows)
    assert hint.type is ChartType.BAR
    assert hint.x == "region"
    assert hint.y == "total"


def test_line_when_temporal_and_numeric() -> None:
    columns = [_col("day", "timestamp"), _col("revenue", "numeric")]
    rows = [["2026-01-01", 100], ["2026-01-02", 200]]
    hint = select_chart(columns, rows)
    assert hint.type is ChartType.LINE
    assert hint.x == "day"
    assert hint.y == "revenue"


def test_scatter_when_two_numerics() -> None:
    columns = [_col("height", "numeric"), _col("weight", "numeric")]
    rows = [[170, 65], [180, 80]]
    hint = select_chart(columns, rows)
    assert hint.type is ChartType.SCATTER
    assert hint.x == "height"
    assert hint.y == "weight"


def test_table_when_empty() -> None:
    hint = select_chart([], [])
    assert hint.type is ChartType.TABLE
    assert hint.x is None
    assert hint.y is None


def test_table_when_no_categorical_or_numeric() -> None:
    columns = [_col("id", "uuid")]
    rows = [["abc"]]
    hint = select_chart(columns, rows)
    assert hint.type is ChartType.TABLE
