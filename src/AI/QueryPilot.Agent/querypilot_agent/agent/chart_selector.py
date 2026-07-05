"""Chart selection logic.

Given a result set shape (column names + types), pick the most
appropriate chart type. The decision table is unit-tested in
``tests/test_chart_selector.py``.
"""

from __future__ import annotations

from collections.abc import Iterable, Mapping
from dataclasses import dataclass
from enum import StrEnum


class ChartType(StrEnum):
    BAR = "bar"
    LINE = "line"
    SCATTER = "scatter"
    AREA = "area"
    TABLE = "table"


@dataclass(frozen=True, slots=True)
class ChartHint:
    type: ChartType
    x: str | None
    y: str | None
    group_by: str | None = None


def select_chart(
    columns: Iterable[Mapping[str, object]],
    rows: Iterable[Iterable[object]],
) -> ChartHint:
    cols = list(columns)
    if not cols or not rows:
        return ChartHint(type=ChartType.TABLE, x=None, y=None)

    name_types = {str(c.get("name", "")): str(c.get("type", "")).lower() for c in cols}

    categoricals = [n for n, t in name_types.items() if _is_categorical(t)]
    numerics = [n for n, t in name_types.items() if _is_numeric(t)]
    temporals = [n for n, t in name_types.items() if _is_temporal(t)]

    if temporals and numerics:
        return ChartHint(type=ChartType.LINE, x=temporals[0], y=numerics[0])
    if categoricals and numerics:
        return ChartHint(type=ChartType.BAR, x=categoricals[0], y=numerics[0])
    if len(numerics) >= 2:
        return ChartHint(type=ChartType.SCATTER, x=numerics[0], y=numerics[1])
    return ChartHint(type=ChartType.TABLE, x=None, y=None)


def _is_categorical(t: str) -> bool:
    return any(k in t for k in ("char", "text", "uuid", "bool"))


def _is_numeric(t: str) -> bool:
    return any(k in t for k in ("int", "numeric", "decimal", "float", "double", "real"))


def _is_temporal(t: str) -> bool:
    return any(k in t for k in ("date", "time", "timestamp"))
