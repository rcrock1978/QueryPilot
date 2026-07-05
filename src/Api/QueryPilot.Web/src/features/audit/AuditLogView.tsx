import { useQuery } from '@tanstack/react-query';
import { ApiClient } from '../../lib/apiClient';
import styles from './AuditLogView.module.css';

export interface AuditLogViewProps {
  api: ApiClient;
}

interface AuditEntry {
  id: string;
  actor_user_id: string | null;
  action: string;
  resource_type: string | null;
  outcome: 'success' | 'denied' | 'failed';
  created_at: string;
}

export function AuditLogView({ api }: AuditLogViewProps): JSX.Element {
  const { data, error, isLoading } = useQuery({
    queryKey: ['audit-log'],
    queryFn: () => api.request<{ items: AuditEntry[] }>('/audit-log'),
  });

  if (isLoading) return <p>Loading audit log…</p>;
  if (error) return <p role="alert">Failed to load audit log.</p>;

  return (
    <section aria-labelledby="audit-log-title">
      <h2 id="audit-log-title">Audit log</h2>
      <table className={styles.table}>
        <thead>
          <tr>
            <th>Time</th>
            <th>Action</th>
            <th>Resource</th>
            <th>Outcome</th>
          </tr>
        </thead>
        <tbody>
          {data?.items.map((e) => (
            <tr key={e.id}>
              <td>{new Date(e.created_at).toLocaleString()}</td>
              <td>{e.action}</td>
              <td>{e.resource_type ?? '—'}</td>
              <td className={e.outcome === 'success' ? styles.success : styles.failure}>
                {e.outcome}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  );
}
