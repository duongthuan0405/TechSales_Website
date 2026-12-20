import { AccountDirectory } from '../../components/business/AccountDirectory';
import { useState } from 'react';
import { UserPlus } from 'lucide-react';
import { toast } from 'sonner';
import { useAuth } from '../../context/AuthContext';
import { useCreateUser } from '../../../dataHook/userDataHook';
import { UserForm } from '../../components/business/UserForm';
import { Button } from '../../components/ui/button';
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription } from '../../components/ui/dialog';
import { ConfirmDialog } from '../../components/ui/confirm-dialog';

export function StaffManagementPage() {
  const { user } = useAuth();
  const [open, setOpen] = useState(false);
  const [pendingStaff, setPendingStaff] = useState<any | null>(null);
  const create = useCreateUser();
  const canCreate = user?.role === 'Business Admin' || user?.role === 'Technical Admin';
  return <>
    <AccountDirectory title="Quản lý nhân viên" kind="staff" headerActions={canCreate &&
      <Button onClick={() => setOpen(true)}><UserPlus className="mr-2 size-4" />Thêm nhân viên</Button>} />
    {canCreate && <Dialog open={open} onOpenChange={value => { if (!create.isPending && !pendingStaff) setOpen(value); }}>
      <DialogContent className="max-h-[90vh] overflow-y-auto sm:max-w-xl"><DialogHeader>
        <DialogTitle>Thêm nhân viên bán hàng</DialogTitle><DialogDescription>Tạo tài khoản nhân viên bằng email và mật khẩu tạm thời.</DialogDescription>
      </DialogHeader>
      <UserForm forcedRole="Staff" currentUserRole={user?.role} isLoading={create.isPending} onSubmit={setPendingStaff} />
      </DialogContent>
    </Dialog>}
    <ConfirmDialog open={pendingStaff !== null} onOpenChange={value => { if (!value) setPendingStaff(null); }}
      title="Xác nhận tạo tài khoản nhân viên"
      description={`Tạo tài khoản nhân viên bán hàng cho ${pendingStaff?.email ?? 'email đã nhập'}?`}
      confirmText="Tạo tài khoản" variant="info" busy={create.isPending}
      onConfirm={async () => {
        if (!pendingStaff) return;
        try {
          await create.mutateAsync({ ...pendingStaff, role: 'Staff', roles: ['Staff'] });
          toast.success('Đã tạo tài khoản nhân viên.');
          setOpen(false);
        } catch (error) {
          toast.error(error instanceof Error ? error.message : 'Không tạo được tài khoản nhân viên.');
          throw error;
        }
      }} />
  </>;
}
