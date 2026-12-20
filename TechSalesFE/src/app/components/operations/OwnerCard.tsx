import { useQuery } from '@tanstack/react-query';
import { Phone, UserRound } from 'lucide-react';
import { userService } from '../../../services/userService';
import { useAuth } from '../../context/AuthContext';

export function OwnerCard({ customerId }: { customerId?: string }) {
  const { user } = useAuth();
  const own = !!customerId && user?.id === customerId;
  const canReadCustomers = !!user && [user.role, ...(user.roles ?? [])].some(role => ['Staff', 'Business Admin', 'Technical Admin'].includes(role));
  const profile = useQuery({
    queryKey: ['owner-card', customerId],
    enabled: !!customerId && !own && canReadCustomers,
    queryFn: async () => {
      const result = await userService.getAccountPage('customers', { pageNumber: 1, pageSize: 20, keyword: customerId });
      return result.items.find(item => item.id === customerId) ?? null;
    },
    staleTime: 300000,
    retry: false,
  });
  const name = own ? user?.name : profile.data?.fullName;
  const phone = own ? user?.phone : profile.data?.phone;
  return <section aria-label="Chủ sở hữu" className="flex min-w-0 items-start gap-3 rounded-xl border border-blue-500/15 bg-blue-500/5 p-4">
    <span className="flex size-10 shrink-0 items-center justify-center rounded-full bg-blue-500/10 text-blue-700 dark:text-blue-300"><UserRound className="size-5" aria-hidden="true" /></span>
    <div className="min-w-0 space-y-1.5"><p className="text-xs font-medium text-muted-foreground">Chủ sở hữu</p><p className="font-semibold">{name || (!customerId ? 'Chưa xác định' : profile.isFetching ? 'Đang tải thông tin…' : 'Chưa có thông tin họ tên')}</p>
      <p className="break-all font-mono text-xs text-muted-foreground">ID: {customerId || '—'}</p>
      <p className="flex items-center gap-2 text-sm"><Phone className="size-3.5 shrink-0 text-muted-foreground" aria-hidden="true" />{phone || 'Chưa có số điện thoại'}</p>
      {profile.error && <button type="button" onClick={() => profile.refetch()} className="text-xs text-destructive underline">Không tải được thông tin. Thử lại</button>}
    </div>
  </section>;
}
