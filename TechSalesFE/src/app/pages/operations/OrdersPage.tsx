import { useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { ArrowLeft, ArrowRight, CalendarDays, MapPin, Package, RefreshCw, Search, ShoppingBag, Store, Truck } from 'lucide-react';
import { orderApi, reviewApi, OrderRecord } from '../../../services/operationsService';
import { productService } from '../../../services/productService';
import { formatCurrency } from '../../../utils/format';
import { Button, Choice, DateField, Field, Input, OperationHeading, Panel, Pager, QueryState, StatusBadge, WorkflowStep, dateText, useOperation } from '../../components/operations/OperationsUI';
import { OrderProductRow, OrderProgress, orderMessages, orderTabs } from '../../components/operations/OrderVisuals';
import { cn } from '../../components/ui/utils';
import { OwnerCard } from '../../components/operations/OwnerCard';
import { PaymentPanel } from '../../components/operations/PaymentPanel';
import { ReviewEditor } from '../../components/operations/ReviewEditor';
import { ConfirmDialog } from '../../components/ui/confirm-dialog';
import { ProcessingHistory, useActorNames } from '../../components/operations/ProcessingHistory';
import { RefundHistory } from '../../components/operations/RefundHistory';

export function ProductName({ id }: { id: string }) {
  const query = useQuery({ queryKey: ['product', id], queryFn: () => productService.getProductById(id), staleTime: 300000 });
  return <span>{query.data?.name ?? id}</span>;
}
export function OrdersPage({ management = false, base = '/customer' }: { management?: boolean; base?: string }) {
  const [params, setParams] = useSearchParams();
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const [filters, setFilters] = useState({ orderId: '', customerId: '', from: '', to: '' });
  const status = params.get('status') ?? '';
  const change = (key: string, value: string) => { setFilters(current => ({ ...current, [key]: value })); setPage(1); };
  const list = useQuery({ queryKey: ['orders-live', management, filters, status, page, pageSize], queryFn: () => orderApi.list(management,
    { ...(management ? filters : {}), status, from: management && filters.from ? new Date(filters.from).toISOString() : undefined,
      to: management && filters.to ? new Date(`${filters.to}T23:59:59`).toISOString() : undefined, pageNumber: page, pageSize }) });
  return <div className="mx-auto max-w-6xl space-y-5"><OperationHeading icon={ShoppingBag} title={management ? 'Quản lý đơn hàng' : 'Đơn hàng của tôi'} description="Mọi đơn hàng, theo dõi ngay tại đây." actions={<Button variant="outline" disabled={list.isFetching} onClick={() => list.refetch()}><RefreshCw className={cn('size-4', list.isFetching && 'animate-spin')} aria-hidden="true" />Tải lại đơn hàng</Button>} />
    <div className={cn("grid gap-4 rounded-xl border bg-card p-5 shadow-sm", management ? "sm:grid-cols-2 xl:grid-cols-5" : "sm:grid-cols-[minmax(0,20rem)]")}><Choice label="Trạng thái đơn hàng" value={status} all="Tất cả đơn hàng" options={orderTabs.filter(tab => tab.value).map(tab => ({ value: tab.value, label: tab.label }))} onChange={value => { setPage(1); setParams(current => { const next = new URLSearchParams(current); if (value) next.set('status', value); else next.delete('status'); return next; }); }} />
    {management && <><Field label="Mã đơn"><div className="relative"><Search className="pointer-events-none absolute left-3 top-3 size-4 text-muted-foreground" aria-hidden="true" /><Input className="pl-9" placeholder="Nhập mã đơn hàng" value={filters.orderId} onChange={e => change('orderId', e.target.value.trim())} /></div></Field><Field label="Mã khách hàng"><Input placeholder="Nhập mã khách hàng" value={filters.customerId} onChange={e => change('customerId', e.target.value.trim())} /></Field>
      <DateField label="Từ ngày" value={filters.from} onChange={value => change('from', value)} /><DateField label="Đến ngày" value={filters.to} onChange={value => change('to', value)} /></>}
    </div>
    <QueryState query={list} />
    {list.data?.items.length === 0 && <div className="flex flex-col items-center gap-3 rounded-2xl border bg-card px-5 py-16 text-center"><span className="rounded-full bg-muted p-5"><ShoppingBag className="size-10 text-muted-foreground/50" aria-hidden="true" /></span><h2 className="text-lg font-semibold">Chưa có đơn hàng ở đây</h2><p className="text-sm text-muted-foreground">Đơn hàng phù hợp sẽ xuất hiện trong mục này.</p>{!management && <Button asChild variant="outline"><Link to="/customer/products">Khám phá sản phẩm<ArrowRight className="size-4" aria-hidden="true" /></Link></Button>}</div>}
    <div className="space-y-5">{list.data?.items.map(order => <article key={order.id} className="overflow-hidden rounded-2xl border bg-card shadow-sm transition-shadow hover:shadow-md">
      <div className="flex flex-wrap items-center justify-between gap-3 border-b px-5 py-4"><div className="flex min-w-0 flex-wrap items-center gap-x-3 gap-y-1"><span className="flex items-center gap-2 font-semibold"><Store className="size-4 text-primary" aria-hidden="true" />TechSales</span><span className="text-border">|</span><span title={order.id} className="font-mono text-xs text-muted-foreground">#{order.id.slice(0, 8).toUpperCase()}</span></div><StatusBadge status={order.status} context="order" /></div>
      <div className="divide-y px-5 py-5">{order.items?.length ? order.items.map(item => <OrderProductRow key={item.productId} item={item} />) : <p className="text-sm text-muted-foreground">Xem chi tiết để kiểm tra các sản phẩm trong đơn.</p>}</div>
      <footer className="space-y-4 border-t bg-muted/20 px-5 py-4"><div className="flex flex-wrap items-center justify-between gap-3"><p className="flex items-center gap-2 text-xs text-muted-foreground"><CalendarDays className="size-4" aria-hidden="true" />{dateText(order.createdAt)}</p><p className="flex items-baseline gap-2 text-sm">Thành tiền:<span className="text-2xl font-bold tracking-tight text-primary">{formatCurrency(order.totalAmount)}</span></p></div>
        <div className="flex flex-wrap items-center justify-between gap-4"><p className="flex max-w-xl items-start gap-2 text-xs leading-relaxed text-muted-foreground"><Truck className="mt-0.5 size-4 shrink-0" aria-hidden="true" />{orderMessages[order.status]}</p><Button asChild className="ml-auto min-w-36"><Link to={`${base}/orders/${order.id}`}>Xem chi tiết<ArrowRight className="size-4" aria-hidden="true" /></Link></Button></div></footer>
    </article>)}</div>
    {list.data && <Pager page={page} size={pageSize} total={list.data.totalCount} change={setPage}
      changeSize={size => { setPageSize(size); setPage(1); }} busy={list.isFetching} />}
  </div>;
}
export function OrderDetailPage({ management = false }: { management?: boolean }) {
  const { id = '' } = useParams();
  const query = useQuery({ queryKey: ['order-live', management, id], queryFn: () => orderApi.detail(management, id) });
  return <div className="mx-auto max-w-6xl space-y-5"><Link to=".." relative="path" className="inline-flex items-center gap-2 text-sm text-muted-foreground hover:text-primary"><ArrowLeft className="size-4" aria-hidden="true" />Danh sách đơn hàng</Link><OperationHeading icon={Package} title="Chi tiết đơn hàng" description="Thông tin sản phẩm, giao hàng và thanh toán." actions={<Button variant="outline" disabled={query.isFetching} onClick={() => query.refetch()}><RefreshCw className="size-4" aria-hidden="true" />Tải lại trạng thái đơn</Button>} /><QueryState query={query} />
    {query.data && <OrderDetail key={id} order={query.data} management={management} />}</div>;
}
function OrderDetail({ order, management }: { order: OrderRecord; management: boolean }) {
  const task = useOperation();
  const actorNames = useActorNames([order.approvedBy, order.shippedBy, order.deliveredBy, order.cancelledBy]);
  const [serials, setSerials] = useState<Record<string, string[]>>({});
  const [shippingNote, setShippingNote] = useState('');
  const [confirmAction, setConfirmAction] = useState<{
    title: string;
    description: string;
    confirmText: string;
    variant: 'default' | 'destructive' | 'success' | 'warning' | 'info';
    run: () => Promise<unknown>;
  } | null>(null);
  const units = order.items.flatMap(item => Array.from({ length: item.quantity }, (_, index) => ({ productId: item.productId, serialNumber: (serials[item.productId]?.[index] ?? '').trim() })));
  return <>
    <div className="flex flex-wrap justify-between gap-2 text-xs text-muted-foreground"><p className="break-all">Mã đơn hàng: <span className="font-mono">{order.id}</span></p><p>{dateText(order.createdAt)}</p></div>
    <OrderProgress status={order.status} />
    <ProcessingHistory names={actorNames} steps={[
      { label: 'Duyệt đơn và gán serial', actorId: order.approvedBy, at: order.approvedAt },
      { label: 'Bắt đầu giao hàng', actorId: order.shippedBy, at: order.shippedAt },
      { label: 'Xác nhận đã giao', actorId: order.deliveredBy, at: order.deliveredAt },
      { label: 'Hủy đơn', actorId: order.cancelledBy, at: order.cancelledAt },
    ]} />
    {order.shippingNote && <div className="rounded-xl border border-blue-500/20 bg-blue-500/5 p-4 text-sm"><p className="font-medium">Ghi chú khi bắt đầu giao hàng</p><p className="mt-1 whitespace-pre-wrap break-words text-muted-foreground">{order.shippingNote}</p></div>}
    <WorkflowStep number={1} title="Kiểm tra thông tin đơn" description="Đối chiếu người nhận, địa chỉ và số tiền trước khi xử lý.">
    <div className="grid items-start gap-5 lg:grid-cols-2"><Panel title="Địa chỉ nhận hàng" icon={MapPin}>
      <p className="whitespace-pre-line break-words text-sm leading-7">{order.shippingAddressSnapshot || 'Chưa có thông tin địa chỉ.'}</p>
      {management && order.userId && <OwnerCard customerId={order.userId} />}
    </Panel><Panel title="Thông tin thanh toán" icon={ShoppingBag}>
      <dl className="space-y-3 text-sm"><div className="flex justify-between gap-3"><dt className="text-muted-foreground">Tiền hàng</dt><dd>{formatCurrency(order.totalProductAmount)}</dd></div><div className="flex justify-between gap-3"><dt className="text-muted-foreground">Phí giao hàng</dt><dd>{formatCurrency(order.shippingFee)}</dd></div><div className="flex justify-between gap-3"><dt className="text-muted-foreground">Giảm giá</dt><dd className="text-emerald-600 dark:text-emerald-400">−{formatCurrency(order.discountAmount)}</dd></div><div className="flex items-baseline justify-between gap-3 border-t pt-4"><dt className="font-medium">Tổng thanh toán</dt><dd className="text-2xl font-bold text-primary">{formatCurrency(order.totalAmount)}</dd></div></dl>
    </Panel></div></WorkflowStep>
    <WorkflowStep number={2} title={management ? 'Kiểm tra sản phẩm, gán serial và duyệt' : 'Sản phẩm trong đơn'} description={management ? 'Điền serial cho từng máy, hoặc chọn gợi ý từ kho; kiểm tra xong rồi duyệt với serial đã nhập.' : 'Kiểm tra sản phẩm, số lượng, giá mua và serial đã được gán.'}>
    <Panel title="Sản phẩm và số serial" icon={Package}><div className="divide-y">{order.items.map(item => <OrderProductRow key={item.productId} item={item}>
      <div className="flex flex-wrap items-center gap-2 text-xs text-muted-foreground"><span>Serial:</span>{item.serialNumbers?.length ? item.serialNumbers.map(serial => <span key={serial} className="rounded-md border bg-muted/40 px-2 py-1 font-mono break-all">{serial}</span>) : <span>Chưa gán</span>}</div>
      {management && order.status === 'PENDING' && <div className="grid gap-2 md:grid-cols-2">{Array.from({ length: item.quantity }, (_, index) =>
        <Field key={index} label={`Serial máy ${index + 1}`}><Input value={serials[item.productId]?.[index] ?? ''} onChange={e => setSerials(current => {
          const values = [...(current[item.productId] ?? [])]; values[index] = e.target.value; return { ...current, [item.productId]: values };
        })} /></Field>)}</div>}
      {!management && order.status === 'DELIVERED' && <PurchasedProductReview productId={item.productId} />}
    </OrderProductRow>)}</div></Panel>
    {management && order.status === 'PENDING' && <Panel title="Duyệt đơn hàng"><div className="flex flex-wrap gap-3">
      {order.status === 'PENDING' && <>
        <Button variant="info" disabled={task.busy} onClick={() => task.run(async () => {
          const result = await orderApi.suggestions(order.id); const values: Record<string, string[]> = {};
          result.units.forEach(unit => { (values[unit.productId] ??= []).push(unit.serialNumber); }); setSerials(values);
        })}>Chọn serial từ kho để điền</Button>
        <Button variant="success" disabled={task.busy || units.some(unit => !unit.serialNumber) || new Set(units.map(unit => `${unit.productId}:${unit.serialNumber}`)).size !== units.length} onClick={() => setConfirmAction({ title: 'Xác nhận duyệt đơn hàng', description: 'Xác nhận gán các serial đã nhập và chuyển đơn sang trạng thái đã duyệt?', confirmText: 'Duyệt đơn', variant: 'success', run: () => orderApi.approve(order.id, units) })}>Duyệt với serial đã nhập</Button>
      </>}
    </div></Panel>}
    </WorkflowStep>
    <WorkflowStep number={3} title="Theo dõi và thực hiện thanh toán" description="Xem trạng thái thanh toán tổng, mở thanh toán online hoặc xác nhận khoản tiền mặt đã thu.">
      <PaymentPanel type="ORDER" refId={order.id} management={management} canCreate={order.status !== 'CANCELLED'} />
      <RefundHistory orderId={order.id} management={management} />
    </WorkflowStep>
    {management && <WorkflowStep number={4} title="Giao hàng và xác nhận hoàn tất" description="Sau khi duyệt đơn, bắt đầu giao hàng; khi khách đã nhận hàng thì xác nhận đã giao. Đơn tiền mặt có thể thu tiền khi giao."><Panel title="Xử lý giao hàng" icon={Truck}>
      <div className="flex flex-wrap items-center gap-3"><StatusBadge status={order.status} context="order" />
      {order.status === 'APPROVED' && <div className="w-full space-y-3"><Field label="Ghi chú giao hàng (không bắt buộc)"><textarea maxLength={500} value={shippingNote} onChange={event => setShippingNote(event.target.value)} placeholder="Ví dụ: Anh Nam giao hàng, số điện thoại liên hệ..." className="min-h-20 w-full rounded-lg border bg-background p-3 text-sm" /></Field><Button variant="info" disabled={task.busy} onClick={() => setConfirmAction({ title: 'Xác nhận bắt đầu giao hàng', description: shippingNote.trim() ? `Chuyển đơn hàng sang đang giao. Ghi chú: ${shippingNote.trim()}` : 'Chuyển đơn hàng sang trạng thái đang giao hàng?', confirmText: 'Bắt đầu giao', variant: 'info', run: () => orderApi.advance(order.id, 'ship', { shippingNote: shippingNote.trim() || null }) })}>Bắt đầu giao hàng</Button></div>}
      {order.status === 'SHIPPING' && <Button variant="success" disabled={task.busy} onClick={() => setConfirmAction({ title: 'Xác nhận đã giao hàng', description: 'Xác nhận đơn đã giao đến khách?', confirmText: 'Đã giao', variant: 'success', run: () => orderApi.advance(order.id, 'deliver') })}>Xác nhận đã giao</Button>}</div>
      {order.status === 'PENDING' && <p className="text-sm text-muted-foreground">Gán serial và duyệt đơn ở bước 2 trước khi giao hàng.</p>}
    </Panel></WorkflowStep>}
    {!management && order.status === 'PENDING' && <details className="rounded-xl border border-rose-500/20 p-4"><summary className="cursor-pointer text-sm font-semibold text-destructive">Thao tác khác: hủy đơn hàng</summary><div className="mt-4"><Panel title="Hủy đơn hàng">
      <p className="text-sm text-muted-foreground">Bạn được hủy khi đơn còn chờ duyệt. Nếu đã thanh toán, cửa hàng sẽ xử lý hoàn tiền sau khi đối soát.</p>
      <Button variant="destructive" disabled={task.busy} onClick={() => setConfirmAction({ title: 'Xác nhận hủy đơn hàng', description: 'Bạn chắc chắn muốn hủy đơn hàng này?', confirmText: 'Hủy đơn hàng', variant: 'destructive', run: () => orderApi.cancelMine(order.id) })}>Hủy đơn hàng của tôi</Button>
    </Panel></div></details>}
    {management && ['PENDING', 'APPROVED'].includes(order.status) && <details className="rounded-xl border border-rose-500/20 p-4"><summary className="cursor-pointer text-sm font-semibold text-destructive">Thao tác khác: hủy đơn</summary><div className="mt-4 space-y-3"><p className="text-sm text-muted-foreground">Hủy đơn sẽ giải phóng hàng và đối soát khoản đã thanh toán để hoàn tiền khi cần.</p><Button variant="destructive" disabled={task.busy} onClick={() => setConfirmAction({ title: 'Xác nhận hủy đơn hàng', description: 'Hủy đơn này? Hệ thống sẽ đối soát thanh toán và tạo hoàn tiền khi cần.', confirmText: 'Hủy đơn', variant: 'destructive', run: () => orderApi.advance(order.id, 'cancel') })}>Hủy đơn</Button></div></details>}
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
  </>;
}

function PurchasedProductReview({ productId }: { productId: string }) {
  const query = useQuery({ queryKey: ['purchased-product-review', productId], queryFn: () => reviewApi.list(productId, false, { pageNumber: 1, pageSize: 20 }) });
  const own = query.data?.items.find(item => item.isMine);
  return <><QueryState query={query} />{query.data && <ReviewEditor key={`${own?.id ?? 'new'}-${own?.comment ?? ''}`}
    productId={productId} reviewId={own?.id} initialRating={own?.rating} initialComment={own?.comment} />}</>;
}
