import { formatCurrency } from './format';

export function formatReportDate(value: unknown): string {
  if (typeof value === 'string' && /^\d{4}-\d{2}-\d{2}/.test(value)) {
    return value.slice(0, 10).split('-').reverse().join('/');
  }
  if (value && typeof value === 'object') {
    const date = value as Record<string, unknown>;
    const year = date.year ?? date.Year;
    const month = date.month ?? date.Month;
    const day = date.day ?? date.Day;
    if ([year, month, day].every(part => typeof part === 'number')) {
      return `${String(day).padStart(2, '0')}/${String(month).padStart(2, '0')}/${year}`;
    }
  }
  return '—';
}

export function formatReportValue(key: string, value: unknown): string {
  if (value == null) return '—';
  if (key === 'periodStart') return formatReportDate(value);
  if (typeof value === 'number') {
    const counts = ['recognizedOrderCount', 'recognizedRepairCount', 'successfulPaymentCount', 'successfulRefundCount', 'totalOrders', 'deliveredAndPaidOrderCount', 'quantitySold', 'count'];
    if (key === 'sharePercentage') return `${value.toLocaleString('vi-VN')}%`;
    return counts.includes(key) ? value.toLocaleString('vi-VN') : formatCurrency(value);
  }
  if (typeof value === 'object') {
    if (Array.isArray(value)) return value.map(item => formatReportValue(key, item)).join('; ');
    return Object.entries(value).map(([field, item]) => `${field}: ${formatReportValue(field, item)}`).join(' · ');
  }
  return String(value);
}
