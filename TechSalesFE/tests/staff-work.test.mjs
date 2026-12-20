import test from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { build } from 'esbuild';

const service = await build({ entryPoints: ['src/services/staffWorkService.ts'], bundle: true, write: false,
  format: 'esm', platform: 'browser', define: { 'import.meta.env': '{}' } });
const { staffWorkService } = await import(`data:text/javascript;base64,${Buffer.from(service.outputFiles[0].text).toString('base64')}`);
test('overview calls exactly one counts endpoint', async () => {
  const calls = [];
  globalThis.localStorage = { getItem: key => key === 'token' ? 'staff-token' : 'staff' };
  globalThis.fetch = async url => { calls.push(url); return new Response(JSON.stringify({ success: true, data: { orders: { pending: 42 } } }), { status: 200 }); };
  assert.equal((await staffWorkService.getOverview()).orders.pending, 42);
  assert.deepEqual(calls, ['/api/reports/staff-work-overview']);
});

const renderBundle = await build({ stdin: { contents: `
  import React from 'react';
  import { renderToString } from 'react-dom/server';
  import { MemoryRouter } from 'react-router';
  import { StaffWorkPage } from './src/app/pages/sales/StaffWorkPage';
  export const render = () => renderToString(<MemoryRouter><StaffWorkPage /></MemoryRouter>);
`, loader: 'tsx', resolveDir: process.cwd() }, bundle: true, write: false, platform: 'node', format: 'cjs', jsx: 'automatic',
  define: { 'process.env.NODE_ENV': '"production"', 'import.meta.env': '{}' },
  plugins: [{ name: 'staff-queues-fixture', setup(builder) {
    builder.onResolve({ filter: /^@tanstack\/react-query$/ }, () => ({ path: 'queries', namespace: 'fixture' }));
    builder.onLoad({ filter: /.*/, namespace: 'fixture' }, () => ({ contents: `
      export const useQuery = () => ({
        isPending: false, isFetching: false, error: null, refetch() {},
        data: { orders: { pending: 42, approved: 2, shipping: 3 }, returns: { checking: 4, processing: 5 }, repairs: { checking: 6, inProgress: 7, readyForPickup: 8 }, payments: { pending: 9 }, refunds: { pending: 10 } },
        ...(globalThis.__staffQueueError ? { data: undefined, error: new Error('Queue unavailable') } : {}),
      });
      export const useMutation = () => ({});
      export const useQueryClient = () => ({});
    `, loader: 'js' }));
  } }],
});
const module = { exports: {} };
new Function('require', 'module', 'exports', renderBundle.outputFiles[0].text)(createRequire(import.meta.url), module, module.exports);
test('Staff overview displays actionable records and links, without financial reporting', () => {
  globalThis.__staffQueueError = false;
  const html = module.exports.render().replace(/<!--.*?-->/g, '');
  assert.ok(html.includes('42'));
  assert.ok(html.includes('/sales/repairs?status=READY_FOR_PICKUP'));
  assert.ok(html.includes('/sales/orders?status=PENDING'));
  assert.ok(!html.includes('Doanh thu') && !html.includes('/reports') && !html.includes('Thu ròng'));
});
test('a failing queue shows a retry and never claims there are zero pending tasks', () => {
  globalThis.__staffQueueError = true;
  const html = module.exports.render();
  assert.ok(html.includes('Queue unavailable') && html.includes('Thử lại'));
  assert.ok(!html.includes('Hiện không có công việc trong nhóm này.'));
});
