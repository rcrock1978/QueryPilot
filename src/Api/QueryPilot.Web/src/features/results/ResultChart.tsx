import { useMemo } from 'react';
import { Group } from '@visx/group';
import { Bar, Line, Area } from '@visx/shape';
import { scaleBand, scaleLinear, scaleTime } from '@visx/scale';
import { AxisBottom, AxisLeft } from '@visx/axis';
import { ParentSize } from '@visx/responsive';
import styles from './ResultChart.module.css';

export type ChartKind = 'bar' | 'line' | 'scatter' | 'area' | 'table';

export interface ResultChartProps {
  hint: { type: ChartKind; x: string | null; y: string | null; group_by?: string | null };
  columns: ReadonlyArray<{ name: string; type: string }>;
  rows: ReadonlyArray<ReadonlyArray<unknown>>;
}

const MARGIN = { top: 16, right: 16, bottom: 48, left: 56 };

export function ResultChart({ hint, columns, rows }: ResultChartProps): JSX.Element {
  if (hint.type === 'table' || !hint.x || !hint.y) {
    return <ChartTable columns={columns} rows={rows} />;
  }
  return (
    <ParentSize>
      {({ width, height }) => (
        <div className={styles.root} role="img" aria-label={`${hint.type} chart`}>
          <svg width={width} height={height}>
            <Inner width={width} height={height} hint={hint} columns={columns} rows={rows} />
          </svg>
        </div>
      )}
    </ParentSize>
  );
}

function Inner({
  width,
  height,
  hint,
  columns,
  rows,
}: ResultChartProps & { width: number; height: number }): JSX.Element {
  const idxX = columns.findIndex((c) => c.name === hint.x);
  const idxY = columns.findIndex((c) => c.name === hint.y);
  const data = useMemo(
    () =>
      rows
        .map((r) => ({
          x: r[idxX],
          y: Number(r[idxY] ?? 0),
        }))
        .filter((d) => Number.isFinite(d.y)),
    [rows, idxX, idxY],
  );

  if (hint.type === 'bar') {
    const xScale = scaleBand<string>({
      domain: data.map((d) => String(d.x)),
      range: [MARGIN.left, width - MARGIN.right],
      padding: 0.2,
    });
    const yScale = scaleLinear<number>({
      domain: [0, Math.max(...data.map((d) => d.y), 1)],
      range: [height - MARGIN.bottom, MARGIN.top],
      nice: true,
    });
    return (
      <Group>
        {data.map((d) => {
          const x = xScale(String(d.x)) ?? 0;
          const y = yScale(d.y) ?? 0;
          return (
            <Bar
              key={String(d.x)}
              x={x}
              y={y}
              width={xScale.bandwidth()}
              height={height - MARGIN.bottom - y}
              fill="rgb(var(--qp-accent))"
              rx={2}
            />
          );
        })}
        <AxisBottom
          top={height - MARGIN.bottom}
          scale={xScale}
          tickLabelProps={() => ({ fill: 'currentColor', fontSize: 11, textAnchor: 'middle' })}
        />
        <AxisLeft
          left={MARGIN.left}
          scale={yScale}
          numTicks={4}
          tickLabelProps={() => ({ fill: 'currentColor', fontSize: 11, textAnchor: 'end', dx: '-0.25em', dy: '0.33em' })}
        />
      </Group>
    );
  }

  if (hint.type === 'line' || hint.type === 'area') {
    const xScale = scaleLinear<number>({
      domain: [0, data.length - 1 || 1],
      range: [MARGIN.left, width - MARGIN.right],
    });
    const yScale = scaleLinear<number>({
      domain: [0, Math.max(...data.map((d) => d.y), 1)],
      range: [height - MARGIN.bottom, MARGIN.top],
      nice: true,
    });
    const points = data.map((d, i) => ({ x: xScale(i) ?? 0, y: yScale(d.y) ?? 0 }));
    return (
      <Group>
        {hint.type === 'area' ? (
          <AreaClosed points={points} fill="rgb(var(--qp-accent) / 0.2)" stroke="rgb(var(--qp-accent))" />
        ) : (
          <LinePath points={points} stroke="rgb(var(--qp-accent))" strokeWidth={2} />
        )}
        <AxisBottom top={height - MARGIN.bottom} scale={xScale} numTicks={4} />
        <AxisLeft left={MARGIN.left} scale={yScale} numTicks={4} />
      </Group>
    );
  }

  if (hint.type === 'scatter') {
    const xs = data.map((d) => Number(d.x));
    const ys = data.map((d) => d.y);
    const xScale = scaleLinear<number>({
      domain: [Math.min(...xs, 0), Math.max(...xs, 1)],
      range: [MARGIN.left, width - MARGIN.right],
    });
    const yScale = scaleLinear<number>({
      domain: [Math.min(...ys, 0), Math.max(...ys, 1)],
      range: [height - MARGIN.bottom, MARGIN.top],
    });
    return (
      <Group>
        {data.map((d, i) => (
          <circle
            key={i}
            cx={xScale(Number(d.x)) ?? 0}
            cy={yScale(d.y) ?? 0}
            r={3}
            fill="rgb(var(--qp-accent))"
          />
        ))}
        <AxisBottom top={height - MARGIN.bottom} scale={xScale} numTicks={4} />
        <AxisLeft left={MARGIN.left} scale={yScale} numTicks={4} />
      </Group>
    );
  }

  return <ChartTable columns={columns} rows={rows} />;
}

function ChartTable({
  columns,
  rows,
}: {
  columns: ReadonlyArray<{ name: string; type: string }>;
  rows: ReadonlyArray<ReadonlyArray<unknown>>;
}): JSX.Element {
  return (
    <table className={styles.table}>
      <thead>
        <tr>
          {columns.map((c) => (
            <th key={c.name} scope="col">
              {c.name}
            </th>
          ))}
        </tr>
      </thead>
      <tbody>
        {rows.map((r, i) => (
          <tr key={i}>
            {r.map((v, j) => (
              <td key={j}>{v === null ? '∅' : String(v)}</td>
            ))}
          </tr>
        ))}
      </tbody>
    </table>
  );
}

// Local minimal re-exports to avoid a visx curve import cycle.
import { LinePath, AreaClosed } from '@visx/shape';
