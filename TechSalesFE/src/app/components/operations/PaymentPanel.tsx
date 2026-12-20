import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { ArrowLeftRight, Banknote, CreditCard, ExternalLink, Plus, RefreshCw } from 'lucide-react';
import { financeApi, PaymentReference } from '../../../services/operationsService';
import { paymentService } from '../../../services/paymentService';
import { formatCurrency } from '../../../utils/format';
import { Button, Choice, Panel, Pager, QueryState, StatusBadge, dateText, useOperation } from './OperationsUI';
import { ConfirmDialog } from '../ui/confirm-dialog';

export function PaymentPanel({ type, refId, management = false, canCreate = true }: { type: PaymentReference; refId: string; management?: boolean; canCreate?: boolean }) {
  const [method, setMethod] = useState('');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const task = useOperation();
  const [confirmAction, setConfirmAction] = useState<{
    title: string;
    description: string;
    confirmText: string;
    variant: 'success' | 'warning' | 'info';
    run: () => Promise<unknown>;
  } | null>(null);
  const methods = useQuery({ queryKey: ['payment-methods'], queryFn: paymentService.getPaymentMethods });
  const payments = useQuery({ queryKey: ['payments', management, type, refId, page, pageSize],
    queryFn: () => financeApi.payments(management, { type, refId, pageNumber: page, pageSize }), refetchInterval: 15000 });
  const selected = methods.data?.find(item => item.id === method);
  const pending = payments.data?.items.some(item => item.status === 'PENDING');
  const sameMethod = payments.data?.items.some(item => item.status === 'PENDING' && item.transactionMethodId === method);
  const onlinePending = payments.data?.items.some(item => item.status === 'PENDING' && methods.data?.find(method => method.id === item.transactionMethodId)?.type === 'ONLINE');
  const canChangePayment = canCreate && !payments.isPending && !payments.error && payments.data?.overallStatus !== 'SUCCESS';
  const showCreate = canChangePayment && (management || type === 'ORDER') && !pending;
  const showReplace = canChangePayment && !!pending;
  const showCheckout = canChangePayment && !!onlinePending;
  const openCheckout = () => task.run(async () => {
    const result = await financeApi.checkout(management, type, refId);
    const url = new URL(result.paymentUrl);
    if (!['https:', 'http:'].includes(url.protocol)) throw new Error('Đường dẫn thanh toán không hợp lệ.');
    window.location.assign(url.href);
  });
  return <Panel title="Thanh toán" icon={CreditCard} action={<Button variant="outline" disabled={payments.isFetching} onClick={() => payments.refetch()}><RefreshCw className="size-4" aria-hidden="true" />Tải lại trạng thái</Button>}>
    <QueryState query={methods} /><QueryState query={payments} />
    <section aria-label="Thực hiện thanh toán" className="flex flex-wrap items-center justify-between gap-4 rounded-xl border border-blue-500/20 bg-blue-500/5 p-5">
      <div className="min-w-0 space-y-3"><h3 className="font-semibold">{type === 'ORDER' ? 'Thanh toán đơn hàng' : 'Thanh toán phiếu sửa chữa'}</h3>
        <div className="flex flex-wrap items-center gap-2" role="status" aria-live="polite"><span className="text-sm text-muted-foreground">Trạng thái thanh toán tổng:</span>{!payments.error && payments.data?.overallStatus ? <StatusBadge status={payments.data.overallStatus} context="payment" /> : <span className="text-sm text-muted-foreground">{payments.isPending ? 'Đang tải…' : 'Chưa xác định'}</span>}</div>
        {showCheckout && <p className="max-w-xl text-sm leading-relaxed text-muted-foreground">Tiếp tục thanh toán bằng phương thức online hiện tại. Bạn không cần chọn lại phương thức ở phần bên dưới.</p>}</div>
      {showCheckout && <Button variant="info" disabled={task.busy} onClick={openCheckout}><ExternalLink className="size-4" aria-hidden="true" />Mở trang thanh toán online</Button>}
    </section>
    {(showCreate || showReplace) && <section aria-label="Cập nhật phương thức thanh toán" className="space-y-3 rounded-xl border p-4">
    <h3 className="text-sm font-semibold">Cập nhật phương thức thanh toán</h3>
    <div className="flex flex-wrap items-end gap-3">
      <Choice label="Phương thức thanh toán" value={method} onChange={setMethod} all="Chọn phương thức" options={methods.data?.map(item => ({ value: item.id, label: item.name })) ?? []} />
      {showCreate && <Button variant="info" disabled={!method || task.busy} onClick={() => setConfirmAction({ title: 'Xác nhận tạo phiên thanh toán', description: `Tạo phiên thanh toán ${type === 'ORDER' ? 'đơn hàng' : 'sửa chữa'} bằng ${selected?.name ?? 'phương thức đã chọn'}?`, confirmText: 'Tạo phiên', variant: 'info', run: () => financeApi.create(management, type, refId, method) })}><Plus className="size-4" aria-hidden="true" />Tạo phiên thanh toán</Button>}
      {showReplace && <Button variant="warning" disabled={!method || task.busy || sameMethod} onClick={() => setConfirmAction({ title: 'Xác nhận đổi phương thức thanh toán', description: `Chuyển sang ${selected?.name ?? 'phương thức đã chọn'}? Hệ thống sẽ kiểm tra giao dịch hiện tại trước khi thay thế.`, confirmText: 'Đổi phương thức', variant: 'warning', run: () => financeApi.replace(management, type, refId, method) })}><ArrowLeftRight className="size-4" aria-hidden="true" />Đổi phương thức</Button>}
    </div>
    {selected && <p className="text-sm">Đang chọn: {selected.name}. Khi đổi phương thức online, hệ thống sẽ kiểm tra giao dịch cũ trước.</p>}
    {sameMethod && <p className="text-sm text-muted-foreground">Đây là phương thức hiện tại. Chọn phương thức khác để đổi; dùng nút mở thanh toán để tiếp tục phiên online.</p>}
    </section>}
    <h3 className="text-sm font-semibold">Lịch sử thanh toán</h3>
    <p className="text-sm text-muted-foreground">Chỉ xác nhận tiền mặt sau khi đã thực thu. Thanh toán online được cập nhật từ cổng thanh toán; bấm tải lại khi khách đã chuyển khoản.</p>
    <div className="space-y-3">{payments.data?.items.map(payment => <div key={payment.id} className="flex flex-wrap items-center justify-between gap-4 rounded-xl border bg-muted/20 p-4">
      <div className="min-w-0 flex-1 space-y-2"><div className="flex flex-wrap items-center gap-3"><p className="text-lg font-bold">{formatCurrency(payment.amount)}</p><StatusBadge status={payment.status} context="payment" /></div><p className="break-all font-mono text-xs text-muted-foreground">{payment.id}</p><p className="flex items-center gap-2 text-sm"><Banknote className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />{methods.data?.find(item => item.id === payment.transactionMethodId)?.name ?? payment.transactionMethodId}</p>
        <p className="text-xs text-muted-foreground">{dateText(payment.createdAt)}{payment.failureReason ? ` · ${payment.failureReason}` : ''}</p>
        {payment.transactionRef && <p className="text-xs">Mã giao dịch: {payment.transactionRef}</p>}{payment.completedAt && <p className="text-xs">Hoàn thành: {dateText(payment.completedAt)}</p>}</div>
      {management && payment.status === 'PENDING' && methods.data?.find(item => item.id === payment.transactionMethodId)?.type === 'CASH' &&
        <Button variant="success" disabled={task.busy} onClick={() => setConfirmAction({ title: 'Xác nhận đã thu tiền mặt', description: `Bạn đã thực thu ${formatCurrency(payment.amount)} cho giao dịch này?`, confirmText: 'Xác nhận đã thu', variant: 'success', run: () => financeApi.confirmCash(payment.id) })}>Đã thu tiền mặt</Button>}
    </div>)}</div>
    {payments.data && <Pager page={page} size={pageSize} total={payments.data.totalCount} change={setPage}
      changeSize={size => { setPageSize(size); setPage(1); }} busy={payments.isFetching} />}
    <ConfirmDialog open={confirmAction !== null} onOpenChange={open => { if (!open) setConfirmAction(null); }}
      title={confirmAction?.title ?? ''} description={confirmAction?.description ?? ''}
      confirmText={confirmAction?.confirmText} variant={confirmAction?.variant} busy={task.busy}
      onConfirm={() => confirmAction ? task.runAsync(confirmAction.run) : Promise.resolve()} />
  </Panel>;
}
