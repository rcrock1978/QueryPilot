/**
 * Lightweight fetch wrapper that:
 *   1. Injects the OIDC bearer token.
 *   2. Generates / propagates a correlation id for every request.
 *   3. Surfaces RFC 7807 problem details as typed errors.
 *
 * See specs/001-nl2sql-copilot/contracts/api.md §Conventions.
 */

import { z } from 'zod';

const problemSchema = z.object({
  type: z.string(),
  title: z.string(),
  status: z.number(),
  detail: z.string().optional(),
  instance: z.string().optional(),
  errors: z
    .array(z.object({ field: z.string(), code: z.string(), message: z.string().optional() }))
    .optional(),
});

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly title: string,
    message: string,
    public readonly fieldErrors?: ReadonlyArray<{ field: string; code: string; message?: string }>,
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

export interface ApiClientOptions {
  baseUrl: string;
  getAccessToken: () => Promise<string | null>;
  correlationIdFactory?: () => string;
}

export class ApiClient {
  private readonly baseUrl: string;
  private readonly getAccessToken: () => Promise<string | null>;
  private readonly correlationIdFactory: () => string;

  constructor(opts: ApiClientOptions) {
    this.baseUrl = opts.baseUrl.replace(/\/+$/, '');
    this.getAccessToken = opts.getAccessToken;
    this.correlationIdFactory =
      opts.correlationIdFactory ??
      (() =>
        globalThis.crypto.randomUUID
          ? globalThis.crypto.randomUUID()
          : Math.random().toString(36).slice(2));
  }

  async request<T>(path: string, init: RequestInit = {}): Promise<T> {
    const token = await this.getAccessToken();
    const correlationId = this.correlationIdFactory();
    const headers = new Headers(init.headers);
    headers.set('X-Correlation-Id', correlationId);
    if (token) headers.set('Authorization', `Bearer ${token}`);
    if (init.body && !headers.has('Content-Type')) {
      headers.set('Content-Type', 'application/json');
    }

    const response = await fetch(`${this.baseUrl}${path}`, { ...init, headers });
    if (!response.ok) {
      throw await this.toApiError(response);
    }
    if (response.status === 204) return undefined as T;
    return (await response.json()) as T;
  }

  private async toApiError(response: Response): Promise<ApiError> {
    const text = await response.text();
    try {
      const parsed = problemSchema.parse(JSON.parse(text));
      return new ApiError(
        parsed.status,
        parsed.title,
        parsed.detail ?? parsed.title,
        parsed.errors,
      );
    } catch {
      return new ApiError(response.status, response.statusText, text || response.statusText);
    }
  }
}
