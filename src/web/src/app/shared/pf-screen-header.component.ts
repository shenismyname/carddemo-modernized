import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-pf-screen-header',
  standalone: true,
  imports: [RouterLink],
  template: `
    <div class="header-row">
      <div>
        <span class="screen-id">{{ screenId() }}</span>
        <h1>{{ title() }}</h1>
      </div>
      <div class="actions">
        <ng-content />
        <a [routerLink]="exitRoute()" class="btn">{{ exitLabel() }}</a>
      </div>
    </div>
  `
})
export class PfScreenHeaderComponent {
  readonly screenId = input.required<string>();
  readonly title = input.required<string>();
  readonly exitRoute = input<string | string[]>('/menu');
  readonly exitLabel = input<string>('Exit (PF3)');
}
