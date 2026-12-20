import { useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Bell, CheckCheck } from 'lucide-react';
import { useNavigate } from 'react-router';
import { toast } from 'sonner';
import api from '../../../api/apiClient';
import { NotificationPage, notificationKey, notificationPath } from '../../components/layout/NotificationDropdown';
import { OperationHeading, Pager, Panel, QueryState } from '../../components/operations/OperationsUI';
import { Button } from '../../components/ui/button';
import { useAuth } from '../../context/AuthContext';

export function NotificationsPage() {
  const { user } = useAuth();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(20);
  const [busy, setBusy] = useState(false);
  const key = notificationKey(user?.id ?? '');
  const notifications = useQuery({ queryKey: [...key, page, pageSize], enabled: !!user?.id,
    queryFn: () => api.get<NotificationPage>(`/api/notifications?pageNumber=${page}&pageSize=${pageSize}`) });
  const refresh = () => queryClient.invalidateQueries({ queryKey: key });
  const open = async (item: NotificationPage['items'][number]) => {
    try {
      if (!item.isRead) {
        await api.put(`/api/notifications/${item.id}/read`);
        await refresh();
      }
      const path = notificationPath(item, user?.role ?? 'Customer');
      if (path) navigate(path);
    } catch (error) {
      toast.error(error instanceof Error ? error.message : 'Không thể đánh dấu đã đọc.');
    }
  };

  return <div className="mx-auto max-w-5xl space-y-5">
    <OperationHeading title="Thông báo" description="Theo dõi các thay đổi liên quan đến đơn hàng và phiếu xử lý của bạn." icon={Bell}
      actions={<Button variant="outline" disabled={busy || !notifications.data?.unreadCount} onClick={async () => {
        setBusy(true);
        try { await api.put('/api/notifications/read-all'); await refresh(); }
        catch (error) { toast.error(error instanceof Error ? error.message : 'Không thể đánh dấu đã đọc.'); }
        finally { setBusy(false); }
      }}><CheckCheck className="size-4" />Đánh dấu đã đọc tất cả</Button>} />
    <QueryState query={notifications} />
    {notifications.data && <Panel title={`${notifications.data.totalCount} thông báo · ${notifications.data.unreadCount} chưa đọc`}>
      {!notifications.data.items.length ? <p className="py-8 text-center text-sm text-muted-foreground">Chưa có thông báo.</p>
        : <div className="divide-y rounded-xl border">{notifications.data.items.map(item => <button key={item.id} type="button"
          onClick={() => open(item)} className={`flex w-full gap-3 p-4 text-left hover:bg-muted/60 ${item.isRead ? '' : 'bg-primary/5'}`}>
          <span className={`mt-2 size-2 shrink-0 rounded-full ${item.isRead ? 'bg-transparent' : 'bg-primary'}`} />
          <span><span className="block font-semibold">{item.title}</span><span className="mt-1 block text-sm text-muted-foreground">{item.content}</span>
            {item.createdAt && <span className="mt-2 block text-xs text-muted-foreground">{new Date(item.createdAt).toLocaleString('vi-VN')}</span>}</span>
        </button>)}</div>}
      <Pager page={page} size={pageSize} total={notifications.data.totalCount} change={setPage}
        changeSize={size => { setPageSize(size); setPage(1); }} busy={notifications.isFetching} />
    </Panel>}
  </div>;
}
