import { useListUrlState } from '../../../dataHook/useListUrlState';
import { ListPagination } from '../../components/ui/list-pagination';
import { useApiError } from '../../../dataHook/useApiError';
import { useState } from "react";
import { Card, CardContent, CardHeader, CardTitle } from "../../components/ui/card";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "../../components/ui/table";
import { Badge } from "../../components/ui/badge";
import { Button } from "../../components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "../../components/ui/dialog";
import { 
  Ticket, 
  Plus, 
  CircleOff, 
  Loader2,
  Calendar,
  Zap,
  TrendingDown,
  Info,
  Pencil
} from "lucide-react";
import { 
  useGetVouchers, 
  useCreateVoucher, 
  useDeleteVoucher,
  useGetVoucher,
  useUpdateVoucher
} from "../../../dataHook/voucherDataHook";
import { Voucher, VoucherType } from "../../../models/ui_types/voucher";
import { toast } from "sonner";
import { VoucherForm } from "../../components/business/VoucherForm";
import { formatCurrency } from "../../../utils/format";
import { VoucherRequest } from '../../../services/voucherService';
import { ConfirmDialog } from '../../components/ui/confirm-dialog';

export function VoucherManagementPage() {
  const { pageNumber: page, setPageNumber: setPage, pageSize, setPageSize } = useListUrlState({});

  const { data: voucherData, isLoading, isFetching, error: apiError } = useGetVouchers(page, pageSize);
  useApiError(apiError);
  const createMutation = useCreateVoucher();
  const deactivateMutation = useDeleteVoucher(); // Still use the same hook as it calls the soft-delete API

  const [isFormOpen, setIsFormOpen] = useState(false);
  const [editingId, setEditingId] = useState<string>();
  const [pendingSave, setPendingSave] = useState<VoucherRequest | null>(null);
  const [deactivatingId, setDeactivatingId] = useState<string | null>(null);
  const { data: editingVoucher, isPending: detailLoading, error: detailError, refetch: retryDetail } = useGetVoucher(editingId);
  const updateMutation = useUpdateVoucher();
  const isSaving = createMutation.isPending || updateMutation.isPending;

  const handleSave = (data: VoucherRequest) => setPendingSave(data);

  const confirmSave = async () => {
    if (!pendingSave) return;
    try {
      if (editingId) await updateMutation.mutateAsync({ id: editingId, data: pendingSave });
      else await createMutation.mutateAsync(pendingSave);
      toast.success(editingId ? 'Đã cập nhật mã giảm giá.' : 'Đã tạo mã giảm giá thành công.');
      setIsFormOpen(false);
      setEditingId(undefined);
    } catch (error) {
      toast.error(error instanceof Error ? error.message : 'Không lưu được mã giảm giá.');
      throw error;
    }
  };

  const handleDeactivate = (id: string) => setDeactivatingId(id);
  const confirmDeactivate = async () => {
    if (!deactivatingId) return;
    try {
      await deactivateMutation.mutateAsync(deactivatingId);
      toast.success('Đã ngừng mã giảm giá.');
    } catch (error) {
      toast.error('Không ngừng được mã giảm giá.');
      throw error;
    }
  };

  const getStatusBadge = (voucher: Voucher) => {
    const now = new Date();
    const startDate = voucher.startDate ? new Date(voucher.startDate) : null;
    const endDate = voucher.endDate ? new Date(voucher.endDate) : null;

    if (!voucher.isActive) return <Badge variant="secondary">Đã ngừng</Badge>;
    if (voucher.usedCount >= voucher.maxUsage) return <Badge variant="destructive">Hết lượt</Badge>;
    if (endDate && now > endDate) return <Badge variant="destructive">Hết hạn</Badge>;
    if (startDate && now < startDate) return <Badge variant="outline">Chưa đến hạn</Badge>;
    
    return <Badge variant="success">Đang áp dụng</Badge>;
  };

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-3xl font-bold tracking-tight">Quản lý mã giảm giá</h1>
          <p className="text-muted-foreground">Tạo và quản lý mã giảm giá dành cho khách hàng</p>
        </div>
        <Button onClick={() => { setEditingId(undefined); setIsFormOpen(true); }}>
          <Plus className="mr-2 h-4 w-4" />
          Tạo mã giảm giá
        </Button>
      </div>

      {isLoading ? (
        <div className="flex h-64 items-center justify-center">
          <Loader2 className="h-8 w-8 animate-spin text-primary" />
        </div>
      ) : !voucherData?.items || voucherData.items.length === 0 ? (
        <Card className="flex h-64 flex-col items-center justify-center text-center">
          <Ticket className="h-12 w-12 text-muted-foreground mb-4" />
          <p className="text-xl font-semibold">Chưa có mã giảm giá</p>
          <p className="text-muted-foreground">Tạo mã giảm giá đầu tiên để bắt đầu</p>
        </Card>
      ) : (
        <Card>
          <CardHeader className="pb-2">
            <CardTitle className="text-lg font-medium">
              Danh sách mã giảm giá ({voucherData.totalCount})
            </CardTitle>
          </CardHeader>
          <CardContent>
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Mã giảm giá</TableHead>
                  <TableHead>Loại giảm</TableHead>
                  <TableHead>Giá trị</TableHead>
                  <TableHead>Đơn tối thiểu</TableHead>
                  <TableHead>Giảm tối đa</TableHead>
                  <TableHead>Lượt sử dụng</TableHead>
                  <TableHead>Thời gian áp dụng</TableHead>
                  <TableHead>Trạng thái</TableHead>
                  <TableHead className="text-right">Thao tác</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {voucherData.items.map((voucher) => (
                  <TableRow key={voucher.id}>
                    <TableCell className="font-mono font-bold text-primary">
                      {voucher.code}
                    </TableCell>
                    <TableCell>
                      {voucher.type === VoucherType.PERCENTAGE ? (
                        <span className="flex items-center gap-1"><TrendingDown className="h-3 w-3" /> Phần trăm</span>
                      ) : (
                        <span className="flex items-center gap-1"><Zap className="h-3 w-3" /> Số tiền</span>
                      )}
                    </TableCell>
                    <TableCell className="font-semibold">
                      {voucher.type === VoucherType.PERCENTAGE ? `${voucher.value}%` : formatCurrency(voucher.value)}
                    </TableCell>
                    <TableCell>{formatCurrency(voucher.minOrderAmount)}</TableCell>
                    <TableCell>{voucher.type === VoucherType.PERCENTAGE
                      ? (voucher.maximumDiscountAmount != null ? formatCurrency(voucher.maximumDiscountAmount) : 'Không giới hạn') : '—'}</TableCell>
                    <TableCell>
                      <div className="space-y-1">
                        <div className="text-xs text-muted-foreground">
                          {voucher.usedCount} / {voucher.maxUsage === Number.MAX_SAFE_INTEGER ? 'Không giới hạn' : voucher.maxUsage} lượt
                        </div>
                        <div className="w-24 h-1.5 bg-muted rounded-full overflow-hidden">
                          <div 
                            className="h-full bg-primary" 
                            style={{ width: `${Math.min(100, (voucher.usedCount / voucher.maxUsage) * 100)}%` }}
                          />
                        </div>
                      </div>
                    </TableCell>
                    <TableCell>
                      <div className="flex flex-col text-xs gap-1">
                        <span className="flex items-center gap-1">
                          <Calendar className="h-3 w-3" /> 
                          {voucher.startDate ? new Date(voucher.startDate).toLocaleDateString('vi-VN') : 'Áp dụng ngay'}
                        </span>
                        <span className="text-muted-foreground pl-4">đến</span>
                        <span className="flex items-center gap-1">
                          <Calendar className="h-3 w-3" />
                          {voucher.endDate ? new Date(voucher.endDate).toLocaleDateString('vi-VN') : 'Không giới hạn'}
                        </span>
                      </div>
                    </TableCell>
                    <TableCell>{getStatusBadge(voucher)}</TableCell>
                    <TableCell className="text-right">
                      <Button variant="ghost" size="icon" title="Sửa mã giảm giá" aria-label={`Sửa ${voucher.code}`}
                        onClick={() => { setEditingId(voucher.id); setIsFormOpen(true); }}>
                        <Pencil className="h-4 w-4" />
                      </Button>
                      {voucher.isActive && (new Date() < new Date(voucher.endDate || '2099-12-31')) && (
                        <Button 
                          variant="ghost" 
                          size="icon" 
                          className="text-destructive hover:text-destructive hover:bg-destructive/10"
                          onClick={() => handleDeactivate(voucher.id)}
                          disabled={deactivateMutation.isPending}
                          title="Ngừng mã trước hạn"
                        >
                          <CircleOff className="h-4 w-4" />
                        </Button>
                      )}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
            
          </CardContent>
        </Card>
      )}

      <ListPagination pageNumber={page} pageSize={pageSize} totalCount={voucherData?.totalCount ?? 0}
        disabled={isFetching} onPageChange={setPage}
        onPageSizeChange={setPageSize} />

      {/* Info Card */}
      <Card className="bg-primary/5 border-primary/20">
        <CardContent className="p-4 flex gap-4">
          <Info className="h-5 w-5 text-primary shrink-0 mt-0.5" />
          <div className="text-sm">
            <p className="font-semibold text-primary">Điều kiện áp dụng</p>
            <ul className="list-disc list-inside text-muted-foreground mt-1 space-y-1">
              <li>Đơn hàng phải đạt giá trị tối thiểu để sử dụng mã giảm giá.</li>
              <li>Mã phần trăm tính trên tiền hàng trước giảm, không gồm phí giao hàng, và không vượt mức giảm tối đa nếu có.</li>
              <li>Mã không còn áp dụng khi hết hạn hoặc hết lượt sử dụng.</li>
            </ul>
          </div>
        </CardContent>
      </Card>

      {/* Form Dialog */}
      <Dialog open={isFormOpen} onOpenChange={open => { if (!isSaving && !pendingSave) { setIsFormOpen(open); if (!open) setEditingId(undefined); } }}>
        <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-2xl">
          <DialogHeader>
            <DialogTitle>{editingId ? 'Sửa mã giảm giá' : 'Tạo mã giảm giá mới'}</DialogTitle>
            <DialogDescription>
              {editingId ? 'Cập nhật cấu hình cho các lần áp dụng tiếp theo. Đơn đã chốt không thay đổi; mã đã ngừng không tự kích hoạt lại.' : 'Nhập thông tin để tạo mã giảm giá cho cửa hàng.'}
            </DialogDescription>
          </DialogHeader>
          {editingId && detailLoading ? <Loader2 className="mx-auto h-6 w-6 animate-spin" aria-label="Đang tải voucher" />
            : editingId && detailError ? <div role="alert" className="space-y-3"><p>{detailError.message}</p><Button onClick={() => retryDetail()}>Thử lại</Button></div>
            : <VoucherForm key={editingId ?? 'new'} voucher={editingId ? editingVoucher : undefined}
                onSubmit={handleSave} isLoading={isSaving} />}
        </DialogContent>
      </Dialog>
      <ConfirmDialog open={pendingSave !== null} onOpenChange={open => { if (!open) setPendingSave(null); }}
        title={editingId ? 'Xác nhận cập nhật voucher' : 'Xác nhận tạo voucher'}
        description={`Lưu mã ${pendingSave?.code ?? ''} với giá trị ${pendingSave?.value ?? 0}${pendingSave?.type === VoucherType.PERCENTAGE ? '%' : ' ₫'}?`}
        confirmText={editingId ? 'Lưu thay đổi' : 'Tạo voucher'} variant="info" busy={isSaving}
        onConfirm={confirmSave} />
      <ConfirmDialog open={deactivatingId !== null} onOpenChange={open => { if (!open) setDeactivatingId(null); }}
        title="Xác nhận ngừng voucher" description="Ngừng mã giảm giá trước hạn? Thao tác này không thể hoàn tác."
        confirmText="Ngừng voucher" variant="destructive" busy={deactivateMutation.isPending}
        onConfirm={confirmDeactivate} />
    </div>
  );
}
