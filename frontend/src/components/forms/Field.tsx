/** Label + control + field error from a 400 VALIDATION_ERROR (keys are the API's camelCase field names). */
export function Field({
  id,
  label,
  error,
  hint,
  children,
}: {
  id: string;
  label: string;
  error?: string[];
  hint?: string;
  children: React.ReactNode;
}) {
  return (
    <div className="cp-field">
      <label htmlFor={id}>{label}</label>
      {children}
      {hint && !error?.length && <span className="xsmall muted">{hint}</span>}
      {error?.map((message) => (
        <span key={message} className="xsmall" style={{ color: "var(--danger-fg)" }}>
          {message}
        </span>
      ))}
    </div>
  );
}
