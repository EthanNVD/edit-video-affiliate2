// End-to-end check of a running license server (local `wrangler dev` or deployed).
// Usage: node scripts/smoke-test.mjs <base-url> <admin-token> <public-key-spki-b64>
import { webcrypto as crypto, randomBytes, createHash } from 'node:crypto';
import assert from 'node:assert/strict';

const [base, adminToken, publicKeyB64] = process.argv.slice(2);
const enc = new TextEncoder();
const h = s => createHash('sha256').update(s).digest('hex');
const admin = (path, body) => fetch(base + '/admin/api/' + path, {
  method: body ? 'POST' : 'GET', headers: { authorization: 'Bearer ' + adminToken, 'content-type': 'application/json' },
  body: body ? JSON.stringify(body) : undefined
}).then(async r => ({ status: r.status, body: await r.json() }));
const activate = body => fetch(base + '/v1/activate', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify(body) })
  .then(async r => ({ status: r.status, body: await r.json() }));

const publicKey = await crypto.subtle.importKey('spki', Buffer.from(publicKeyB64, 'base64'), { name: 'ECDSA', namedCurve: 'P-256' }, false, ['verify']);
const release = 'test-' + randomBytes(4).toString('hex');
const releaseKey = randomBytes(32);
const machine = ['guid', 'board', 'cpu', 'disk'].map(x => h(x + '-A'));

assert.equal((await admin('licenses')).status, 200, 'admin list');
assert.equal((await fetch(base + '/admin/api/licenses').then(r => r.status)), 401, 'admin requires token');
assert.equal((await admin('releases', { id: release, key: releaseKey.toString('base64'), note: 'smoke' })).status, 200, 'release upload');
const created = (await admin('licenses', { customer: 'Khách thử', contact: '0900', note: 'smoke' })).body;
assert.match(created.key, /^CV-[0-9A-Z]{5}(-[0-9A-Z]{5}){3}$/, 'key format');

const first = await activate({ key: created.key.toLowerCase().replace(/-/g, ' '), fp: machine, release, app: '0.5.0' });
assert.equal(first.status, 200, 'activation: ' + JSON.stringify(first.body));
const payload = Buffer.from(first.body.license, 'base64');
assert.ok(await crypto.subtle.verify({ name: 'ECDSA', hash: 'SHA-256' }, publicKey, Buffer.from(first.body.signature, 'base64'), payload), 'signature');
const license = JSON.parse(payload);
assert.deepEqual(license.fp, machine); assert.equal(license.rel, release);
assert.ok(license.refresh - license.iat === 3 * 86400000 && license.exp - license.iat === 14 * 86400000, 'refresh 3 days, offline 14 days');

const nonce = Buffer.from(first.body.wrap.nonce, 'base64');
const material = await crypto.subtle.importKey('raw', enc.encode(created.key + '|' + machine.join('|')), 'HKDF', false, ['deriveKey']);
const kek = await crypto.subtle.deriveKey({ name: 'HKDF', hash: 'SHA-256', salt: nonce, info: enc.encode('clonevoice-engine-v1') }, material, { name: 'AES-GCM', length: 256 }, false, ['decrypt']);
const opened = Buffer.from(await crypto.subtle.decrypt({ name: 'AES-GCM', iv: nonce, additionalData: enc.encode(release) }, kek, Buffer.from(first.body.wrap.data, 'base64')));
assert.ok(opened.equals(releaseKey), 'engine key unwraps for this key and machine');

const newRam = [...machine]; newRam[3] = h('disk-B');
assert.equal((await activate({ key: created.key, fp: newRam, release })).status, 200, 'one changed component is still the same machine');
const otherMachine = ['guid', 'board', 'cpu', 'disk'].map(x => h(x + '-OTHER'));
assert.equal((await activate({ key: created.key, fp: otherMachine, release })).status, 409, 'other machine refused');
assert.equal((await activate({ key: created.key, fp: machine, release: 'not-registered' })).status, 426, 'unknown release refused');
assert.equal((await activate({ key: 'CV-00000-00000-00000-00000', fp: machine, release })).status, 404, 'wrong key');

const list = (await admin('licenses?q=smoke')).body.licenses;
const row = list.find(x => x.customer === 'Khách thử' && x.status === 'active');
const reissued = (await admin('licenses/' + row.id + '/reissue', { reason: 'Đổi máy' })).body;
assert.equal((await activate({ key: created.key, fp: machine, release })).status, 403, 'old key revoked');
assert.equal((await activate({ key: reissued.key, fp: otherMachine, release })).status, 200, 'new key works on the new machine');
const alerts = (await admin('events')).body.events.map(e => e.type);
assert.ok(alerts.includes('other-machine') && alerts.includes('revoked-use'), 'alerts logged');
console.log('LICENSE SERVER OK — release ' + release);
