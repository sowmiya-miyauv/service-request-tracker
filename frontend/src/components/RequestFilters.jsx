const FILTER_OPTIONS = [
  { value: 'All', label: 'All' },
  { value: 'Open', label: 'Open' },
  { value: 'InProgress', label: 'In Progress' },
  { value: 'Resolved', label: 'Resolved' },
];

export default function RequestFilters({ selectedFilter, onChange, disabled }) {
  return (
    <div
      role="tablist"
      aria-label="Filter service requests by status"
      className="inline-flex flex-wrap gap-1 rounded-lg border border-slate-200 bg-slate-100 p-1"
    >
      {FILTER_OPTIONS.map((option) => {
        const isActive = selectedFilter === option.value;
        return (
          <button
            key={option.value}
            type="button"
            role="tab"
            aria-selected={isActive}
            disabled={disabled}
            onClick={() => onChange(option.value)}
            className={`rounded-md px-3.5 py-1.5 text-sm font-medium transition-colors focus:outline-none focus:ring-2 focus:ring-blue-500 ${
              isActive
                ? 'bg-white text-slate-900 shadow-sm'
                : 'text-slate-600 hover:text-slate-900'
            } ${disabled ? 'cursor-not-allowed opacity-60' : ''}`}
          >
            {option.label}
          </button>
        );
      })}
    </div>
  );
}
