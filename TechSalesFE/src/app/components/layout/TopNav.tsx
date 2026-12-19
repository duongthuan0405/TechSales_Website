import { Search, User } from 'lucide-react';
import { Button } from '../ui/button';
import { Input } from '../ui/input';
import { NotificationDropdown } from './NotificationDropdown';
import { useNavigate } from 'react-router';
import { useAuth } from '../../context/AuthContext';
import { useState } from 'react';

interface TopNavProps {
  userName: string;
  userRole: string;
  userAvatar?: string;
  onLogout: () => void;
}

export function TopNav({ userName, userRole, userAvatar, onLogout }: TopNavProps) {
  const navigate = useNavigate();
  const { user } = useAuth();
  const [keyword, setKeyword] = useState('');
  const profilePaths: Record<string, string> = {
    Customer: '/customer/profile', Staff: '/sales/profile',
    'Business Admin': '/business/profile', 'Technical Admin': '/technical/profile',
  };
  return (
    <div className="flex h-16 items-center justify-between border-b border-border bg-background px-6">
      <div className="flex items-center gap-4 flex-1 max-w-xl">
        <form className="relative flex-1" onSubmit={event => { event.preventDefault(); navigate(`${user?.role === 'Staff' ? '/sales/products' : user && user.role !== 'Customer' ? '/business/products' : '/customer/products'}?keyword=${encodeURIComponent(keyword.trim())}`); }}>
          <Search className="absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
          <Input
            type="search"
            placeholder="Tìm kiếm nhanh..."
            aria-label="Tìm sản phẩm" value={keyword} onChange={event => setKeyword(event.target.value)}
            className="pl-9 h-10 rounded-xl bg-muted/50 border-none focus-visible:ring-1 focus-visible:ring-primary/20 font-medium text-xs tracking-wider placeholder:text-muted-foreground/50"
          />
        </form>
      </div>
      <div className="flex items-center gap-6">
        {user ? <><NotificationDropdown />
        <div className="flex items-center gap-3 pl-4 border-l border-border/50">
          <div className="text-right">
            <div className="text-sm font-medium">{userName}</div>
            <div className="text-xs text-muted-foreground">{userRole}</div>
          </div>
          <button type="button" aria-label="Tài khoản cá nhân" title="Tài khoản cá nhân" onClick={() => navigate(profilePaths[user?.role ?? 'Customer'])} className="flex h-10 w-10 items-center justify-center rounded-full bg-primary text-primary-foreground overflow-hidden">
            {userAvatar ? (
              <img src={userAvatar} alt={userName} className="h-full w-full object-cover" />
            ) : (
              <User className="h-5 w-5" />
            )}
          </button>
        </div>
        <Button variant="outline" size="sm" onClick={onLogout}>
          Đăng xuất
        </Button>
        </> : <><Button variant="outline" size="sm" onClick={() => navigate('/auth/signup')}>Đăng ký</Button>
          <Button size="sm" onClick={() => navigate('/auth/login')}>Đăng nhập</Button></>}
      </div>
    </div>
  );
}
