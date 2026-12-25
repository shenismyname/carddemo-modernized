export interface CardDto {
  cardNum: string;
  acctId: number;
  embossedName: string;
  expirationDate: string;
  activeStatus: 'Y' | 'N' | string;
}

export interface CardXrefDto {
  cardNum: string;
  custId: number;
  acctId: number;
}

export interface UpdateCardRequest {
  embossedName: string;
  expirationDate: string;
  activeStatus: 'Y' | 'N';
  cvvCd?: number | null;
}

export interface CardListFilters {
  acctId?: number | null;
  cardNum?: string;
  status?: 'Y' | 'N' | '';
}
