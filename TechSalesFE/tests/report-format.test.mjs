import test from 'node:test';
import assert from 'node:assert/strict';
import { build } from 'esbuild';

const bundle = await build({ entryPoints: ['src/utils/reportFormat.ts'], bundle: true, write: false, format: 'esm' });
const { formatReportDate, formatReportValue } = await import(`data:text/javascript;base64,${Buffer.from(bundle.outputFiles[0].text).toString('base64')}`);
test('report dates render ISO and structured dates without object coercion', () => {
  assert.equal(formatReportDate('2026-12-18'), '18/12/2026');
  assert.equal(formatReportValue('periodStart', { year: 2026, month: 12, day: 18 }), '18/12/2026');
  assert.equal(formatReportDate({ Year: 2026, Month: 1, Day: 2 }), '02/01/2026');
  assert.equal(formatReportDate(undefined), '—');
});
test('report amounts and nested values never render object Object', () => {
  assert.ok(formatReportValue('netRevenue', 200000).includes('200.000'));
  assert.equal(formatReportValue('count', 42), '42');
  assert.equal(formatReportValue('sharePercentage', 25), '25%');
  assert.ok(!formatReportValue('periods', [{ periodStart: '2026-12-18', netRevenue: 200000 }]).includes('[object Object]'));
});
