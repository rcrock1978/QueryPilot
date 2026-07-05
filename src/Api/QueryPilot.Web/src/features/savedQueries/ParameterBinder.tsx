import styles from './ParameterBinder.module.css';

export interface ParameterDescriptor {
  name: string;
  type: 'text' | 'number' | 'boolean' | 'date' | 'timestamp';
  required: boolean;
  default?: unknown;
}

export interface ParameterBinderProps {
  parameters: ReadonlyArray<ParameterDescriptor>;
  values: Readonly<Record<string, unknown>>;
  onChange: (values: Record<string, unknown>) => void;
}

export function ParameterBinder({ parameters, values, onChange }: ParameterBinderProps): JSX.Element {
  return (
    <fieldset className={styles.root}>
      <legend>Parameters</legend>
      {parameters.map((p) => {
        const value = values[p.name] ?? p.default ?? '';
        const inputId = `qp-param-${p.name}`;
        return (
          <label key={p.name} htmlFor={inputId}>
            {p.name}
            {p.required && <span aria-label="required" className={styles.required}>*</span>}
            {p.type === 'boolean' ? (
              <input
                id={inputId}
                type="checkbox"
                checked={Boolean(value)}
                onChange={(e) => onChange({ ...values, [p.name]: e.target.checked })}
              />
            ) : (
              <input
                id={inputId}
                type={
                  p.type === 'number'
                    ? 'number'
                    : p.type === 'date' || p.type === 'timestamp'
                      ? 'datetime-local'
                      : 'text'
                }
                value={String(value)}
                required={p.required}
                onChange={(e) => onChange({ ...values, [p.name]: e.target.value })}
              />
            )}
          </label>
        );
      })}
    </fieldset>
  );
}
