import { useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { ArrowUpRight, Banknote, CreditCard, ReceiptText, RefreshCw, ShieldCheck } from 'lucide-react';
import { financeApi } from '../../../services/operationsService';
import { paymentService } from '../../../services/paymentService';
import { formatCurrency } from '../../../utils/format';
import { Button, Choice, DetailField, EmptyState, Field, Input, OperationHeading, Panel, Pager, QueryState, StatusBadge, WorkflowStep, dateText, statusText, useOperation } from '../../components/operations/OperationsUI';
import { ConfirmDialog } from '../../components/ui/confirm-dialog';
import { useActorNames } from '../../components/operations/ProcessingHistory';

export function FinancePage({ refunds = false, base = '/sales' }: { refunds?: boolean; base?: string }) {
  const [search] = useSearchParams(); const [source, setSource] = useState(search.get('orderId') ?? '');
  const [status, setStatus] = useState(search.get('status') ?? ''); const [type, setType] = useState(''); const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const [references, setReferences] = useState<Record<string, string>>({}); const task = useOperation();
  const [confirmAction, setConfirmAction] = useState<{
    title: string;
    description: string;
    confirmText: string;
    variant: 'default' | 'destructive' | 'success' | 'warning' | 'info';
    run: () => Promise<unknown>;
  } | null>(null);
  const methods = useQuery({ queryKey: ['payment-methods'], queryFn: paymentService.getPaymentMethods, enabled: !refunds });
  const payments = useQuery({ queryKey: ['finance-payments-live', source, status, type, page, pageSize], enabled: !refunds,
    queryFn: () => financeApi.payments(true, { refId: source, type, status, pageNumber: page, pageSize }) });
  const refundQuery = useQuery({ queryKey: ['finance-refunds-live', source, status, page, pageSize], enabled: refunds,
    queryFn: () => financeApi.refunds({ orderId: source, status, pageNumber: page, pageSize }) });
  const actorNames = useActorNames(refundQuery.data?.items.map(refund => refund.confirmedBy) ?? []);
  const data = refunds ? refundQuery.data : payments.data;
  const filter = (set: (value: string) => void, value: string) => { set(value); setPage(1); };
  return <div className="mx-auto max-w-6xl space-y-5"><OperationHeading icon={refunds ? Banknote : CreditCard} title={refunds ? 'Hoàn tiền' : 'Giao dịch thu tiền'} description={refunds ? 'Theo dõi các khoản hoàn và xác nhận thực chi cho khách hàng.' : 'Theo dõi giao dịch và xác nhận các khoản đã thu.'} actions={<Button variant="outline" disabled={refundQuery.isFetching || payments.isFetching} onClick={() => refunds ? refundQuery.refetch() : payments.refetch()}><RefreshCw className="size-4" aria-hidden="true" />Tải lại giao dịch</Button>} />
    <div className="grid gap-4 rounded-xl border bg-card p-5 shadow-sm md:grid-cols-3"><Field label={refunds ? 'Mã đơn nguồn' : 'Mã đơn / phiếu sửa'}><Input placeholder="Nhập mã để tìm giao dịch" value={source} onChange={e => filter(setSource, e.target.value.trim())} /></Field>
      <Choice label="Trạng thái" value={status} onChange={value => filter(setStatus, value)} options={['PENDING', 'SUCCESS', 'FAILED', 'CANCELLED'].map(value => ({ value, label: value === 'PENDING' ? (refunds ? 'Chờ hoàn tiền' : 'Chờ thanh toán') : value === 'SUCCESS' ? (refunds ? 'Đã hoàn tiền' : 'Đã thanh toán') : statusText(value) }))} />
      {!refunds && <Choice label="Loại giao dịch" value={type} onChange={value => filter(setType, value)} options={['ORDER', 'REPAIR']} />}
    </div><QueryState query={refunds ? refundQuery : payments} />
    {data?.items.length === 0 && <EmptyState icon={refunds ? Banknote : CreditCard} title="Không có giao dịch phù hợp" description="Thử thay đổi trạng thái hoặc mã đơn trong bộ lọc để tìm giao dịch." />}
    {!refunds && payments.data?.items.map(payment => <Panel key={payment.id} icon={CreditCard} title={<span className="text-2xl font-bold tracking-tight">{formatCurrency(payment.amount)}</span>} action={<StatusBadge status={payment.status} context="payment" />}>
      <p className="text-sm font-medium text-muted-foreground">{statusText(payment.type)}</p><p className="break-all font-mono text-xs text-muted-foreground">{payment.id}</p><p className="flex flex-wrap items-center gap-2 text-sm"><Banknote className="size-4 text-muted-foreground" aria-hidden="true" />{methods.data?.find(method => method.id === payment.transactionMethodId)?.name}<span className="text-muted-foreground">· {dateText(payment.createdAt)}</span></p>
      {payment.transactionRef && <p>Mã giao dịch: {payment.transactionRef}</p>}{payment.completedAt && <p>Hoàn thành: {dateText(payment.completedAt)}</p>}
      {payment.failureReason && <p className="text-destructive">{payment.failureReason}</p>}
      <Button asChild variant="outline"><Link to={`${base}/${payment.type === 'ORDER' ? 'orders' : 'repairs'}/${payment.orderId ?? payment.repairRequestId}`}>Xem nguồn thanh toán<ArrowUpRight className="size-4" aria-hidden="true" /></Link></Button>
      {payment.status === 'PENDING' && methods.data?.find(method => method.id === payment.transactionMethodId)?.type === 'CASH' && <Button variant="success" disabled={task.busy} onClick={() => setConfirmAction({ title: 'Xác nhận đã thu tiền mặt', description: `Đã thực thu ${formatCurrency(payment.amount)}?`, confirmText: 'Xác nhận đã thu', variant: 'success', run: () => financeApi.confirmCash(payment.id) })}>Xác nhận đã thu tiền mặt</Button>}
    </Panel>)}
    {refunds && refundQuery.data?.items.map(refund => <Panel key={refund.id} icon={Banknote} title={<span className="text-2xl font-bold tracking-tight text-emerald-700 dark:text-emerald-400">{formatCurrency(refund.amount)}</span>} action={<StatusBadge status={refund.status} context="refund" />}>
      <WorkflowStep number={1} title="Đối chiếu phiếu và khoản hoàn" description="Kiểm tra đúng đơn hàng, lý do hoàn và số tiền trước khi thực trả cho khách.">
      <div className="flex flex-wrap items-center justify-between gap-3"><span className="rounded-lg bg-violet-500/10 px-3 py-1.5 text-xs font-medium text-violet-700 dark:text-violet-300">{statusText(refund.type)}</span>{refund.returnTicketId && <Button asChild variant="outline" size="sm"><Link to={`${base}/returns/${refund.returnTicketId}`}>Xem phiếu trả hàng<ArrowUpRight className="size-4" aria-hidden="true" /></Link></Button>}</div>
      <dl className="grid gap-4 rounded-xl bg-muted/25 p-4 sm:grid-cols-2 lg:grid-cols-4"><DetailField label="Mã phiếu hoàn tiền" mono>{refund.id}</DetailField><DetailField label="Đơn hàng nguồn" mono>{refund.orderId}</DetailField><DetailField label="Ngày tạo">{dateText(refund.createdAt)}</DetailField><DetailField label="Người xác nhận">{refund.confirmedBy ? <><span className="block font-medium">{actorNames[refund.confirmedBy.toLowerCase()] ?? 'Chưa có tên hiển thị'}</span><span className="block break-all font-mono text-xs text-muted-foreground">ID: {refund.confirmedBy}</span></> : 'Chưa xác nhận'}</DetailField></dl>
      {refund.orderId && <Button asChild variant="outline" size="sm"><Link to={`${base}/orders/${refund.orderId}`}>Đối chiếu đơn hàng<ArrowUpRight className="size-4" aria-hidden="true" /></Link></Button>}
      </WorkflowStep>
      <WorkflowStep number={2} title="Thực trả tiền và xác nhận" description="Nhân viên trả tiền cho khách bên ngoài hệ thống. Sau khi thực chi xong, nhập mã chứng từ và xác nhận bên dưới.">
      {refund.status === 'PENDING' && <form className="space-y-4 rounded-xl border border-amber-500/25 bg-amber-500/5 p-4" onSubmit={event => { event.preventDefault(); setConfirmAction({ title: 'Xác nhận đã hoàn tiền', description: `Xác nhận đã trả ${formatCurrency(refund.amount)} cho khách?`, confirmText: 'Xác nhận hoàn tiền', variant: 'success', run: () => financeApi.confirmRefund(refund.id, references[refund.id].trim()) }); }}>
        <p className="flex items-center gap-2 text-sm font-semibold"><ShieldCheck className="size-4 text-amber-700 dark:text-amber-400" aria-hidden="true" />Xác nhận khoản đã thực chi</p>
        <Field label="Mã chứng từ thực chi"><Input required value={references[refund.id] ?? ''} onChange={e => setReferences(current => ({ ...current, [refund.id]: e.target.value }))} /></Field>
        <p className="text-sm text-muted-foreground">Chỉ xác nhận sau khi đã trả tiền. Thao tác ghi nhận hoàn thành, không chuyển tiền qua ngân hàng.</p>
        <Button variant="success" disabled={task.busy || !references[refund.id]?.trim()}>Xác nhận đã hoàn tiền</Button>
      </form>}
      {refund.status !== 'PENDING' && <p className="text-sm text-muted-foreground">{refund.status === 'SUCCESS' ? 'Khoản hoàn đã được xác nhận thực chi. Không cần xác nhận lại.' : 'Phiếu không ở trạng thái chờ hoàn tiền, không thể xác nhận thực chi.'}</p>}
      </WorkflowStep>
      <WorkflowStep number={3} title="Kiểm tra kết quả và chứng từ" description="Lưu mã chứng từ và thời điểm hoàn tất để đối soát. Với hoàn do trả hàng, quay lại phiếu trả hàng để hoàn tất các bước còn lại.">
      <p className="flex items-start gap-2 rounded-lg bg-muted/50 p-3 text-sm"><ReceiptText className="mt-0.5 size-4 shrink-0 text-muted-foreground" aria-hidden="true" /><span className="min-w-0 break-words">Chứng từ: {refund.refundTransactionRef || 'Chưa xác nhận thực chi'} · {dateText(refund.completedAt)}</span></p>
      {refund.returnTicketId && refund.status === 'SUCCESS' && <Button asChild variant="info"><Link to={`${base}/returns/${refund.returnTicketId}`}>Quay lại hoàn tất phiếu trả hàng<ArrowUpRight className="size-4" aria-hidden="true" /></Link></Button>}
      </WorkflowStep>
    </Panel>)}
    {data && <Pager page={page} size={pageSize} total={data.totalCount} change={setPage}
      changeSize={size => { setPageSize(size); setPage(1); }} busy={payments.isFetching || refundQuery.isFetching} />}
    <ConfirmDialog
      open={confirmAction !== null}
      onOpenChange={(open) => { if (!open) setConfirmAction(null); }}
      title={confirmAction?.title ?? ''}
      description={confirmAction?.description ?? ''}
      confirmText={confirmAction?.confirmText}
      variant={confirmAction?.variant}
      busy={task.busy}
      onConfirm={() => confirmAction ? task.runAsync(confirmAction.run) : Promise.resolve()}
    />
  </div>;
}
