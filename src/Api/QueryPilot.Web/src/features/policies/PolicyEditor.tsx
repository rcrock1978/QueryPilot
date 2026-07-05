import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { ApiClient, ApiError } from '../../lib/apiClient';
import styles from './PolicyEditor.module.css';

export interface PolicyEditorProps {
  api: ApiClient;
  datasourceId: string;
}

interface CreatePolicyBody {
  datasource_id: string;
  subject_role: string;
  row_predicate: string;
  column_denylist: string[];
  priority: number;
}

export function PolicyEditor({ api, datasourceId }: PolicyEditorProps): JSX.Element {
  const queryClient = useQueryClient();
  const [rowPredicate, setRowPredicate] = useState('');
  const [denylist, setDenylist] = useState('');
  const [role, setRole] = useState('Analyst');
  const [priority, setPriority] = useState(100);
  const [error, setError] = useState<string | null>(null);

  const create = useMutation({
    mutationFn: (body: CreatePolicyBody) =>
      api.request('/access-policies', { method: 'POST', body: JSON.stringify(body) }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['policies', datasourceId] }),
    onError: (err: unknown) =>
      setError(err instanceof ApiError ? `${err.title}: ${err.message}` : String(err)),
  });

  return (
    <form
      className={styles.root}
      onSubmit={(e) => {
        e.preventDefault();
        setError(null);
        create.mutate({
          datasource_id: datasourceId,
          subject_role: role,
          row_predicate: rowPredicate,
          column_denylist: denylist
            .split(/[,\s]+/)
            .filter(Boolean),
          priority,
        });
      }}
    >
      <label>
        Role
        <select value={role} onChange={(e) => setRole(e.target.value)}>
          <option value="Reader">Reader</option>
          <option value="Analyst">Analyst</option>
          <option value="Author">Author</option>
          <option value="Admin">Admin</option>
        </select>
      </label>

      <label>
        Row predicate (SQL fragment)
        <input
          type="text"
          value={rowPredicate}
          onChange={(e) => setRowPredicate(e.target.value)}
          placeholder="region = :subject.region"
        />
      </label>

      <label>
        Column denylist (comma or space separated)
        <input
          type="text"
          value={denylist}
          onChange={(e) => setDenylist(e.target.value)}
          placeholder="public.users.ssn, public.users.email"
        />
      </label>

      <label>
        Priority
        <input
          type="number"
          min={0}
          max={1000}
          value={priority}
          onChange={(e) => setPriority(Number.parseInt(e.target.value, 10) || 0)}
        />
      </label>

      <button type="submit" disabled={create.isPending}>
        {create.isPending ? 'Saving…' : 'Add policy'}
      </button>
      {error && <p role="alert">{error}</p>}
    </form>
  );
}
