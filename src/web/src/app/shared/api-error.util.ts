export function extractApiError(err: unknown, fallback: string): string {
  const httpErr = err as {
    error?: {
      message?: string;
      error?: string;
      title?: string;
      errors?: Record<string, string[]>;
    };
  } | null;

  const body = httpErr?.error;
  if (!body) {
    return fallback;
  }

  if (body.errors && typeof body.errors === 'object') {
    const messages = Object.values(body.errors).flat().filter(Boolean);
    if (messages.length > 0) {
      return messages.join(' ');
    }
  }

  if (typeof body.error === 'string' && body.error.trim()) {
    return body.error.trim();
  }

  if (typeof body.message === 'string' && body.message.trim()) {
    return body.message.trim();
  }

  if (typeof body.title === 'string' && body.title.trim()) {
    return body.title.trim();
  }

  return fallback;
}
