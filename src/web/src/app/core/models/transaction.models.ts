export interface TransactionDto {
  tranId: string;
  typeCd: string;
  catCd: number;
  source: string | null;
  description: string | null;
  amt: number;
  merchantId: number | null;
  merchantName: string | null;
  merchantCity: string | null;
  merchantZip: string | null;
  cardNum: string;
  acctId: number | null;
  origTs: string;
  procTs: string;
  typeDescription?: string | null;
  categoryDescription?: string | null;
}

export interface CreateTransactionRequest {
  tranId?: string | null;
  cardNum?: string | null;
  acctId?: number | null;
  typeCd: string;
  catCd: number;
  source: string;
  description: string;
  amt: number;
  merchantId?: number | null;
  merchantName?: string | null;
  merchantCity?: string | null;
  merchantZip?: string | null;
  origTs?: string | null;
  procTs?: string | null;
}

export interface TranTypeDto {
  typeCd: string;
  description: string;
}

export interface TranCategoryDto {
  typeCd: string;
  catCd: number;
  description: string;
}

export interface TransactionListFilters {
  tranId?: string;
  cardNum?: string;
  acctId?: number | null;
  typeCd?: string;
  catCd?: number | null;
  from?: string;
  to?: string;
}
