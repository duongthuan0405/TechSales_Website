import { useQuery } from '@tanstack/react-query';
import { Wallet } from 'lucide-react';
import { financeApi } from '../../../services/operationsService';
import { formatCurrency } from '../../../utils/format';
import { ProcessingHistory, useActorNames } from './ProcessingHistory';
import { QueryState, StatusBadge, dateText } from './OperationsUI';

export function RefundHistory({ orderId, management, returnTicketId }: {
  orderId?: string;
  management: boolean;
  returnTicketId?: string;
}) {
  const query = useQuery({
    queryKey: ['order-refund-history', orderId, management],
    enabled: !!orderId,
    queryFn: async () => management
      ? (await financeApi.refunds({ orderId, pageNumber: 1, pageSize: 100 })).items
      : financeApi.myRefunds(orderId!),
  });
  const refunds = (query.data ?? []).filter(refund =>
    returnTicketId ? refund.returnTicketId === returnTicketId : true);
  const names = useActorNames(refunds.map(refund => refund.confirmedBy));
  if (!orderId) return null;
  return <section className="space-y-3" aria-label="Tiến độ hoàn tiền">
    <QueryState query={query} />
    {refunds.map(refund => <div key={refund.id} className="space-y-3 rounded-xl border border-emerald-500/20 bg-emerald-500/5 p-4">
      <div className="flex flex-wrap items-center justify-between gap-2"><h3 className="flex items-center gap-2 font-semibold"><Wallet className="size-4" aria-hidden="true" />Hoàn tiền {formatCurrency(refund.amount)}</h3><StatusBadge status={refund.status} context="refund" /></div>
      <p className="break-all font-mono text-xs text-muted-foreground">Mã phiếu: {refund.id}</p>
      <p className="text-xs text-muted-foreground">Lập phiếu: {dateText(refund.createdAt)} · {refund.type === 'ORDER_RETURN' ? 'Do trả hàng' : 'Do hủy đơn'}</p>
      <ProcessingHistory title="Giai đoạn hoàn tiền" names={names} steps={[
        { label: 'Nhân viên xác nhận đã hoàn tiền', actorId: refund.confirmedBy, at: refund.completedAt },
      ]} />
    </div>)}
  </section>;
}
