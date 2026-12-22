const PRIORITY_STYLES = {
  Low: {
    label: 'Low',
    className: 'bg-slate-100 text-slate-700 ring-slate-200',
  },
  Medium: {
    label: 'Medium',
    className: 'bg-amber-50 text-amber-700 ring-amber-200',
  },
  High: {
    label: 'High',
    className: 'bg-red-50 text-red-700 ring-red-200',
  },
};

export default function PriorityBadge({ priority }) {
  const style = PRIORITY_STYLES[priority] || {
    label: priority || 'Unknown',
    className: 'bg-slate-100 text-slate-700 ring-slate-200',
  };

  return (
    <span
      className={`inline-flex items-center rounded-full px-2.5 py-0.5 text-xs font-medium ring-1 ring-inset ${style.className}`}
    >
      {style.label}
    </span>
  );
}
