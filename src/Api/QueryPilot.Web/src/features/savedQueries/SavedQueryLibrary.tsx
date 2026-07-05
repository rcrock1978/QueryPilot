import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { ApiClient, ApiError } from '../../lib/apiClient';
import { ParameterBinder } from './ParameterBinder';
import { DriftBadge } from './DriftBadge';
import styles from './SavedQueryLibrary.module.css';

export interface SavedQueryLibraryProps {
  api: ApiClient;
}

interface SavedQueryListItem {
  id: string;
  name: string;
  description: string | null;
  datasource_id: string;
}

interface SavedQueryDetail {
  id: string;
  name: string;
  description: string | null;
  current_revision: {
    id: string;
    revision_number: number;
    sql_text: string;
    parameters: ReadonlyArray<{ name: string; type: string; required: boolean; default?: unknown }>;
  };
  revisions: ReadonlyArray<{ id: string; revision_number: number }>;
}

export function SavedQueryLibrary({ api }: SavedQueryLibraryProps): JSX.Element {
  const queryClient = useQueryClient();
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [parameters, setParameters] = useState<Record<string, unknown>>({});
  const [execution, setExecution] = useState<unknown>(null);
  const [error, setError] = useState<string | null>(null);

  const list = useQuery({
    queryKey: ['saved-queries'],
    queryFn: () => api.request<{ items: SavedQueryListItem[] }>('/saved-queries'),
  });

  const detail = useQuery({
    queryKey: ['saved-query', selectedId],
    queryFn: () => (selectedId ? api.request<SavedQueryDetail>(`/saved-queries/${selectedId}`) : null),
    enabled: Boolean(selectedId),
  });

  const execute = useMutation({
    mutationFn: () =>
      api.request(`/saved-queries/${selectedId}/execute`, {
        method: 'POST',
        body: JSON.stringify({ parameters }),
      }),
    onSuccess: (data) => setExecution(data),
    onError: (err: unknown) =>
      setError(err instanceof ApiError ? `${err.title}: ${err.message}` : String(err)),
  });

  return (
    <section aria-labelledby="saved-library-title">
      <h2 id="saved-library-title">Saved queries</h2>
      <div className={styles.layout}>
        <ul className={styles.list}>
          {list.data?.items.map((sq) => (
            <li key={sq.id}>
              <button
                type="button"
                onClick={() => {
                  setSelectedId(sq.id);
                  setExecution(null);
                  setError(null);
                }}
                className={selectedId === sq.id ? styles.selected : undefined}
              >
                <strong>{sq.name}</strong>
                {sq.description && <p>{sq.description}</p>}
              </button>
            </li>
          ))}
        </ul>
        <div className={styles.detail}>
          {detail.data && (
            <>
              <header>
                <h3>{detail.data.name}</h3>
                <DriftBadge api={api} savedQueryId={detail.data.id} />
              </header>
              <pre>
                <code>{detail.data.current_revision.sql_text}</code>
              </pre>
              {detail.data.current_revision.parameters.length > 0 && (
                <ParameterBinder
                  parameters={detail.data.current_revision.parameters}
                  values={parameters}
                  onChange={setParameters}
                />
              )}
              <button
                type="button"
                onClick={() => execute.mutate()}
                disabled={execute.isPending}
              >
                {execute.isPending ? 'Executing…' : 'Execute with parameters'}
              </button>
              {error && <p role="alert">{error}</p>}
              {execution !== null && (
                <pre>
                  <code>{JSON.stringify(execution, null, 2)}</code>
                </pre>
              )}
            </>
          )}
        </div>
      </div>
    </section>
  );
}
