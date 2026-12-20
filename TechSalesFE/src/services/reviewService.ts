import { Review, ReviewStatus } from '../models/ui_types/review';
import { reviewApi, ReviewRecord } from './operationsService';
import { ApiError } from '../api/apiClient';

const mapReview = (item: ReviewRecord, productId: string): Review => ({
  ...item, productId, userId: item.userId ?? '', userName: item.profile?.fullName ?? item.userName ?? 'Khách hàng',
  userAvatar: item.profile?.avatarUrl ?? item.avatarUrl, comment: item.comment ?? '',
  status: (item.status ?? 'VISIBLE') as ReviewStatus,
});
export const reviewService = {
  getReviewsByProductId: async (productId: string, pageNumber = 1, pageSize = 20) => {
    const page = await reviewApi.list(productId, false, { pageNumber, pageSize });
    return { reviews: page.items.map(item => mapReview(item, productId)), averageRating: page.averageRating ?? 0, totalCount: page.totalCount };
  },
  getAllReviews: async (productId?: string): Promise<Review[]> => {
    if (!productId) throw new ApiError('Vui lòng chọn sản phẩm để quản lý đánh giá.', 400);
    return (await reviewApi.list(productId, true)).items.map(item => mapReview(item, productId));
  },
  submitReview: async (input: { productId: string; ratingStars: number; reviewComment: string; orderId?: string }): Promise<void> => {
    await reviewApi.create(input.productId, input.ratingStars, input.reviewComment);
  },
  moderateReview: async (id: string, status: ReviewStatus): Promise<void> => {
    await reviewApi.moderate(id, status === ReviewStatus.DELETED ? 'delete' : status === ReviewStatus.HIDDEN ? 'hide' : 'show');
  },
  replyToReview: async (id: string, content: string): Promise<void> => { await reviewApi.reply(id, content); },
};
