import styles from './GeneratedSqlViewer.module.css';

export interface GeneratedSqlViewerProps {
  sql: string;
  explanation: string;
  confidence: number;
  citations: ReadonlyArray<{ table: string; column?: string; row_id?: string }>;
}

export function GeneratedSqlViewer({
  sql,
  explanation,
  confidence,
  citations,
}: GeneratedSqlViewerProps): JSX.Element {
  return (
    <article aria-labelledby="generated-sql-title" className={styles.root}>
      <h3 id="generated-sql-title">Generated SQL</h3>
      <pre className={styles.sql}>
        <code>{sql}</code>
      </pre>
      <p className={styles.explanation}>
        <strong>What it does:</strong> {explanation}
      </p>
      <p className={styles.confidence}>
        <strong>Confidence:</strong> {(confidence * 100).toFixed(0)}%
      </p>
      {citations.length > 0 && (
        <details>
          <summary>Grounding ({citations.length})</summary>
          <ul>
            {citations.map((c, i) => (
              <li key={i}>
                {c.table}
                {c.column ? `.${c.column}` : ''}
                {c.row_id ? ` (#${c.row_id})` : ''}
              </li>
            ))}
          </ul>
        </details>
      )}
    </article>
  );
}
