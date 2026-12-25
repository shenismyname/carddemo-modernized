import { Injectable, signal } from '@angular/core';

export type StatusSeverity = 'info' | 'success' | 'error';

export interface StatusMessage {
  text: string;
  severity: StatusSeverity;
}

@Injectable({ providedIn: 'root' })
export class StatusMessageService {
  private readonly current = signal<StatusMessage | null>(null);
  readonly message = this.current.asReadonly();

  info(text: string): void {
    this.current.set({ text, severity: 'info' });
  }

  success(text: string): void {
    this.current.set({ text, severity: 'success' });
  }

  error(text: string): void {
    this.current.set({ text, severity: 'error' });
  }

  clear(): void {
    this.current.set(null);
  }
}
