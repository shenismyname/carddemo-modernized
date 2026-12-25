export type ReportPreset = 'monthly' | 'yearly' | 'custom';
export type ReportGroupBy = 'account' | 'card' | 'type' | 'none';

export interface TransactionReportQuery {
  preset?: ReportPreset;
  from?: string;
  to?: string;
  acctId?: number | null;
  cardNum?: string;
  typeCd?: string;
  catCd?: number | null;
  groupBy?: ReportGroupBy;
  page?: number;
  pageSize?: number;
}

export interface TransactionReportGroupDto {
  groupKey: string;
  groupLabel: string;
  transactionCount: number;
  totalAmount: number;
}

export interface TransactionReportItemDto {
  tranId: string;
  typeCd: string;
  catCd: number;
  amt: number;
  cardNum: string | null;
  acctId: number;
  custId: number | null;
  customerName: string | null;
  embossedName: string | null;
  accountStatus: string | null;
  accountGroupId: string | null;
  merchantId: number | null;
  merchantName: string | null;
  merchantCity: string | null;
  merchantZip: string | null;
  origTs: string;
  eventSource: string;
}

export interface TransactionReportResponse {
  reportType: string;
  from: string | null;
  to: string | null;
  page: number;
  pageSize: number;
  totalCount: number;
  totalAmount: number;
  groups: TransactionReportGroupDto[];
  items: TransactionReportItemDto[];
}
