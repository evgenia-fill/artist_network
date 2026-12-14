import assert from 'node:assert/strict';
import { randomBytes } from 'node:crypto';
import { setTimeout as delay } from 'node:timers/promises';

const web = process.env.PIXELFLOW_WEB_URL || 'http://127.0.0.1:8080';
const prometheus = process.env.PIXELFLOW_PROMETHEUS_URL || 'http://127.0.0.1:9090';
const loki = process.env.PIXELFLOW_LOKI_URL || 'http://127.0.0.1:3100';

async function call(path, { token, method, json, body, status = 200, base = web } = {}) {
    const headers = new Headers();
    if (token) headers.set('Authorization', `Bearer ${token}`);
    if (json) headers.set('Content-Type', 'application/json');
    const response = await fetch(new URL(path, base), {
        method, headers, body: json ? JSON.stringify(json) : body,
        signal: AbortSignal.timeout(10_000),
    });
    assert.equal(response.status, status, `${method ?? 'GET'} ${path} returned ${response.status}: ${response.ok ? '' : await response.text()}`);
    return response;
}

async function read(path, options) {
    return (await call(path, options)).json();
}

async function waitFor(check, message) {
    for (let attempt = 0; attempt < 60; attempt += 1) {
        if (await check()) return;
        await delay(1500);
    }
    assert.fail(message);
}

assert.match(await (await call('/')).text(), /<div id="root">/);
await call('/health');
const unauthorized = await call('/api/profile/me', { status: 401 });
const correlationId = unauthorized.headers.get('x-correlation-id');
assert.ok(correlationId, 'API did not return a correlation ID');

const suffix = randomBytes(5).toString('hex');
const password = 'smoke-test-password';
async function register(label) {
    const login = `${label}_${suffix}`;
    return read('/api/auth/register', { method: 'POST', json: { login, password, name: label, description: 'Smoke test' } });
}

const alice = await register('Alice');
const bob = await register('Bob');
const aliceAuth = { token: alice.token };
const bobAuth = { token: bob.token };
const bobProfile = `/api/users/${bob.user.id}`;
const credentials = { login: alice.user.login, password };
assert.equal((await read('/api/auth/login', { method: 'POST', json: credentials })).user.id, alice.user.id);
assert.equal((await read('/api/profile/me', aliceAuth)).name, 'Alice');
assert.equal((await read('/api/profile/me', {
    ...aliceAuth, method: 'PATCH', json: { name: 'Alice Updated', description: null },
})).name, 'Alice Updated');

const query = new URLSearchParams({ query: bob.user.login, page: 1 });
assert.equal((await read(`/api/users?${query}`, aliceAuth)).items[0].id, bob.user.id);
assert.equal((await read(`/api/friends/suggestions?${query}`, aliceAuth))[0].id, bob.user.id);
assert.equal((await read(bobProfile, aliceAuth)).isFriend, false);
await call(`${bobProfile}/images`, { ...aliceAuth, status: 404 });
await read('/api/friends', { ...aliceAuth, method: 'POST', json: { login: bob.user.login } });
assert.ok((await read('/api/friends', aliceAuth)).some((friend) => friend.id === bob.user.id));
assert.equal((await read(bobProfile, aliceAuth)).isFriend, true);

const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAACAAAAAYCAIAAAAUMWhjAAAAJElEQVR4nGP4nxJAU8QwasGoBaMWjFowasGoBaMWjFowNCwAAB33GUyIw4EZAAAAAElFTkSuQmCC', 'base64');
const upload = new FormData();
upload.set('file', new Blob([png], { type: 'image/png' }), 'smoke.png');
const { imageId } = await read('/api/images', { ...bobAuth, method: 'POST', body: upload, status: 201 });
const editorImage = `/api/images/${imageId}`;
const socialImage = `/api/social/images/${imageId}`;

const adjustments = [['brightness', 1.2], ['contrast', 0.9], ['blur', 1]];
for (const [type, value] of adjustments) {
    await read(`${editorImage}/${type}`, { ...bobAuth, method: 'POST', json: { value } });
}
const steps = adjustments.map(([type, value]) => ({ type, value }));
await read('/api/images/batch/apply-template', { ...bobAuth, method: 'POST', json: { imageIds: [imageId], steps } });
const job = await read(`${editorImage}/jobs`, { ...bobAuth, method: 'POST', json: { steps }, status: 202 });
await waitFor(async () => {
    const current = await read(`/api/jobs/${job.id}`, bobAuth);
    assert.notEqual(current.status, 'Failed', current.error);
    return current.status === 'Completed';
}, 'Worker did not finish the job');
assert.equal((await read(`${editorImage}/versions`, bobAuth)).length, 6);

assert.ok((await read('/api/feed', aliceAuth)).items.some((image) => image.id === imageId));
assert.ok((await read('/api/feed?scope=all', bobAuth)).items.some((image) => image.id === imageId));
assert.ok((await read('/api/feed?scope=me', bobAuth)).items.some((image) => image.id === imageId));
assert.equal((await read(`${bobProfile}/images`, aliceAuth)).items[0].id, imageId);
const file = await call(`${socialImage}/file`, aliceAuth);
assert.match(file.headers.get('content-type'), /^image\//);
assert.ok((await file.arrayBuffer()).byteLength);
assert.equal((await read(`${socialImage}/like`, { ...aliceAuth, method: 'PUT' })).likeCount, 1);
assert.equal((await read('/api/profile/me', bobAuth)).likesReceived, 1);
assert.equal((await read(`${socialImage}/like`, { ...aliceAuth, method: 'DELETE' })).likedByMe, false);

const visibility = `${editorImage}/visibility`;
assert.equal((await read(visibility, bobAuth)).isPrivate, false);
await call(visibility, { ...aliceAuth, status: 404 });
await call(visibility, { ...aliceAuth, method: 'PUT', json: { isPrivate: true }, status: 404 });
await call(visibility, { ...bobAuth, method: 'PUT', json: {}, status: 400 });
assert.equal((await read(visibility, { ...bobAuth, method: 'PUT', json: { isPrivate: true } })).isPrivate, true);
assert.equal((await read(`${bobProfile}/images`, aliceAuth)).totalCount, 0);
assert.equal((await read(bobProfile, aliceAuth)).imagesCount, 0);
assert.equal((await read('/api/feed?scope=all', aliceAuth)).items.some(({ id }) => id === imageId), false);
await call(`${socialImage}/file`, { ...aliceAuth, status: 404 });
await call(`${socialImage}/like`, { ...aliceAuth, method: 'PUT', status: 404 });
await call(`${socialImage}/like`, { ...aliceAuth, method: 'DELETE', status: 404 });
assert.equal((await read(`${bobProfile}/images`, bobAuth)).items[0].isPrivate, true);
await call(`${editorImage}/file`, bobAuth);
assert.equal((await read(`${editorImage}/versions`, bobAuth)).length, 6);
await read(visibility, { ...bobAuth, method: 'PUT', json: { isPrivate: false } });
await call(`${socialImage}/file`, aliceAuth);

upload.set('isPrivate', 'true');
const privateUpload = await read('/api/images', { ...bobAuth, method: 'POST', body: upload, status: 201 });
assert.equal((await read(`/api/images/${privateUpload.imageId}/visibility`, bobAuth)).isPrivate, true);
await call(`/api/social/images/${privateUpload.imageId}/file`, { ...aliceAuth, status: 404 });
assert.equal((await read(`${bobProfile}/images`, aliceAuth)).totalCount, 1);

await call(`/api/friends/${bob.user.id}`, { ...aliceAuth, method: 'DELETE', status: 204 });
await call(`${socialImage}/file`, { ...aliceAuth, status: 404 });

await waitFor(async () => {
    const { data } = await read('/api/v1/targets', { base: prometheus });
    return ['pixelflow-api', 'pixelflow-worker', 'pixelflow-rabbitmq', 'pixelflow-loki'].every((jobName) =>
        data.activeTargets.some(({ health, labels }) => health === 'up' && labels.job === jobName));
}, 'Prometheus targets did not become healthy');

const logQuery = new URLSearchParams({
    query: `{compose_service="api"} | json | correlationId="${correlationId}"`,
    since: '10m',
    limit: '1',
});
await waitFor(async () => {
    const { data } = await read(`/loki/api/v1/query_range?${logQuery}`, { base: loki });
    return data.result.some(({ values }) => values.length > 0);
}, 'API request log did not reach Loki');

console.log('Smoke test passed: web, auth, social API, editing, worker, Prometheus and Loki');
