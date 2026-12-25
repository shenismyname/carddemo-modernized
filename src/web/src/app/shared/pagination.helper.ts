import { Component, computed, input, output } from '@angular/core';

export interface PageMeta {
  page: number;
  pageSize: number;
  totalCount: number;
}

export function hasPreviousPage(meta: PageMeta): boolean {
  return meta.page > 1;
}

export function hasNextPage(meta: PageMeta): boolean {
  return meta.page * meta.pageSize < meta.totalCount;
}

export function totalPages(meta: PageMeta): number {
  return Math.max(1, Math.ceil(meta.totalCount / Math.max(1, meta.pageSize)));
}

@Component({
  selector: 'app-pf-pager',
  standalone: true,
  template: `
    <div class="pager">
      <span class="muted">
        Page {{ page() }} of {{ pageCount() }} · {{ totalCount() }} total
      </span>
      <div class="actions">
        <button
          type="button"
          class="btn"
          [disabled]="!canPrev()"
          (click)="pageChange.emit(page() - 1)"
        >
          Prev (PF7)
        </button>
        <button
          type="button"
          class="btn"
          [disabled]="!canNext()"
          (click)="pageChange.emit(page() + 1)"
        >
          Next (PF8)
        </button>
      </div>
    </div>
  `
})
export class PfPagerComponent {
  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly totalCount = input.required<number>();
  readonly pageChange = output<number>();

  readonly canPrev = computed(() =>
    hasPreviousPage({ page: this.page(), pageSize: this.pageSize(), totalCount: this.totalCount() })
  );
  readonly canNext = computed(() =>
    hasNextPage({ page: this.page(), pageSize: this.pageSize(), totalCount: this.totalCount() })
  );
  readonly pageCount = computed(() =>
    totalPages({ page: this.page(), pageSize: this.pageSize(), totalCount: this.totalCount() })
  );
}
