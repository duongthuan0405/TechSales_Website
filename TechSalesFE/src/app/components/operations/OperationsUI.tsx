import { ReactNode, useId } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import { Button } from '../ui/button';
import { Input } from '../ui/input';
import { Label } from '../ui/label';
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '../ui/select';
import { DatePicker } from '../ui/date-picker';
import { Badge } from '../ui/badge';
import { BadgeCheck, Ban, CheckCheck, CircleCheck, CircleDashed, CircleHelp, CircleX, ClipboardCheck, Clock3, Eye, EyeOff, LoaderCircle, PackageCheck, SearchCheck, Trash2, Truck, Wrench } from 'lucide-react';
import type { LucideIcon } from 'lucide-react';
import { cn } from '../ui/utils';
import { ListPagination } from '../ui/list-pagination';

export const statusLabels: Record<string, string> = {
  PENDING: 'Chờ xử lý', APPROVED: 'Đã duyệt', SHIPPING: 'Đang giao', DELIVERED: 'Đã giao', CANCELLED: 'Đã hủy',
  SUCCESS: 'Thành công', FAILED: 'Thất bại', NOT_CREATED: 'Chưa tạo thanh toán', CHECKING: 'Đang kiểm tra', PROCESSING: 'Đang xử lý',
  IN_PROGRESS: 'Đang sửa', READY_FOR_PICKUP: 'Chờ nhận máy', COMPLETED: 'Hoàn tất', ACCEPTED: 'Chấp nhận', REJECTED: 'Từ chối',
  WARRANTY: 'Bảo hành', REPAIR: 'Sửa có phí', ORDER: 'Đơn hàng', ORDER_RETURN: 'Hoàn do trả hàng', ORDER_CANCELATION: 'Hoàn do hủy đơn',
  VISIBLE: 'Hiển thị', HIDDEN: 'Đã ẩn', DELETED: 'Đã xóa', IN_STOCK: 'Nhập lại kho', DAMAGED: 'Hàng lỗi',
};
export const statusText = (value?: string) => value ? statusLabels[value] ?? value : '—';
type StatusContext = 'order' | 'payment' | 'refund' | 'return' | 'repair';
const statusStyles: Record<string, { icon: LucideIcon; color: string }> = {
  NOT_CREATED: { icon: CircleDashed, color: 'border-slate-500/25 bg-slate-500/10 text-slate-600 dark:text-slate-300' },
  PENDING: { icon: Clock3, color: 'border-amber-500/25 bg-amber-500/10 text-amber-700 dark:text-amber-300' },
  APPROVED: { icon: ClipboardCheck, color: 'border-blue-500/25 bg-blue-500/10 text-blue-700 dark:text-blue-300' },
  SHIPPING: { icon: Truck, color: 'border-violet-500/25 bg-violet-500/10 text-violet-700 dark:text-violet-300' },
  DELIVERED: { icon: PackageCheck, color: 'border-emerald-500/25 bg-emerald-500/10 text-emerald-700 dark:text-emerald-300' },
  SUCCESS: { icon: CircleCheck, color: 'border-emerald-500/25 bg-emerald-500/10 text-emerald-700 dark:text-emerald-300' },
  FAILED: { icon: CircleX, color: 'border-rose-500/25 bg-rose-500/10 text-rose-700 dark:text-rose-300' },
  CANCELLED: { icon: Ban, color: 'border-slate-500/25 bg-slate-500/10 text-slate-600 dark:text-slate-300' },
  CHECKING: { icon: SearchCheck, color: 'border-amber-500/25 bg-amber-500/10 text-amber-700 dark:text-amber-300' },
  PROCESSING: { icon: LoaderCircle, color: 'border-blue-500/25 bg-blue-500/10 text-blue-700 dark:text-blue-300' },
  IN_PROGRESS: { icon: Wrench, color: 'border-blue-500/25 bg-blue-500/10 text-blue-700 dark:text-blue-300' },
  READY_FOR_PICKUP: { icon: BadgeCheck, color: 'border-violet-500/25 bg-violet-500/10 text-violet-700 dark:text-violet-300' },
  COMPLETED: { icon: CheckCheck, color: 'border-emerald-500/25 bg-emerald-500/10 text-emerald-700 dark:text-emerald-300' },
  ACCEPTED: { icon: CircleCheck, color: 'border-emerald-500/25 bg-emerald-500/10 text-emerald-700 dark:text-emerald-300' },
  REJECTED: { icon: CircleX, color: 'border-rose-500/25 bg-rose-500/10 text-rose-700 dark:text-rose-300' },
  VISIBLE: { icon: Eye, color: 'border-emerald-500/35 bg-emerald-500/10 text-emerald-700 dark:text-emerald-300' },
  HIDDEN: { icon: EyeOff, color: 'border-amber-500 bg-amber-100 text-amber-900 dark:border-amber-500/70 dark:bg-amber-900/40 dark:text-amber-200' },
  DELETED: { icon: Trash2, color: 'border-slate-500/30 bg-slate-500/10 text-slate-600 dark:text-slate-300' },
};
const contextualLabels: Partial<Record<StatusContext, Record<string, string>>> = {
  order: { PENDING: 'Chờ duyệt' },
  payment: { PENDING: 'Chờ thanh toán', SUCCESS: 'Đã thanh toán', FAILED: 'Thanh toán thất bại', CANCELLED: 'Đã hủy thanh toán' },
  refund: { PENDING: 'Chờ hoàn tiền', SUCCESS: 'Đã hoàn tiền', FAILED: 'Hoàn tiền thất bại', CANCELLED: 'Đã hủy hoàn tiền' },
};
export function StatusBadge({ status, context, className }: { status?: string; context?: StatusContext; className?: string }) {
  const style = status ? statusStyles[status] : undefined;
  const Icon = style?.icon ?? (status ? CircleHelp : CircleDashed);
  const label = (context && status && contextualLabels[context]?.[status]) || statusText(status);
  return <Badge variant="outline" className={cn('inline-flex shrink-0 items-center gap-1.5 whitespace-nowrap rounded-full px-2.5 py-1 text-xs font-semibold',
    style?.color ?? 'border-border bg-muted text-muted-foreground', className)}>
    <Icon className="size-3.5 shrink-0" aria-hidden="true" />{label}
  </Badge>;
}
export function OperationHeading({ title, description, icon: Icon, actions }: { title: string; description: string; icon: LucideIcon; actions?: ReactNode }) {
  return <header className="flex flex-wrap items-center justify-between gap-4">
    <div className="flex min-w-0 items-center gap-3"><span className="flex size-12 shrink-0 items-center justify-center rounded-2xl border border-primary/15 bg-primary/10 text-primary"><Icon className="size-6" aria-hidden="true" /></span>
      <div><h1 className="text-2xl font-bold tracking-tight">{title}</h1><p className="mt-1 text-sm text-muted-foreground">{description}</p></div>
    </div>{actions}
  </header>;
}
export const dateText = (value?: string) => value ? new Date(value).toLocaleString('vi-VN') : '—';
export function Panel({ title, children, icon: Icon, action }: { title: ReactNode; children: ReactNode; icon?: LucideIcon; action?: ReactNode }) {
  return <section className="min-w-0 space-y-4 rounded-xl border bg-card p-5 shadow-sm"><div className="flex flex-wrap items-center justify-between gap-3">
    <h2 className="flex min-w-0 items-center gap-2 text-lg font-semibold break-all">{Icon && <Icon className="size-5 shrink-0 text-primary" aria-hidden="true" />}{title}</h2>{action}</div>{children}</section>;
}
export function DetailField({ label, children, mono = false }: { label: string; children: ReactNode; mono?: boolean }) {
  return <div className="min-w-0 space-y-1.5"><dt className="text-xs text-muted-foreground">{label}</dt><dd className={cn('break-words text-sm leading-relaxed', mono && 'break-all font-mono text-xs')}>{children || '—'}</dd></div>;
}
export function EmptyState({ icon: Icon, title, description }: { icon: LucideIcon; title: string; description: string }) {
  return <div className="flex flex-col items-center gap-3 rounded-2xl border bg-card px-5 py-14 text-center"><span className="flex size-16 items-center justify-center rounded-2xl bg-muted"><Icon className="size-8 text-muted-foreground/60" aria-hidden="true" /></span><h2 className="font-semibold">{title}</h2><p className="max-w-md text-sm leading-relaxed text-muted-foreground">{description}</p></div>;
}
export function WorkflowStep({ number, title, description, children }: { number: number; title: string; description: string; children: ReactNode }) {
  return <section className="space-y-4"><header className="flex items-start gap-3"><span className="flex size-8 shrink-0 items-center justify-center rounded-full border border-primary/20 bg-primary/10 text-sm font-bold text-primary">{number}</span><div><h2 className="font-semibold">{title}</h2><p className="mt-1 text-sm leading-relaxed text-muted-foreground">{description}</p></div></header><div className="space-y-4">{children}</div></section>;
}
export function Field({ label, children }: { label: string; children: ReactNode }) {
  return <label className="flex min-w-0 flex-col gap-2 text-sm"><span className="font-medium">{label}</span>{children}</label>;
}
export function Choice({ label, value, onChange, options, all = 'Tất cả', required = false, disabled = false }: {
  label: string; value: string; onChange: (value: string) => void; options: (string | { value: string; label: string })[]; all?: string; required?: boolean; disabled?: boolean;
}) {
  const id = useId();
  const emptyOption = '__operations_all__';
  const items = options.map(option => typeof option === 'string' ? { value: option, label: statusText(option) } : option);
  const selectedLabel = items.find(item => item.value === value)?.label;
  return <div className="flex min-w-0 flex-col gap-2 text-sm">
    <Label htmlFor={id}>{label}</Label>
    <Select required={required} disabled={disabled} value={value} onValueChange={next => onChange(next === emptyOption ? '' : next)}>
      <SelectTrigger id={id} aria-label={label} className="h-11 rounded-lg"><SelectValue placeholder={all}>{selectedLabel}</SelectValue></SelectTrigger>
      <SelectContent>{!required && <SelectItem value={emptyOption}>{all}</SelectItem>}
        {items.map(item => <SelectItem key={item.value} value={item.value}>{item.label}</SelectItem>)}
      </SelectContent>
    </Select>
  </div>;
}
export function DateField({ label, value, onChange, disabled = false }: {
  label: string; value: string; onChange: (value: string) => void; disabled?: boolean;
}) {
  const id = useId();
  return <div className="flex min-w-0 flex-col gap-2 text-sm"><Label htmlFor={id}>{label}</Label>
    <DatePicker id={id} value={value} onChange={onChange} disabled={disabled} clearable />
  </div>;
}
export function QueryState({ query }: { query: { isPending?: boolean; isLoading?: boolean; error: Error | null; refetch: () => unknown } }) {
  if (query.error) return <div role="alert" className="rounded border border-destructive p-4"><p>{query.error.message}</p><Button className="mt-2" variant="outline" onClick={() => query.refetch()}>Thử lại</Button></div>;
  return query.isPending || query.isLoading ? <p role="status">Đang tải…</p> : null;
}
export function Pager({ page, total, size, change, changeSize, busy }: {
  page: number; total: number; size: number; change: (value: number) => void;
  changeSize: (value: number) => void; busy?: boolean;
}) {
  return <ListPagination pageNumber={page} pageSize={size} totalCount={total}
    onPageChange={change} onPageSizeChange={changeSize} disabled={busy} />;
}
export function useOperation() {
  const cache = useQueryClient();
  const mutation = useMutation({ mutationFn: (work: () => Promise<unknown>) => work(),
    onSuccess: () => { cache.invalidateQueries(); toast.success('Đã cập nhật thành công.'); },
    onError: (error: Error) => toast.error(error.message),
  });
  return { busy: mutation.isPending, run: mutation.mutate, runAsync: mutation.mutateAsync };
}
export { Button, Input, Label };
