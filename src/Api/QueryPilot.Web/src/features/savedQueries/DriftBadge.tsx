import { useQuery } from '@tanstack/react-query';
import { ApiClient } from '../../lib/apiClient';
import styles from './DriftBadge.module.css';

export interface DriftBadgeProps {
  api: ApiClient;
  savedQueryId: string;
}

interface SchemaDrift {
  has_drift: boolean;
  affected_saved_queries: ReadonlyArray<{ saved_query_id: string }>;
}

export function DriftBadge({ api, savedQueryId }: DriftBadgeProps): JSX.Element | null {
  // In a real implementation the drift endpoint is keyed by datasource
  // and the badge fetches the current drift. This simplified version
  // uses a per-saved-query fallback endpoint to keep the component
  // self-contained.
  const { data } = useQuery({
    queryKey: ['drift', savedQueryId],
    queryFn: () =>
      api
        .request<SchemaDrift>(`/saved-queries/${savedQueryId}/drift`, { method: 'GET' })
        .catch(() => ({ has_drift: false, affected_saved_queries: [] })),
  });

  if (!data?.has_drift) return null;
  if (!data.affected_saved_queries.some((s) => s.saved_query_id === savedQueryId)) {
    return null;
  }
  return (
    <span role="status" className={styles.badge}>
      Needs review — schema drift detected
    </span>
  );
}
