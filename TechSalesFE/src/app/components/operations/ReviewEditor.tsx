import { useState } from 'react';
import { Star } from 'lucide-react';
import { reviewApi } from '../../../services/operationsService';
import { Button, Field, useOperation } from './OperationsUI';
import { ConfirmDialog } from '../ui/confirm-dialog';

const ratingLabels = ['', 'Chưa tốt', 'Tạm được', 'Bình thường', 'Rất tốt', 'Tuyệt vời'];

export function ReviewEditor({ productId, reviewId, initialRating = 0, initialComment = '', saved }: {
  productId: string; reviewId?: string; initialRating?: number; initialComment?: string; saved?: () => void;
}) {
  const [rating, setRating] = useState(initialRating);
  const [previewRating, setPreviewRating] = useState(0);
  const [comment, setComment] = useState(initialComment);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const task = useOperation();
  const save = async () => {
    if (reviewId) await reviewApi.update(reviewId, rating, comment.trim());
    else await reviewApi.create(productId, rating, comment.trim());
    saved?.();
  };
  return <><form className="space-y-3 rounded border p-4" onSubmit={event => { event.preventDefault(); setConfirmOpen(true); }}>
    <p className="font-medium">{reviewId ? 'Sửa đánh giá của bạn' : 'Đánh giá sản phẩm đã nhận'}</p>
    <p className="text-xs text-muted-foreground">Mỗi tài khoản chỉ có một đánh giá cho mỗi sản phẩm, sau khi có đơn đã giao.</p>
    <fieldset className="rounded-xl border border-amber-200/70 bg-amber-50/60 px-4 py-3 dark:border-amber-900/50 dark:bg-amber-950/20">
      <legend className="px-1 text-sm font-medium">Số sao đánh giá</legend>
      <div className="flex items-center gap-1" onMouseLeave={() => setPreviewRating(0)}>
        {[1, 2, 3, 4, 5].map(star => <button key={star} type="button" disabled={task.busy}
          aria-label={`Chọn ${star} sao`} aria-pressed={rating === star} title={`${star} sao`}
          onClick={() => setRating(star)} onMouseEnter={() => setPreviewRating(star)}
          onFocus={() => setPreviewRating(star)} onBlur={() => setPreviewRating(0)}
          className="rounded-lg p-1 transition-transform hover:scale-110 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-amber-500 disabled:opacity-50">
          <Star className={`size-8 transition-colors ${(previewRating || rating) >= star
            ? 'fill-amber-400 text-amber-500' : 'text-muted-foreground/35'}`} />
        </button>)}
      </div>
      <p className="mt-1 text-sm text-amber-800 dark:text-amber-200" aria-live="polite">
        {previewRating || rating ? `${previewRating || rating}/5 sao · ${ratingLabels[previewRating || rating]}` : 'Chưa chọn số sao'}
      </p>
    </fieldset>
    <Field label="Nội dung (tối đa 2.000 ký tự)"><textarea maxLength={2000} value={comment} onChange={event => setComment(event.target.value)} className="min-h-20 rounded border bg-background p-3" /></Field>
    <Button type="submit" disabled={task.busy || !rating}>{reviewId ? 'Lưu đánh giá' : 'Gửi đánh giá'}</Button>
  </form>
    <ConfirmDialog open={confirmOpen} onOpenChange={setConfirmOpen}
      title={reviewId ? 'Xác nhận cập nhật đánh giá' : 'Xác nhận gửi đánh giá'}
      description={`Gửi đánh giá ${rating}/5 sao cho sản phẩm này? Nội dung sẽ được hiển thị theo quy định của cửa hàng.`}
      confirmText={reviewId ? 'Lưu đánh giá' : 'Gửi đánh giá'} variant="info" busy={task.busy}
      onConfirm={() => task.runAsync(save)} />
  </>;
}
