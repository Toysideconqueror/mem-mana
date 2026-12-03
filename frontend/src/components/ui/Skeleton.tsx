/** Placeholder shown while a page has no data yet. Keeps the layout stable (no jump when data arrives). */
export function Skeleton({ lines = 3, label = "Đang tải dữ liệu" }: { lines?: number; label?: string }) {
  return (
    <div className="cp-card cp-stack" aria-busy="true">
      <span className="cp-sr-only">{label}</span>
      <span className="cp-skeleton" style={{ width: "32%", height: "0.8rem" }} />
      <span className="cp-skeleton" style={{ width: "58%", height: "1.4rem" }} />
      {Array.from({ length: lines }, (_, i) => (
        <span key={i} className="cp-skeleton" style={{ width: `${92 - i * 14}%` }} />
      ))}
    </div>
  );
}

/** Several card placeholders, for list pages. */
export function SkeletonList({ count = 3 }: { count?: number }) {
  return (
    <div className="cp-stack">
      {Array.from({ length: count }, (_, i) => (
        <Skeleton key={i} lines={2} />
      ))}
    </div>
  );
}
