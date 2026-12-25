export interface CreatePaymentRequest {
  acctId: number;
}

export interface PaymentDto {
  paymentId: string;
  acctId: number;
  amount: number;
  tranId: string;
  status: string;
  paidTs: string;
}
