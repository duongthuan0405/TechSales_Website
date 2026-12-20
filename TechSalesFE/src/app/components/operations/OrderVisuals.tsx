import type { ReactNode } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Ban, Check, ClipboardCheck, Clock3, ImageIcon, PackageCheck, ShoppingBag, Truck } from 'lucide-react';
import { productService } from '../../../services/productService';
import { formatCurrency } from '../../../utils/format';
import { ImageWithFallback } from '../figma/ImageWithFallback';
import { cn } from '../ui/utils';
import { StatusBadge } from './OperationsUI';

export const orderTabs = [
  { value: '', label: 'Tất cả', icon: ShoppingBag },
  { value: 'PENDING', label: 'Chờ duyệt', icon: Clock3 },
  { value: 'APPROVED', label: 'Chờ giao hàng', icon: ClipboardCheck },
  { value: 'SHIPPING', label: 'Đang giao', icon: Truck },
  { value: 'DELIVERED', label: 'Đã giao', icon: PackageCheck },
  { value: 'CANCELLED', label: 'Đã hủy', icon: Ban },
];
export const orderMessages: Record<string, string> = {
  PENDING: 'Đơn hàng đang chờ cửa hàng xác nhận.',
  APPROVED: 'Đơn đã được duyệt và đang chuẩn bị giao.',
  SHIPPING: 'Đơn hàng đang trên đường đến người nhận.',
  DELIVERED: 'Đơn hàng đã được giao thành công. Cảm ơn bạn đã mua sắm!',
  CANCELLED: 'Đơn hàng đã hủy. Khoản đã thanh toán sẽ được đối soát để hoàn tiền.',
};

export function OrderProductRow({ item, children, compact = false }: { item: { productId: string; quantity: number; price?: number }; children?: ReactNode; compact?: boolean }) {
  const product = useQuery({ queryKey: ['product', item.productId], queryFn: () => productService.getProductById(item.productId), staleTime: 300000 });
  const image = product.data?.imageUrl || product.data?.images?.[0];
  return <div className="py-5 first:pt-0 last:pb-0">
    <div className={cn('grid grid-cols-[4rem_minmax(0,1fr)] items-start gap-x-3 gap-y-2 sm:gap-4', compact ? 'sm:grid-cols-[4rem_minmax(0,1fr)_auto]' : 'sm:grid-cols-[6rem_minmax(0,1fr)_auto]')}>
      <div className={cn('row-span-2 flex size-16 items-center justify-center overflow-hidden rounded-xl border bg-muted/30 sm:row-span-1', !compact && 'sm:size-24')}>
        {image ? <ImageWithFallback src={image} alt={product.data?.name ?? 'Sản phẩm trong đơn'} loading="lazy" className="size-full object-contain p-2" /> : <ImageIcon className="size-7 text-muted-foreground/40" aria-hidden="true" />}
      </div>
      <div className="min-w-0 flex-1"><p className="break-words font-semibold leading-relaxed">{product.data?.name ?? `Sản phẩm ${item.productId}`}</p>
        <p className="mt-1 text-sm text-muted-foreground">Số lượng: {item.quantity}</p>
        {item.price != null && <p className="mt-2 text-sm text-muted-foreground">{formatCurrency(item.price)} / sản phẩm</p>}
      </div>
      <p className="col-start-2 text-sm font-semibold sm:col-start-3 sm:text-base">{item.price != null ? formatCurrency(item.price * item.quantity) : 'Chờ xác nhận giá'}</p>
    </div>
    {children && <div className="mt-4 space-y-3 sm:ml-28">{children}</div>}
  </div>;
}

export function OrderProgress({ status }: { status: string }) {
  const steps = orderTabs.slice(1, 5).map((step, index) => ({ ...step, label: ['Đặt hàng', 'Đã duyệt', 'Đang giao', 'Đã giao'][index] }));
  const current = steps.findIndex(step => step.value === status);
  return <section className="overflow-hidden rounded-2xl border bg-card shadow-sm" aria-label="Tiến trình đơn hàng">
    <div className="flex flex-wrap items-center justify-between gap-3 border-b bg-muted/25 px-5 py-4"><p className="font-semibold">Tiến trình đơn hàng</p><StatusBadge status={status} context="order" /></div>
    {status === 'CANCELLED' ? <div className="flex items-start gap-3 p-6"><Ban className="mt-0.5 size-6 shrink-0 text-muted-foreground" aria-hidden="true" /><div><p className="font-semibold">Đơn hàng đã được hủy</p><p className="mt-1 text-sm text-muted-foreground">{orderMessages.CANCELLED}</p></div></div>
      : current >= 0 ? <ol className="grid grid-cols-2 gap-y-6 px-4 py-7 sm:grid-cols-4">{steps.map((step, index) => {
        const reached = index <= current;
        const Icon = index < current ? Check : step.icon;
        return <li key={step.value} aria-current={index === current ? 'step' : undefined} className="relative flex flex-col items-center gap-3 text-center">
          {index !== steps.length - 1 && <span aria-hidden="true" className={cn('absolute left-1/2 top-6 hidden h-0.5 w-full sm:block', index < current ? 'bg-emerald-500' : 'bg-border')} />}
          <span className={cn('relative z-10 flex size-12 items-center justify-center rounded-full border-2', reached ? 'border-emerald-500 bg-emerald-50 text-emerald-600 dark:bg-emerald-950' : 'border-border bg-card text-muted-foreground')}><Icon className="size-5" aria-hidden="true" /></span>
          <span className={cn('text-xs sm:text-sm', reached ? 'font-semibold text-emerald-700 dark:text-emerald-300' : 'text-muted-foreground')}>{step.label}</span>
        </li>;
      })}</ol> : <p className="p-6 text-sm text-muted-foreground">Chưa có thông tin tiến trình.</p>}
    {status !== 'CANCELLED' && orderMessages[status] && <p className="border-t bg-muted/20 px-5 py-3 text-sm text-muted-foreground">{orderMessages[status]}</p>}
  </section>;
}
