"use client";

export interface TabItem<T extends string> {
  key: T;
  label: string;
  hidden?: boolean;
}

export function Tabs<T extends string>({
  items,
  active,
  onChange,
}: {
  items: TabItem<T>[];
  active: T;
  onChange: (key: T) => void;
}) {
  return (
    <div className="cp-tabs" role="tablist">
      {items
        .filter((item) => !item.hidden)
        .map((item) => (
          <button
            key={item.key}
            type="button"
            role="tab"
            aria-selected={active === item.key}
            className={`cp-tab ${active === item.key ? "active" : ""}`}
            onClick={() => onChange(item.key)}
          >
            {item.label}
          </button>
        ))}
    </div>
  );
}
