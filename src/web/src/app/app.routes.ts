import { Routes } from '@angular/router';
import { authGuard, adminGuard } from './core/guards/auth.guard';
import { ShellComponent } from './layout/shell.component';
import { LoginComponent } from './features/login/login.component';
import { RoleMenuComponent } from './features/menu/role-menu.component';
import { UserListComponent } from './features/admin-users/user-list.component';
import { UserFormComponent } from './features/admin-users/user-form.component';
import { UserDeleteComponent } from './features/admin-users/user-delete.component';
import { AccountListComponent } from './features/accounts/account-list.component';
import { AccountDetailComponent } from './features/accounts/account-detail.component';
import { AccountEditComponent } from './features/accounts/account-edit.component';
import { CardListComponent } from './features/cards/card-list.component';
import { CardDetailComponent } from './features/cards/card-detail.component';
import { CardEditComponent } from './features/cards/card-edit.component';
import { TransactionListComponent } from './features/transactions/transaction-list.component';
import { TransactionDetailComponent } from './features/transactions/transaction-detail.component';
import { TransactionCreateComponent } from './features/transactions/transaction-create.component';
import { BillPaymentComponent } from './features/billpay/bill-payment.component';
import { TransactionReportComponent } from './features/reports/transaction-report.component';

export const routes: Routes = [
  { path: 'login', component: LoginComponent },
  {
    path: '',
    component: ShellComponent,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'menu' },
      { path: 'menu', component: RoleMenuComponent, data: { menuRole: 'User' } },
      { path: 'admin', component: RoleMenuComponent, canActivate: [adminGuard], data: { menuRole: 'Admin' } },
      { path: 'admin/users', component: UserListComponent, canActivate: [adminGuard] },
      { path: 'admin/users/new', component: UserFormComponent, canActivate: [adminGuard] },
      { path: 'admin/users/:id', component: UserFormComponent, canActivate: [adminGuard] },
      { path: 'admin/users/:id/delete', component: UserDeleteComponent, canActivate: [adminGuard] },

      { path: 'accounts', component: AccountListComponent },
      { path: 'accounts/:id', component: AccountDetailComponent },
      { path: 'accounts/:id/edit', component: AccountEditComponent },

      { path: 'cards', component: CardListComponent },
      { path: 'cards/:cardNo', component: CardDetailComponent },
      { path: 'cards/:cardNo/edit', component: CardEditComponent },

      { path: 'transactions', component: TransactionListComponent },
      { path: 'transactions/new', component: TransactionCreateComponent },
      { path: 'transactions/:tranId', component: TransactionDetailComponent },

      { path: 'billpay', component: BillPaymentComponent },
      { path: 'billpay/:acctId', component: BillPaymentComponent },

      { path: 'reports', component: TransactionReportComponent }
    ]
  },
  { path: '**', redirectTo: 'login' }
];
