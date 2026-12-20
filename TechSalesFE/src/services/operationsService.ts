import api from '../api/apiClient';

export interface Page<T> { items: T[]; totalCount: number; pageNumber: number; pageSize: number }
export type Filters = Record<string, string | number | undefined>;
export const queryString = (filters: Filters = {}) => {
  const query = new URLSearchParams();
  Object.entries(filters).forEach(([key, value]) => { if (value !== undefined && value !== '') query.set(key, String(value)); });
  return query.size ? `?${query}` : '';
};
const id = encodeURIComponent;
export interface OrderLine { productId: string; price: number; quantity: number; serialNumbers?: string[] }
export interface OrderRecord {
  id: string; userId?: string; status: string; totalProductAmount: number; shippingFee: number;
  discountAmount: number; totalAmount: number; shippingAddressSnapshot?: string; createdAt: string;
  items: OrderLine[];
  approvedBy?: string; approvedAt?: string; shippedBy?: string; shippedAt?: string;
  shippingNote?: string | null;
  deliveredBy?: string; deliveredAt?: string; cancelledBy?: string; cancelledAt?: string;
}
export interface CheckoutInput { items: { productId: string; quantity: number }[]; addressId: string; voucherCode?: string; transactionMethodId?: string }
export interface CheckoutQuote { items: OrderLine[]; shippingAddressSnapshot: string; totalProductAmount: number; shippingFee: number; discountAmount: number; totalAmount: number }
export interface CreatedOrder extends CheckoutQuote { orderId: string; status: string; cartUpdated: boolean; warning?: string; paymentInitialized: boolean; paymentWarning?: string; paymentId?: string }
export interface PaymentRecord { id: string; type: string; orderId?: string; repairRequestId?: string; transactionMethodId: string; status: string; amount: number; transactionRef?: string; failureReason?: string; createdAt: string; completedAt?: string }
export interface PaymentPage extends Page<PaymentRecord> { overallStatus?: string | null }
export interface RefundRecord { id: string; orderId?: string; returnTicketId?: string; type: string; status: string; amount: number; refundTransactionRef?: string; confirmedBy?: string; completedAt?: string; createdAt: string }
export type PaymentReference = 'ORDER' | 'REPAIR';
export const orderApi = {
  list: (management: boolean, filters: Filters = {}) => api.get<Page<OrderRecord>>(`/api/orders/${management ? 'management' : 'my'}${queryString(filters)}`),
  detail: (management: boolean, orderId: string) => api.get<OrderRecord>(`/api/orders/${management ? 'management' : 'my'}/${id(orderId)}`),
  preview: (input: CheckoutInput) => api.post<CheckoutQuote>('/api/orders/checkout/preview', input),
  create: (input: CheckoutInput) => api.post<CreatedOrder>('/api/orders', input),
  cancelMine: (orderId: string) => api.post(`/api/orders/my/${id(orderId)}/cancel`),
  suggestions: (orderId: string) => api.get<{ orderId: string; units: { productId: string; serialNumber: string }[] }>(`/api/orders/management/${id(orderId)}/serial-suggestions`),
  approve: (orderId: string, units: { productId: string; serialNumber: string }[]) => api.post(`/api/orders/management/${id(orderId)}/approve`, { units }),
  advance: (orderId: string, action: 'ship' | 'deliver' | 'cancel', body?: { shippingNote?: string | null }) => api.post(`/api/orders/management/${id(orderId)}/${action}`, body),
};
export const financeApi = {
  payments: (management: boolean, filters: Filters = {}) => api.get<PaymentPage>(`/api/${management ? 'admin/' : ''}payments${queryString(filters)}`),
  payment: (paymentId: string) => api.get<PaymentRecord>(`/api/payments/${id(paymentId)}`),
  create: (management: boolean, type: PaymentReference, refId: string, transactionMethodId: string) => api.post<{ paymentId: string }>(`/api/${management ? 'admin/' : ''}payments`, { type, refId, transactionMethodId }),
  replace: (management: boolean, type: PaymentReference, refId: string, transactionMethodId: string) => api.post<{ paymentId: string }>(`/api/${management ? 'admin/' : ''}payments/replace`, { type, refId, transactionMethodId }),
  checkout: (management: boolean, type: PaymentReference, refId: string, transactionMethodId?: string) => api.post<{ paymentId: string; paymentUrl: string }>(`/api/${management ? 'admin/' : ''}payments/checkout/by-ref`, { type, refId, ...(management && transactionMethodId ? { transactionMethodId } : {}) }),
  confirmCash: (paymentId: string) => api.post(`/api/admin/payments/${id(paymentId)}/confirm-cash`),
  refunds: async (filters: Filters = {}) => (await api.get<{ page: Page<RefundRecord> }>(`/api/admin/refunds${queryString(filters)}`)).page,
  myRefunds: (orderId: string) => api.get<RefundRecord[]>(`/api/refunds/my${queryString({ orderId })}`),
  createReturnRefund: (ticketId: string) => api.post(`/api/admin/refunds/returns/${id(ticketId)}`),
  confirmRefund: (refundId: string, reference: string) => api.post(`/api/admin/refunds/${id(refundId)}/confirm-manual`, { reference }),
};
export interface DeviceLookup { productId: string; serialNumber: string; orderedAt?: string; orderId?: string; customerId?: string; orderStatus?: string; canReturn: boolean; canRepair: boolean; blockingReason?: string; holdingTickets: { ticketId: string; ticketType: string }[] }
export interface TicketItem {
  id: string; orderId?: string; productId: string; serialNumber: string; status?: string;
  decision?: string; checkingDescription?: string; refundAmount?: number; stockDisposition?: string;
  inventoryProcessedAt?: string; returnedToCustomerAt?: string; problemDescription?: string; receivedCondition?: string;
  repairType?: string; checkingResult?: string; solutionDescription?: string; totalAmount?: number;
  customerApprovedAt?: string; repairFinishedAt?: string; deliveredToCustomerAt?: string; cancellationReason?: string;
  inventoryProcessedBy?: string; returnedToCustomerBy?: string; customerApprovalRecordedBy?: string;
  reviewedBy?: string; startedBy?: string; finishedBy?: string; deliveredBy?: string;
  reviewedAt?: string; startedAt?: string;
  cancelledBy?: string; cancelledAt?: string;
}
export interface Ticket {
  id: string; orderId?: string; customerId: string; contactName: string; contactPhone: string;
  contactNote?: string; reasonDescription?: string; note?: string; status: string; createdAt: string;
  completedAt?: string; itemCount?: number; approvedRefundAmount?: number; readyForRefund?: boolean;
  items?: TicketItem[]; cancellationReason?: string;
  createdBy?: string; reviewedBy?: string; reviewedAt?: string; completedBy?: string;
  cancelledBy?: string; cancelledAt?: string;
}
export interface IntakeDevice { productId: string; serialNumber: string; problemDescription?: string; receivedCondition?: string }
export interface ReturnActionResult { status?: string; remainingSteps?: { code: string; itemId?: string; description: string }[]; items?: { itemId: string; inventoryProcessedAt?: string; errorCode?: string; errorMessage?: string }[] }
export interface IntakeInput { contactName: string; contactPhone: string; contactNote?: string; reasonDescription?: string; note?: string; items: IntakeDevice[] }
export type TicketKind = 'returns' | 'repairs';
export interface RepairBilling { repairTicketId: string; amountPayable: number | null; readyToPay: boolean; reasons: { code: string; message: string }[]; items: { repairTicketItemId: string; amount: number | null; isValid: boolean; reasons: { code: string; message: string }[] }[] }
const ticketPath = (kind: TicketKind, management: boolean, ticketId?: string) => `/api/after-sale/${kind}/${management ? 'management' : 'my'}${ticketId ? `/${id(ticketId)}` : ''}`;
export const afterSaleApi = {
  lookup: (serialNumber: string, productId?: string) => api.get<{ items: DeviceLookup[] }>(`/api/after-sale/serials/lookup${queryString({ serialNumber, productId })}`),
  list: (kind: TicketKind, management: boolean, filters: Filters = {}) => api.get<Page<Ticket>>(`${ticketPath(kind, management)}${queryString(filters)}`),
  detail: (kind: TicketKind, management: boolean, ticketId: string) => api.get<Ticket>(ticketPath(kind, management, ticketId)),
  create: (kind: TicketKind, input: IntakeInput) => api.post<{ id?: string; ticketId?: string; returnTicketId?: string; repairTicketId?: string }>(`/api/after-sale/${kind}`, input),
  reviewReturn: (ticketId: string, items: { itemId: string; decision: string; checkingDescription: string; stockDisposition: string | null }[]) => api.put(`${ticketPath('returns', true, ticketId)}/review`, { items }),
  returnAction: (ticketId: string, action: 'inventory' | 'complete' | 'deliver-rejected' | 'cancel', body?: unknown) => api.post<ReturnActionResult>(`${ticketPath('returns', true, ticketId)}/${action}`, body),
  repairAction: (ticketId: string, itemId: string, action: 'review' | 'approve-quote' | 'start' | 'finish' | 'cancel', body?: unknown) => api.put(`${ticketPath('repairs', true, ticketId)}/items/${id(itemId)}/${action}`, body),
  deliverRepair: (ticketId: string, itemIds: string[], cancelled = false) => api.post(`${ticketPath('repairs', true, ticketId)}/items/${cancelled ? 'deliver-cancelled' : 'deliver'}`, { repairTicketItemIds: itemIds }),
  billing: (ticketId: string) => api.get<RepairBilling>(`${ticketPath('repairs', true, ticketId)}/billing`),
};
export interface ReviewRecord { id: string; productId?: string; userId?: string; userName?: string; avatarUrl?: string; isMine?: boolean; profile?: { fullName: string; avatarUrl?: string }; rating: number; comment?: string; status?: string; createdAt: string; responses: { id: string; userName: string; content: string; createdAt: string }[] }
export const reviewApi = {
  list: (productId: string, management = false, filters: Filters = {}) => api.get<Page<ReviewRecord> & { averageRating?: number }>(`${management && !productId ? '/api/reviews/management' : `/api/reviews/${management ? 'management/' : ''}product/${id(productId)}`}${queryString(filters)}`),
  create: (productId: string, rating: number, comment: string) => api.post('/api/reviews', { productId, rating, comment }),
  update: (reviewId: string, rating: number, comment: string) => api.put(`/api/reviews/${id(reviewId)}`, { rating, comment }),
  moderate: (reviewId: string, action: 'hide' | 'show' | 'delete') => action === 'delete' ? api.delete(`/api/reviews/${id(reviewId)}`) : api.put(`/api/reviews/${id(reviewId)}/${action}`),
  reply: (reviewId: string, content: string) => api.post(`/api/reviews/${id(reviewId)}/responses`, { content }),
};
export const reportApi = {
  get: async (report: string, filters: Filters): Promise<Record<string, unknown>> => {
    const data = await api.get<Record<string, unknown> | Record<string, unknown>[]>(`/api/admin/reports/${report}${queryString(filters)}`);
    const collections: Record<string, string> = { 'revenue-trend': 'periods', 'top-products': 'products', 'category-sales': 'categories', 'brand-sales': 'brands' };
    return Array.isArray(data) ? { [collections[report] ?? 'items']: data } : data;
  },
};
