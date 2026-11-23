import http from 'k6/http';
import { check } from 'k6';

// Baseline vs optimized sales report comparison.
// Usage:
//   1) Start the API with a seeded database (see tools/StokPlus.SeedTool).
//   2) STOK_TOKEN=<jwt> k6 run k6/sales-report.js
//
// Measures p95 latency for /api/reports/sales (naive in-memory aggregation)
// and /api/reports/sales/optimized (server-side aggregate + covering index).

const BASE = __ENV.BASE ?? 'http://localhost:5000';
const TOKEN = __ENV.STOK_TOKEN;

if (!TOKEN) {
  throw new Error('STOK_TOKEN env var is required (a valid admin JWT)');
}

// A 90-day window over the seeded 365-day date range.
const FROM = new Date(Date.now() - 90 * 24 * 3600 * 1000).toISOString().slice(0, 10);
const TO = new Date().toISOString().slice(0, 10);

const headers = { Authorization: `Bearer ${TOKEN}` };

export const options = {
  scenarios: {
    baseline: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: '10s', target: 5 },
        { duration: '30s', target: 5 },
        { duration: '10s', target: 0 },
      ],
      exec: 'baseline',
    },
    optimized: {
      executor: 'ramping-vus',
      // Run after the baseline so the two scenarios don't compete for SQL Server.
      startTime: '55s',
      startVUs: 0,
      stages: [
        { duration: '10s', target: 5 },
        { duration: '30s', target: 5 },
        { duration: '10s', target: 0 },
      ],
      exec: 'optimized',
    },
  },
  thresholds: {
    'http_req_duration{endpoint:baseline}': ['p(95)<5000'],
    'http_req_duration{endpoint:optimized}': ['p(95)<1000'],
  },
};

export function baseline() {
  const res = http.get(
    `${BASE}/api/reports/sales?from=${FROM}&to=${TO}`,
    { headers, tags: { endpoint: 'baseline' } },
  );
  check(res, {
    'baseline: status 200': (r) => r.status === 200,
  });
}

export function optimized() {
  const res = http.get(
    `${BASE}/api/reports/sales/optimized?from=${FROM}&to=${TO}`,
    { headers, tags: { endpoint: 'optimized' } },
  );
  check(res, {
    'optimized: status 200': (r) => r.status === 200,
  });
}
