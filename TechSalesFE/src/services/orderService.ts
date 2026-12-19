import { orderApi, financeApi, CheckoutInput, OrderRecord } from './operationsService';
import { productService } from './productService';
import { inventoryService } from './inventoryService';
import { voucherService, calculateVoucherDiscount } from './voucherService';
import { ApiError } from '../api/apiClient';
import { Order, OrderStatus, ProductUnit } from '../models/ui_types/order';

export interface CheckoutPreviewParams { items: { productId: string; quantity: number }[]; couponCode?: string; addressId?: string }
export interface CheckoutSummary { subtotal: number; shippingFee: number; total: number; discount: number }
const mapOrder = (row: OrderRecord): Order => ({ ...row, status: row.status as OrderStatus,
  items: row.items?.map(item => ({ ...item, orderId: row.id })) });
export const orderService = {
  getOrders: async (pageNumber = 1, pageSize = 20): Promise<Order[]> => (await orderApi.list(false, { pageNumber, pageSize })).items.map(mapOrder),
  getOrderById: async (id: string): Promise<Order> => mapOrder(await orderApi.detail(false, id)),
  getOrderStaffDetail: async (id: string): Promise<Order> => mapOrder(await orderApi.detail(true, id)),
  getAdminOrders: async (pageNumber = 1, pageSize = 20): Promise<Order[]> => (await orderApi.list(true, { pageNumber, pageSize })).items.map(mapOrder),
  getPendingOrders: async (pageNumber = 1, pageSize = 20): Promise<Order[]> => (await orderApi.list(true, { status: 'PENDING', pageNumber, pageSize })).items.map(mapOrder),
  calculateCheckoutSummary: async (params: CheckoutPreviewParams): Promise<CheckoutSummary> => {
    if (params.addressId) {
      const quote = await orderApi.preview({ items: params.items, addressId: params.addressId, voucherCode: params.couponCode });
      return { subtotal: quote.totalProductAmount, shippingFee: quote.shippingFee, discount: quote.discountAmount, total: quote.totalAmount };
    }
    // Price estimate before choosing an address. Live checkout always uses orderApi.preview.
    const lines = await Promise.all(params.items.map(async item => {
      const product = await productService.getProductById(item.productId);
      if (product.priceIsUnset) throw new ApiError('Sản phẩm chưa có giá bán.', 409);
      return product.price * item.quantity;
    }));
    const subtotal = lines.reduce((sum, value) => sum + value, 0);
    const discount = params.couponCode ? calculateVoucherDiscount(await voucherService.validateVoucher(params.couponCode, subtotal), subtotal) : 0;
    return { subtotal, discount, shippingFee: 0, total: subtotal - discount };
  },
  createOrder: async (input: CheckoutInput | { productsWithQuantity: Record<string, number>; shippingAddressId: string; paymentMethodId: string; voucherCode?: string }) => {
    const request = 'items' in input ? input : { items: Object.entries(input.productsWithQuantity).map(([productId, quantity]) => ({ productId, quantity })), addressId: input.shippingAddressId, transactionMethodId: input.paymentMethodId, voucherCode: input.voucherCode };
    return orderApi.create(request);
  },
  cancelOrder: async (id: string): Promise<void> => { await orderApi.cancelMine(id); },
  updateOrderStatus: async (id: string, status: OrderStatus, itemSerials?: Record<string, string[]>): Promise<void> => {
    if (status === OrderStatus.APPROVED) { await orderApi.approve(id, Object.entries(itemSerials ?? {}).flatMap(([productId, serials]) => serials.map(serialNumber => ({ productId, serialNumber })))); return; }
    const actions: Partial<Record<OrderStatus, 'ship' | 'deliver' | 'cancel'>> = { SHIPPING: 'ship', DELIVERED: 'deliver', CANCELLED: 'cancel' };
    const action = actions[status];
    if (!action) throw new ApiError('Trạng thái chuyển đơn không hợp lệ.', 400);
    await orderApi.advance(id, action);
  },
  getAvailableSerials: async (productId: string): Promise<string[]> => (await inventoryService.getUnits({ productId, status: 'IN_STOCK', pageNumber: 1, pageSize: 100 })).items.map(item => item.serialNumber),
  getProductUnitsByProductId: async (productId: string): Promise<ProductUnit[]> => (await inventoryService.getUnits({ productId, pageNumber: 1, pageSize: 100 })).items,
  searchOrders: async (params: { orderCode?: string; customerName?: string; phoneNumber?: string; fromDate?: string; toDate?: string; pageNumber?: number; pageSize?: number }): Promise<Order[]> => {
    if (params.customerName || params.phoneNumber) throw new ApiError('API đơn hàng hỗ trợ lọc theo mã đơn, mã khách và thời gian; không hỗ trợ tìm theo tên hoặc điện thoại.', 400);
    return (await orderApi.list(true, { orderId: params.orderCode, from: params.fromDate, to: params.toDate, pageNumber: params.pageNumber ?? 1, pageSize: params.pageSize ?? 20 })).items.map(mapOrder);
  },
  initiateRefund: async (_id: string): Promise<void> => { throw new ApiError('Hoàn tiền hủy đơn được BE tự khởi tạo. Xem danh sách hoàn tiền để xác nhận thực chi.', 409); },
  repay: async (id: string, paymentMethodId?: string): Promise<string> => {
    if (paymentMethodId) await financeApi.replace(false, 'ORDER', id, paymentMethodId);
    return (await financeApi.checkout(false, 'ORDER', id)).paymentUrl;
  },
  updatePaymentMethod: async (orderId: string, paymentMethodId: string): Promise<void> => { await financeApi.replace(false, 'ORDER', orderId, paymentMethodId); },
};
