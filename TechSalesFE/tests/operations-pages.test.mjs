import test from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { build } from 'esbuild';

const compiled = await build({ stdin: { contents: `
  import React from 'react';
  import { renderToString } from 'react-dom/server';
  import { MemoryRouter, Routes, Route } from 'react-router';
  import { OrdersPage, OrderDetailPage } from './src/app/pages/operations/OrdersPage';
  import { AfterSalePage } from './src/app/pages/operations/AfterSalePage';
  import { FinancePage } from './src/app/pages/operations/FinancePage';
  import { ProductReviews } from './src/app/pages/operations/ReviewsPage';
  import { ReportsPage } from './src/app/pages/operations/ReportsPage';
  import { CheckoutPage } from './src/app/pages/customer/CheckoutPage';
  export function render(screen, management = false) {
    const base = management ? '/sales' : '/customer';
    const views = {
      orders: <OrdersPage management={management} base={base} />,
      order: <OrderDetailPage management={management} />,
      returns: <AfterSalePage kind="returns" management={management} base={base} />,
      return: <AfterSalePage kind="returns" management={management} base={base} />,
      repair: <AfterSalePage kind="repairs" management={management} base={base} />,
      refunds: <FinancePage refunds base={base} />,
      reviews: <ProductReviews productId="p" management={management} />,
      reports: <ReportsPage />,
      checkout: <CheckoutPage />,
    };
    const detail = ['order', 'return', 'repair'].includes(screen);
    return renderToString(<MemoryRouter initialEntries={[detail ? '/view/ticket' : '/view']}>
      <Routes><Route path={detail ? '/view/:id' : '/view'} element={views[screen]} /></Routes>
    </MemoryRouter>);
  }
`, loader: 'tsx', resolveDir: process.cwd() }, bundle: true, write: false, platform: 'node', format: 'cjs', jsx: 'automatic',
  define: { 'process.env.NODE_ENV': '"production"', 'import.meta.env': '{}' },
  plugins: [{ name: 'query-fixtures', setup(builder) {
    builder.onResolve({ filter: /^@tanstack\/react-query$/ }, () => ({ path: 'query', namespace: 'fixture' }));
    builder.onLoad({ filter: /.*/, namespace: 'fixture' }, () => ({ contents: `
      export const useQuery = options => {
        const result = globalThis.__queries(options.queryKey);
        return { data: result, isPending: !result, isLoading: !result, isFetching: false, error: null, refetch() {}, ...(globalThis.__error ? { data: undefined, isPending: false, isLoading: false, error: new Error('Source unavailable') } : {}) };
      };
      export const useMutation = () => ({ mutate() {}, mutateAsync() {}, isPending: false });
      export const useQueryClient = () => ({ invalidateQueries() {} });
    `, loader: 'js' }));
    builder.onLoad({ filter: /AuthContext\.tsx$/ }, () => ({ contents: 'export const useAuth = () => ({ user: globalThis.__viewer });', loader: 'js' }));
  } }],
});
const mod = { exports: {} };
new Function('require', 'module', 'exports', compiled.outputFiles[0].text)(createRequire(import.meta.url), mod, mod.exports);
const ticket = { id: 'ticket', customerId: 'owner', orderId: 'order', status: 'CHECKING', contactName: 'Contact Person', contactPhone: '0900000000', createdAt: '2026-12-01',
  items: [{ id: 'item', productId: 'p', serialNumber: 'REAL-SERIAL', decision: 'PENDING', status: 'CHECKING', problemDescription: 'Fault', receivedCondition: 'Used' }] };
function fixture(overrides = {}) {
  globalThis.__error = false; globalThis.__viewer = { id: 'owner', role: 'Customer' };
  globalThis.__queries = key => overrides[key[0]] ?? ({
    'tickets-live': { items: [ticket], totalCount: 21 }, 'ticket-live': ticket,
    'orders-live': { items: [{ id: 'order', totalAmount: 200000, status: 'PENDING', createdAt: '2026-12-01', items: [{ productId: 'p', quantity: 2, price: 100000 }] }], totalCount: 21 },
    'order-live': { id: 'order', status: 'PENDING', totalAmount: 200000, totalProductAmount: 200000, discountAmount: 0, shippingFee: 0, items: [{ productId: 'p', quantity: 2, price: 100000, serialNumbers: [] }] },
    product: { name: 'Real Product' }, 'payment-methods': [{ id: 'cash', name: 'Cash', type: 'CASH' }],
    payments: { items: [], totalCount: 0 }, 'finance-refunds-live': { items: [{ id: 'refund', orderId: 'order', type: 'ORDER_CANCELATION', status: 'PENDING', amount: 200000 }], totalCount: 1 },
    'repair-billing-live': { amountPayable: null, readyToPay: false, reasons: [{ code: 'NOT_READY', message: 'All machines must finish' }], items: [] },
    'reviews-live': { items: [{ id: 'review', rating: 5, comment: 'Real review', isMine: true, profile: { fullName: 'Customer' }, responses: [], createdAt: '2026-12-01' }], totalCount: 1, averageRating: 5 },
    'reports-live': { salesRevenue: 500000, repairRevenue: 100000, netRevenue: 550000 },
    cart: [{ productId: 'p', quantity: 2 }], addresses: [{ id: 'address', detail: 'Real address', province: 'HCM', ward: 'Ward', isDefault: true }],
    'checkout-preview-live': { totalProductAmount: 1000000, shippingFee: 35000, discountAmount: 200000, totalAmount: 835000 },
  })[key[0]];
}
test('management order requires manual serials and offers warehouse suggestions before approval', () => {
  fixture(); const html = mod.exports.render('order', true);
  assert.ok(html.includes('Serial máy 1') && html.includes('Serial máy 2'));
  assert.ok(html.includes('Chọn serial từ kho để điền'));
  assert.match(html, /disabled=""[^>]*>Duyệt với serial đã nhập/);
  assert.ok(!html.includes('Bắt đầu giao hàng'));
});
test('customer order has financial history and no management commands', () => {
  fixture(); const html = mod.exports.render('order');
  assert.ok(html.includes('Thanh toán'));
  assert.ok(!html.includes('Duyệt với serial') && !html.includes('Bắt đầu giao hàng'));
  assert.ok(html.includes('Hủy đơn hàng của tôi'));
});

test('customer cancellation is hidden once an order has been approved', () => {
  fixture({ 'order-live': { id: 'order', status: 'APPROVED', totalAmount: 200000, totalProductAmount: 200000,
    shippingFee: 0, discountAmount: 0, items: [] } });
  assert.ok(!mod.exports.render('order').includes('Hủy đơn hàng của tôi'));
});
test('ticket ownership views show contact and serial without exposing intake/review actions', () => {
  fixture(); const html = mod.exports.render('return');
  assert.ok(html.includes('Contact Person') && html.includes('REAL-SERIAL'));
  assert.ok(!html.includes('Duyệt toàn bộ phiếu') && !html.includes('Tạo / lấy phiếu hoàn tiền'));
  const list = mod.exports.render('returns'); assert.ok(!list.includes('Tiếp nhận theo serial'));
});
test('management return review is disabled until every item has a decision', () => {
  fixture(); const html = mod.exports.render('return', true);
  assert.match(html, /disabled=""[^>]*>Duyệt toàn bộ phiếu/);
  assert.ok(html.includes('Lý do hủy tiếp nhận') && html.includes('Đã trả toàn bộ máy'));
});
test('repair pages retain per-device fees and report why the whole bill cannot be collected', () => {
  fixture(); const html = mod.exports.render('repair', true);
  assert.ok(html.includes('aria-label="Loại xử lý máy"') && html.includes('role="combobox"') && html.includes('Phí sửa (VND)'));
  assert.ok(html.includes('All machines must finish'));
  assert.ok(!html.includes('Ghi nhận khách đồng ý báo giá'));
});
test('refund confirmation explicitly requests the actual disbursement receipt', () => {
  fixture(); const html = mod.exports.render('refunds', true);
  assert.ok(html.includes('Mã chứng từ thực chi') && html.includes('Xác nhận đã hoàn tiền'));
  assert.ok(html.includes('Hoàn do hủy đơn'));
});
test('review edit is shown only for BE-identified owner and does not offer a second create', () => {
  fixture(); const html = mod.exports.render('reviews');
  assert.ok(html.includes('Sửa đánh giá') && html.includes('Đánh giá của bạn'));
  assert.ok(!html.includes('Gửi đánh giá'));
});
test('reports display real amounts and failed sources do not render zero revenue', () => {
  fixture(); assert.ok(mod.exports.render('reports', true).includes('550.000'));
  globalThis.__error = true; const html = mod.exports.render('reports', true);
  assert.ok(html.includes('Source unavailable') && html.includes('Thử lại'));
  assert.ok(!html.includes('550.000'));
});
test('checkout uses the server quote and waits for payment-method selection before creating', () => {
  fixture(); const html = mod.exports.render('checkout');
  assert.ok(html.includes('835.000') && html.includes('200.000'));
  assert.match(html, /disabled=""[^>]*>Xác nhận đặt hàng/);
});
