import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { ClipboardList, RefreshCw } from 'lucide-react';
import api from '../../../api/apiClient';
import { Choice, DateField, Field, Input, OperationHeading, Pager, Panel, QueryState, dateText } from '../../components/operations/OperationsUI';
import type { Page, Filters } from '../../../services/operationsService';
import { queryString } from '../../../services/operationsService';

interface ActivityLog {
  id: string;
  occurredAt: string;
  actorUserId?: string | null;
  actorName?: string | null;
  actorRole?: string | null;
  source: string;
  module: string;
  action: string;
  entityType: string;
  entityId?: string | null;
  result: string;
  changes?: Record<string, unknown> | null;
  reason?: string | null;
  traceId?: string | null;
}

const modules = ['ORDER', 'PAYMENT', 'REFUND', 'RETURN', 'REPAIR', 'INVENTORY', 'CATALOG', 'PROMOTION', 'AUTH', 'REVIEW'];
const moduleNames: Record<string, string> = {
  ORDER: 'Đơn hàng', PAYMENT: 'Thanh toán', REFUND: 'Hoàn tiền', RETURN: 'Trả hàng',
  REPAIR: 'Sửa chữa', INVENTORY: 'Kho', CATALOG: 'Sản phẩm', PROMOTION: 'Khuyến mãi',
  AUTH: 'Tài khoản', REVIEW: 'Đánh giá',
};
const actionNames: Record<string, string> = {
  ORDER_CREATED: 'Tạo đơn', ORDER_APPROVED: 'Duyệt đơn', ORDER_SHIPPED: 'Chuyển giao hàng',
  ORDER_DELIVERED: 'Xác nhận đã giao', ORDER_CANCELLED: 'Hủy đơn',
  PAYMENT_CREATED: 'Tạo thanh toán', PAYMENT_METHOD_CHANGED: 'Đổi phương thức thanh toán',
  PAYMENT_CASH_CONFIRMED: 'Xác nhận thu tiền mặt', PAYMENT_GATEWAY_SUCCEEDED: 'Cổng xác nhận thanh toán',
  PAYMENT_GATEWAY_FAILED: 'Cổng báo thanh toán thất bại', PAYMENT_CANCELLED: 'Hủy phiên thanh toán',
  REFUND_CREATED: 'Tạo phiếu hoàn tiền', REFUND_CONFIRMED: 'Xác nhận đã hoàn tiền',
  RETURN_CREATED: 'Lập phiếu trả hàng', RETURN_REVIEWED: 'Duyệt phiếu trả hàng',
  RETURN_INVENTORY_RECEIVED: 'Nhận hàng vào kho', RETURN_REJECTED_ITEMS_DELIVERED: 'Trả máy bị từ chối',
  RETURN_COMPLETED: 'Hoàn tất phiếu trả hàng', RETURN_CANCELLED: 'Hủy phiếu trả hàng',
  REPAIR_CREATED: 'Lập phiếu sửa chữa', REPAIR_ITEM_REVIEWED: 'Chốt kết luận sửa chữa',
  REPAIR_QUOTE_APPROVED: 'Khách đồng ý báo giá', REPAIR_ITEM_STARTED: 'Bắt đầu sửa',
  REPAIR_ITEM_FINISHED: 'Hoàn tất sửa', REPAIR_ITEMS_DELIVERED: 'Bàn giao máy',
  REPAIR_ITEM_CANCELLED: 'Hủy sửa máy', REPAIR_CANCELLED_ITEMS_DELIVERED: 'Trả máy đã hủy',
  STOCK_RECEIVED: 'Nhập hàng vào kho', PRODUCT_UNIT_STATUS_CHANGED: 'Đổi trạng thái máy',
  PRODUCT_CREATED: 'Tạo sản phẩm', PRODUCT_UPDATED: 'Cập nhật sản phẩm',
  CATEGORY_CREATED: 'Tạo danh mục', CATEGORY_UPDATED: 'Cập nhật danh mục',
  BRAND_CREATED: 'Tạo hãng', BRAND_UPDATED: 'Cập nhật hãng',
  VOUCHER_CREATED: 'Tạo voucher', VOUCHER_UPDATED: 'Cập nhật voucher', VOUCHER_DELETED: 'Ngừng áp dụng voucher',
  ACCOUNT_CREATED_BY_ADMIN: 'Tạo tài khoản', ACCOUNT_UPDATED_BY_ADMIN: 'Cập nhật tài khoản',
  ACCOUNT_LOCKED: 'Khóa tài khoản', ACCOUNT_UNLOCKED: 'Mở khóa tài khoản',
  ACCOUNT_DEACTIVATED: 'Vô hiệu hóa tài khoản', USER_ROLES_CHANGED: 'Đổi vai trò người dùng',
  ROLE_PERMISSIONS_CHANGED: 'Đổi quyền vai trò',
  REVIEW_HIDDEN: 'Ẩn đánh giá', REVIEW_SHOWN: 'Hiện đánh giá',
  REVIEW_DELETED: 'Xóa đánh giá', REVIEW_RESPONSE_CREATED: 'Phản hồi đánh giá',
};
const fields = { actorUserId: '', entityId: '', action: '', from: '', to: '' };

export function ActivityLogsPage() {
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const [module, setModule] = useState('');
  const [result, setResult] = useState('');
  const [source, setSource] = useState('');
  const [filters, setFilters] = useState(fields);
  const [draft, setDraft] = useState(fields);
  const params: Filters = {
    pageNumber: page, pageSize, module, result, source,
    actorUserId: filters.actorUserId, entityId: filters.entityId, action: filters.action.trim().toUpperCase(),
    from: filters.from ? new Date(`${filters.from}T00:00:00+07:00`).toISOString() : undefined,
    to: filters.to ? new Date(`${filters.to}T23:59:59+07:00`).toISOString() : undefined,
  };
  const logs = useQuery({ queryKey: ['activity-logs', params], queryFn: () => api.get<Page<ActivityLog>>(`/api/admin/activity-logs${queryString(params)}`) });
  const setChoice = (setter: (value: string) => void) => (value: string) => { setter(value); setPage(1); };

  return <div className="space-y-5">
    <OperationHeading title="Nhật ký hoạt động" description="Các thay đổi nghiệp vụ đã được ghi nhận trong hệ thống." icon={ClipboardList}
      actions={<button className="inline-flex items-center gap-2 rounded-lg border px-3 py-2 text-sm hover:bg-muted" onClick={() => logs.refetch()}><RefreshCw className="size-4" />Tải lại</button>} />
    <Panel title="Bộ lọc">
      <div className="grid gap-3 md:grid-cols-3">
        <Choice label="Nhóm" value={module} onChange={setChoice(setModule)} all="Tất cả nhóm"
          options={modules.map(value => ({ value, label: moduleNames[value] }))} />
        <Choice label="Nguồn" value={source} onChange={setChoice(setSource)} all="Tất cả nguồn"
          options={[{ value: 'USER', label: 'Người dùng' }, { value: 'SYSTEM', label: 'Hệ thống' }, { value: 'GATEWAY', label: 'Cổng thanh toán' }]} />
        <Choice label="Kết quả" value={result} onChange={setChoice(setResult)} all="Tất cả kết quả"
          options={[{ value: 'SUCCESS', label: 'Thành công' }, { value: 'FAILED', label: 'Thất bại' }]} />
      </div>
      <form className="mt-3 grid gap-3 md:grid-cols-3" onSubmit={event => {
        event.preventDefault(); setFilters(draft); setPage(1);
      }}>
        <Field label="Mã người thao tác"><Input value={draft.actorUserId} onChange={event => setDraft(value => ({ ...value, actorUserId: event.target.value }))} placeholder="UUID" /></Field>
        <Field label="Mã đối tượng"><Input value={draft.entityId} onChange={event => setDraft(value => ({ ...value, entityId: event.target.value }))} placeholder="UUID" /></Field>
        <Field label="Mã hành động"><Input value={draft.action} onChange={event => setDraft(value => ({ ...value, action: event.target.value }))} placeholder="ORDER_APPROVED" /></Field>
        <DateField label="Từ ngày" value={draft.from} onChange={value => setDraft(current => ({ ...current, from: value }))} />
        <DateField label="Đến ngày" value={draft.to} onChange={value => setDraft(current => ({ ...current, to: value }))} />
        <div className="flex items-end"><button type="submit" className="h-11 rounded-lg bg-primary px-5 text-sm font-medium text-primary-foreground">Áp dụng bộ lọc</button></div>
      </form>
    </Panel>
    <QueryState query={logs} />
    {logs.data && <Panel title={`Lịch sử hoạt động · ${logs.data.totalCount} bản ghi`}>
      {logs.data.items.length === 0 ? <p className="py-8 text-center text-sm text-muted-foreground">Chưa có hoạt động phù hợp.</p>
        : <div className="space-y-3">{logs.data.items.map(log => <article key={log.id} className="rounded-xl border p-4">
          <div className="flex flex-wrap items-start justify-between gap-2">
            <div><p className="font-semibold">{actionNames[log.action] ?? log.action}</p><p className="mt-1 text-xs text-muted-foreground">{moduleNames[log.module] ?? log.module} · {dateText(log.occurredAt)}</p></div>
            <span className={log.result === 'SUCCESS' ? 'rounded-full bg-emerald-500/10 px-3 py-1 text-xs font-semibold text-emerald-700 dark:text-emerald-300' : 'rounded-full bg-rose-500/10 px-3 py-1 text-xs font-semibold text-rose-700 dark:text-rose-300'}>{log.result === 'SUCCESS' ? 'Thành công' : 'Thất bại'}</span>
          </div>
          <div className="mt-3 grid gap-2 text-sm sm:grid-cols-2">
            <p><span className="text-muted-foreground">Thực hiện:</span> {log.actorName || (log.source === 'GATEWAY' ? 'Cổng thanh toán' : log.source === 'SYSTEM' ? 'Hệ thống' : 'Người dùng')} {log.actorRole && `· ${log.actorRole}`}</p>
            <p className="break-all"><span className="text-muted-foreground">Đối tượng:</span> {log.entityType} {log.entityId && <span className="font-mono text-xs">{log.entityId}</span>}</p>
          </div>
          {(log.changes || log.reason || log.actorUserId) && <details className="mt-3 text-xs"><summary className="cursor-pointer text-primary">Xem chi tiết</summary>
            <div className="mt-2 space-y-2 rounded-lg bg-muted/40 p-3">
              {log.actorUserId && <p className="break-all">Người thao tác: {log.actorUserId}</p>}
              {log.reason && <p>Lý do: {log.reason}</p>}
              {log.changes && <pre className="overflow-x-auto whitespace-pre-wrap break-all">{JSON.stringify(log.changes, null, 2)}</pre>}
            </div></details>}
        </article>)}</div>}
      <div className="mt-4"><Pager page={page} size={pageSize} total={logs.data.totalCount} change={setPage}
        changeSize={size => { setPageSize(size); setPage(1); }} busy={logs.isFetching} /></div>
    </Panel>}
  </div>;
}
