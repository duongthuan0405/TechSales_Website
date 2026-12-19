import { useId } from 'react';
import { ResponsiveContainer, AreaChart, Area, BarChart, Bar, PieChart, Pie, Cell, XAxis, YAxis, CartesianGrid, Tooltip, Legend } from 'recharts';
import { formatCurrency } from '../../../utils/format';
import { Panel, statusText } from '../operations/OperationsUI';
import { formatReportDate } from '../../../utils/reportFormat';

const colors = ['#6366f1', '#14b8a6', '#f59e0b', '#f43f5e', '#8b5cf6', '#0ea5e9', '#ec4899', '#84cc16'];
const compact = (value: number) => new Intl.NumberFormat('vi-VN', { notation: 'compact', maximumFractionDigits: 1 }).format(value);
const tooltipStyle = { borderRadius: 12, border: '1px solid var(--border)', background: 'var(--card)', color: 'var(--foreground)', boxShadow: '0 8px 24px #00000012' };
type Row = Record<string, unknown>;
const rows = (data: Row, key: string): Row[] => Array.isArray(data[key]) ? data[key] as Row[] : [];

function EmptyChart() {
  return <div className="flex h-64 items-center justify-center rounded-lg border border-dashed text-sm text-muted-foreground">Không có dữ liệu phát sinh trong khoảng ngày đã chọn.</div>;
}
function ChartBars({ title, data, money = true, horizontal = false }: { title: string; data: { name: string; value: number }[]; money?: boolean; horizontal?: boolean }) {
  return <Panel title={title}>{!data.some(item => item.value !== 0) ? <EmptyChart /> : <div role="img" aria-label={title} className="min-w-0" style={{ height: horizontal ? Math.max(300, data.length * 44) : 330 }}>
    <ResponsiveContainer width="100%" height="100%"><BarChart data={data} layout={horizontal ? 'vertical' : 'horizontal'} margin={{ top: 12, right: 24, left: horizontal ? 4 : 8, bottom: horizontal ? 8 : 35 }} accessibilityLayer>
      <CartesianGrid strokeDasharray="3 3" vertical={false} stroke="var(--border)" />
      <XAxis type={horizontal ? 'number' : 'category'} dataKey={horizontal ? undefined : 'name'} tickFormatter={horizontal ? compact : undefined} tick={{ fontSize: 11, fill: 'var(--muted-foreground)' }} interval={0} angle={horizontal ? 0 : -15} textAnchor={horizontal ? 'middle' : 'end'} />
      <YAxis type={horizontal ? 'category' : 'number'} dataKey={horizontal ? 'name' : undefined} width={horizontal ? 150 : 70} tickFormatter={horizontal ? (value: string) => value.length > 23 ? `${value.slice(0, 23)}…` : value : compact} tick={{ fontSize: 11, fill: 'var(--muted-foreground)' }} allowDecimals={money} />
      <Tooltip contentStyle={tooltipStyle} formatter={(value: number) => [money ? formatCurrency(value) : value.toLocaleString('vi-VN'), money ? 'Số tiền' : 'Số lượng']} cursor={{ fill: 'var(--muted)', opacity: 0.4 }} />
      <Bar dataKey="value" maxBarSize={44} radius={horizontal ? [0, 6, 6, 0] : [6, 6, 0, 0]}>{data.map((item, index) => <Cell key={`${item.name}-${index}`} fill={colors[index % colors.length]} />)}</Bar>
    </BarChart></ResponsiveContainer>
  </div>}</Panel>;
}
function Distribution({ title, data, money = true }: { title: string; data: { name: string; value: number }[]; money?: boolean }) {
  const positive = data.filter(item => item.value > 0);
  return <Panel title={title}>{!positive.length ? <EmptyChart /> : <div role="img" aria-label={title} className="h-80 min-w-0">
    <ResponsiveContainer width="100%" height="100%"><PieChart><Pie data={positive} dataKey="value" nameKey="name" innerRadius="48%" outerRadius="75%" paddingAngle={3} stroke="none">
      {positive.map((item, index) => <Cell key={`${item.name}-${index}`} fill={colors[index % colors.length]} />)}
    </Pie><Tooltip contentStyle={tooltipStyle} formatter={(value: number) => money ? formatCurrency(value) : `${value.toLocaleString('vi-VN')} đơn`} /><Legend iconType="circle" wrapperStyle={{ fontSize: 12 }} /></PieChart></ResponsiveContainer>
  </div>}</Panel>;
}
export function RevenueTrendChart({ data }: { data: Row }) {
  const gradient = useId().replace(/:/g, '');
  const periods = rows(data, 'periods');
  return <Panel title="Diễn biến doanh thu"><p className="text-xs text-muted-foreground">Doanh thu bán hàng, sửa chữa, khoản hoàn ghi giảm và doanh thu thuần theo kỳ (VNĐ).</p>
    {!periods.some(item => ['salesRevenue', 'repairRevenue', 'recognizedRevenueRefundAmount', 'netRevenue'].some(key => Number(item[key]) !== 0)) ? <EmptyChart /> : <div role="img" aria-label="Biểu đồ diễn biến doanh thu" className="h-96 min-w-0">
      <ResponsiveContainer width="100%" height="100%"><AreaChart data={periods} margin={{ top: 16, right: 16, bottom: 8, left: 8 }} accessibilityLayer>
        <defs>{colors.slice(0, 4).map((color, index) => <linearGradient key={color} id={`${gradient}-${index}`} x1="0" y1="0" x2="0" y2="1"><stop offset="0%" stopColor={color} stopOpacity={0.25} /><stop offset="95%" stopColor={color} stopOpacity={0.02} /></linearGradient>)}</defs>
        <CartesianGrid strokeDasharray="3 3" stroke="var(--border)" vertical={false} />
        <XAxis dataKey="periodStart" minTickGap={30} tick={{ fontSize: 11, fill: 'var(--muted-foreground)' }} tickFormatter={formatReportDate} />
        <YAxis tickFormatter={compact} width={70} tick={{ fontSize: 11, fill: 'var(--muted-foreground)' }} />
        <Tooltip contentStyle={tooltipStyle} formatter={(value: number, name: string) => [formatCurrency(value), name]} labelFormatter={formatReportDate} /><Legend iconType="circle" wrapperStyle={{ fontSize: 12 }} />
        {[['salesRevenue', 'Bán hàng'], ['repairRevenue', 'Sửa chữa'], ['recognizedRevenueRefundAmount', 'Hoàn ghi giảm'], ['netRevenue', 'Doanh thu thuần']].map(([key, label], index) =>
          <Area key={key} type="monotone" dataKey={key} name={label} stroke={colors[index]} fill={`url(#${gradient}-${index})`} strokeWidth={2.5} dot={false} activeDot={{ r: 5 }} />)}
      </AreaChart></ResponsiveContainer>
    </div>}
  </Panel>;
}
export function ReportCharts({ report, data }: { report: string; data: Row }) {
  if (report === 'revenue-trend') return <RevenueTrendChart data={data} />;
  if (report === 'overview') return <div className="grid gap-5 xl:grid-cols-2"><Distribution title="Cơ cấu doanh thu trước hoàn" data={[
    { name: 'Bán hàng', value: Number(data.salesRevenue) }, { name: 'Sửa chữa', value: Number(data.repairRevenue) },
  ]} /><ChartBars title="Doanh thu và khoản hoàn ghi giảm" data={[
    { name: 'Trước hoàn', value: Number(data.grossRevenue) }, { name: 'Hoàn ghi giảm', value: Number(data.recognizedRevenueRefundAmount) }, { name: 'Doanh thu thuần', value: Number(data.netRevenue) },
  ]} /></div>;
  if (report === 'orders') return <Distribution title="Phân bố trạng thái đơn hàng" money={false} data={rows(data, 'ordersByStatus').map(item => ({ name: statusText(String(item.status)), value: Number(item.count) }))} />;
  if (report === 'top-products') return <div className="grid gap-5 xl:grid-cols-2"><ChartBars title="Sản phẩm theo số lượng bán" horizontal money={false} data={rows(data, 'products').map(item => ({ name: String(item.name), value: Number(item.quantitySold) }))} /><ChartBars title="Giá trị tiền hàng theo sản phẩm" horizontal data={rows(data, 'products').map(item => ({ name: String(item.name), value: Number(item.goodsSalesBeforeRefund) }))} /></div>;
  if (report === 'category-sales' || report === 'brand-sales') {
    const list = rows(data, report === 'category-sales' ? 'categories' : 'brands').map(item => ({ name: String(item.name ?? item.brandName), value: Number(item.goodsSalesBeforeRefund) }));
    return <div className="grid gap-5 xl:grid-cols-2"><Distribution title={report === 'category-sales' ? 'Tỷ trọng tiền hàng theo danh mục' : 'Tỷ trọng tiền hàng theo hãng'} data={list} /><ChartBars title="So sánh giá trị tiền hàng trước hoàn" horizontal data={list} /></div>;
  }
  if (report === 'cash-flow') return <div className="grid gap-5 xl:grid-cols-2"><ChartBars title="So sánh thực thu, thực hoàn và thu ròng" data={[
    { name: 'Đã thu', value: Number(data.totalCollectedAmount) }, { name: 'Đã hoàn', value: Number(data.totalRefundedAmount) }, { name: 'Thu ròng', value: Number(data.netCollectedAmount) },
  ]} /><Distribution title="Cơ cấu tiền đã hoàn" data={[
    { name: 'Trả hàng', value: Number(data.returnRefundAmount) }, { name: 'Hủy đơn', value: Number(data.cancellationRefundAmount) },
  ]} /></div>;
  if (report === 'refunds') return <ChartBars title="Hoàn tiền theo nghiệp vụ và tiến độ" data={[
    { name: 'Trả hàng thành công', value: Number(data.successfulReturnRefundAmount) }, { name: 'Hủy đơn thành công', value: Number(data.cancelledOrderRefundAmount) }, { name: 'Đang chờ hoàn', value: Number(data.pendingRefundAmount) },
  ]} />;
  return null;
}
