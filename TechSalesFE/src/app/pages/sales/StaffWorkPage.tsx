import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { ShoppingCart, PackageOpen, Wrench, Wallet, Banknote, RefreshCw, ArrowRight } from 'lucide-react';
import { staffWorkService, StaffWorkOverview } from '../../../services/staffWorkService';
import { Button, QueryState } from '../../components/operations/OperationsUI';

const groups = [
  { title: 'Đơn hàng', icon: ShoppingCart, path: 'orders', description: 'Duyệt đơn, chuẩn bị hàng và theo dõi giao nhận.', items: [
    { label: 'Chờ duyệt', status: 'PENDING', count: (data: StaffWorkOverview) => data.orders.pending },
    { label: 'Đã duyệt, chờ giao', status: 'APPROVED', count: (data: StaffWorkOverview) => data.orders.approved },
    { label: 'Đang giao, cần theo dõi', status: 'SHIPPING', count: (data: StaffWorkOverview) => data.orders.shipping },
  ] },
  { title: 'Trả hàng', icon: PackageOpen, path: 'returns', description: 'Kiểm tra thiết bị, xử lý hàng nhận lại và hoàn tất phiếu.', items: [
    { label: 'Chờ kiểm tra và duyệt', status: 'CHECKING', count: (data: StaffWorkOverview) => data.returns.checking },
    { label: 'Đang xử lý kho / bàn giao / hoàn tất', status: 'PROCESSING', count: (data: StaffWorkOverview) => data.returns.processing },
  ] },
  { title: 'Bảo hành & sửa chữa', icon: Wrench, path: 'repairs', description: 'Theo dõi theo phiếu; một phiếu có thể có nhiều máy.', items: [
    { label: 'Chờ kiểm tra / báo giá / khách đồng ý', status: 'CHECKING', count: (data: StaffWorkOverview) => data.repairs.checking },
    { label: 'Đang sửa chữa', status: 'IN_PROGRESS', count: (data: StaffWorkOverview) => data.repairs.inProgress },
    { label: 'Chờ thu tiền và bàn giao', status: 'READY_FOR_PICKUP', count: (data: StaffWorkOverview) => data.repairs.readyForPickup },
  ] },
  { title: 'Thanh toán', icon: Wallet, path: 'payments', description: 'Mở giao dịch để thu tiền mặt hoặc theo dõi chuyển khoản.', items: [
    { label: 'Giao dịch đang chờ xử lý', status: 'PENDING', count: (data: StaffWorkOverview) => data.payments.pending },
  ] },
  { title: 'Hoàn tiền', icon: Banknote, path: 'refunds', description: 'Đối chiếu và xác nhận sau khi thực chi cho khách.', items: [
    { label: 'Phiếu hoàn tiền chờ thực chi', status: 'PENDING', count: (data: StaffWorkOverview) => data.refunds.pending },
  ] },
];

export function StaffWorkPage() {
  const overview = useQuery({ queryKey: ['staff-work-overview'], queryFn: staffWorkService.getOverview, refetchInterval: 60000 });
  return <div className="space-y-6">
    <div className="flex flex-wrap items-center justify-between gap-3"><div>
      <h1 className="text-2xl font-bold">Công việc cần xử lý</h1>
      <p className="mt-1 text-sm text-muted-foreground">Chọn một công việc để đến danh sách xử lý. Số lượng được hệ thống cập nhật mỗi phút.</p>
    </div><Button variant="outline" disabled={overview.isFetching} onClick={() => overview.refetch()}><RefreshCw className="mr-2 h-4 w-4" />Tải lại công việc</Button></div>
    <QueryState query={overview} />
    <div className="grid items-start gap-5 lg:grid-cols-2">{groups.map(group => <section key={group.path} className="overflow-hidden rounded-xl border bg-card">
      <div className="flex items-start gap-3 border-b bg-muted/30 p-5"><div className="rounded-lg bg-primary/10 p-2 text-primary"><group.icon className="h-5 w-5" aria-hidden="true" /></div>
        <div><h2 className="text-lg font-semibold">{group.title}</h2><p className="mt-1 text-sm text-muted-foreground">{group.description}</p></div>
      </div><div className="divide-y">{group.items.map(item => <Link key={item.status} to={`/sales/${group.path}?status=${item.status}`}
        className="flex items-center gap-3 px-5 py-4 transition-colors hover:bg-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-inset focus-visible:ring-ring">
        <span className="min-w-0 flex-1 text-sm font-medium">{item.label}</span>
        <span className="min-w-10 rounded-lg bg-primary/10 px-3 py-1 text-center text-lg font-bold tabular-nums text-primary">
          {overview.error ? '—' : overview.data ? item.count(overview.data).toLocaleString('vi-VN') : '…'}
        </span><ArrowRight className="h-4 w-4 shrink-0 text-muted-foreground" aria-hidden="true" />
      </Link>)}</div>
    </section>)}</div>
  </div>;
}
