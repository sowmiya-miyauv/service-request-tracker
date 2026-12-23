import { Search, X } from 'lucide-react';

const FILTER_OPTIONS = [
  { value: 'All', label: 'All' },
  { value: 'Open', label: 'Open' },
  { value: 'InProgress', label: 'In Progress' },
  { value: 'Resolved', label: 'Resolved' },
];

export default function RequestFilters({
  selectedFilter,
  onChange,
  categories = [],
  selectedCategoryId = 'All',
  onCategoryChange,
  searchQuery = '',
  onSearchChange,
  disabled,
}) {
  return (
    <div className="flex flex-wrap items-center gap-3">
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

      {onCategoryChange && (
        <div className="flex items-center gap-2">
          <label htmlFor="filter-category" className="text-xs font-medium text-slate-500">
            Category
          </label>
          <select
            id="filter-category"
            value={selectedCategoryId}
            disabled={disabled}
            onChange={(e) => onCategoryChange(e.target.value)}
            className="rounded-md border border-slate-300 bg-white px-3 py-1.5 text-sm text-slate-700 shadow-sm focus:border-blue-500 focus:outline-none focus:ring-2 focus:ring-blue-200 disabled:cursor-not-allowed disabled:bg-slate-50 disabled:opacity-60"
          >
            <option value="All">All Categories</option>
            {categories.map((cat) => (
              <option key={cat.id} value={String(cat.id)}>
                {cat.name}
                {cat.isActive === false ? ' (Inactive)' : ''}
              </option>
            ))}
          </select>
        </div>
      )}

      {onSearchChange && (
        <div className="relative flex-1 min-w-[200px] sm:flex-initial">
          <Search
            className="pointer-events-none absolute left-2.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400"
            aria-hidden="true"
          />
          <input
            type="text"
            value={searchQuery}
            onChange={(e) => onSearchChange(e.target.value)}
            placeholder="Search ticket # (e.g. SR-2026)"
            aria-label="Search by ticket number"
            className="w-full rounded-md border border-slate-300 bg-white py-1.5 pl-8 pr-8 text-sm text-slate-700 shadow-sm placeholder:text-slate-400 focus:border-blue-500 focus:outline-none focus:ring-2 focus:ring-blue-200 sm:w-56"
          />
          {searchQuery && (
            <button
              type="button"
              onClick={() => onSearchChange('')}
              aria-label="Clear ticket number search"
              className="absolute right-2 top-1/2 -translate-y-1/2 rounded p-0.5 text-slate-400 hover:bg-slate-100 hover:text-slate-600"
            >
              <X className="h-3.5 w-3.5" aria-hidden="true" />
            </button>
          )}
        </div>
      )}
    </div>
  );
}
