export interface PaymentMethod {
  id: string;
  name: string;
  type?: string;
  code?: string | null;
  description?: string;
  isActive: boolean;
  createdAt?: string;
}
