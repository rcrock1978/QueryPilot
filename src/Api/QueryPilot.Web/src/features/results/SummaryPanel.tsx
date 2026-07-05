import { useState } from 'react';
import styles from './SummaryPanel.module.css';

export interface SummaryPanelProps {
  summary: string;
  citations: ReadonlyArray<{ row: number; field: string; claim: string }>;
  showReasoningDefault?: boolean;
}

export function SummaryPanel({
  summary,
  citations,
  showReasoningDefault = false,
}: SummaryPanelProps): JSX.Element {
  const [open, setOpen] = useState(showReasoningDefault);
  return (
    <section className={styles.root} aria-labelledby="summary-title">
      <h3 id="summary-title">Summary</h3>
      <p>{summary}</p>
      {citations.length > 0 && (
        <details open={open} onToggle={(e) => setOpen((e.target as HTMLDetailsElement).open)}>
          <summary>Show reasoning ({citations.length} citation{citations.length === 1 ? '' : 's'})</summary>
          <ol className={styles.citations}>
            {citations.map((c, i) => (
              <li key={i}>
                <span className={styles.claim}>{c.claim}</span>
                <span className={styles.ref}>
                  {' '}
                  — row {c.row}, field <code>{c.field}</code>
                </span>
              </li>
            ))}
          </ol>
        </details>
      )}
    </section>
  );
}
