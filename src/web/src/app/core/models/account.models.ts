export interface AccountDto {
  acctId: number;
  activeStatus: 'Y' | 'N' | string;
  currBal: number;
  creditLimit: number;
  cashCreditLimit: number;
  openDate: string | null;
  expirationDate: string | null;
  reissueDate: string | null;
  currCycCredit: number;
  currCycDebit: number;
  addrZip: string | null;
  groupId: string | null;
}

export interface UpdateAccountRequest {
  activeStatus: 'Y' | 'N';
  currBal: number;
  creditLimit: number;
  cashCreditLimit: number;
  openDate: string | null;
  expirationDate: string | null;
  reissueDate: string | null;
  currCycCredit: number;
  currCycDebit: number;
  addrZip: string | null;
  groupId: string | null;
}

export interface AccountListFilters {
  status?: 'Y' | 'N' | '';
  groupId?: string;
}

export interface CustomerDto {
  custId: number;
  firstName: string;
  middleName: string | null;
  lastName: string;
  addrLine1: string | null;
  addrLine2: string | null;
  addrLine3: string | null;
  stateCd: string | null;
  countryCd: string | null;
  zip: string | null;
  phone1: string | null;
  phone2: string | null;
  ssnMasked: string | null;
  govtId: string | null;
  dob: string | null;
  eftAccountId: string | null;
  priCardHolderInd: 'Y' | 'N' | string | null;
  ficoScore: number | null;
}

export interface UpdateCustomerRequest {
  firstName: string;
  middleName: string | null;
  lastName: string;
  addrLine1: string | null;
  addrLine2: string | null;
  addrLine3: string | null;
  stateCd: string | null;
  countryCd: string | null;
  zip: string | null;
  phone1: string | null;
  phone2: string | null;
  ssn: string | null;
  govtId: string | null;
  dob: string | null;
  eftAccountId: string | null;
  priCardHolderInd: 'Y' | 'N' | null;
  ficoScore: number | null;
}
