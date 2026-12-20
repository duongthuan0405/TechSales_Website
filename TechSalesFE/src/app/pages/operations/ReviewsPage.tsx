import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Star } from 'lucide-react';
import { reviewApi, ReviewRecord } from '../../../services/operationsService';
import { productService } from '../../../services/productService';
import { Button, Choice, Field, Input, Panel, Pager, QueryState, StatusBadge, dateText, useOperation } from '../../components/operations/OperationsUI';
import { ReviewEditor } from '../../components/operations/ReviewEditor';
import { useAuth } from '../../context/AuthContext';
import { ProductName } from './OrdersPage';
import { ConfirmDialog } from '../../components/ui/confirm-dialog';

export function ReviewsPage() {
  const [keyword, setKeyword] = useState(''); const [productId, setProductId] = useState('');
  const [productPage, setProductPage] = useState(1);
  const [productPageSize, setProductPageSize] = useState(20);
  const products = useQuery({ queryKey: ['review-products', keyword, productPage, productPageSize],
    queryFn: () => productService.getAdminProducts({ keyword, pageNumber: productPage, pageSize: productPageSize }) });
  return <div className="space-y-5"><h1 className="text-2xl font-bold">Quản lý đánh giá</h1>
    <Panel title="Bộ lọc sản phẩm"><div className="space-y-4">
      <div className="grid gap-3 md:grid-cols-2"><Field label="Tìm sản phẩm"><Input value={keyword} onChange={event => { setKeyword(event.target.value); setProductPage(1); setProductId(''); }} placeholder="Tên sản phẩm" /></Field>
      <Choice label="Sản phẩm" value={productId} onChange={setProductId} options={products.data?.items.map(item => ({ value: item.id, label: item.name })) ?? []} all="Tất cả sản phẩm" /></div>
      <QueryState query={products} />
      {products.data && <Pager page={productPage} size={productPageSize} total={products.data.totalCount}
        change={value => { setProductPage(value); setProductId(''); }}
        changeSize={size => { setProductPageSize(size); setProductPage(1); setProductId(''); }} busy={products.isFetching} />}
    </div></Panel>
    <ProductReviews key={productId || 'all'} productId={productId} management />
  </div>;
}
export function ProductReviews({ productId, management = false }: { productId: string; management?: boolean }) {
  const [page, setPage] = useState(1); const [status, setStatus] = useState(''); const [rating, setRating] = useState('');
  const [pageSize, setPageSize] = useState(20);
  const { user } = useAuth();
  const reviews = useQuery({ queryKey: ['reviews-live', productId, management, page, pageSize, status, rating, user?.id],
    queryFn: () => reviewApi.list(productId, management, { pageNumber: page, pageSize, status: management ? status : undefined, rating: management ? rating : undefined }) });
  const own = reviews.data?.items.find(item => item.isMine);
  return <div className="space-y-4">{management && <Panel title="Lọc đánh giá"><div className="grid gap-3 md:grid-cols-2">
    <Choice label="Trạng thái" value={status} onChange={value => { setStatus(value); setPage(1); }} options={['VISIBLE', 'HIDDEN', 'DELETED']} all="Tất cả trạng thái" />
    <div className="space-y-1.5"><p className="text-sm font-medium">Số sao</p><div className="flex flex-wrap gap-1.5">
      <button type="button" aria-pressed={!rating} onClick={() => { setRating(''); setPage(1); }}
        className={`rounded-lg border px-2.5 py-2 text-xs font-medium transition-colors ${!rating ? 'border-amber-400 bg-amber-50 text-amber-900 dark:bg-amber-950/30 dark:text-amber-200' : 'hover:bg-muted'}`}>Tất cả</button>
      {[1, 2, 3, 4, 5].map(value => <button key={value} type="button" aria-label={`Lọc đánh giá ${value} sao`}
        aria-pressed={rating === String(value)} onClick={() => { setRating(String(value)); setPage(1); }}
        className={`inline-flex items-center gap-1 rounded-lg border px-2.5 py-2 text-xs font-medium transition-colors ${rating === String(value) ? 'border-amber-400 bg-amber-50 text-amber-900 dark:bg-amber-950/30 dark:text-amber-200' : 'hover:bg-muted'}`}>
        <Star className="size-3.5 fill-amber-400 text-amber-500" />{value}
      </button>)}
    </div></div>
  </div></Panel>}<QueryState query={reviews} />
    {management && reviews.data && <p className="text-sm text-muted-foreground">{reviews.data.totalCount} đánh giá · Mới nhất trước</p>}
    {!management && reviews.data && <p>{reviews.data.totalCount} đánh giá · Trung bình {reviews.data.averageRating ?? 0}/5 sao</p>}
    {reviews.data?.items.map(review => <ReviewCard key={review.id} review={review} productId={productId || review.productId || ''} management={management} showProduct={management && !productId} />)}
    {reviews.data?.items.length === 0 && <p>Chưa có đánh giá phù hợp.</p>}
    {reviews.data && <Pager page={page} size={pageSize} total={reviews.data.totalCount} change={setPage}
      changeSize={size => { setPageSize(size); setPage(1); }} busy={reviews.isFetching} />}
    {!management && user?.role === 'Customer' && page === 1 && reviews.data && !own && <ReviewEditor productId={productId} />}
  </div>;
}
function ReviewCard({ review, productId, management, showProduct = false }: { review: ReviewRecord; productId: string; management: boolean; showProduct?: boolean }) {
  const [editing, setEditing] = useState(false); const [reply, setReply] = useState(''); const task = useOperation();
  const [confirmAction, setConfirmAction] = useState<{ title: string; description: string; confirmText: string; variant: 'info' | 'destructive'; run: () => Promise<unknown> } | null>(null);
  return <Panel title={`${review.profile?.fullName ?? review.userName ?? 'Khách hàng'} · ${review.rating}/5 sao`}
    action={review.status && <StatusBadge status={review.status} className={review.status === 'HIDDEN' ? 'ring-2 ring-amber-400/60' : undefined} />}>
    {showProduct && review.productId && <p className="text-sm font-medium text-primary">Sản phẩm: <ProductName id={review.productId} /></p>}
    <p className="whitespace-pre-wrap">{review.comment}</p><p className="text-xs text-muted-foreground">{dateText(review.createdAt)}{review.isMine && ' · Đánh giá của bạn'}</p>
    {review.responses?.map(response => <div key={response.id} className="ml-4 rounded bg-muted p-3 text-sm"><p className="font-medium">{response.userName}</p><p className="whitespace-pre-wrap">{response.content}</p></div>)}
    {review.isMine && <Button variant="outline" onClick={() => setEditing(value => !value)}>Sửa đánh giá</Button>}
    {editing && <ReviewEditor productId={productId} reviewId={review.id} initialRating={review.rating} initialComment={review.comment} saved={() => setEditing(false)} />}
    {management && review.status !== 'DELETED' && <><div className="flex gap-2">
      <Button variant="outline" disabled={task.busy} onClick={() => setConfirmAction({ title: review.status === 'HIDDEN' ? 'Xác nhận hiện đánh giá' : 'Xác nhận ẩn đánh giá', description: review.status === 'HIDDEN' ? 'Đánh giá này sẽ xuất hiện lại với khách hàng.' : 'Đánh giá này sẽ không còn hiển thị cho khách hàng.', confirmText: review.status === 'HIDDEN' ? 'Hiện đánh giá' : 'Ẩn đánh giá', variant: 'info', run: () => reviewApi.moderate(review.id, review.status === 'HIDDEN' ? 'show' : 'hide') })}>{review.status === 'HIDDEN' ? 'Hiện đánh giá' : 'Ẩn đánh giá'}</Button>
      <Button variant="destructive" disabled={task.busy} onClick={() => setConfirmAction({ title: 'Xác nhận xóa đánh giá', description: 'Xóa đánh giá này khỏi danh sách quản lý?', confirmText: 'Xóa đánh giá', variant: 'destructive', run: () => reviewApi.moderate(review.id, 'delete') })}>Xóa</Button>
    </div><form className="flex gap-2" onSubmit={event => { event.preventDefault(); setConfirmAction({ title: 'Xác nhận gửi phản hồi', description: 'Phản hồi này sẽ được gửi tới khách hàng và hiển thị cùng đánh giá.', confirmText: 'Gửi phản hồi', variant: 'info', run: async () => { await reviewApi.reply(review.id, reply.trim()); setReply(''); } }); }}>
      <Input aria-label="Phản hồi của cửa hàng" required maxLength={2000} value={reply} onChange={e => setReply(e.target.value)} placeholder="Phản hồi của cửa hàng" /><Button disabled={task.busy || !reply.trim()}>Gửi phản hồi</Button>
    </form></>}
    <ConfirmDialog open={confirmAction !== null} onOpenChange={open => { if (!open) setConfirmAction(null); }}
      title={confirmAction?.title ?? ''} description={confirmAction?.description ?? ''}
      confirmText={confirmAction?.confirmText} variant={confirmAction?.variant} busy={task.busy}
      onConfirm={() => confirmAction ? task.runAsync(confirmAction.run) : Promise.resolve()} />
  </Panel>;
}
