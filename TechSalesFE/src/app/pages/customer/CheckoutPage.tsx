import { useMemo, useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import { ArrowLeft, CreditCard, MapPin, Package, ShieldCheck, ShoppingBag, TicketPercent } from 'lucide-react';
import { cartService } from '../../../services/cartService';
import { addressService } from '../../../services/addressService';
import { paymentService } from '../../../services/paymentService';
import { orderApi } from '../../../services/operationsService';
import { formatCurrency } from '../../../utils/format';
import { Button, Choice, Field, Input, OperationHeading, Panel, QueryState } from '../../components/operations/OperationsUI';
import { OrderProductRow } from '../../components/operations/OrderVisuals';
import { VoucherModal } from '../../components/customer/VoucherModal';
import { ConfirmDialog } from '../../components/ui/confirm-dialog';

export function CheckoutPage() {
  const location = useLocation(); const navigate = useNavigate(); const cache = useQueryClient();
  const [addressId, setAddress] = useState(''); const [method, setMethod] = useState('');
  const [code, setCode] = useState(''); const [appliedCode, setAppliedCode] = useState(''); const [voucherOpen, setVoucherOpen] = useState(false);
  const [orderConfirmOpen, setOrderConfirmOpen] = useState(false);
  const cart = useQuery({ queryKey: ['cart'], queryFn: cartService.getCart });
  const addresses = useQuery({ queryKey: ['addresses'], queryFn: addressService.getAddresses });
  const methods = useQuery({ queryKey: ['payment-methods'], queryFn: paymentService.getPaymentMethods });
  const requested: { productId: string; quantity: number }[] = location.state?.items ?? [];
  const items = useMemo(() => {
    if (location.state?.fromCart) return (cart.data ?? []).filter(item => !requested.length || requested.some(selected => selected.productId === item.productId)).map(item => ({ productId: item.productId, quantity: item.quantity }));
    return (requested.length ? requested : cart.data ?? []).map(item => ({ productId: item.productId, quantity: item.quantity }));
  }, [cart.data, location.state]);
  const selectedAddress = addressId || addresses.data?.find(item => item.isDefault)?.id || addresses.data?.[0]?.id || '';
  const input = { items, addressId: selectedAddress, voucherCode: appliedCode || undefined };
  const preview = useQuery({ queryKey: ['checkout-preview-live', input], queryFn: () => orderApi.preview(input), enabled: !!selectedAddress && items.length > 0, retry: false });
  const create = useMutation({ mutationFn: () => orderApi.create({ ...input, transactionMethodId: method }),
    onSuccess: async result => {
      await cache.invalidateQueries({ queryKey: ['cart'] });
      await cache.invalidateQueries({ queryKey: ['orders-live'] });
      if (result.warning) toast.warning(result.warning);
      if (result.paymentWarning) toast.warning(result.paymentWarning);
      toast.success('Đặt hàng thành công.');
      navigate(`/customer/orders/${result.orderId}`, { replace: true });
    }, onError: (error: Error) => toast.error(error.message),
  });
  return <div className="mx-auto max-w-6xl space-y-6"><Link to="/customer/cart" className="inline-flex items-center gap-2 text-sm text-muted-foreground hover:text-primary"><ArrowLeft className="size-4" aria-hidden="true" />Quay lại giỏ hàng</Link><OperationHeading icon={ShoppingBag} title="Đặt hàng" description="Kiểm tra sản phẩm và chọn cách nhận hàng của bạn." />
    <QueryState query={cart} /><QueryState query={addresses} /><QueryState query={methods} />
    {!items.length && !cart.isPending && <p>Chưa chọn sản phẩm. <Link className="underline" to="/customer/cart">Về giỏ hàng</Link></p>}
    <div className="grid items-start gap-6 lg:grid-cols-[minmax(0,1fr)_23rem]"><div className="min-w-0 space-y-5">
    <Panel title="Sản phẩm" icon={Package} action={<span className="rounded-full bg-muted px-3 py-1 text-xs font-medium text-muted-foreground">{items.reduce((total, item) => total + item.quantity, 0)} sản phẩm</span>}><div className="divide-y">{items.map(item => <OrderProductRow compact key={item.productId} item={{ ...item, price: !preview.error && !preview.isFetching ? preview.data?.items?.find(line => line.productId === item.productId)?.price : undefined }} />)}</div></Panel>
    <Panel title="Giao hàng" icon={MapPin}><Choice label="Địa chỉ nhận hàng" value={selectedAddress} onChange={setAddress} all="Chọn địa chỉ" options={addresses.data?.map(item => ({ value: item.id, label: `${item.detail}, ${item.ward}, ${item.province}` })) ?? []} />
      <Button asChild variant="outline"><Link to="/customer/addresses">Thêm hoặc sửa địa chỉ</Link></Button></Panel>
    <Panel title="Mã giảm giá" icon={TicketPercent}><div className="flex flex-wrap items-end gap-3"><Field label="Mã voucher"><Input placeholder="Nhập mã giảm giá" value={code} onChange={e => setCode(e.target.value.toUpperCase())} /></Field>
      <Button variant="success" disabled={create.isPending} onClick={() => setAppliedCode(code.trim())}>Áp dụng</Button><Button variant="outline" onClick={() => setVoucherOpen(true)}>Chọn voucher</Button>
      {appliedCode && <Button variant="ghost" className="text-rose-600 hover:bg-rose-500/10 hover:text-rose-700 dark:text-rose-400" onClick={() => { setAppliedCode(''); setCode(''); }}>Gỡ mã {appliedCode}</Button>}</div></Panel>
    </div><aside className="min-w-0 space-y-5 lg:sticky lg:top-6">
    <QueryState query={{ ...preview, isPending: preview.isPending && !!selectedAddress && items.length > 0 }} />
    <Panel title="Thanh toán" icon={CreditCard}>
    {preview.data && <dl className="space-y-3 text-sm"><div className="flex justify-between gap-3"><dt className="text-muted-foreground">Tiền hàng</dt><dd>{formatCurrency(preview.data.totalProductAmount)}</dd></div><div className="flex justify-between gap-3"><dt className="text-muted-foreground">Phí giao hàng</dt><dd>{formatCurrency(preview.data.shippingFee)}</dd></div><div className="flex justify-between gap-3"><dt className="text-muted-foreground">Giảm giá</dt><dd className="text-emerald-700 dark:text-emerald-400">−{formatCurrency(preview.data.discountAmount)}</dd></div><div className="flex items-baseline justify-between gap-3 border-t pt-4"><dt className="font-semibold">Tổng thanh toán</dt><dd className="text-2xl font-bold tracking-tight text-primary">{formatCurrency(preview.data.totalAmount)}</dd></div></dl>}
    <Choice label="Phương thức thanh toán" value={method} onChange={setMethod} all="Chọn phương thức" options={methods.data?.map(item => ({ value: item.id, label: item.name })) ?? []} />
    <Button variant="success" className="h-11 w-full rounded-xl font-semibold" disabled={create.isPending || !preview.data || preview.isFetching || !!preview.error || !method || !items.length} onClick={() => setOrderConfirmOpen(true)}>{create.isPending ? 'Đang tạo đơn…' : 'Xác nhận đặt hàng'}</Button>
    <p className="flex items-start gap-2 text-xs leading-relaxed text-muted-foreground"><ShieldCheck className="mt-0.5 size-4 shrink-0 text-emerald-600" aria-hidden="true" />Kiểm tra giá, tồn kho và ưu đãi trước khi xác nhận. Nếu chọn online, bạn có thể thanh toán tại chi tiết đơn sau khi đặt hàng.</p>
    </Panel></aside></div>
    <VoucherModal isOpen={voucherOpen} onClose={() => setVoucherOpen(false)} currentTotal={preview.data?.totalProductAmount ?? 0} onSelect={voucher => { setCode(voucher.code); setAppliedCode(voucher.code); setVoucherOpen(false); }} />
    <ConfirmDialog open={orderConfirmOpen} onOpenChange={setOrderConfirmOpen}
      title="Xác nhận đặt hàng"
      description={`Đặt ${items.reduce((total, item) => total + item.quantity, 0)} sản phẩm với tổng tiền ${formatCurrency(preview.data?.totalAmount ?? 0)} bằng ${methods.data?.find(item => item.id === method)?.name ?? 'phương thức đã chọn'}?`}
      confirmText="Đặt hàng" variant="success" busy={create.isPending}
      onConfirm={() => create.mutateAsync()} />
  </div>;
}
