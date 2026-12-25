import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import { MenuResponse } from '../../core/models/auth.models';

@Component({
  selector: 'app-role-menu',
  standalone: true,
  imports: [RouterLink, ReactiveFormsModule],
  template: `
    <div class="menu-page">
      @if (loading()) {
        <div class="card">Loading menu options...</div>
      } @else {
        @if (menu(); as currentMenu) {
          <div class="header-row">
            <div>
              <span class="screen-id">{{ currentMenu.legacyScreen }}</span>
              <h1>{{ currentMenu.title }}</h1>
            </div>

            <form [formGroup]="optionForm" (ngSubmit)="selectOption()" class="option-selector">
              <label for="optNum">Option #</label>
              <input
                id="optNum"
                type="number"
                min="1"
                [max]="currentMenu.items.length"
                formControlName="optionNumber"
                placeholder="1-{{ currentMenu.items.length }}"
              />
              <button type="submit" class="btn btn-primary">Go (Enter)</button>
            </form>
          </div>

          <div class="menu-grid">
            @for (item of currentMenu.items; track item.optionNumber) {
              <a [routerLink]="item.route" class="card menu-card">
                <div class="menu-card-top">
                  <span class="opt-num">{{ item.optionNumber < 10 ? '0' + item.optionNumber : item.optionNumber }}</span>
                  <span class="legacy-pgm">{{ item.legacyProgram }}</span>
                </div>
                <h2>{{ item.name }}</h2>
                <p>{{ item.description }}</p>
              </a>
            }
          </div>
        } @else {
          <div class="card">Unable to load menu options.</div>
        }
      }
    </div>
  `,
  styles: [`
    .header-row {
      display: flex;
      justify-content: space-between;
      align-items: flex-end;
      gap: 1rem;
      margin-bottom: 1.5rem;
      flex-wrap: wrap;
    }
    .screen-id {
      font-family: var(--mono);
      font-size: 0.78rem;
      color: var(--accent);
    }
    h1 {
      margin: 0.2rem 0 0;
      font-size: 1.6rem;
    }
    .option-selector {
      display: flex;
      align-items: center;
      gap: 0.5rem;
    }
    .option-selector label {
      font-size: 0.85rem;
      color: var(--muted);
    }
    .option-selector input {
      width: 5.5rem;
      padding: 0.5rem 0.65rem;
      border-radius: 6px;
      border: 1px solid var(--border);
      background: var(--surface);
      color: var(--text);
      font-family: var(--mono);
    }
    .menu-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(260px, 1fr));
      gap: 1rem;
    }
    .menu-card {
      display: flex;
      flex-direction: column;
      gap: 0.45rem;
      color: var(--text);
      text-decoration: none;
      transition: border-color 0.15s ease, transform 0.15s ease;
    }
    .menu-card:hover {
      border-color: var(--accent);
      transform: translateY(-2px);
      text-decoration: none;
    }
    .menu-card-top {
      display: flex;
      justify-content: space-between;
      align-items: center;
      font-family: var(--mono);
      font-size: 0.78rem;
    }
    .opt-num {
      color: var(--accent);
      font-weight: 700;
    }
    .legacy-pgm {
      color: var(--muted);
    }
    .menu-card h2 {
      margin: 0;
      font-size: 1.05rem;
    }
    .menu-card p {
      margin: 0;
      color: var(--muted);
      font-size: 0.86rem;
      line-height: 1.35;
    }
  `]
})
export class RoleMenuComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly status = inject(StatusMessageService);
  private readonly fb = inject(FormBuilder);

  readonly loading = signal(true);
  readonly menu = signal<MenuResponse | null>(null);

  readonly optionForm = this.fb.group({
    optionNumber: [null as number | null]
  });

  ngOnInit(): void {
    const requestedRole = this.route.snapshot.data['menuRole'] as 'Admin' | 'User' | undefined;
    this.auth.getMenu(requestedRole).subscribe({
      next: response => {
        this.menu.set(response);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.status.error('Failed to load role menu.');
      }
    });
  }

  selectOption(): void {
    const num = Number(this.optionForm.controls.optionNumber.value);
    const items = this.menu()?.items ?? [];
    const match = items.find(i => i.optionNumber === num);
    if (!match) {
      this.status.error('Please enter a valid option number.');
      return;
    }
    this.status.clear();
    this.router.navigateByUrl(match.route);
  }
}
