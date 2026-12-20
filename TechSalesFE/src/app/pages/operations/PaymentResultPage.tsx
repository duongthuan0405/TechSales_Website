import { useQuery } from '@tanstack/react-query';
import { CircleCheck, CircleX, Clock3, RefreshCw } from 'lucide-react';
import { Link, useSearchParams } from 'react-router';
import { financeApi } from '../../../services/operationsService';
import { formatCurrency } from '../../../utils/format';
import { useAuth } from '../../context/AuthContext';
import { Button } from '../../components/ui/button';
import { StatusBadge } from '../../components/operations/OperationsUI';

const isGuid = (value: string) => /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(value);

export function PaymentResultPage() {
  const { user } = useAuth();
  const [params] = useSearchParams();
  const gatewayReference = params.get('vnp_TxnRef') ?? '';
  const paymentId = params.get('paymentId') ?? (/^[0-9a-f]{32}$/i.test(gatewayReference)
    ? `${gatewayReference.slice(0, 8)}-${gatewayReference.slice(8, 12)}-${gatewayReference.slice(12, 16)}-${gatewayReference.slice(16, 20)}-${gatewayReference.slice(20)}` : '');
  const validId = isGuid(paymentId);
  const payment = useQuery({
    queryKey: ['payment-return-result', paymentId],
    enabled: !!user && validId,
    queryFn: () => financeApi.payment(paymentId),
    refetchInterval: query => query.state.data?.status === 'PENDING' ? 3000 : false,
    retry: false,
  });
  const status = payment.data?.status;
  const successful = status === 'SUCCESS';
  const failed = status === 'FAILED' || status === 'CANCELLED';
  const Icon = successful ? CircleCheck : failed ? CircleX : Clock3;
  const base = user?.role === 'Staff' ? '/sales'
    : user?.role === 'Business Admin' ? '/business'
    : user?.role === 'Technical Admin' ? '/technical' : '/customer';
  const referenceId = payment.data?.type === 'REPAIR' ? payment.data.repairRequestId : payment.data?.orderId;
  const referencePath = referenceId
    ? `${base}/${payment.data?.type === 'REPAIR' ? 'repairs' : 'orders'}/${referenceId}` : null;

  return <main className="mx-auto flex min-h-[65vh] max-w-2xl items-center justify-center p-4">
    <section className="w-full space-y-5 rounded-2xl border bg-card p-7 text-center shadow-sm" aria-live="polite">
      <span className={`mx-auto flex size-16 items-center justify-center rounded-full ${successful ? 'bg-emerald-500/10 text-emerald-600' : failed ? 'bg-rose-500/10 text-rose-600' : 'bg-amber-500/10 text-amber-600'}`}>
        <Icon className="size-9" aria-hidden="true" />
      </span>
      <h1 className="text-2xl font-bold">{!user ? 'Đăng nhập để xem kết quả thanh toán'
        : !validId ? 'Không xác định được giao dịch thanh toán'
        : payment.isPending ? 'Đang kiểm tra thanh toán'
        : payment.isError ? 'Chưa đọc được kết quả thanh toán'
        : successful ? 'Thanh toán thành công'
        : failed ? 'Thanh toán chưa thành công' : 'Đang xác nhận thanh toán'}</h1>
      <p className="text-sm leading-relaxed text-muted-foreground">{successful
        ? 'Hệ thống đã ghi nhận khoản thanh toán. Bạn có thể xem lại đơn hàng hoặc phiếu sửa chữa.'
        : failed ? 'Giao dịch đã thất bại hoặc bị hủy. Bạn có thể quay lại để chọn cách thanh toán phù hợp.'
        : 'Kết quả chỉ được xác nhận sau khi hệ thống đối soát với VNPay. Vui lòng tải lại nếu trạng thái chưa cập nhật.'}</p>
      {payment.data && <div className="space-y-2 rounded-xl bg-muted/40 p-4 text-left text-sm">
        <div className="flex flex-wrap items-center justify-between gap-2"><span>Trạng thái</span><StatusBadge status={status} context="payment" /></div>
        <div className="flex justify-between gap-2"><span>Số tiền</span><strong>{formatCurrency(payment.data.amount)}</strong></div>
        <p className="break-all font-mono text-xs text-muted-foreground">Mã giao dịch: {paymentId}</p>
      </div>}
      <div className="flex flex-wrap justify-center gap-3">
        {!user && <Button asChild><Link to="/auth/login">Đăng nhập</Link></Button>}
        {user && validId && <Button variant="outline" disabled={payment.isFetching} onClick={() => payment.refetch()}><RefreshCw className="size-4" aria-hidden="true" />Tải lại trạng thái</Button>}
        {referencePath && <Button asChild><Link to={referencePath}>Xem {payment.data?.type === 'REPAIR' ? 'phiếu sửa chữa' : 'đơn hàng'}</Link></Button>}
        {user && !referencePath && <Button asChild variant="outline"><Link to={`${base}/orders`}>Xem đơn hàng</Link></Button>}
        <Button asChild variant="outline"><Link to={base}>Về trang chính</Link></Button>
      </div>
    </section>
  </main>;
}
