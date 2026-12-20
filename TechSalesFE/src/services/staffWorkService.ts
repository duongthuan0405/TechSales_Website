import api from '../api/apiClient';

export interface StaffWorkOverview {
  orders: { pending: number; approved: number; shipping: number };
  returns: { checking: number; processing: number };
  repairs: { checking: number; inProgress: number; readyForPickup: number };
  payments: { pending: number };
  refunds: { pending: number };
}

export const staffWorkService = {
  getOverview: (): Promise<StaffWorkOverview> => api.get('/api/reports/staff-work-overview'),
};
