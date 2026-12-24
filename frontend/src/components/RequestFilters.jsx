import SearchBar from './SearchBar';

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
  onSearchClear,
  onSearchSubmit,
  searchPlaceholder,
  searchLoading = false,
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
        <SearchBar
          value={searchQuery}
          onChange={onSearchChange}
          onClear={onSearchClear}
          onSubmit={onSearchSubmit}
          placeholder={searchPlaceholder}
          loading={searchLoading}
        />
      )}
    </div>
  );
}
