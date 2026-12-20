import { useQuery } from '@tanstack/react-query';
import { CalendarDays } from 'lucide-react';
import { orderApi } from '../../../services/operationsService';
import { dateText } from './OperationsUI';

export function UnitPurchaseInfo({ orderId, management = false, orderedAt }: { orderId?: string; management?: boolean; orderedAt?: string }) {
  const order = useQuery({
    queryKey: ['order-live', management, orderId],
    queryFn: () => orderApi.detail(management, orderId!),
    enabled: !!orderId && !orderedAt,
    staleTime: 300000,
    retry: false,
  });
  const purchasedAt = orderedAt || order.data?.createdAt;
  return <div className="flex items-start gap-2 rounded-lg border border-blue-500/15 bg-blue-500/5 px-3 py-2.5 text-sm">
    <CalendarDays className="mt-0.5 size-4 shrink-0 text-blue-700 dark:text-blue-300" aria-hidden="true" />
    <div className="min-w-0"><p className="text-xs text-muted-foreground">Ngày mua / đặt đơn</p>
      <p className="mt-1 font-semibold">{purchasedAt ? dateText(purchasedAt) : orderId && order.isFetching ? 'Đang tải…' : 'Chưa có thông tin ngày mua'}</p>
      {order.error && !orderedAt && <button type="button" onClick={() => order.refetch()} className="mt-1 text-xs text-destructive underline">Không tải được ngày mua. Thử lại</button>}
    </div>
  </div>;
}
