import { Routes } from '@angular/router';
import { authGuard, adminGuard } from './core/guards/auth.guard';
import { ShellComponent } from './layout/shell.component';
import { LoginComponent } from './features/login/login.component';
import { RoleMenuComponent } from './features/menu/role-menu.component';
import { UserListComponent } from './features/admin-users/user-list.component';
import { UserFormComponent } from './features/admin-users/user-form.component';
import { UserDeleteComponent } from './features/admin-users/user-delete.component';
import { ModulePlaceholderComponent } from './features/placeholder/module-placeholder.component';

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

      // Upcoming domain routes registered per docs/modernization-spec.md Section 7
      { path: 'accounts', component: ModulePlaceholderComponent, data: { title: 'Accounts', legacyScreen: 'COACTVW / COACTUP' } },
      { path: 'accounts/:id', component: ModulePlaceholderComponent, data: { title: 'Account View', legacyScreen: 'COACTVW' } },
      { path: 'accounts/:id/edit', component: ModulePlaceholderComponent, data: { title: 'Account Update', legacyScreen: 'COACTUP' } },
      { path: 'cards', component: ModulePlaceholderComponent, data: { title: 'Credit Cards', legacyScreen: 'COCRDLI' } },
      { path: 'cards/:cardNo', component: ModulePlaceholderComponent, data: { title: 'Credit Card View', legacyScreen: 'COCRDSL' } },
      { path: 'cards/:cardNo/edit', component: ModulePlaceholderComponent, data: { title: 'Credit Card Update', legacyScreen: 'COCRDUP' } },
      { path: 'transactions', component: ModulePlaceholderComponent, data: { title: 'Transactions', legacyScreen: 'COTRN00' } },
      { path: 'transactions/new', component: ModulePlaceholderComponent, data: { title: 'Add Transaction', legacyScreen: 'COTRN02' } },
      { path: 'transactions/:tranId', component: ModulePlaceholderComponent, data: { title: 'Transaction View', legacyScreen: 'COTRN01' } },
      { path: 'billpay', component: ModulePlaceholderComponent, data: { title: 'Bill Payment', legacyScreen: 'COBIL00' } },
      { path: 'billpay/:acctId', component: ModulePlaceholderComponent, data: { title: 'Bill Payment', legacyScreen: 'COBIL00' } },
      { path: 'reports', component: ModulePlaceholderComponent, data: { title: 'Transaction Reports', legacyScreen: 'CORPT00' } }
    ]
  },
  { path: '**', redirectTo: 'login' }
];
