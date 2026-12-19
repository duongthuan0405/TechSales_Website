import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import api from '../../../api/apiClient';
import { Button, Choice, Panel, QueryState, useOperation } from '../../components/operations/OperationsUI';

interface Permission { id: string; code: string; name: string; module: string }
interface Role { id: string; name: string; description?: string; permissions: Permission[] }
export function PermissionsPage() {
  const roles = useQuery({ queryKey: ['rbac-roles'], queryFn: () => api.get<Role[]>('/api/admin/rbac/roles') });
  const permissions = useQuery({ queryKey: ['rbac-permissions'], queryFn: () => api.get<Permission[]>('/api/admin/rbac/permissions') });
  const [roleId, setRole] = useState(''); const [selected, setSelected] = useState<string[] | null>(null); const task = useOperation();
  const role = roles.data?.find(item => item.id === roleId); const values = selected ?? role?.permissions.map(item => item.id) ?? [];
  return <div className="space-y-5"><h1 className="text-2xl font-bold">Phân quyền vai trò</h1><QueryState query={roles} /><QueryState query={permissions} />
    <Choice label="Vai trò" value={roleId} onChange={value => { setRole(value); setSelected(null); }} options={roles.data?.map(item => ({ value: item.id, label: item.name })) ?? []} all="Chọn vai trò" />
    {role && <Panel title={role.name}><p>{role.description}</p><div className="grid gap-3 md:grid-cols-2">{permissions.data?.map(permission => <label key={permission.id} className="flex gap-2 rounded border p-3"><input type="checkbox" disabled={task.busy} checked={values.includes(permission.id)} onChange={event => setSelected(event.target.checked ? [...values, permission.id] : values.filter(value => value !== permission.id))} /><span>{permission.name}<span className="block text-xs text-muted-foreground">{permission.module}</span></span></label>)}</div>
      <Button disabled={task.busy || !permissions.data} onClick={() => { if (window.confirm(`Lưu toàn bộ danh sách quyền cho vai trò ${role.name}?`)) task.run(async () => { await api.put(`/api/admin/rbac/roles/${role.id}/permissions`, { permissionIds: values }); setSelected(null); }); }}>Lưu quyền của vai trò</Button>
    </Panel>}
  </div>;
}
