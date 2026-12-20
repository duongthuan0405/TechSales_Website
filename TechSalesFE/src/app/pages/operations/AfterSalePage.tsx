import { FormEvent, useState } from 'react';
import { Link, useNavigate, useParams, useSearchParams } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { ArrowLeft, ArrowUpRight, CalendarDays, ClipboardCheck, ClipboardList, Package, Phone, RefreshCw, ShieldCheck, PackageOpen, UserRound, Wallet, Wrench } from 'lucide-react';
import { toast } from 'sonner';
import { afterSaleApi, DeviceLookup, financeApi, IntakeDevice, Ticket, TicketItem, TicketKind } from '../../../services/operationsService';
import { formatCurrency } from '../../../utils/format';
import { Button, Choice, DateField, DetailField, EmptyState, Field, Input, OperationHeading, Panel, Pager, QueryState, StatusBadge, WorkflowStep, dateText, statusText, useOperation } from '../../components/operations/OperationsUI';
import { PaymentPanel } from '../../components/operations/PaymentPanel';
import { UnitPurchaseInfo } from '../../components/operations/UnitPurchaseInfo';
import { OwnerCard } from '../../components/operations/OwnerCard';
import { ProductName } from './OrdersPage';
import { ConfirmDialog } from '../../components/ui/confirm-dialog';
import { ProcessingHistory, useActorNames } from '../../components/operations/ProcessingHistory';
import { RefundHistory } from '../../components/operations/RefundHistory';

type ConfirmAction = {
  title: string;
  description: string;
  confirmText: string;
  variant: 'default' | 'destructive' | 'success' | 'warning' | 'info';
  run: () => Promise<unknown>;
};

export function AfterSalePage({ kind, management = false, base = '/customer' }: { kind: TicketKind; management?: boolean; base?: string }) {
  const { id } = useParams();
  const [params] = useSearchParams();
  const [page, setPage] = useState(1); const [pageSize, setPageSize] = useState(20); const [create, setCreate] = useState(false);
  const [filters, setFilters] = useState({ status: params.get('status') ?? '', itemStatus: '', contactPhone: '', serialNumber: '', orderId: '', customerId: '', from: '', to: '' });
  const change = (key: string, value: string) => { setFilters(current => ({ ...current, [key]: value })); setPage(1); };
  const query = useQuery({ queryKey: ['tickets-live', kind, management, filters, page, pageSize], enabled: !id,
    queryFn: () => afterSaleApi.list(kind, management, { status: filters.status,
      ...(management ? { customerId: filters.customerId } : {}),
      contactPhone: management || kind === 'returns' ? filters.contactPhone : undefined,
      ...(kind === 'repairs' ? { serialNumber: filters.serialNumber, itemStatus: filters.itemStatus } : { orderId: filters.orderId }),
      from: filters.from ? new Date(filters.from).toISOString() : undefined, to: filters.to ? new Date(`${filters.to}T23:59:59`).toISOString() : undefined,
      pageNumber: page, pageSize }) });
  const title = kind === 'returns' ? 'Trả hàng' : 'Sửa chữa và bảo hành';
  if (id) return <TicketDetail key={`${kind}-${id}`} id={id} kind={kind} management={management} base={base} />;
  return <div className="mx-auto max-w-6xl space-y-5"><OperationHeading icon={kind === 'returns' ? PackageOpen : Wrench} title={title} description="Theo dõi tiếp nhận và tiến độ xử lý từng thiết bị." actions={management && <Button variant={create ? 'outline' : 'info'} onClick={() => setCreate(value => !value)}><ClipboardList className="size-4" aria-hidden="true" />{create ? 'Đóng tiếp nhận' : 'Tiếp nhận theo serial'}</Button>} />
    {!management && <p className="rounded-xl border border-blue-500/20 bg-blue-500/5 p-4 text-sm leading-relaxed text-muted-foreground">Phiếu được nhân viên tiếp nhận tại cửa hàng. Bạn có thể xem tiến độ các thiết bị thuộc đơn hàng của mình.</p>}
    {management && create && <IntakeForm kind={kind} saved={() => setCreate(false)} />}
    <div className="grid gap-4 rounded-xl border bg-card p-5 shadow-sm md:grid-cols-3"><Choice label="Trạng thái phiếu" value={filters.status} onChange={value => change('status', value)} options={kind === 'returns' ? ['CHECKING', 'PROCESSING', 'COMPLETED', 'CANCELLED'] : ['CHECKING', 'IN_PROGRESS', 'READY_FOR_PICKUP', 'COMPLETED', 'CANCELLED']} />
      {kind === 'repairs' ? <><Choice label="Trạng thái máy" value={filters.itemStatus} onChange={value => change('itemStatus', value)} options={['CHECKING', 'IN_PROGRESS', 'READY_FOR_PICKUP', 'COMPLETED', 'CANCELLED']} /><Field label="Serial"><Input value={filters.serialNumber} onChange={e => change('serialNumber', e.target.value)} /></Field></>
        : <Field label="Mã đơn nguồn"><Input value={filters.orderId} onChange={e => change('orderId', e.target.value)} /></Field>}
      {(management || kind === 'returns') && <Field label="Điện thoại liên hệ"><Input value={filters.contactPhone} onChange={e => change('contactPhone', e.target.value)} /></Field>}
      {management && <Field label="Mã khách hàng"><Input value={filters.customerId} onChange={e => change('customerId', e.target.value)} /></Field>}
      <DateField label="Từ ngày" value={filters.from} onChange={value => change('from', value)} /><DateField label="Đến ngày" value={filters.to} onChange={value => change('to', value)} />
    </div><Button variant="outline" disabled={query.isFetching} onClick={() => query.refetch()}><RefreshCw className="size-4" aria-hidden="true" />Tải lại danh sách</Button><QueryState query={query} />
    {query.data?.items.length === 0 && <EmptyState icon={kind === 'returns' ? PackageOpen : Wrench} title="Chưa có phiếu phù hợp" description="Các phiếu được tiếp nhận sẽ xuất hiện ở đây. Bạn có thể thay đổi bộ lọc để xem các trạng thái khác." />}
    {query.data?.items.map(ticket => <Panel key={ticket.id} icon={kind === 'returns' ? PackageOpen : Wrench} title={ticket.contactName} action={<StatusBadge status={ticket.status} context={kind === 'returns' ? 'return' : 'repair'} />}><p className="break-all font-mono text-xs text-muted-foreground">{ticket.id}</p>
      <div className="flex flex-wrap gap-x-6 gap-y-3 rounded-xl bg-muted/30 p-4 text-sm"><span className="flex items-center gap-2"><Phone className="size-4 text-muted-foreground" aria-hidden="true" />{ticket.contactPhone}</span><span className="flex items-center gap-2"><CalendarDays className="size-4 text-muted-foreground" aria-hidden="true" />{dateText(ticket.createdAt)}</span><span className="flex items-center gap-2"><Package className="size-4 text-muted-foreground" aria-hidden="true" />{ticket.itemCount ?? '—'} thiết bị</span></div>
      <div className="flex justify-end"><Button asChild variant="info"><Link to={`${base}/${kind}/${ticket.id}`}>Xem phiếu<ArrowUpRight className="size-4" aria-hidden="true" /></Link></Button></div></Panel>)}
    {query.data && <Pager page={page} size={pageSize} total={query.data.totalCount} change={setPage}
      changeSize={size => { setPageSize(size); setPage(1); }} busy={query.isFetching} />}
  </div>;
}
function IntakeForm({ kind, saved }: { kind: TicketKind; saved: () => void }) {
  const task = useOperation(); const [serial, setSerial] = useState(''); const [matches, setMatches] = useState<DeviceLookup[]>([]);
  const [lookupBusy, setLookupBusy] = useState(false);
  const [devices, setDevices] = useState<(IntakeDevice & { customerId?: string; orderId?: string })[]>([]);
  const [contact, setContact] = useState({ contactName: '', contactPhone: '', contactNote: '', reasonDescription: '', note: '' });
  const [confirmAction, setConfirmAction] = useState<ConfirmAction | null>(null);
  const add = (device: DeviceLookup) => {
    if (devices.some(item => item.productId === device.productId && item.serialNumber === device.serialNumber)) return toast.error('Máy này đã có trong phiếu.');
    if (devices.length && (kind === 'returns' ? devices[0].orderId !== device.orderId : devices[0].customerId !== device.customerId)) return toast.error(kind === 'returns' ? 'Các máy trả phải cùng đơn hàng.' : 'Các máy sửa phải cùng chủ sở hữu.');
    setDevices(current => [...current, { productId: device.productId, serialNumber: device.serialNumber, customerId: device.customerId, orderId: device.orderId, problemDescription: '', receivedCondition: '' }]);
    setMatches([]); setSerial('');
  };
  const lookup = async (event: FormEvent) => {
    event.preventDefault();
    if (lookupBusy) return;
    setLookupBusy(true);
    setMatches([]);
    try {
      const result = await afterSaleApi.lookup(serial.trim());
      setMatches(result.items);
      if (!result.items.length) toast.info('Không tìm thấy serial.');
    } catch (error) {
      toast.error(error instanceof Error ? error.message : 'Không thể tra cứu serial.');
    } finally {
      setLookupBusy(false);
    }
  };
  const submit = (event: FormEvent) => {
    event.preventDefault();
    setConfirmAction({
      title: kind === 'returns' ? 'Xác nhận lập phiếu trả hàng' : 'Xác nhận lập phiếu sửa chữa',
      description: `Lập phiếu cho ${devices.length} máy, liên hệ ${contact.contactName} (${contact.contactPhone})?`,
      confirmText: 'Lập phiếu',
      variant: 'success',
      run: async () => { await afterSaleApi.create(kind, { ...contact, items: devices.map(({ customerId, orderId, ...item }) => item) }); saved(); },
    });
  };
  return <Panel title="Tra thiết bị và lập phiếu" icon={ClipboardList}>
    <form className="flex flex-wrap items-end gap-3 rounded-xl bg-blue-500/5 p-4" onSubmit={lookup}>
      <Field label="Serial trên thiết bị"><Input required maxLength={100} value={serial} onChange={event => setSerial(event.target.value)} disabled={lookupBusy} /></Field><Button disabled={lookupBusy || task.busy || !serial.trim()}>Tra cứu</Button>
    </form>
    {matches.map(device => <div className="space-y-2 rounded border p-3" key={`${device.productId}-${device.serialNumber}`}><p><ProductName id={device.productId} /> · {device.serialNumber}</p><OwnerCard customerId={device.customerId} /><UnitPurchaseInfo orderId={device.orderId} orderedAt={device.orderedAt} management /><div className="rounded-xl border bg-muted/20 p-4"><div className="flex flex-wrap items-center justify-between gap-2"><span className="flex items-center gap-2 text-sm font-medium"><Package className="size-4 text-muted-foreground" aria-hidden="true" />Đơn hàng gốc</span>{device.orderStatus && <StatusBadge status={device.orderStatus} context="order" />}</div><p className="mt-2 break-all font-mono text-xs text-muted-foreground">{device.orderId || 'Chưa xác định đơn hàng'}</p></div>
      {device.blockingReason && <p className="text-destructive">{device.blockingReason}</p>}{(kind === 'returns' ? device.canReturn : device.canRepair) && <Button variant="info" onClick={() => add(device)}>Thêm vào phiếu</Button>}</div>)}
    <form onSubmit={submit} className="space-y-4"><div className="grid gap-3 md:grid-cols-2">
      {(['contactName', 'contactPhone', 'contactNote'] as const).map(key => <Field key={key} label={{ contactName: 'Người liên hệ', contactPhone: 'Điện thoại liên hệ', contactNote: 'Ghi chú người liên hệ' }[key]}><Input required={key !== 'contactNote'} maxLength={key === 'contactName' ? 150 : key === 'contactPhone' ? 30 : undefined} value={contact[key]} onChange={e => setContact(current => ({ ...current, [key]: e.target.value }))} /></Field>)}
      <Field label={kind === 'returns' ? 'Lý do trả hàng' : 'Ghi chú phiếu'}><Input required={kind === 'returns'} value={kind === 'returns' ? contact.reasonDescription : contact.note} onChange={e => setContact(current => ({ ...current, [kind === 'returns' ? 'reasonDescription' : 'note']: e.target.value }))} /></Field>
    </div>{devices[0]?.customerId && <OwnerCard customerId={devices[0].customerId} />}<p className="text-sm text-muted-foreground">Người liên hệ có thể khác chủ đơn. Chủ sở hữu và đơn nguồn được BE xác định từ serial.</p>
      {devices.map((device, index) => <div key={`${device.productId}-${device.serialNumber}`} className="space-y-3 rounded border p-3"><p><ProductName id={device.productId} /> · {device.serialNumber}</p>
        {kind === 'repairs' && (['problemDescription', 'receivedCondition'] as const).map(key => <Field key={key} label={key === 'problemDescription' ? 'Lỗi khách mô tả' : 'Tình trạng tiếp nhận'}><Input required value={device[key]} onChange={e => setDevices(current => current.map((item, i) => i === index ? { ...item, [key]: e.target.value } : item))} /></Field>)}
        <Button type="button" variant="destructive" onClick={() => setDevices(current => current.filter((_, i) => i !== index))}>Bỏ thiết bị</Button></div>)}
      <Button variant="success" disabled={task.busy || !devices.length}>Lập phiếu tiếp nhận {devices.length} máy</Button>
    </form>
    <ConfirmDialog open={confirmAction !== null} onOpenChange={open => { if (!open) setConfirmAction(null); }}
      title={confirmAction?.title ?? ''} description={confirmAction?.description ?? ''}
      confirmText={confirmAction?.confirmText} variant={confirmAction?.variant} busy={task.busy}
      onConfirm={() => confirmAction ? task.runAsync(confirmAction.run) : Promise.resolve()} />
  </Panel>;
}
function TicketDetail({ id, kind, management, base }: { id: string; kind: TicketKind; management: boolean; base: string }) {
  const query = useQuery({ queryKey: ['ticket-live', kind, management, id], queryFn: () => afterSaleApi.detail(kind, management, id) });
  const intakeNames = useActorNames([query.data?.createdBy]);
  return <div className="mx-auto max-w-6xl space-y-5"><div className="flex flex-wrap justify-between gap-3"><Button asChild variant="outline"><Link to={`${base}/${kind}`}><ArrowLeft className="size-4" aria-hidden="true" />Về danh sách</Link></Button><Button variant="outline" disabled={query.isFetching} onClick={() => query.refetch()}><RefreshCw className="size-4" aria-hidden="true" />Tải lại phiếu</Button></div><QueryState query={query} />
    {query.data && <><OperationHeading icon={kind === 'returns' ? PackageOpen : Wrench} title={kind === 'returns' ? 'Chi tiết trả hàng' : 'Chi tiết sửa chữa và bảo hành'} description={`Phiếu #${query.data.id.slice(0, 8).toUpperCase()}`} actions={<StatusBadge status={query.data.status} context={kind === 'returns' ? 'return' : 'repair'} />} />
      <Panel title="Thông tin tiếp nhận" icon={UserRound}><OwnerCard customerId={query.data.customerId} /><dl className="grid gap-5 sm:grid-cols-2 lg:grid-cols-3"><DetailField label="Người liên hệ">{query.data.contactName}</DetailField><DetailField label="Điện thoại">{query.data.contactPhone}</DetailField><DetailField label="Ngày tiếp nhận">{dateText(query.data.createdAt)}</DetailField><DetailField label="Mã phiếu" mono>{query.data.id}</DetailField><DetailField label="Ghi chú liên hệ">{query.data.contactNote}</DetailField></dl><div className="rounded-xl bg-muted/30 p-4 text-sm leading-relaxed"><p className="mb-1 text-xs font-medium text-muted-foreground">{kind === 'returns' ? 'Lý do trả hàng' : 'Ghi chú tiếp nhận'}</p>{query.data.reasonDescription ?? query.data.note ?? 'Không có ghi chú.'}</div>{query.data.cancellationReason && <p className="rounded-lg border border-rose-500/20 bg-rose-500/5 p-3 text-sm text-rose-700 dark:text-rose-300">Lý do hủy: {query.data.cancellationReason}</p>}</Panel>
      <ProcessingHistory title="Người tiếp nhận" names={intakeNames} steps={[{ label: 'Lập phiếu tiếp nhận', actorId: query.data.createdBy, at: query.data.createdAt }]} />
      {kind === 'returns' ? <ReturnDetails ticket={query.data} management={management} base={base} /> : <RepairDetails ticket={query.data} management={management} />}
    </>}
  </div>;
}
function ReturnDetails({ ticket, management, base }: { ticket: Ticket; management: boolean; base: string }) {
  const task = useOperation(); const [reviews, setReviews] = useState<Record<string, { decision: string; checkingDescription: string; stockDisposition: string }>>({});
  const [selected, setSelected] = useState<string[]>([]); const [reason, setReason] = useState(''); const [allReturned, setAllReturned] = useState(false); const [remaining, setRemaining] = useState<string[]>([]);
  const [confirmAction, setConfirmAction] = useState<ConfirmAction | null>(null);
  const review = (item: TicketItem) => reviews[item.id] ?? { decision: item.decision === 'PENDING' ? '' : item.decision ?? '', checkingDescription: item.checkingDescription ?? '', stockDisposition: item.stockDisposition ?? '' };
  const update = (item: TicketItem, field: string, value: string) => setReviews(current => ({ ...current, [item.id]: { ...review(item), [field]: value } }));
  const items = ticket.items ?? [];
  const actorNames = useActorNames([ticket.reviewedBy, ticket.completedBy, ticket.cancelledBy,
    ...items.flatMap(item => [item.inventoryProcessedBy, item.returnedToCustomerBy])]);
  const awaitingInventory = items.filter(item => item.decision === 'ACCEPTED' && !item.inventoryProcessedAt);
  const awaitingHandover = items.filter(item => item.decision === 'REJECTED' && !item.returnedToCustomerAt);
  const [inventoryErrors, setInventoryErrors] = useState<string[]>([]);
  const receiveInventory = () => setConfirmAction({
    title: 'Xác nhận nhận hàng vào kho',
    description: `Xử lý kho cho ${awaitingInventory.length} máy được chấp nhận trả?`,
    confirmText: 'Xử lý kho',
    variant: 'info',
    run: async () => {
    setInventoryErrors([]);
    const result = await afterSaleApi.returnAction(ticket.id, 'inventory');
    const errors = (result.items ?? []).filter(item => item.errorCode || item.errorMessage)
      .map(item => `${items.find(device => device.id === item.itemId)?.serialNumber ?? item.itemId}: ${item.errorMessage || item.errorCode}`);
    setInventoryErrors(errors);
    if (errors.length) toast.warning('Một số thiết bị chưa xử lý kho thành công. Xem lỗi theo serial bên dưới.');
    },
  });
  return <div className="space-y-8">
    <ProcessingHistory names={actorNames} steps={[
      { label: 'Duyệt kết luận trả hàng', actorId: ticket.reviewedBy, at: ticket.reviewedAt },
      { label: 'Hoàn tất phiếu', actorId: ticket.completedBy, at: ticket.completedAt },
      { label: 'Hủy tiếp nhận', actorId: ticket.cancelledBy, at: ticket.cancelledAt },
    ]} />
    <WorkflowStep number={1} title="Kiểm tra và duyệt trả hàng" description="Kiểm tra từng serial, chọn kết luận và tình trạng hàng nhận lại; sau đó duyệt toàn bộ phiếu."><Panel title="Kết luận từng thiết bị" icon={ClipboardCheck}>{items.map(item => <div key={item.id} className="space-y-4 rounded-xl border bg-muted/10 p-4"><div className="flex flex-wrap items-start justify-between gap-3"><div className="min-w-0"><p className="font-semibold"><ProductName id={item.productId} /></p><p className="mt-1 break-all font-mono text-xs text-muted-foreground">Serial: {item.serialNumber}</p></div><StatusBadge status={item.decision} /></div>
    <UnitPurchaseInfo orderId={ticket.orderId} management={management} /><dl className="grid gap-4 rounded-lg bg-muted/30 p-4 sm:grid-cols-2 lg:grid-cols-4"><DetailField label="Tiền hoàn được duyệt"><span className="font-semibold text-emerald-700 dark:text-emerald-400">{item.refundAmount == null ? 'Chưa duyệt' : formatCurrency(item.refundAmount)}</span></DetailField><DetailField label="Hướng xử lý kho">{statusText(item.stockDisposition)}</DetailField><DetailField label="Đã xử lý kho">{dateText(item.inventoryProcessedAt)}</DetailField><DetailField label="Đã trả máy">{dateText(item.returnedToCustomerAt)}</DetailField></dl>
    <ProcessingHistory title={`Xử lý máy ${item.serialNumber}`} names={actorNames} steps={[
      { label: 'Nhận và xử lý kho', actorId: item.inventoryProcessedBy, at: item.inventoryProcessedAt },
      { label: 'Bàn giao lại khách', actorId: item.returnedToCustomerBy, at: item.returnedToCustomerAt },
    ]} />
    {item.checkingDescription && <p className="text-sm leading-relaxed text-muted-foreground">{item.checkingDescription}</p>}
    {management && ticket.status === 'CHECKING' && <div className="grid gap-3 md:grid-cols-3"><Choice label="Quyết định" value={review(item).decision} onChange={value => update(item, 'decision', value)} all="Chọn quyết định" options={['ACCEPTED', 'REJECTED']} />
      <Field label="Kết quả kiểm tra"><Input value={review(item).checkingDescription} onChange={e => update(item, 'checkingDescription', e.target.value)} /></Field>
      {review(item).decision === 'ACCEPTED' && <Choice label="Hàng nhận lại vào kho" value={review(item).stockDisposition} onChange={value => update(item, 'stockDisposition', value)} all="Chọn tình trạng kho" options={['IN_STOCK', 'DAMAGED']} />}</div>}
  </div>)}
      {management && ticket.status === 'CHECKING' && <Button variant="success" disabled={task.busy || items.some(item => !review(item).decision || review(item).decision === 'ACCEPTED' && !review(item).stockDisposition)} onClick={() => setConfirmAction({ title: 'Xác nhận duyệt phiếu trả hàng', description: `Duyệt kết luận cho ${items.length} máy? Số tiền được hoàn sẽ dựa trên kết quả duyệt này.`, confirmText: 'Duyệt phiếu', variant: 'success', run: () => afterSaleApi.reviewReturn(ticket.id, items.map(item => ({ itemId: item.id, ...review(item), stockDisposition: review(item).decision === 'ACCEPTED' ? review(item).stockDisposition : null }))) })}>Duyệt toàn bộ phiếu</Button>}
    </Panel></WorkflowStep>
    {management && <WorkflowStep number={2} title="Nhận lại hàng và xử lý kho" description="Nhận kho máy được chấp nhận trả, gồm cả hàng tốt và hàng lỗi. Với máy bị từ chối, chọn đúng serial bên dưới rồi xác nhận đã trả lại khách."><Panel title="Xử lý trả hàng" icon={ClipboardList}>
      {awaitingHandover.length > 0 && <div className="space-y-2"><p className="text-sm font-medium">Máy bị từ chối cần trả lại khách</p>{awaitingHandover.map(item => <label key={item.id} className="flex items-center gap-3 rounded-xl border p-3"><input type="checkbox" checked={selected.includes(item.id)} onChange={event => setSelected(current => event.target.checked ? [...current, item.id] : current.filter(id => id !== item.id))} /><span className="min-w-0"><span className="block text-sm"><ProductName id={item.productId} /></span><span className="break-all font-mono text-xs text-muted-foreground">{item.serialNumber}</span></span></label>)}</div>}
      {ticket.status === 'PROCESSING' && (awaitingInventory.length > 0 || awaitingHandover.length > 0) && <div className="flex flex-wrap gap-3 rounded-xl bg-blue-500/5 p-4">
        {awaitingInventory.length > 0 && <Button variant="info" disabled={task.busy} onClick={receiveInventory}>Xử lý hàng nhập lại kho</Button>}
        {awaitingHandover.length > 0 && <Button variant="info" disabled={task.busy || !selected.length} onClick={() => setConfirmAction({ title: 'Xác nhận trả máy bị từ chối', description: `Đã bàn giao ${selected.length} máy bị từ chối cho người liên hệ?`, confirmText: 'Xác nhận bàn giao', variant: 'info', run: async () => { await afterSaleApi.returnAction(ticket.id, 'deliver-rejected', { itemIds: selected }); setSelected([]); } })}>Xác nhận bàn giao máy bị từ chối</Button>}
      </div>}<p className="text-sm leading-relaxed text-muted-foreground">Nhận lại cả máy còn tốt và máy hỏng theo kết luận đã duyệt. Máy chọn Hàng lỗi được ghi nhận DAMAGED, không đưa vào hàng bán được.</p>
      {inventoryErrors.length > 0 && <div role="alert" className="space-y-2 rounded-xl border border-rose-500/25 bg-rose-500/5 p-4"><p className="text-sm font-semibold text-destructive">Chưa xử lý kho thành công</p>{inventoryErrors.map((message, index) => <p key={index} className="break-words text-sm">{message}</p>)}</div>}
      {ticket.status === 'CHECKING' && <p className="text-sm text-muted-foreground">Duyệt phiếu ở bước 1 trước khi xử lý kho.</p>}
    </Panel></WorkflowStep>}
    <WorkflowStep number={management ? 3 : 2} title="Hoàn tiền cho khách" description="Sau khi xử lý kho, tạo hoặc lấy phiếu hoàn tiền; thực trả tiền rồi xác nhận chứng từ tại trang Hoàn tiền."><Panel title="Hoàn tiền" icon={Wallet}><div className="rounded-xl border border-emerald-500/20 bg-emerald-500/5 p-5"><p className="text-sm text-muted-foreground">Số tiền được duyệt</p><p className="mt-2 text-2xl font-bold text-emerald-700 dark:text-emerald-400">{ticket.approvedRefundAmount == null ? 'Chưa chốt' : formatCurrency(ticket.approvedRefundAmount)}</p></div>
      {management && <><p>{ticket.readyForRefund ? 'Phiếu đủ điều kiện hoàn tiền (phiếu hoàn tiền được hệ thống tự động tạo).' : 'Chưa đủ điều kiện hoàn tiền.'}</p>
        {!ticket.readyForRefund && <div className="space-y-2 rounded-xl border border-amber-500/25 bg-amber-500/5 p-4 text-sm" role="status">
          {ticket.status === 'CANCELLED' ? <p>Phiếu đã hủy tiếp nhận, không thể lập hoàn tiền từ phiếu này.</p> : <>
            {ticket.status === 'CHECKING' && <p>Cần duyệt toàn bộ phiếu trước khi lập hoàn tiền.</p>}
            {ticket.approvedRefundAmount == null && <p>Chưa chốt đủ kết luận và tiền hoàn cho từng thiết bị.</p>}
            {awaitingInventory.length > 0 && <><p>Còn {awaitingInventory.length} máy được chấp nhận trả nhưng chưa xử lý nhập kho:</p><ul className="list-inside list-disc space-y-1">{awaitingInventory.map(item => <li key={item.id} className="break-all font-mono text-xs">{item.serialNumber}</li>)}</ul><p>Trong phần Xử lý trả hàng, bấm <strong>Xử lý hàng nhập lại kho</strong>, sau đó tải lại phiếu.</p></>}
            {ticket.status !== 'CHECKING' && ticket.approvedRefundAmount != null && !awaitingInventory.length && <p>Tải lại phiếu để kiểm tra điều kiện mới nhất từ hệ thống.</p>}
          </>}
        </div>}
        {ticket.readyForRefund && ticket.approvedRefundAmount != null && ticket.approvedRefundAmount > 0 && <Button asChild variant="outline"><Link to={`${base}/refunds?orderId=${ticket.orderId ?? ''}`}>Xem và xác nhận thực chi</Link></Button>}</>}
      <RefundHistory orderId={ticket.orderId} management={management} returnTicketId={ticket.id} />
    </Panel></WorkflowStep>
    {management && <WorkflowStep number={4} title="Kiểm tra và đóng phiếu" description="Chỉ hoàn tất sau khi xử lý xong hàng và tiền hoàn. Nếu còn thiếu bước, hệ thống sẽ liệt kê bên dưới."><Panel title="Hoàn tất trả hàng" icon={ClipboardCheck}>
      {ticket.status === 'PROCESSING' && <Button variant="success" disabled={task.busy} onClick={() => setConfirmAction({ title: 'Xác nhận hoàn tất phiếu trả hàng', description: 'Hệ thống sẽ kiểm tra việc nhận kho, bàn giao máy bị từ chối và hoàn tiền trước khi đóng phiếu.', confirmText: 'Kiểm tra và hoàn tất', variant: 'success', run: async () => { const result = await afterSaleApi.returnAction(ticket.id, 'complete'); setRemaining(result.remainingSteps?.map(step => step.description) ?? []); } })}>Kiểm tra và hoàn tất phiếu</Button>}
      {ticket.status !== 'PROCESSING' && <StatusBadge status={ticket.status} context="return" />}
      {remaining.map((message, index) => <p key={index} className="text-sm text-destructive">{message}</p>)}
    </Panel></WorkflowStep>}
    {management && ticket.status === 'CHECKING' && <details className="rounded-xl border border-rose-500/20 p-4"><summary className="cursor-pointer text-sm font-semibold text-destructive">Thao tác khác: hủy tiếp nhận</summary><form className="mt-4 space-y-3" onSubmit={event => { event.preventDefault(); setConfirmAction({ title: 'Xác nhận hủy tiếp nhận trả hàng', description: 'Hủy phiếu sau khi đã trả toàn bộ máy cho người liên hệ? Thao tác này không thể hoàn tác.', confirmText: 'Hủy tiếp nhận', variant: 'destructive', run: () => afterSaleApi.returnAction(ticket.id, 'cancel', { cancellationReason: reason, allItemsReturned: allReturned }) }); }}>
      <Field label="Lý do hủy tiếp nhận"><Input required value={reason} onChange={e => setReason(e.target.value)} /></Field><label className="flex gap-2"><input type="checkbox" required checked={allReturned} onChange={e => setAllReturned(e.target.checked)} />Đã trả toàn bộ máy cho người liên hệ</label><Button variant="destructive" disabled={task.busy}>Hủy tiếp nhận</Button>
    </form></details>}
    <ConfirmDialog open={confirmAction !== null} onOpenChange={open => { if (!open) setConfirmAction(null); }}
      title={confirmAction?.title ?? ''} description={confirmAction?.description ?? ''}
      confirmText={confirmAction?.confirmText} variant={confirmAction?.variant} busy={task.busy}
      onConfirm={() => confirmAction ? task.runAsync(confirmAction.run) : Promise.resolve()} />
  </div>;
}
function RepairDetails({ ticket, management }: { ticket: Ticket; management: boolean }) {
  const task = useOperation(); const [selected, setSelected] = useState<string[]>([]);
  const [confirmAction, setConfirmAction] = useState<ConfirmAction | null>(null);
  const billing = useQuery({ queryKey: ['repair-billing-live', ticket.id], queryFn: () => afterSaleApi.billing(ticket.id), enabled: management });
  const items = ticket.items ?? [];
  const readyForHandover = items.some(item => item.status === 'READY_FOR_PICKUP' && !item.deliveredToCustomerAt);
  const cancelledForHandover = items.some(item => item.status === 'CANCELLED' && !item.deliveredToCustomerAt);
  const actorNames = useActorNames(items.flatMap(item => [item.reviewedBy, item.customerApprovalRecordedBy,
    item.startedBy, item.finishedBy, item.deliveredBy, item.cancelledBy]));
  const deliver = (cancelled: boolean) => setConfirmAction({
    title: cancelled ? 'Xác nhận trả máy đã hủy sửa' : 'Xác nhận bàn giao máy đã sửa',
    description: `Đã bàn giao ${selected.length} máy được chọn cho người liên hệ?`,
    confirmText: cancelled ? 'Xác nhận trả máy' : 'Xác nhận bàn giao',
    variant: cancelled ? 'warning' : 'success',
    run: async () => { await afterSaleApi.deliverRepair(ticket.id, selected, cancelled); setSelected([]); },
  });
  return <div className="space-y-8"><WorkflowStep number={1} title="Kiểm tra, báo giá và sửa từng máy" description="Lưu báo giá → ghi nhận khách đồng ý → bắt đầu sửa → xác nhận sửa xong. Thao tác đang có sẵn nằm ngay dưới mỗi thiết bị.">
    {items.map(item => <Panel key={item.id} icon={item.repairType === 'WARRANTY' ? ShieldCheck : Wrench} title={item.serialNumber} action={<StatusBadge status={item.status} context="repair" />}><div className="flex flex-wrap items-center justify-between gap-3"><p className="font-semibold"><ProductName id={item.productId} /></p>{item.repairType && <span className="flex items-center gap-1.5 rounded-full border border-violet-500/20 bg-violet-500/10 px-3 py-1 text-xs font-medium text-violet-700 dark:text-violet-300">{item.repairType === 'WARRANTY' && <ShieldCheck className="size-3.5" aria-hidden="true" />}{statusText(item.repairType)}</span>}</div>
      <UnitPurchaseInfo orderId={item.orderId} management={management} /><dl className="grid gap-5 rounded-xl bg-muted/25 p-4 sm:grid-cols-2 lg:grid-cols-3"><DetailField label="Đơn nguồn" mono>{item.orderId}</DetailField><DetailField label="Lỗi khách mô tả">{item.problemDescription}</DetailField><DetailField label="Tình trạng khi nhận">{item.receivedCondition}</DetailField><DetailField label="Phí sửa chữa"><span className="font-semibold text-primary">{item.totalAmount == null ? 'Chưa chốt' : formatCurrency(item.totalAmount)}</span></DetailField><DetailField label="Kết quả kiểm tra">{item.checkingResult}</DetailField><DetailField label="Phương án xử lý">{item.solutionDescription}</DetailField></dl>
      <dl className="grid gap-4 border-t pt-4 text-sm sm:grid-cols-3"><DetailField label="Khách đồng ý">{dateText(item.customerApprovedAt)}</DetailField><DetailField label="Sửa xong">{dateText(item.repairFinishedAt)}</DetailField><DetailField label="Bàn giao">{dateText(item.deliveredToCustomerAt)}</DetailField></dl>
      <ProcessingHistory title={`Xử lý máy ${item.serialNumber}`} names={actorNames} steps={[
        { label: 'Kiểm tra và báo giá', actorId: item.reviewedBy, at: item.reviewedAt },
        { label: 'Ghi nhận khách đồng ý', actorId: item.customerApprovalRecordedBy, at: item.customerApprovedAt },
        { label: 'Bắt đầu sửa chữa', actorId: item.startedBy, at: item.startedAt },
        { label: 'Xác nhận sửa xong', actorId: item.finishedBy, at: item.repairFinishedAt },
        { label: 'Bàn giao máy', actorId: item.deliveredBy, at: item.deliveredToCustomerAt },
        { label: 'Hủy xử lý máy', actorId: item.cancelledBy, at: item.cancelledAt },
      ]} />
      {item.cancellationReason && <p>Lý do hủy: {item.cancellationReason}</p>}
      {management && <RepairItemActions key={`${item.id}-${item.status}-${item.customerApprovedAt ?? ''}-${item.totalAmount ?? ''}`} ticketId={ticket.id} item={item} />}
    </Panel>)}</WorkflowStep>
    <WorkflowStep number={2} title="Chốt phí và thanh toán" description="Phiếu có phí: sửa xong toàn bộ máy trước khi tạo thanh toán và thu đủ tiền. Phiếu miễn phí bỏ qua việc tạo Payment.">
    {management && <><Panel title="Kiểm tra điều kiện thu tiền" icon={Wallet}><QueryState query={billing} />
      {billing.data && <><div className="rounded-xl border border-blue-500/20 bg-blue-500/5 p-5"><p className="text-sm text-muted-foreground">Phải thu</p><p className="mt-2 text-xl font-bold text-primary">{billing.data.amountPayable == null ? 'Chưa đủ điều kiện chốt tiền' : formatCurrency(billing.data.amountPayable)}</p></div>{billing.data.reasons.map(reason => <p key={reason.code} className="text-sm text-destructive">{reason.message}</p>)}
        {billing.data.items.flatMap(item => item.reasons.map(reason => <p key={`${item.repairTicketItemId}-${reason.code}`} className="text-sm">{items.find(device => device.id === item.repairTicketItemId)?.serialNumber}: {reason.message}</p>))}</>}
      <p className="text-sm">Phiếu có phí chỉ bàn giao sau khi toàn bộ máy sửa xong và đã thu đủ tiền. Phiếu miễn phí không cần tạo Payment.</p>
    </Panel><PaymentPanel type="REPAIR" refId={ticket.id} management canCreate={!!billing.data?.readyToPay} /></>}
    {!management && <PaymentPanel type="REPAIR" refId={ticket.id} />}
    </WorkflowStep>
    {management && <WorkflowStep number={3} title="Chọn máy và bàn giao" description="Sau khi đủ điều kiện thu tiền, chọn các máy thực tế giao lại cho khách rồi xác nhận. Máy hủy sửa được trả bằng nút riêng."><Panel title="Bàn giao thiết bị" icon={Package}>
      <div className="space-y-2">{items.filter(item => ['READY_FOR_PICKUP', 'CANCELLED'].includes(item.status ?? '') && !item.deliveredToCustomerAt).map(item => <label key={item.id} className="flex items-center gap-3 rounded-xl border p-4"><input type="checkbox" checked={selected.includes(item.id)} onChange={event => setSelected(current => event.target.checked ? [...current, item.id] : current.filter(id => id !== item.id))} /><span className="min-w-0 flex-1"><span className="block text-sm font-medium"><ProductName id={item.productId} /></span><span className="break-all font-mono text-xs text-muted-foreground">{item.serialNumber}</span></span><StatusBadge status={item.status} context="repair" /></label>)}</div>
      {!items.some(item => ['READY_FOR_PICKUP', 'CANCELLED'].includes(item.status ?? '') && !item.deliveredToCustomerAt) && <p className="text-sm text-muted-foreground">Chưa có máy chờ bàn giao hoặc các máy đã được bàn giao.</p>}
      {(readyForHandover || cancelledForHandover) && <div className="flex flex-wrap gap-3">
        {readyForHandover && <Button variant="success" disabled={task.busy || !selected.length || selected.some(id => items.find(item => item.id === id)?.status !== 'READY_FOR_PICKUP')} onClick={() => deliver(false)}>Bàn giao các máy sửa xong</Button>}
        {cancelledForHandover && <Button variant="warning" disabled={task.busy || !selected.length || selected.some(id => items.find(item => item.id === id)?.status !== 'CANCELLED')} onClick={() => deliver(true)}>Trả các máy đã hủy sửa</Button>}
      </div>}
    </Panel></WorkflowStep>}
    <ConfirmDialog open={confirmAction !== null} onOpenChange={open => { if (!open) setConfirmAction(null); }}
      title={confirmAction?.title ?? ''} description={confirmAction?.description ?? ''}
      confirmText={confirmAction?.confirmText} variant={confirmAction?.variant} busy={task.busy}
      onConfirm={() => confirmAction ? task.runAsync(confirmAction.run) : Promise.resolve()} />
  </div>;
}
function RepairItemActions({ ticketId, item }: { ticketId: string; item: TicketItem }) {
  const task = useOperation(); const [type, setType] = useState(item.repairType ?? ''); const [checking, setChecking] = useState(item.checkingResult ?? '');
  const [solution, setSolution] = useState(item.solutionDescription ?? ''); const [amount, setAmount] = useState(String(item.totalAmount ?? ''));
  const [reason, setReason] = useState(''); const [returned, setReturned] = useState(false);
  const [confirmAction, setConfirmAction] = useState<ConfirmAction | null>(null);
  return <div className="space-y-4 border-t pt-4">
    {item.status === 'CHECKING' && !item.customerApprovedAt && <form className="space-y-4 rounded-xl border border-blue-500/20 bg-blue-500/5 p-4" onSubmit={event => { event.preventDefault(); setConfirmAction({ title: 'Xác nhận lưu kết quả kiểm tra', description: `Lưu kết luận ${type === 'WARRANTY' ? 'bảo hành miễn phí' : `sửa chữa với phí ${formatCurrency(Number(amount))}`} cho máy ${item.serialNumber}?`, confirmText: 'Lưu báo giá', variant: 'info', run: () => afterSaleApi.repairAction(ticketId, item.id, 'review', { repairType: type, checkingResult: checking, solutionDescription: solution, totalAmount: type === 'WARRANTY' ? 0 : Number(amount) }) }); }}>
      <Choice required label="Loại xử lý máy" value={type} onChange={value => { setType(value); if (value === 'WARRANTY') setAmount('0'); }} all="Chọn loại" options={['WARRANTY', 'REPAIR']} />
      <Field label="Kết quả kiểm tra"><Input required value={checking} onChange={e => setChecking(e.target.value)} /></Field><Field label="Phương án sửa"><Input required value={solution} onChange={e => setSolution(e.target.value)} /></Field>
      <Field label="Phí sửa (VND)"><Input type="number" required min={type === 'WARRANTY' ? 0 : 1} max={Number.MAX_SAFE_INTEGER} step="1" readOnly={type === 'WARRANTY'} value={amount} onChange={e => setAmount(e.target.value)} /></Field><Button variant="info" disabled={task.busy || !type}>Lưu báo giá</Button>
    </form>}
    {item.status === 'CHECKING' && !item.customerApprovedAt && item.repairType && <Button variant="success" disabled={task.busy} onClick={() => setConfirmAction({ title: 'Xác nhận khách đồng ý báo giá', description: 'Khách đã đồng ý báo giá và phương án sửa này?', confirmText: 'Xác nhận đồng ý', variant: 'success', run: () => afterSaleApi.repairAction(ticketId, item.id, 'approve-quote') })}>Ghi nhận khách đồng ý báo giá</Button>}
    {item.status === 'CHECKING' && item.customerApprovedAt && <Button variant="info" disabled={task.busy} onClick={() => setConfirmAction({ title: 'Xác nhận bắt đầu sửa', description: 'Chuyển trạng thái máy sang đang sửa chữa?', confirmText: 'Bắt đầu sửa', variant: 'info', run: () => afterSaleApi.repairAction(ticketId, item.id, 'start') })}>Bắt đầu sửa</Button>}
    {item.status === 'IN_PROGRESS' && <form className="space-y-3" onSubmit={event => { event.preventDefault(); setConfirmAction({ title: 'Xác nhận sửa xong', description: 'Xác nhận đã hoàn tất sửa chữa thiết bị này?', confirmText: 'Xác nhận sửa xong', variant: 'success', run: () => afterSaleApi.repairAction(ticketId, item.id, 'finish', { solutionDescription: solution }) }); }}><Field label="Giải pháp đã thực hiện"><Input required value={solution} onChange={e => setSolution(e.target.value)} /></Field><Button variant="success" disabled={task.busy}>Xác nhận sửa xong</Button></form>}
    {item.status === 'CHECKING' && !item.customerApprovedAt && <details className="rounded-xl border border-rose-500/20 p-4"><summary className="cursor-pointer text-sm font-semibold text-destructive">Thao tác khác: hủy tiếp nhận máy</summary><form className="mt-4 space-y-3" onSubmit={event => { event.preventDefault(); setConfirmAction({ title: 'Xác nhận hủy tiếp nhận máy', description: 'Hủy sửa chữa thiết bị này? Thao tác không thể hoàn tác.', confirmText: 'Hủy tiếp nhận', variant: 'destructive', run: () => afterSaleApi.repairAction(ticketId, item.id, 'cancel', { cancellationReason: reason, returnedToCustomer: returned }) }); }}>
      <Field label="Lý do hủy sửa máy này"><Input required value={reason} onChange={e => setReason(e.target.value)} /></Field><label className="flex gap-2"><input type="checkbox" checked={returned} onChange={e => setReturned(e.target.checked)} />Đã trả máy cho khách ngay</label><Button variant="destructive" disabled={task.busy}>Hủy tiếp nhận máy</Button>
    </form></details>}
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
