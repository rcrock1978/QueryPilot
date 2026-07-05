import { useState } from 'react';
import { useMutation } from '@tanstack/react-query';
import { ApiClient, ApiError } from '../../lib/apiClient';
import styles from './ValidationPanel.module.css';

export interface ValidationPanelProps {
  api: ApiClient;
  queryRequestId: string;
}

interface ValidationResponse {
  validation_status: 'passed' | 'failed';
  validation_reasons: string[];
  estimated_row_count: number;
  estimated_cost_usd: number;
  dry_run_explain_plan: string;
}

export function ValidationPanel({ api, queryRequestId }: ValidationPanelProps): JSX.Element {
  const [error, setError] = useState<string | null>(null);
  const validate = useMutation({
    mutationFn: () =>
      api.request<ValidationResponse>(`/queries/${queryRequestId}/validate`, { method: 'POST' }),
    onError: (err: unknown) =>
      setError(err instanceof ApiError ? `${err.title}: ${err.message}` : String(err)),
  });

  const result = validate.data;

  return (
    <section className={styles.root} aria-labelledby="validation-title">
      <h3 id="validation-title">Validate</h3>
      <button
        type="button"
        onClick={() => validate.mutate()}
        disabled={validate.isPending}
        aria-busy={validate.isPending}
      >
        {validate.isPending ? 'Validating…' : 'Validate query'}
      </button>
      {error && (
        <p role="alert" className={styles.error}>
          {error}
        </p>
      )}
      {result && (
        <dl className={styles.list}>
          <dt>Status</dt>
          <dd
            className={
              result.validation_status === 'passed' ? styles.passed : styles.failed
            }
          >
            {result.validation_status}
          </dd>
          <dt>Reasons</dt>
          <dd>{result.validation_reasons.join('; ') || '—'}</dd>
          <dt>Estimated rows</dt>
          <dd>{result.estimated_row_count}</dd>
          <dt>Estimated cost (USD)</dt>
          <dd>{result.estimated_cost_usd.toFixed(4)}</dd>
          <dt>EXPLAIN plan</dt>
          <dd>
            <pre>{result.dry_run_explain_plan}</pre>
          </dd>
        </dl>
      )}
    </section>
  );
}
