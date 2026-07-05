import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { ApiClient, ApiError } from '../../lib/apiClient';
import styles from './ExecutionPanel.module.css';

export interface ExecutionPanelProps {
  api: ApiClient;
  queryRequestId: string;
}

interface ExecutionResponse {
  execution_id: string;
  columns: ReadonlyArray<{ name: string; type: string }>;
  rows: ReadonlyArray<ReadonlyArray<unknown>>;
  row_count: number;
  duration_ms: number;
}

export function ExecutionPanel({ api, queryRequestId }: ExecutionPanelProps): JSX.Element {
  const queryClient = useQueryClient();
  const [error, setError] = useState<string | null>(null);

  const execute = useMutation({
    mutationFn: () =>
      api.request<ExecutionResponse>(`/queries/${queryRequestId}/execute`, {
        method: 'POST',
        body: JSON.stringify({}),
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['execution', queryRequestId] }),
    onError: (err: unknown) =>
      setError(err instanceof ApiError ? `${err.title}: ${err.message}` : String(err)),
  });

  const { data: result } = useQuery<ExecutionResponse | null>({
    queryKey: ['execution', queryRequestId, execute.data?.execution_id],
    queryFn: () => execute.data ?? null,
    enabled: Boolean(execute.data),
  });

  return (
    <section className={styles.root} aria-labelledby="execution-title">
      <h3 id="execution-title">Execute</h3>
      <button
        type="button"
        onClick={() => execute.mutate()}
        disabled={execute.isPending}
        aria-busy={execute.isPending}
      >
        {execute.isPending ? 'Executing…' : 'Run query'}
      </button>
      {error && (
        <p role="alert" className={styles.error}>
          {error}
        </p>
      )}
      {result && <ResultTable result={result} />}
    </section>
  );
}

function ResultTable({ result }: { result: ExecutionResponse }): JSX.Element {
  return (
    <div>
      <p className={styles.meta}>
        {result.row_count} rows in {result.duration_ms} ms
      </p>
      <div className={styles.scroll}>
        <table>
          <thead>
            <tr>
              {result.columns.map((c) => (
                <th key={c.name} scope="col">
                  {c.name}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {result.rows.map((row, i) => (
              <tr key={i}>
                {row.map((cell, j) => (
                  <td key={j}>{cell === null ? '∅' : String(cell)}</td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
