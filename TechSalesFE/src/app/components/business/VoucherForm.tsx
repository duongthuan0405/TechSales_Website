import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import * as z from "zod";
import {
  Form,
  FormControl,
  FormField,
  FormItem,
  FormLabel,
  FormMessage,
} from "../ui/form";
import { Input } from "../ui/input";
import { Button } from "../ui/button";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "../ui/select";
import { Voucher, VoucherType } from "../../../models/ui_types/voucher";
import { VoucherRequest } from "../../../services/voucherService";
import { format } from 'date-fns';
import { Loader2 } from "lucide-react";
import { DatePicker } from '../ui/date-picker';

const optionalPositiveInteger = z.preprocess(value => value === '' || value == null ? null : Number(value),
  z.number().int('Phải là số nguyên.').positive('Phải lớn hơn 0.').max(Number.MAX_SAFE_INTEGER).nullable());
const voucherSchema = z.object({
  code: z.string().trim().min(1, "Vui lòng nhập mã giảm giá.").max(50, 'Mã tối đa 50 ký tự.'),
  type: z.nativeEnum(VoucherType),
  value: z.coerce.number().int('Giá trị giảm phải là số nguyên.').min(1, "Giá trị giảm phải lớn hơn 0.").max(Number.MAX_SAFE_INTEGER),
  maxUsage: optionalPositiveInteger.refine(value => value == null || value <= 2147483647, 'Số lượt vượt giới hạn cho phép.'),
  minOrderAmount: z.coerce.number().int('Số tiền phải là số nguyên.').min(0, "Giá trị đơn tối thiểu không được âm.").max(Number.MAX_SAFE_INTEGER),
  maximumDiscountAmount: optionalPositiveInteger,
  startDate: z.string().optional(),
  endDate: z.string().optional(),
}).refine(data => data.type !== VoucherType.PERCENTAGE || data.value <= 100, {
  message: 'Phần trăm giảm không được vượt quá 100%.', path: ['value'],
});

type VoucherFormValues = z.infer<typeof voucherSchema>;

interface VoucherFormProps {
  onSubmit: (data: VoucherRequest) => void;
  isLoading?: boolean;
  voucher?: Voucher;
}

export function VoucherForm({ onSubmit, isLoading, voucher }: VoucherFormProps) {
  const dateValue = (value?: string) => value ? format(new Date(value), 'yyyy-MM-dd') : '';
  const form = useForm<VoucherFormValues>({
    resolver: zodResolver(voucherSchema) as any,
    defaultValues: {
      code: voucher?.code ?? "",
      type: voucher?.type ?? VoucherType.FIXED,
      value: voucher?.value ?? 1,
      maxUsage: voucher ? (voucher.maxUsage === Number.MAX_SAFE_INTEGER ? null : voucher.maxUsage) : 100,
      minOrderAmount: voucher?.minOrderAmount ?? 0,
      maximumDiscountAmount: voucher?.maximumDiscountAmount ?? null,
      startDate: dateValue(voucher?.startDate),
      endDate: dateValue(voucher?.endDate),
    },
  });

  const handleFormSubmit = (data: VoucherFormValues) => {
    if (data.maxUsage != null && data.maxUsage < (voucher?.usedCount ?? 0)) {
      form.setError('maxUsage', { message: `Không được thấp hơn ${voucher!.usedCount} lượt đã sử dụng.` });
      return;
    }
    // Transform empty strings to undefined and convert to ISO string for the API
    const submissionData = {
      ...data,
      code: data.code.toUpperCase(),
      maximumDiscountAmount: data.type === VoucherType.PERCENTAGE ? data.maximumDiscountAmount : null,
      startDate: data.startDate ? (!form.formState.dirtyFields.startDate && voucher?.startDate ? voucher.startDate : new Date(data.startDate).toISOString()) : undefined,
      endDate: data.endDate ? (!form.formState.dirtyFields.endDate && voucher?.endDate ? voucher.endDate : new Date(data.endDate).toISOString()) : undefined,
    };
    if (submissionData.startDate && submissionData.endDate && Date.parse(submissionData.endDate) <= Date.parse(submissionData.startDate)) {
      form.setError('endDate', { message: 'Ngày kết thúc phải sau ngày bắt đầu.' });
      return;
    }
    onSubmit(submissionData);
  };

  return (
    <Form {...form}>
      <form onSubmit={form.handleSubmit(handleFormSubmit)} className="space-y-4">
        <fieldset disabled={isLoading} className="space-y-4">
        <FormField
          control={form.control}
          name="code"
          render={({ field }) => (
            <FormItem>
              <FormLabel>Mã giảm giá</FormLabel>
              <FormControl>
                <Input placeholder="SUMMER2024" {...field} className="uppercase" />
              </FormControl>
              <FormMessage />
            </FormItem>
          )}
        />

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <FormField
            control={form.control}
            name="type"
            render={({ field }) => (
              <FormItem>
                <FormLabel>Loại giảm giá</FormLabel>
                <Select onValueChange={value => { field.onChange(value); if (value === VoucherType.FIXED) form.setValue('maximumDiscountAmount', null, { shouldValidate: true }); }} value={field.value} disabled={isLoading}>
                  <FormControl>
                    <SelectTrigger>
                      <SelectValue placeholder="Chọn loại" />
                    </SelectTrigger>
                  </FormControl>
                  <SelectContent>
                    <SelectItem value={VoucherType.FIXED}>Số tiền (VND)</SelectItem>
                    <SelectItem value={VoucherType.PERCENTAGE}>Phần trăm (%)</SelectItem>
                  </SelectContent>
                </Select>
                <FormMessage />
              </FormItem>
            )}
          />
          <FormField
            control={form.control}
            name="value"
            render={({ field }) => (
              <FormItem>
                <FormLabel>Giá trị giảm</FormLabel>
                <FormControl>
                  <Input type="number" min="1" step="1" max={form.watch('type') === VoucherType.PERCENTAGE ? 100 : undefined} {...field} />
                </FormControl>
                <FormMessage />
              </FormItem>
            )}
          />
        </div>

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <FormField
            control={form.control}
            name="maxUsage"
            render={({ field }) => (
              <FormItem>
                <FormLabel>Lượt sử dụng tối đa (tùy chọn)</FormLabel>
                <FormControl>
                  <Input type="number" min={Math.max(1, voucher?.usedCount ?? 0)} step="1" placeholder="Để trống nếu không giới hạn" {...field} value={field.value ?? ''} />
                </FormControl>
                <FormMessage />
              </FormItem>
            )}
          />
          <FormField
            control={form.control}
            name="minOrderAmount"
            render={({ field }) => (
              <FormItem>
                <FormLabel>Giá trị đơn tối thiểu (VND)</FormLabel>
                <FormControl>
                  <Input type="number" min="0" step="1" {...field} />
                </FormControl>
                <FormMessage />
              </FormItem>
            )}
          />
        </div>

        {form.watch('type') === VoucherType.PERCENTAGE && <FormField
          control={form.control} name="maximumDiscountAmount"
          render={({ field }) => <FormItem>
            <FormLabel>Số tiền giảm tối đa (VND, tùy chọn)</FormLabel>
            <FormControl><Input type="number" min="1" step="1" placeholder="Để trống nếu không giới hạn" {...field} value={field.value ?? ''} /></FormControl>
            <p className="text-xs text-muted-foreground">Tiền giảm theo phần trăm sẽ không vượt quá mức này.</p>
            <FormMessage />
          </FormItem>}
        />}

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <FormField
            control={form.control}
            name="startDate"
            render={({ field }) => (
              <FormItem>
                <FormLabel>Ngày bắt đầu (tùy chọn)</FormLabel>
                <FormControl>
                  <DatePicker value={field.value ?? ''} onChange={field.onChange} placeholder="Chọn ngày bắt đầu" disabled={isLoading} clearable />
                </FormControl>
                <FormMessage />
              </FormItem>
            )}
          />
          <FormField
            control={form.control}
            name="endDate"
            render={({ field }) => (
              <FormItem>
                <FormLabel>Ngày kết thúc (tùy chọn)</FormLabel>
                <FormControl>
                  <DatePicker value={field.value ?? ''} onChange={field.onChange} placeholder="Chọn ngày kết thúc" disabled={isLoading} clearable />
                </FormControl>
                <FormMessage />
              </FormItem>
            )}
          />
        </div>

        <div className="flex justify-end pt-4">
          <Button type="submit" disabled={isLoading} className="w-full">
            {isLoading && <Loader2 className="mr-2 h-4 w-4 animate-spin" />}
            {voucher ? 'Lưu thay đổi' : 'Tạo mã giảm giá'}
          </Button>
        </div>
        </fieldset>
      </form>
    </Form>
  );
}
