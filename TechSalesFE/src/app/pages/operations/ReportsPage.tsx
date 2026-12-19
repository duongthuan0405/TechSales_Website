import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { reportApi } from '../../../services/operationsService';
import { formatCurrency } from '../../../utils/format';
import { Choice, DateField, Field, Input, Panel, QueryState, statusText } from '../../components/operations/OperationsUI';
import { ReportCharts, RevenueTrendChart } from '../../components/analytics/ReportCharts';
import { formatReportValue } from '../../../utils/reportFormat';

const reportTypes = [
  { value: 'overview', label: 'Tổng quan doanh thu', explanation: 'Doanh thu bán hàng chỉ ghi nhận đơn đã giao và Payment thành công. Doanh thu sửa chữa chỉ ghi nhận phiếu đủ điều kiện hoàn tất, bàn giao và thực thu. Doanh thu thuần = doanh thu bán + sửa − khoản hoàn được ghi nhận vào doanh thu; tiền của đơn hủy không tính vào doanh thu bán hàng.' },
  { value: 'revenue-trend', label: 'Doanh thu theo thời gian', explanation: 'Cùng điều kiện ghi nhận doanh thu như tổng quan, chia theo ngày/tháng/năm trong múi giờ Việt Nam; mỗi kỳ có doanh thu bán, sửa, tiền hoàn ghi giảm và doanh thu thuần.' },
  { value: 'orders', label: 'Tình hình đơn hàng', explanation: 'Đếm đơn được tạo trong khoảng ngày và phân loại theo trạng thái hiện tại. Giá trị chờ xử lý là tổng tiền đơn PENDING và APPROVED; số đơn đã giao và thực thu được trả riêng, không coi mọi đơn tạo ra là doanh thu.' },
  { value: 'top-products', label: 'Sản phẩm bán chạy', explanation: 'Thống kê sản phẩm từ đơn đủ điều kiện bán hàng đã giao và thanh toán thành công. Giá trị tiền hàng đã phân bổ giảm giá, trước hoàn tiền; không cộng phí giao hàng hoặc phí sửa chữa.' },
  { value: 'category-sales', label: 'Bán hàng theo danh mục', explanation: 'Nhóm các dòng hàng đủ điều kiện doanh thu theo danh mục; hiển thị số lượng, giá trị tiền hàng trước hoàn và tỷ trọng. Không phân bổ hoàn tiền tổng phiếu vào danh mục.' },
  { value: 'brand-sales', label: 'Bán hàng theo hãng', explanation: 'Nhóm các dòng hàng đủ điều kiện doanh thu theo hãng; hiển thị số lượng, giá trị tiền hàng sau giảm giá trước hoàn và tỷ trọng.' },
  { value: 'refunds', label: 'Tình hình hoàn tiền', explanation: 'Tách hoàn do trả hàng và hoàn do hủy đơn. Tổng hoàn thành công tính theo thời điểm hoàn thực tế; hoàn đang chờ được trình bày riêng. Chỉ khoản hoàn đủ điều kiện doanh thu được ghi giảm doanh thu; hoàn của đơn hủy vẫn có trong thống kê hoàn và dòng tiền.' },
  { value: 'cash-flow', label: 'Thu / chi tiền', explanation: 'Tổng thu = các Payment thành công trong kỳ, gồm đơn hàng và sửa chữa. Tổng chi = Refund thành công do trả hàng và hủy đơn trong kỳ. Thu ròng = tổng thu − tổng chi. Bao gồm thu/hoàn của đơn hủy, nên thu ròng không đồng nghĩa doanh thu thuần.' },
];
const labels: Record<string, string> = {
  salesRevenue: 'Doanh thu bán hàng', repairRevenue: 'Doanh thu sửa chữa', grossRevenue: 'Tổng doanh thu trước hoàn', recognizedRevenueRefundAmount: 'Hoàn tiền ghi giảm doanh thu', netRevenue: 'Doanh thu thuần', recognizedOrderCount: 'Đơn ghi nhận doanh thu', recognizedRepairCount: 'Phiếu sửa ghi nhận doanh thu',
  orderCollectedAmount: 'Thực thu đơn hàng', repairCollectedAmount: 'Thực thu sửa chữa', totalCollectedAmount: 'Tổng tiền đã thu', returnRefundAmount: 'Đã hoàn do trả hàng', cancellationRefundAmount: 'Đã hoàn do hủy đơn', totalRefundedAmount: 'Tổng tiền đã hoàn', netCollectedAmount: 'Thu ròng', successfulPaymentCount: 'Giao dịch thu thành công', successfulRefundCount: 'Giao dịch hoàn thành công',
  totalOrders: 'Tổng đơn tạo trong kỳ', ordersByStatus: 'Đơn theo trạng thái', pendingOrderValue: 'Giá trị đơn chờ xử lý', deliveredAndPaidOrderCount: 'Đơn đã giao và thực thu', successfulReturnRefundAmount: 'Hoàn trả hàng thành công', cancelledOrderRefundAmount: 'Hoàn đơn hủy thành công', totalSuccessfulRefundAmount: 'Tổng hoàn thành công', pendingRefundAmount: 'Hoàn tiền đang chờ', successfulRefundsInPeriod: 'Các khoản hoàn thành công', nonSuccessfulRefundsCreatedInPeriod: 'Khoản hoàn tạo trong kỳ chưa thành công',
  periods: 'Doanh thu theo kỳ', periodStart: 'Đầu kỳ', products: 'Sản phẩm bán chạy', categories: 'Theo danh mục', brands: 'Theo hãng', productId: 'Mã sản phẩm', categoryId: 'Mã danh mục', brandId: 'Mã hãng', name: 'Tên', brandName: 'Hãng', quantitySold: 'Số lượng bán', goodsSalesBeforeRefund: 'Tiền hàng trước hoàn', sharePercentage: 'Tỷ trọng (%)', type: 'Loại', status: 'Trạng thái', count: 'Số lượng', amount: 'Số tiền',
};
function display(key: string, value: unknown) {
  if ((key === 'status' || key === 'type') && typeof value === 'string') return statusText(value);
  return formatReportValue(key, value);
}
export function ReportsPage() {
  const now = new Date(); const localDate = (date: Date) => `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
  const [report, setReport] = useState('overview'); const [fromDate, setFrom] = useState(localDate(new Date(now.getFullYear(), now.getMonth(), 1))); const [toDate, setTo] = useState(localDate(now));
  const [groupBy, setGroup] = useState('DAY'); const [top, setTop] = useState(10);
  const valid = !!fromDate && !!toDate && fromDate <= toDate;
  const query = useQuery({ queryKey: ['reports-live', report, fromDate, toDate, groupBy, top], enabled: valid,
    queryFn: () => reportApi.get(report, { fromDate, toDate, groupBy: report === 'revenue-trend' ? groupBy : undefined, top: report === 'top-products' ? top : undefined }) });
  const overviewTrend = useQuery({ queryKey: ['report-overview-trend', fromDate, toDate], enabled: valid && report === 'overview',
    queryFn: () => reportApi.get('revenue-trend', { fromDate, toDate, groupBy: 'DAY' }) });
  return <div className="space-y-5"><h1 className="text-2xl font-bold">Báo cáo thống kê</h1>
    <div className="grid gap-3 md:grid-cols-3"><Choice label="Loại báo cáo" value={report} onChange={value => value && setReport(value)} options={reportTypes} all="Chọn báo cáo" />
      <DateField label="Từ ngày" value={fromDate} onChange={value => setFrom(value)} /><DateField label="Đến ngày" value={toDate} onChange={value => setTo(value)} />
      {report === 'revenue-trend' && <Choice label="Gom theo" value={groupBy} onChange={value => value && setGroup(value)} options={[{ value: 'DAY', label: 'Ngày' }, { value: 'MONTH', label: 'Tháng' }, { value: 'YEAR', label: 'Năm' }]} />}
      {report === 'top-products' && <Field label="Số sản phẩm"><Input type="number" min="1" max="50" step="1" value={top} onChange={e => setTop(Math.min(50, Math.max(1, Number(e.target.value))))} /></Field>}
    </div><p className="rounded border bg-muted p-4 text-sm">{reportTypes.find(item => item.value === report)?.explanation}</p>
    {!valid ? <p role="alert">Chọn khoảng ngày hợp lệ.</p> : <QueryState query={query} />}
    {valid && query.data && !query.error && <><div className="grid gap-4 md:grid-cols-3">{Object.entries(query.data).filter(([, value]) => !Array.isArray(value)).map(([key, value]) => <Panel key={key} title={labels[key] ?? key}><p className="text-2xl font-bold">{display(key, value)}</p></Panel>)}</div>
      <ReportCharts report={report} data={query.data} />
      {report === 'overview' && <><QueryState query={overviewTrend} />{overviewTrend.data && !overviewTrend.error && <RevenueTrendChart data={overviewTrend.data} />}</>}
      {Object.entries(query.data).filter(([, value]) => Array.isArray(value)).map(([key, value]) => <ReportTable key={key} title={labels[key] ?? key} rows={value as Record<string, unknown>[]} />)}
    </>}
  </div>;
}
function ReportTable({ title, rows }: { title: string; rows: Record<string, unknown>[] }) {
  const columns = [...new Set(rows.flatMap(row => Object.keys(row)))];
  const numeric = (key: string) => rows.some(row => typeof row[key] === 'number');
  return <Panel title={title}>{!rows.length ? <p>Không có dữ liệu trong kỳ.</p> : <div className="max-h-[36rem] overflow-auto rounded-xl border"><table className="w-full text-left text-sm"><thead className="sticky top-0 z-10 bg-muted"><tr>{columns.map(key => <th key={key} scope="col" className={`whitespace-nowrap border-b px-4 py-3 font-semibold ${numeric(key) ? 'text-right' : ''}`}>{labels[key] ?? key}</th>)}</tr></thead>
    <tbody className="divide-y">{rows.map((row, index) => <tr key={index} className="even:bg-muted/20 hover:bg-muted/40">{columns.map(key => <td key={key} className={`px-4 py-3 ${numeric(key) ? 'whitespace-nowrap text-right tabular-nums' : 'min-w-32'} ${key === 'netRevenue' ? 'font-semibold text-primary' : ''}`}>{display(key, row[key])}</td>)}</tr>)}</tbody></table></div>}</Panel>;
}
