const STATUS_STYLES = {
  Open: {
    label: 'Open',
    className: 'bg-blue-50 text-blue-700 ring-blue-200',
  },
  InProgress: {
    label: 'In Progress',
    className: 'bg-amber-50 text-amber-700 ring-amber-200',
  },
  Resolved: {
    label: 'Resolved',
    className: 'bg-green-50 text-green-700 ring-green-200',
  },
};

export default function StatusBadge({ status }) {
  const style = STATUS_STYLES[status] || {
    label: status || 'Unknown',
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
