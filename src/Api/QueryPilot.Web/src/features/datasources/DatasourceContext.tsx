import { useState } from 'react';
import { ApiClient, ApiError } from '../../lib/apiClient';
import { QueryComposer } from './QueryComposer';

export interface DatasourceContextProviderProps {
  api: ApiClient;
}

interface Datasource {
  id: string;
  name: string;
  engine: string;
  status: string;
}

export function DatasourceContextProvider({ api }: DatasourceContextProviderProps): JSX.Element {
  const [datasources, setDatasources] = useState<Datasource[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [selectedId, setSelectedId] = useState<string | null>(null);

  if (datasources.length === 0 && error === null) {
    void api
      .request<{ items: Datasource[] }>('/datasources')
      .then((res) => setDatasources(res.items ?? []))
      .catch((err: unknown) =>
        setError(err instanceof ApiError ? `${err.title}: ${err.message}` : String(err)),
      );
  }

  if (error) return <p role="alert">{error}</p>;
  if (datasources.length === 0) return <p>Loading datasources…</p>;

  return (
    <div>
      <label htmlFor="datasource">Datasource</label>
      <select
        id="datasource"
        value={selectedId ?? ''}
        onChange={(e) => setSelectedId(e.target.value || null)}
      >
        <option value="">Choose a datasource…</option>
        {datasources.map((d) => (
          <option key={d.id} value={d.id}>
            {d.name} ({d.engine}, {d.status})
          </option>
        ))}
      </select>
      {selectedId && <QueryComposer api={api} datasourceId={selectedId} />}
    </div>
  );
}
