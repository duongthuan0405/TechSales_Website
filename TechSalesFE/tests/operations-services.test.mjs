import test from 'node:test';
import assert from 'node:assert/strict';
import { build } from 'esbuild';

const result = await build({ entryPoints: ['src/services/operationsService.ts'], bundle: true,
  write: false, format: 'esm', platform: 'browser', define: { 'import.meta.env': '{}' } });
const { orderApi, financeApi, afterSaleApi, reviewApi, reportApi } = await import(`data:text/javascript;base64,${Buffer.from(result.outputFiles[0].text).toString('base64')}`);
let calls;
function backend(data, status = 200) {
  calls = [];
  globalThis.localStorage = { getItem: key => key === 'token' ? 'test-token' : 'signed-in-user' };
  globalThis.fetch = async (url, options) => {
    calls.push({ url, method: options.method ?? 'GET', body: options.body ? JSON.parse(options.body) : undefined });
    return new Response(JSON.stringify({ success: status < 400, data, message: 'Server result' }), { status });
  };
}
test('checkout sends only item quantities, owned address and selected method; keeps backend warnings', async () => {
  const input = { items: [{ productId: 'p', quantity: 2 }], addressId: 'address', voucherCode: 'SAVE10' };
  backend({ totalAmount: 900000, discountAmount: 100000 });
  assert.equal((await orderApi.preview(input)).totalAmount, 900000);
  assert.deepEqual(calls[0], { url: '/api/orders/checkout/preview', method: 'POST', body: input });
  backend({ orderId: 'order', cartUpdated: false, paymentInitialized: false, paymentWarning: 'Retry payment creation' });
  const created = await orderApi.create({ ...input, transactionMethodId: 'cash' });
  assert.equal(created.paymentInitialized, false);
  assert.equal(created.cartUpdated, false);
  assert.equal(calls.length, 1);
  assert.equal(calls[0].url, '/api/orders');
  assert.equal(calls[0].body.transactionMethodId, 'cash');
  assert.ok(!('amount' in calls[0].body) && !('customerId' in calls[0].body));
});
test('customer reads and management actions use distinct protected endpoints and actual selected serials', async () => {
  backend({ items: [], totalCount: 99 });
  assert.equal((await orderApi.list(false, { pageNumber: 2, pageSize: 20, status: 'DELIVERED' })).totalCount, 99);
  assert.match(calls[0].url, /^\/api\/orders\/my\?/);
  assert.equal(new URL(calls[0].url, 'http://test').searchParams.get('pageNumber'), '2');
  await orderApi.detail(true, 'order');
  await orderApi.suggestions('order');
  await orderApi.approve('order', [{ productId: 'p', serialNumber: 'SN-1' }]);
  await orderApi.advance('order', 'ship'); await orderApi.advance('order', 'deliver'); await orderApi.advance('order', 'cancel');
  assert.equal(calls[1].url, '/api/orders/management/order');
  assert.equal(calls[2].url, '/api/orders/management/order/serial-suggestions');
  assert.deepEqual(calls[3].body, { units: [{ productId: 'p', serialNumber: 'SN-1' }] });
  assert.deepEqual(calls.slice(4).map(call => call.url), ['ship', 'deliver', 'cancel'].map(action => `/api/orders/management/order/${action}`));
});

test('customer cancellation uses the own-order endpoint without supplying a customer id', async () => {
  backend({ orderId: 'order', status: 'CANCELLED' });
  await orderApi.cancelMine('order');
  assert.deepEqual(calls, [{ url: '/api/orders/my/order/cancel', method: 'POST', body: undefined }]);
});
test('payment commands support both references and management without client-supplied owners or prices', async () => {
  backend({ paymentId: 'payment', paymentUrl: 'https://gateway.test' });
  for (const management of [false, true]) for (const type of ['ORDER', 'REPAIR']) {
    await financeApi.create(management, type, 'source', 'method');
    await financeApi.replace(management, type, 'source', 'method');
    await financeApi.checkout(management, type, 'source');
    const commands = calls.slice(-3); const prefix = `/api/${management ? 'admin/' : ''}payments`;
    assert.deepEqual(commands.map(call => call.url), [prefix, `${prefix}/replace`, `${prefix}/checkout/by-ref`]);
    assert.deepEqual(commands[0].body, { type, refId: 'source', transactionMethodId: 'method' });
    assert.deepEqual(commands[2].body, { type, refId: 'source' });
  }
  await financeApi.confirmCash('payment');
  assert.equal(calls.at(-1).url, '/api/admin/payments/payment/confirm-cash');
});
test('refund ledger unwraps its page and confirmation sends only the real receipt reference', async () => {
  backend({ page: { items: [{ id: 'refund', amount: 120000 }], totalCount: 1 } });
  assert.equal((await financeApi.refunds({ orderId: 'order', status: 'PENDING' })).items[0].amount, 120000);
  await financeApi.createReturnRefund('ticket'); await financeApi.confirmRefund('refund', 'RECEIPT-001');
  assert.equal(calls[1].url, '/api/admin/refunds/returns/ticket');
  assert.deepEqual(calls[2], { url: '/api/admin/refunds/refund/confirm-manual', method: 'POST', body: { reference: 'RECEIPT-001' } });
});
test('serial lookup and multi-device intake do not let staff choose a fake owner or source order', async () => {
  backend({ items: [{ productId: 'p', canRepair: true, customerId: 'owner' }] });
  assert.equal((await afterSaleApi.lookup('SN & 1')).items[0].customerId, 'owner');
  assert.equal(new URL(calls[0].url, 'http://test').searchParams.get('serialNumber'), 'SN & 1');
  const input = { contactName: 'Contact', contactPhone: '0900000000', items: [{ productId: 'p', serialNumber: 'SN1', problemDescription: 'Fault', receivedCondition: 'Used' }, { productId: 'p', serialNumber: 'SN2', problemDescription: 'Fault', receivedCondition: 'Used' }] };
  await afterSaleApi.create('repairs', input);
  assert.equal(calls[1].url, '/api/after-sale/repairs'); assert.equal(calls[1].body.items.length, 2);
  assert.ok(!('customerId' in calls[1].body) && !('orderId' in calls[1].body));
});
test('return review, inventory, rejected handover, cancellation and completion are separate operations', async () => {
  backend({ status: 'PROCESSING', remainingSteps: [{ code: 'REFUND', description: 'Refund not finished' }] });
  const items = [{ itemId: 'item', decision: 'REJECTED', checkingDescription: 'Checked', stockDisposition: null }];
  await afterSaleApi.reviewReturn('ticket', items);
  assert.equal(calls[0].method, 'PUT'); assert.deepEqual(calls[0].body, { items });
  await afterSaleApi.returnAction('ticket', 'inventory');
  await afterSaleApi.returnAction('ticket', 'deliver-rejected', { itemIds: ['item'] });
  await afterSaleApi.returnAction('ticket', 'cancel', { cancellationReason: 'Cancelled', allItemsReturned: true });
  const result = await afterSaleApi.returnAction('ticket', 'complete');
  assert.equal(result.status, 'PROCESSING'); assert.equal(result.remainingSteps[0].description, 'Refund not finished');
  assert.equal(calls.at(-1).url, '/api/after-sale/returns/management/ticket/complete');
});
test('repair item workflow uses per-item quote and separate billing/payment/delivery', async () => {
  backend({ amountPayable: 200000, readyToPay: true });
  const quote = { repairType: 'REPAIR', totalAmount: 200000, checkingResult: 'Fault', solutionDescription: 'Fix' };
  for (const [action, body] of [['review', quote], ['approve-quote'], ['start'], ['finish', { solutionDescription: 'Fixed' }], ['cancel', { cancellationReason: 'Cancel', returnedToCustomer: false }]]) {
    await afterSaleApi.repairAction('ticket', 'item', action, body);
    assert.equal(calls.at(-1).url, `/api/after-sale/repairs/management/ticket/items/item/${action}`);
    assert.equal(calls.at(-1).method, 'PUT');
  }
  assert.equal((await afterSaleApi.billing('ticket')).amountPayable, 200000);
  await afterSaleApi.deliverRepair('ticket', ['a', 'b']); await afterSaleApi.deliverRepair('ticket', ['c'], true);
  assert.deepEqual(calls.at(-2).body, { repairTicketItemIds: ['a', 'b'] });
  assert.equal(calls.at(-1).url, '/api/after-sale/repairs/management/ticket/items/deliver-cancelled');
});
test('customer ticket lists always use my endpoints without accepting a different owner', async () => {
  backend({ items: [], totalCount: 0 });
  for (const kind of ['returns', 'repairs']) {
    await afterSaleApi.list(kind, false, { pageNumber: 2 }); await afterSaleApi.detail(kind, false, 'ticket');
    assert.equal(calls.at(-2).url, `/api/after-sale/${kind}/my?pageNumber=2`);
    assert.equal(calls.at(-1).url, `/api/after-sale/${kind}/my/ticket`);
  }
});
test('review order comes from BE and customer mutations send rating/comment, never a user id', async () => {
  backend({ items: [{ id: 'mine', isMine: true }, { id: 'newer', isMine: false }], totalCount: 2 });
  assert.equal((await reviewApi.list('product')).items[0].id, 'mine');
  await reviewApi.list('product', true, { status: 'HIDDEN', rating: 3, pageNumber: 2 });
  assert.equal(new URL(calls.at(-1).url, 'http://test').searchParams.get('status'), 'HIDDEN');
  await reviewApi.create('product', 4, 'Good'); await reviewApi.update('mine', 5, 'Updated');
  assert.deepEqual(calls.at(-2).body, { productId: 'product', rating: 4, comment: 'Good' });
  assert.deepEqual(calls.at(-1).body, { rating: 5, comment: 'Updated' });
  await reviewApi.reply('mine', 'Thank you'); await reviewApi.moderate('mine', 'hide'); await reviewApi.moderate('mine', 'show'); await reviewApi.moderate('mine', 'delete');
  assert.equal(calls.at(-1).method, 'DELETE');
});
test('all eight reports use server-calculated data and ISO date-only filters', async () => {
  backend({ netRevenue: 123456 });
  for (const report of ['overview', 'revenue-trend', 'orders', 'top-products', 'category-sales', 'brand-sales', 'refunds', 'cash-flow']) {
    assert.equal((await reportApi.get(report, { fromDate: '2026-12-01', toDate: '2026-12-31' })).netRevenue, 123456);
    assert.equal(calls.at(-1).url, `/api/admin/reports/${report}?fromDate=2026-12-01&toDate=2026-12-31`);
  }
});

test('list report responses use named collections for charts and tables rather than numeric cards', async () => {
  for (const [report, key] of Object.entries({ 'revenue-trend': 'periods', 'top-products': 'products', 'category-sales': 'categories', 'brand-sales': 'brands' })) {
    const rows = [{ periodStart: '2026-12-01', salesRevenue: 250000, netRevenue: 250000 }];
    backend(rows);
    assert.deepEqual(await reportApi.get(report, {}), { [key]: rows });
    backend([]);
    assert.deepEqual(await reportApi.get(report, {}), { [key]: [] });
  }
});
test('conflict, ownership failure and unavailable provider errors propagate without success fallback', async () => {
  for (const status of [403, 409, 422, 503]) {
    backend(null, status);
    await assert.rejects(financeApi.replace(true, 'ORDER', 'source', 'method'), error => error.status === status);
    assert.equal(calls.length, 1);
  }
});
