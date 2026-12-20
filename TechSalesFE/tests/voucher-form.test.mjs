import test from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { build } from 'esbuild';

const result = await build({
  stdin: { contents: `
    import React from 'react';
    import { renderToString } from 'react-dom/server';
    import { VoucherForm } from './src/app/components/business/VoucherForm';
    export const render = voucher => renderToString(<VoucherForm voucher={voucher} onSubmit={() => {}} />);
  `, loader: 'tsx', resolveDir: process.cwd() },
  bundle: true, write: false, format: 'cjs', platform: 'node', jsx: 'automatic',
  define: { 'process.env.NODE_ENV': '"production"' },
});
const compiled = { exports: {} };
new Function('require', 'module', 'exports', result.outputFiles[0].text)(createRequire(import.meta.url), compiled, compiled.exports);

test('editing a percentage voucher preloads its cap and unlimited usage', () => {
  const html = compiled.exports.render({ id: 'v', code: 'SAVE10', type: 'PERCENT', value: 10,
    maxUsage: Number.MAX_SAFE_INTEGER, usedCount: 2, minOrderAmount: 500000, maximumDiscountAmount: 200000,
    isActive: true });
  assert.match(html, /name="maximumDiscountAmount"[^>]*value="200000"/);
  assert.match(html, /name="maxUsage"[^>]*value=""/);
  assert.match(html, /name="minOrderAmount"[^>]*value="500000"/);
  assert.ok(html.includes('Lưu thay đổi'));
});

test('creating a fixed voucher hides the percentage-only cap', () => {
  const html = compiled.exports.render();
  assert.ok(!html.includes('name="maximumDiscountAmount"'));
  assert.ok(html.includes('Tạo mã giảm giá'));
});
