import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';

@Component({
  selector: 'app-module-placeholder',
  standalone: true,
  imports: [RouterLink],
  template: `
    <div class="card">
      <span class="screen-id">{{ legacyScreen }}</span>
      <h1>{{ title }}</h1>
      <p class="muted">
        This screen is wired into the CardDemo Angular shell and will be backed by its dedicated microservice in upcoming modernization phases.
      </p>
      <a routerLink="/menu" class="btn">Back to Main Menu (PF3)</a>
    </div>
  `,
  styles: [`
    .screen-id { font-family: var(--mono); font-size: 0.78rem; color: var(--accent); }
    h1 { margin: 0.2rem 0 0.75rem; font-size: 1.4rem; }
    .muted { color: var(--muted); margin-bottom: 1.25rem; }
  `]
})
export class ModulePlaceholderComponent {
  private readonly route = inject(ActivatedRoute);
  readonly title = (this.route.snapshot.data['title'] as string) ?? 'CardDemo Screen';
  readonly legacyScreen = (this.route.snapshot.data['legacyScreen'] as string) ?? '';
}
