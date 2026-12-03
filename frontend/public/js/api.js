import { API_BASE_URL, REQUEST_TIMEOUT_MS } from './config.js';

export class ApiError extends Error {
  // status 0 means the request never got a response (server down, no internet, timeout)
  constructor(status, problem) {
    super(problem?.detail || problem?.title || `Request failed (${status})`);
    this.name = 'ApiError';
    this.status = status;
    this.problem = problem || {};
  }

  // for 400 validation errors the useful text is inside "errors"
  get userMessage() {
    const fieldErrors = Object.values(this.problem.errors || {}).flat();
    return fieldErrors.length ? fieldErrors.join(' ') : this.message;
  }
}

async function request(path, { method = 'GET', body, signal } = {}) {
  const signals = [AbortSignal.timeout(REQUEST_TIMEOUT_MS)];
  if (signal) signals.push(signal);

  let response;
  try {
    response = await fetch(API_BASE_URL + path, {
      method,
      headers: body ? { 'Content-Type': 'application/json' } : undefined,
      body: body ? JSON.stringify(body) : undefined,
      signal: AbortSignal.any(signals),
    });
  } catch (err) {
    if (signal?.aborted) throw err;
    if (err.name === 'TimeoutError') {
      throw new ApiError(0, { detail: 'The server is taking too long to respond. Please try again.' });
    }
    throw new ApiError(0, { detail: "Can't reach the payroll server. Check that the API is running." });
  }

  const isJson = response.headers.get('content-type')?.includes('json');
  const data = isJson ? await response.json().catch(() => null) : null;

  if (!response.ok) throw new ApiError(response.status, data);
  return data;
}

export const api = {
  getPayrollRun: (month, year, page, pageSize, signal) =>
    request(`/api/payroll/${month}/${year}?page=${page}&pageSize=${pageSize}`, { signal }),

  getPreview: (month, year, signal) =>
    request(`/api/payroll/${month}/${year}/preview`, { signal }),

  runPayroll: (month, year) =>
    request('/api/payroll/run', { method: 'POST', body: { month, year } }),

  getPayslip: (runId, employeeId, signal) =>
    request(`/api/payroll/${runId}/slip/${employeeId}`, { signal }),
};
