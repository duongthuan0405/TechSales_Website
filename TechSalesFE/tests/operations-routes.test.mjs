import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { createRequire } from 'node:module';
import { build } from 'esbuild';

const result = await build({ stdin: { contents: `
  import React from 'react';
  import { renderToString } from 'react-dom/server';
  import { MemoryRouter } from 'react-router';
  import App from './src/app/App';
  export const render = path => renderToString(<MemoryRouter initialEntries={[path]}><App /></MemoryRouter>);
`, loader: 'tsx', resolveDir: process.cwd() }, bundle: true, write: false, format: 'cjs', platform: 'node', jsx: 'automatic',
  define: { 'process.env.NODE_ENV': '"production"' },
  plugins: [{ name: 'route-boundaries', setup(builder) {
    builder.onLoad({ filter: /AuthContext\.tsx$/ }, () => ({ contents: `
      export const AuthProvider = ({children}) => children;
      export const useAuth = () => ({ user: { id: 'u', name: 'User', role: globalThis.__role }, isLoading: false, logout() {} });
    `, loader: 'tsx' }));
    builder.onLoad({ filter: /DashboardLayout\.tsx$/ }, () => ({ contents: 'export const DashboardLayout = ({children}) => children;', loader: 'tsx' }));
    builder.onLoad({ filter: /[\\/]pages[\\/].*\.tsx$/ }, async args => {
      const source = await readFile(args.path, 'utf8');
      const names = [...source.matchAll(/export (?:function|const) (\w+)/g)].map(match => match[1]);
      return { contents: names.map(name => `export const ${name} = () => <p data-screen="${name}">${name}</p>;`).join('\n'), loader: 'tsx' };
    });
  } }],
});
const mod = { exports: {} };
new Function('require', 'module', 'exports', result.outputFiles[0].text)(createRequire(import.meta.url), mod, mod.exports);
for (const [role, base] of [['Customer', '/customer'], ['Staff', '/sales'], ['Business Admin', '/business'], ['Technical Admin', '/technical']]) {
  test(`${role} reaches the new order and after-sale routes`, () => {
    globalThis.__role = role;
    for (const [path, screen] of [['orders', 'OrdersPage'], ['orders/id', 'OrderDetailPage'], ['returns', 'AfterSalePage'], ['returns/id', 'AfterSalePage'], ['repairs', 'AfterSalePage'], ['repairs/id', 'AfterSalePage']]) {
      assert.ok(mod.exports.render(`${base}/${path}`).includes(`data-screen="${screen}"`), `${role}: ${path}`);
    }
  });
}
test('management roles reach finance and review screens; customer cannot', () => {
  for (const [role, base] of [['Staff', '/sales'], ['Business Admin', '/business'], ['Technical Admin', '/technical']]) {
    globalThis.__role = role;
    for (const [path, screen] of [['payments', 'FinancePage'], ['refunds', 'FinancePage'], ['reviews', 'ReviewsPage']]) {
      assert.ok(mod.exports.render(`${base}/${path}`).includes(`data-screen="${screen}"`));
    }
  }
  globalThis.__role = 'Customer';
  assert.ok(!mod.exports.render('/sales/refunds').includes('data-screen="FinancePage"'));
  assert.ok(!mod.exports.render('/technical/permissions').includes('data-screen="PermissionsPage"'));
});

test('Staff home shows work queues and no report route; only administrators receive reports', () => {
  globalThis.__role = 'Staff';
  assert.ok(mod.exports.render('/sales').includes('data-screen="StaffWorkPage"'));
  for (const path of ['/sales/reports', '/business/reports', '/technical/reports']) {
    assert.ok(!mod.exports.render(path).includes('data-screen="ReportsPage"'));
  }
  for (const [role, base] of [['Business Admin', '/business'], ['Technical Admin', '/technical']]) {
    globalThis.__role = role;
    assert.ok(mod.exports.render(`${base}/reports`).includes('data-screen="ReportsPage"'));
  }
});
test('only Technical Admin receives the permissions route and can manage vouchers too', () => {
  globalThis.__role = 'Technical Admin';
  assert.ok(mod.exports.render('/technical/permissions').includes('data-screen="PermissionsPage"'));
  assert.ok(mod.exports.render('/business/vouchers').includes('data-screen="VoucherManagementPage"'));
  globalThis.__role = 'Staff';
  assert.ok(!mod.exports.render('/technical/permissions').includes('data-screen="PermissionsPage"'));
});
