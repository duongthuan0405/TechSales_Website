import { useEffect, useState } from 'react';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Bell, CheckCheck, LoaderCircle } from 'lucide-react';
import { useNavigate } from 'react-router';
import { HubConnectionBuilder } from '@microsoft/signalr';
import { toast } from 'sonner';
import api, { apiBaseUrl, refreshAccessToken } from '../../../api/apiClient';
import { useAuth } from '../../context/AuthContext';
import { Button } from '../ui/button';
import { Popover, PopoverContent, PopoverTrigger } from '../ui/popover';

export interface NotificationItem {
  id: string;
  kind?: string | null;
  refTo?: string | null;
  title: string;
  content: string;
  isRead: boolean;
  createdAt?: string | null;
}

export interface NotificationPage {
  items: NotificationItem[];
  totalCount: number;
  unreadCount: number;
  pageNumber: number;
  pageSize: number;
}

export const notificationKey = (userId: string) => ['notifications', userId];

export function notificationPath(item: NotificationItem, role: string): string | null {
  const base = role === 'Customer' ? '/customer' : role === 'Staff' ? '/sales'
    : role === 'Business Admin' ? '/business' : '/technical';
  if (item.kind === 'STAFF_ORDER' && item.refTo) return `${base}/orders/${item.refTo}`;
  if (item.kind === 'STAFF_REFUND' && item.refTo) return `${base}/refunds?orderId=${item.refTo}`;
  if (item.kind === 'ORDER' && item.refTo) return `${base}/orders/${item.refTo}`;
  if (item.kind === 'RETURN' && item.refTo) return `${base}/returns/${item.refTo}`;
  if (item.kind === 'REPAIR' && item.refTo) return `${base}/repairs/${item.refTo}`;
  if (item.kind === 'REVIEW' && item.refTo && role === 'Customer') return `/customer/products/${item.refTo}`;
  return null;
}

export function useNotificationHub(userId?: string) {
  const queryClient = useQueryClient();
  useEffect(() => {
    if (!userId) return;
    let disposed = false;
    let retryTimer: ReturnType<typeof setTimeout> | undefined;
    const connection = new HubConnectionBuilder()
      .withUrl(`${apiBaseUrl}/hubs/notifications`, {
        accessTokenFactory: async () => {
          const token = localStorage.getItem('token');
          if (!token) return '';
          let expiresAt: number | undefined;
          try {
            const encoded = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
            const payload = JSON.parse(atob(encoded));
            if (typeof payload.exp === 'number') expiresAt = payload.exp * 1000;
          } catch {
            // The server will reject an invalid token during the handshake.
          }
          if (expiresAt && expiresAt < Date.now() + 30_000) return refreshAccessToken();
          return token;
        },
      })
      .withAutomaticReconnect([0, 2_000, 10_000, 30_000])
      .build();
    connection.on('NotificationsChanged', () => {
      queryClient.invalidateQueries({ queryKey: notificationKey(userId) });
    });
    connection.onreconnected(() => {
      queryClient.invalidateQueries({ queryKey: notificationKey(userId) });
    });
    const connect = async () => {
      if (disposed || !localStorage.getItem('token')) return;
      try {
        await connection.start();
        if (disposed) await connection.stop();
        else queryClient.invalidateQueries({ queryKey: notificationKey(userId) });
      } catch {
        if (!disposed) retryTimer = setTimeout(connect, 3_000);
      }
    };
    connection.onclose(() => {
      if (!disposed) retryTimer = setTimeout(connect, 3_000);
    });
    connect();
    return () => {
      disposed = true;
      if (retryTimer) clearTimeout(retryTimer);
      void connection.stop();
    };
  }, [userId, queryClient]);
}

export function NotificationDropdown() {
  const { user } = useAuth();
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [busy, setBusy] = useState(false);
  useNotificationHub(user?.id);
  const notifications = useQuery({ queryKey: notificationKey(user?.id ?? ''), enabled: !!user?.id,
    queryFn: () => api.get<NotificationPage>('/api/notifications?pageNumber=1&pageSize=10') });

  const markRead = async (item: NotificationItem) => {
    try {
      if (!item.isRead) {
        await api.put(`/api/notifications/${item.id}/read`);
        await queryClient.invalidateQueries({ queryKey: notificationKey(user?.id ?? '') });
      }
      const path = notificationPath(item, user?.role ?? 'Customer');
      if (path) navigate(path);
    } catch (error) {
      toast.error(error instanceof Error ? error.message : 'Không thể đánh dấu đã đọc.');
    }
  };

  return <Popover>
    <PopoverTrigger asChild>
      <Button variant="ghost" size="icon" aria-label={`Thông báo${notifications.data?.unreadCount ? `, ${notifications.data.unreadCount} chưa đọc` : ''}`} className="relative">
        <Bell className="h-5 w-5" />{!!notifications.data?.unreadCount && <span className="absolute -right-1 -top-1 flex min-w-5 items-center justify-center rounded-full bg-rose-600 px-1 text-[10px] font-bold text-white">{notifications.data.unreadCount > 99 ? '99+' : notifications.data.unreadCount}</span>}
      </Button>
    </PopoverTrigger>
    <PopoverContent align="end" className="w-[min(24rem,calc(100vw-2rem))] p-0">
      <div className="flex items-center justify-between border-b px-4 py-3"><h2 className="font-semibold">Thông báo</h2>
        <Button size="sm" variant="ghost" disabled={busy || !notifications.data?.unreadCount} onClick={async () => {
          setBusy(true);
          try { await api.put('/api/notifications/read-all'); await queryClient.invalidateQueries({ queryKey: notificationKey(user?.id ?? '') }); }
          catch (error) { toast.error(error instanceof Error ? error.message : 'Không thể đánh dấu đã đọc.'); }
          finally { setBusy(false); }
        }}><CheckCheck className="size-4" />Đọc tất cả</Button></div>
      {notifications.isPending ? <p className="flex items-center gap-2 p-4 text-sm text-muted-foreground"><LoaderCircle className="size-4 animate-spin" />Đang tải…</p>
        : notifications.error ? <p className="p-4 text-sm text-destructive">Không tải được thông báo.</p>
        : !notifications.data?.items.length ? <p className="p-6 text-center text-sm text-muted-foreground">Chưa có thông báo.</p>
        : <div className="max-h-80 divide-y overflow-y-auto">{notifications.data.items.map(item => <button key={item.id} type="button" onClick={() => markRead(item)}
          className={`block w-full px-4 py-3 text-left transition-colors hover:bg-muted ${!item.isRead ? 'bg-primary/5' : ''}`}>
          <span className="flex items-start gap-2"><span className={`mt-1.5 size-2 shrink-0 rounded-full ${item.isRead ? 'bg-transparent' : 'bg-primary'}`} />
            <span className="min-w-0"><span className="block text-sm font-semibold">{item.title}</span><span className="mt-0.5 block text-xs text-muted-foreground">{item.content}</span>
              {item.createdAt && <span className="mt-1 block text-[11px] text-muted-foreground">{new Date(item.createdAt).toLocaleString('vi-VN')}</span>}</span></span>
        </button>)}</div>}
      <button type="button" className="w-full border-t px-4 py-3 text-center text-sm font-medium text-primary hover:bg-muted"
        onClick={() => navigate(`${user?.role === 'Customer' ? '/customer' : user?.role === 'Staff' ? '/sales' : user?.role === 'Business Admin' ? '/business' : '/technical'}/notifications`)}>Xem tất cả</button>
    </PopoverContent>
  </Popover>;
}
