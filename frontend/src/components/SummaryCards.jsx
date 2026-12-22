import { CheckCircle2, Clock, FolderOpen, Layers } from 'lucide-react';

const cards = [
  {
    key: 'total',
    label: 'Total Requests',
    icon: Layers,
    iconBg: 'bg-slate-100 text-slate-600',
    valueColor: 'text-slate-900',
  },
  {
    key: 'open',
    label: 'Open',
    icon: FolderOpen,
    iconBg: 'bg-blue-50 text-blue-600',
    valueColor: 'text-blue-700',
  },
  {
    key: 'inProgress',
    label: 'In Progress',
    icon: Clock,
    iconBg: 'bg-amber-50 text-amber-600',
    valueColor: 'text-amber-700',
  },
  {
    key: 'resolved',
    label: 'Resolved',
    icon: CheckCircle2,
    iconBg: 'bg-green-50 text-green-600',
    valueColor: 'text-green-700',
  },
];

export default function SummaryCards({ summary }) {
  return (
    <section
      aria-label="Request summary"
      className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4"
    >
      {cards.map(({ key, label, icon: Icon, iconBg, valueColor }) => (
        <div
          key={key}
          className="flex items-center justify-between rounded-lg border border-slate-200 bg-white px-5 py-4 shadow-sm"
        >
          <div>
            <p className="text-sm font-medium text-slate-500">{label}</p>
            <p className={`mt-1 text-2xl font-semibold tabular-nums ${valueColor}`}>
              {summary[key] ?? 0}
            </p>
          </div>
          <div className={`flex h-10 w-10 items-center justify-center rounded-md ${iconBg}`}>
            <Icon className="h-5 w-5" aria-hidden="true" />
          </div>
        </div>
      ))}
    </section>
  );
}
