import { useQuery } from '@tanstack/react-query';
import { Clock3, UserRound } from 'lucide-react';
import api from '../../../api/apiClient';
import { dateText } from './OperationsUI';

export interface ProcessingStep {
  label: string;
  actorId?: string | null;
  at?: string | null;
}

export function useActorNames(actorIds: Array<string | null | undefined>) {
  const ids = [...new Set(actorIds.filter((id): id is string => !!id))].sort();
  const query = useQuery({
    queryKey: ['actor-profiles', ids],
    enabled: ids.length > 0,
    queryFn: () => api.get<{ id: string; fullName: string }[]>(
      `/api/actor-profiles?${ids.map(id => `ids=${encodeURIComponent(id)}`).join('&')}`),
    staleTime: 300000,
    retry: false,
  });
  return Object.fromEntries((query.data ?? []).map(actor => [actor.id.toLowerCase(), actor.fullName]));
}

export function ProcessingHistory({ steps, names, title = 'Người xử lý theo từng giai đoạn' }: {
  steps: ProcessingStep[];
  names: Record<string, string>;
  title?: string;
}) {
  const occurred = steps.filter(step => step.at || step.actorId);
  if (!occurred.length) return null;
  return <section className="rounded-xl border bg-card p-4" aria-label={title}>
    <h3 className="mb-3 flex items-center gap-2 text-sm font-semibold"><Clock3 className="size-4 text-primary" aria-hidden="true" />{title}</h3>
    <ol className="space-y-3 border-l-2 border-primary/20 pl-4">
      {occurred.map((step, index) => <li key={`${step.label}-${index}`} className="relative space-y-1 text-sm">
        <span className="absolute -left-[1.34rem] top-1.5 size-2 rounded-full bg-primary" />
        <div className="flex flex-wrap items-baseline justify-between gap-2"><span className="font-medium">{step.label}</span><span className="text-xs text-muted-foreground">{dateText(step.at ?? undefined)}</span></div>
        <p className="flex items-center gap-1.5 text-muted-foreground"><UserRound className="size-3.5" aria-hidden="true" />
          <span>{step.actorId ? names[step.actorId.toLowerCase()] || 'Chưa có tên hiển thị' : 'Chưa lưu người xử lý'}</span>
        </p>
        {step.actorId && <p className="break-all font-mono text-xs text-muted-foreground">ID: {step.actorId}</p>}
      </li>)}
    </ol>
  </section>;
}
