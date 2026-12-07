import http from 'k6/http';
import { check, sleep } from 'k6';
import { Rate } from 'k6/metrics';

const serverErrors = new Rate('server_errors');
const base = __ENV.BASE_URL;
if (!/^http:\/\/(127\.0\.0\.1|localhost|host\.docker\.internal):\d+$/.test(base)) {
  throw new Error('Use the isolated local API.');
}

export const options = {
  scenarios: { ordinary: { executor: 'constant-vus', vus: 50, duration: '30s' } },
  thresholds: { http_req_duration: ['p(95)<=800'], server_errors: ['rate<=0.02'], checks: ['rate==1'] },
};

export function setup() {
  for (let i = 0; i < 5; i++) http.get(base + '/api/v1/batches?search=Sierra');
}

export default function () {
  const route = __ITER % 2 ? '/products/category/1?pageIndex=1&pageSize=10' : '/batches?search=Sierra';
  const response = http.get(base + '/api/v1' + route);
  serverErrors.add(response.status >= 500);
  check(response, { 'successful non-empty catalog': r => r.status === 200 &&
    (r.json('totalCount') || r.json('itemCount')) > 0 });
  sleep(0.25);
}
