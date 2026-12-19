import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { reviewApi, ReviewRecord } from '../../../services/operationsService';
import { productService } from '../../../services/productService';
import { Button, Choice, Field, Input, Panel, Pager, QueryState, dateText, statusText, useOperation } from '../../components/operations/OperationsUI';
import { ReviewEditor } from '../../components/operations/ReviewEditor';
import { useAuth } from '../../context/AuthContext';
import { ProductName } from './OrdersPage';

export function ReviewsPage() {
  const [keyword, setKeyword] = useState(''); const [productId, setProductId] = useState('');
  const [productPage, setProductPage] = useState(1);
  const products = useQuery({ queryKey: ['review-products', keyword, productPage], queryFn: () => productService.getAdminProducts({ keyword, pageNumber: productPage, pageSize: 20 }) });
  return <div className="space-y-5"><h1 className="text-2xl font-bold">Quản lý đánh giá</h1>
    <Panel title="Bộ lọc sản phẩm"><div className="space-y-4">
      <div className="grid gap-3 md:grid-cols-2"><Field label="Tìm sản phẩm"><Input value={keyword} onChange={event => { setKeyword(event.target.value); setProductPage(1); setProductId(''); }} placeholder="Tên sản phẩm" /></Field>
      <Choice label="Sản phẩm" value={productId} onChange={setProductId} options={products.data?.items.map(item => ({ value: item.id, label: item.name })) ?? []} all="Tất cả sản phẩm" /></div>
      <QueryState query={products} />
      {products.data && products.data.totalCount > 20 && <Pager page={productPage} total={products.data.totalCount} change={value => { setProductPage(value); setProductId(''); }} busy={products.isFetching} />}
    </div></Panel>
    <ProductReviews key={productId || 'all'} productId={productId} management />
  </div>;
}
export function ProductReviews({ productId, management = false }: { productId: string; management?: boolean }) {
  const [page, setPage] = useState(1); const [status, setStatus] = useState(''); const [rating, setRating] = useState('');
  const { user } = useAuth();
  const reviews = useQuery({ queryKey: ['reviews-live', productId, management, page, status, rating, user?.id],
    queryFn: () => reviewApi.list(productId, management, { pageNumber: page, pageSize: 20, status: management ? status : undefined, rating: management ? rating : undefined }) });
  const own = reviews.data?.items.find(item => item.isMine);
  return <div className="space-y-4">{management && <Panel title="Lọc đánh giá"><div className="grid gap-3 md:grid-cols-2">
    <Choice label="Trạng thái" value={status} onChange={value => { setStatus(value); setPage(1); }} options={['VISIBLE', 'HIDDEN', 'DELETED']} all="Tất cả trạng thái" />
    <Choice label="Số sao" value={rating} onChange={value => { setRating(value); setPage(1); }} options={[1, 2, 3, 4, 5].map(value => ({ value: String(value), label: `${value} sao` }))} all="Tất cả số sao" />
  </div></Panel>}<QueryState query={reviews} />
    {management && reviews.data && <p className="text-sm text-muted-foreground">{reviews.data.totalCount} đánh giá · Mới nhất trước</p>}
    {!management && reviews.data && <p>{reviews.data.totalCount} đánh giá · Trung bình {reviews.data.averageRating ?? 0}/5 sao</p>}
    {reviews.data?.items.map(review => <ReviewCard key={review.id} review={review} productId={productId || review.productId || ''} management={management} showProduct={management && !productId} />)}
    {reviews.data?.items.length === 0 && <p>Chưa có đánh giá phù hợp.</p>}
    {reviews.data && <Pager page={page} total={reviews.data.totalCount} change={setPage} busy={reviews.isFetching} />}
    {!management && user?.role === 'Customer' && page === 1 && reviews.data && !own && <ReviewEditor productId={productId} />}
  </div>;
}
function ReviewCard({ review, productId, management, showProduct = false }: { review: ReviewRecord; productId: string; management: boolean; showProduct?: boolean }) {
  const [editing, setEditing] = useState(false); const [reply, setReply] = useState(''); const task = useOperation();
  return <Panel title={`${review.profile?.fullName ?? review.userName ?? 'Khách hàng'} · ${review.rating}/5 sao`}>
    {showProduct && review.productId && <p className="text-sm font-medium text-primary">Sản phẩm: <ProductName id={review.productId} /></p>}
    <p className="whitespace-pre-wrap">{review.comment}</p><p className="text-xs text-muted-foreground">{dateText(review.createdAt)} {review.status && `· ${statusText(review.status)}`}{review.isMine && ' · Đánh giá của bạn'}</p>
    {review.responses?.map(response => <div key={response.id} className="ml-4 rounded bg-muted p-3 text-sm"><p className="font-medium">{response.userName}</p><p className="whitespace-pre-wrap">{response.content}</p></div>)}
    {review.isMine && <Button variant="outline" onClick={() => setEditing(value => !value)}>Sửa đánh giá</Button>}
    {editing && <ReviewEditor productId={productId} reviewId={review.id} initialRating={review.rating} initialComment={review.comment} saved={() => setEditing(false)} />}
    {management && review.status !== 'DELETED' && <><div className="flex gap-2">
      <Button variant="outline" disabled={task.busy} onClick={() => task.run(() => reviewApi.moderate(review.id, review.status === 'HIDDEN' ? 'show' : 'hide'))}>{review.status === 'HIDDEN' ? 'Hiện đánh giá' : 'Ẩn đánh giá'}</Button>
      <Button variant="destructive" disabled={task.busy} onClick={() => { if (window.confirm('Xóa đánh giá này?')) task.run(() => reviewApi.moderate(review.id, 'delete')); }}>Xóa</Button>
    </div><form className="flex gap-2" onSubmit={event => { event.preventDefault(); task.run(async () => { await reviewApi.reply(review.id, reply.trim()); setReply(''); }); }}>
      <Input aria-label="Phản hồi của cửa hàng" required maxLength={2000} value={reply} onChange={e => setReply(e.target.value)} placeholder="Phản hồi của cửa hàng" /><Button disabled={task.busy || !reply.trim()}>Gửi phản hồi</Button>
    </form></>}
  </Panel>;
}
