import { useState, useTransition } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { ApiClient } from '../../lib/apiClient';
import { GeneratedSqlViewer } from './GeneratedSqlViewer';

export interface QueryComposerProps {
  api: ApiClient;
  datasourceId: string;
}

interface QueryResponse {
  id: string;
  status: 'pending' | 'clarifying' | 'generated' | 'executed' | 'failed';
  generated_query?: {
    id: string;
    sql_text: string;
    explanation: string;
    confidence: number;
    grounding_citations: ReadonlyArray<{ table: string; column?: string; row_id?: string }>;
    validation_status: 'passed' | 'failed' | 'skipped';
  };
  disambiguation?: {
    id: string;
    question: string;
    options: ReadonlyArray<{ key: string; label: string; rationale?: string }>;
    candidate_interpretations?: ReadonlyArray<{ key: string; sql_preview: string; confidence: number }>;
  };
  error?: { code: string; message: string };
}

export function QueryComposer({ api, datasourceId }: QueryComposerProps): JSX.Element {
  const [question, setQuestion] = useState('');
  const [activeId, setActiveId] = useState<string | null>(null);
  const [isPending, startTransition] = useTransition();
  const queryClient = useQueryClient();

  const { data: response } = useQuery<QueryResponse | null>({
    queryKey: ['query', activeId],
    queryFn: () => (activeId ? api.request<QueryResponse>(`/queries/${activeId}`) : null),
    enabled: Boolean(activeId),
  });

  const submit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!question.trim()) return;
    startTransition(async () => {
      const res = await api.request<QueryResponse>('/queries', {
        method: 'POST',
        body: JSON.stringify({ datasource_id: datasourceId, question }),
      });
      setActiveId(res.id);
      await queryClient.invalidateQueries({ queryKey: ['query', res.id] });
    });
  };

  const clarify = (selectedKey: string) => {
    if (!response?.disambiguation) return;
    startTransition(async () => {
      const res = await api.request<QueryResponse>(`/queries/${response.id}/clarify`, {
        method: 'POST',
        body: JSON.stringify({
          disambiguation_id: response.disambiguation!.id,
          selected_option_key: selectedKey,
        }),
      });
      setActiveId(res.id);
      await queryClient.invalidateQueries({ queryKey: ['query', res.id] });
    });
  };

  return (
    <section aria-labelledby="query-composer-title">
      <h2 id="query-composer-title">Ask a question</h2>
      <form onSubmit={submit}>
        <label htmlFor="question">Question</label>
        <textarea
          id="question"
          value={question}
          onChange={(e) => setQuestion(e.target.value)}
          rows={3}
          maxLength={4096}
          required
        />
        <button type="submit" disabled={isPending || !question.trim()}>
          {isPending ? 'Generating…' : 'Generate SQL'}
        </button>
      </form>

      {response?.status === 'generated' && response.generated_query && (
        <GeneratedSqlViewer
          sql={response.generated_query.sql_text}
          explanation={response.generated_query.explanation}
          confidence={response.generated_query.confidence}
          citations={response.generated_query.grounding_citations}
        />
      )}

      {response?.status === 'clarifying' && response.disambiguation && (
        <fieldset>
          <legend>{response.disambiguation.question}</legend>
          {response.disambiguation.options.map((opt) => (
            <label key={opt.key}>
              <input
                type="radio"
                name="qp-disambiguation"
                value={opt.key}
                onChange={() => clarify(opt.key)}
              />
              <strong>{opt.label}</strong>
              {opt.rationale && <span> — {opt.rationale}</span>}
            </label>
          ))}
        </fieldset>
      )}

      {response?.status === 'failed' && response.error && (
        <p role="alert">
          {response.error.code}: {response.error.message}
        </p>
      )}
    </section>
  );
}
