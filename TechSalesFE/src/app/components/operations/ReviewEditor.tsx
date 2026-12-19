import { useState } from 'react';
import { reviewApi } from '../../../services/operationsService';
import { Button, Choice, Field, useOperation } from './OperationsUI';

export function ReviewEditor({ productId, reviewId, initialRating = 5, initialComment = '', saved }: {
  productId: string; reviewId?: string; initialRating?: number; initialComment?: string; saved?: () => void;
}) {
  const [rating, setRating] = useState(String(initialRating));
  const [comment, setComment] = useState(initialComment);
  const task = useOperation();
  return <form className="space-y-3 rounded border p-4" onSubmit={event => { event.preventDefault(); task.run(async () => {
    if (reviewId) await reviewApi.update(reviewId, Number(rating), comment.trim());
    else await reviewApi.create(productId, Number(rating), comment.trim());
    saved?.();
  }); }}>
    <p className="font-medium">{reviewId ? 'Sửa đánh giá của bạn' : 'Đánh giá sản phẩm đã nhận'}</p>
    <p className="text-xs text-muted-foreground">Mỗi tài khoản chỉ có một đánh giá cho mỗi sản phẩm, sau khi có đơn đã giao.</p>
    <Choice label="Số sao" value={rating} onChange={setRating} required options={[1, 2, 3, 4, 5].map(value => ({ value: String(value), label: `${value} sao` }))} all="Chọn số sao" />
    <Field label="Nội dung (tối đa 2.000 ký tự)"><textarea maxLength={2000} value={comment} onChange={event => setComment(event.target.value)} className="min-h-20 rounded border bg-background p-3" /></Field>
    <Button type="submit" disabled={task.busy || !rating}>{reviewId ? 'Lưu đánh giá' : 'Gửi đánh giá'}</Button>
  </form>;
}
