import { getToken } from './auth.js';

export const mockMode = import.meta.env.MODE === 'mock';

export async function authenticatedFetch(path, options) {
    const headers = new Headers(options?.headers);
    const token = mockMode ? null : getToken();
    if (token) headers.set('Authorization', `Bearer ${token}`);

    const response = await fetch(path, { ...options, headers });
    if (response.ok) return response;

    const details = await response.json().catch(() => null);
    const message = response.status === 401
        ? 'Сессия истекла. Войдите снова.'
        : details?.message || details?.detail || details?.title || `Ошибка API: ${response.status}`;
    throw Object.assign(new Error(message), { status: response.status });
}

export async function request(path, options) {
    const response = await authenticatedFetch(path, options);
    return response.status === 204 ? null : response.json();
}

export function json(method, body) {
    return {
        method,
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body),
    };
}
