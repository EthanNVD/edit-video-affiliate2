// CloneVoice license server — Cloudflare Worker + D1.
// Secrets (wrangler secret put): SIGNING_KEY (private ECDSA P-256 JWK), KEY_PEPPER, ADMIN_TOKEN.
import ADMIN_HTML from './admin.html';

const HOUR = 3600_000;
const DAY = 24 * HOUR;
const REFRESH_AFTER = 3 * DAY;      // the app checks in again after 3 days
const OFFLINE_LIMIT = 14 * DAY;     // and stops generating after 14 days without a check
const ATTEMPTS_PER_HOUR = 30;       // per IP, against key guessing
const enc = new TextEncoder();

const b64 = bytes => { let s = ''; for (const b of new Uint8Array(bytes)) s += String.fromCharCode(b); return btoa(s); };
const unb64 = text => Uint8Array.from(atob(text), c => c.charCodeAt(0));
const hex = bytes => [...new Uint8Array(bytes)].map(b => b.toString(16).padStart(2, '0')).join('');

function json(body, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'content-type': 'application/json; charset=utf-8', 'cache-control': 'no-store' }
  });
}

// Keys: CV-XXXXX-XXXXX-XXXXX-XXXXX, 100 random bits in Crockford base32 (no I, L, O, U).
const ALPHABET = '0123456789ABCDEFGHJKMNPQRSTVWXYZ';
function newKey() {
  const random = crypto.getRandomValues(new Uint8Array(20));
  const chars = [...random].map(b => ALPHABET[b % 32]).join('');
  return 'CV-' + chars.match(/.{5}/g).join('-');
}
function normalizeKey(key) {
  const clean = String(key || '').toUpperCase().replace(/[^0-9A-Z]/g, '').replace(/O/g, '0').replace(/[IL]/g, '1');
  return /^CV[0-9A-HJKMNP-TV-Z]{20}$/.test(clean) ? 'CV-' + clean.slice(2).match(/.{5}/g).join('-') : null;
}
async function keyHash(env, key) {
  const hmac = await crypto.subtle.importKey('raw', enc.encode(env.KEY_PEPPER), { name: 'HMAC', hash: 'SHA-256' }, false, ['sign']);
  return hex(await crypto.subtle.sign('HMAC', hmac, enc.encode(key)));
}

function sameMachine(stored, current) {
  // Hardware drifts (new RAM, disk, NIC). Compare only components both sides know; allow one difference.
  let present = 0, matches = 0;
  for (let i = 0; i < 4; i++) {
    if (!stored[i] || !current[i]) continue;
    present++;
    if (stored[i] === current[i]) matches++;
  }
  return present >= 2 && matches >= Math.max(2, present - 1);
}

async function rateLimited(env, ip) {
  const window = Math.floor(Date.now() / HOUR);
  const row = await env.DB.prepare(
    'INSERT INTO attempts (ip, window, count) VALUES (?, ?, 1) ON CONFLICT (ip, window) DO UPDATE SET count = count + 1 RETURNING count'
  ).bind(ip, window).first();
  if (Math.random() < 0.02) await env.DB.prepare('DELETE FROM attempts WHERE window < ?').bind(window - 48).run();
  return row.count > ATTEMPTS_PER_HOUR;
}

async function logEvent(env, licenseId, type, detail, ip) {
  await env.DB.prepare('INSERT INTO events (license_id, type, detail, ip, at) VALUES (?, ?, ?, ?, ?)')
    .bind(licenseId, type, detail ? String(detail).slice(0, 500) : null, ip, Date.now()).run();
}

let signingKey;
async function sign(env, bytes) {
  signingKey ??= await crypto.subtle.importKey('jwk', JSON.parse(env.SIGNING_KEY), { name: 'ECDSA', namedCurve: 'P-256' }, false, ['sign']);
  return crypto.subtle.sign({ name: 'ECDSA', hash: 'SHA-256' }, signingKey, bytes); // IEEE P1363 (r||s)
}

// The engine key of a build, wrapped so only a client that knows this key and machine can open it.
async function wrapReleaseKey(releaseKey, key, fp, release) {
  const nonce = crypto.getRandomValues(new Uint8Array(12));
  const material = await crypto.subtle.importKey('raw', enc.encode(key + '|' + fp.join('|')), 'HKDF', false, ['deriveKey']);
  const kek = await crypto.subtle.deriveKey({ name: 'HKDF', hash: 'SHA-256', salt: nonce, info: enc.encode('clonevoice-engine-v1') },
    material, { name: 'AES-GCM', length: 256 }, false, ['encrypt']);
  const data = await crypto.subtle.encrypt({ name: 'AES-GCM', iv: nonce, additionalData: enc.encode(release) }, kek, releaseKey);
  return { nonce: b64(nonce), data: b64(data) };
}

async function activate(request, env) {
  const ip = request.headers.get('cf-connecting-ip') || 'local';
  if (await rateLimited(env, ip)) return json({ error: 'Thử quá nhiều lần. Hãy đợi một giờ rồi thử lại.' }, 429);
  let body;
  try { body = await request.json(); } catch { return json({ error: 'Yêu cầu không hợp lệ.' }, 400); }
  const key = normalizeKey(body.key);
  const fp = Array.isArray(body.fp) && body.fp.length === 4 && body.fp.every(x => x === '' || /^[0-9a-f]{64}$/.test(x)) ? body.fp : null;
  const release = typeof body.release === 'string' && /^[0-9A-Za-z._-]{6,64}$/.test(body.release) ? body.release : null;
  const app = typeof body.app === 'string' ? body.app.slice(0, 32) : '';
  if (!key) return json({ error: 'Key không đúng định dạng. Key có dạng CV-XXXXX-XXXXX-XXXXX-XXXXX.' }, 400);
  if (!fp || fp.filter(Boolean).length < 2 || !release) return json({ error: 'Yêu cầu không hợp lệ.' }, 400);

  const license = await env.DB.prepare('SELECT * FROM licenses WHERE key_hash = ?').bind(await keyHash(env, key)).first();
  if (!license) { await logEvent(env, null, 'bad-key', key.slice(-5), ip); return json({ error: 'Key không đúng hoặc không tồn tại.' }, 404); }
  if (license.status !== 'active') {
    await logEvent(env, license.id, 'revoked-use', app, ip);
    return json({ error: 'Key này đã bị thu hồi. Hãy liên hệ người bán.', revoked: true }, 403);
  }
  const stored = license.fp ? JSON.parse(license.fp) : null;
  if (stored && !sameMachine(stored, fp)) {
    await logEvent(env, license.id, 'other-machine', JSON.stringify(fp.map(x => x.slice(0, 8))), ip);
    return json({ error: 'Key này đã được kích hoạt trên một máy khác. Mỗi key chỉ dùng cho một máy; liên hệ người bán nếu bạn đổi máy.' }, 409);
  }
  const releaseRow = await env.DB.prepare('SELECT key_b64 FROM releases WHERE id = ?').bind(release).first();
  if (!releaseRow) {
    await logEvent(env, license.id, 'unknown-release', release, ip);
    return json({ error: 'Phiên bản app này chưa được nhà phát hành đăng ký. Hãy tải bản mới nhất.' }, 426);
  }

  const now = Date.now();
  const payload = {
    v: 1, lid: license.id, hint: license.key_hint, customer: license.customer, fp, rel: release,
    iat: now, refresh: now + REFRESH_AFTER, exp: now + OFFLINE_LIMIT
  };
  const payloadBytes = enc.encode(JSON.stringify(payload));
  const signature = await sign(env, payloadBytes);
  const wrap = await wrapReleaseKey(unb64(releaseRow.key_b64), key, fp, release);

  await env.DB.prepare(
    'UPDATE licenses SET fp = ?, activated_at = COALESCE(activated_at, ?), last_seen = ?, last_ip = ?, app_version = ? WHERE id = ?'
  ).bind(JSON.stringify(fp), now, now, ip, app, license.id).run();
  if (!stored) await logEvent(env, license.id, 'activated', app, ip);
  return json({ license: b64(payloadBytes), signature: b64(signature), wrap });
}

// ---------------------------------------------------------------- admin
function authorized(request, env) {
  const supplied = (request.headers.get('authorization') || '').replace(/^Bearer\s+/i, '');
  const expected = env.ADMIN_TOKEN || '';
  if (!expected || supplied.length !== expected.length) return false;
  let diff = 0;
  for (let i = 0; i < expected.length; i++) diff |= supplied.charCodeAt(i) ^ expected.charCodeAt(i);
  return diff === 0;
}

async function createLicense(env, { customer = '', contact = '', note = '' }, replaces = null) {
  const key = newKey();
  const id = crypto.randomUUID();
  await env.DB.prepare('INSERT INTO licenses (id, key_hash, key_hint, customer, contact, note, created_at) VALUES (?, ?, ?, ?, ?, ?, ?)')
    .bind(id, await keyHash(env, key), key.slice(-5), String(customer).slice(0, 120), String(contact).slice(0, 120),
      String(note).slice(0, 500), Date.now()).run();
  await logEvent(env, id, 'created', replaces ? 'thay cho ' + replaces : null, 'admin');
  return { id, key };
}

async function admin(request, env, url) {
  if (!authorized(request, env)) return json({ error: 'Sai mật khẩu quản trị.' }, 401);
  const parts = url.pathname.replace(/^\/admin\/api\//, '').split('/');
  const body = request.method === 'POST' ? await request.json().catch(() => ({})) : {};

  if (parts[0] === 'licenses' && parts.length === 1 && request.method === 'GET') {
    const q = '%' + (url.searchParams.get('q') || '') + '%';
    const { results } = await env.DB.prepare(
      `SELECT id, key_hint, customer, contact, note, status, created_at, activated_at, last_seen, last_ip, app_version,
              revoked_at, revoked_reason, replaced_by, fp IS NOT NULL AS bound
         FROM licenses WHERE customer LIKE ?1 OR contact LIKE ?1 OR note LIKE ?1 OR key_hint LIKE ?1
        ORDER BY created_at DESC LIMIT 500`).bind(q).all();
    return json({ licenses: results });
  }
  if (parts[0] === 'licenses' && parts.length === 1 && request.method === 'POST') return json(await createLicense(env, body));
  if (parts[0] === 'licenses' && parts.length === 3 && request.method === 'POST') {
    const license = await env.DB.prepare('SELECT * FROM licenses WHERE id = ?').bind(parts[1]).first();
    if (!license) return json({ error: 'Không tìm thấy key.' }, 404);
    if (parts[2] === 'revoke' || parts[2] === 'reissue') {
      let created = null;
      if (parts[2] === 'reissue') created = await createLicense(env, { customer: license.customer, contact: license.contact, note: license.note }, license.id);
      await env.DB.prepare('UPDATE licenses SET status = ?, revoked_at = ?, revoked_reason = ?, replaced_by = ? WHERE id = ?')
        .bind('revoked', Date.now(), String(body.reason || (created ? 'Cấp key mới (đổi máy)' : 'Thu hồi')).slice(0, 200), created?.id ?? null, license.id).run();
      await logEvent(env, license.id, 'revoked', body.reason || null, 'admin');
      return json(created ? { revoked: license.id, ...created } : { revoked: license.id });
    }
    if (parts[2] === 'delete') {
      // An active key must be revoked first, so a click cannot silently cut off a paying customer.
      if (license.status === 'active') return json({ error: 'Hãy thu hồi key trước khi xóa.' }, 409);
      await env.DB.prepare('DELETE FROM licenses WHERE id = ?').bind(license.id).run();
      await logEvent(env, license.id, 'deleted', license.customer, 'admin');
      return json({ deleted: license.id });
    }
    if (parts[2] === 'note') {
      await env.DB.prepare('UPDATE licenses SET customer = ?, contact = ?, note = ? WHERE id = ?')
        .bind(String(body.customer ?? license.customer).slice(0, 120), String(body.contact ?? license.contact).slice(0, 120),
          String(body.note ?? license.note).slice(0, 500), license.id).run();
      return json({ saved: true });
    }
  }
  if (parts[0] === 'events' && request.method === 'GET') {
    const license = url.searchParams.get('license');
    const { results } = license
      ? await env.DB.prepare('SELECT * FROM events WHERE license_id = ? ORDER BY at DESC LIMIT 200').bind(license).all()
      : await env.DB.prepare("SELECT * FROM events WHERE type IN ('other-machine', 'revoked-use', 'bad-key', 'unknown-release') ORDER BY at DESC LIMIT 200").all();
    return json({ events: results });
  }
  if (parts[0] === 'releases' && request.method === 'GET') {
    const { results } = await env.DB.prepare('SELECT id, note, created_at FROM releases ORDER BY created_at DESC').all();
    return json({ releases: results });
  }
  if (parts[0] === 'releases' && request.method === 'POST') {
    if (!/^[0-9A-Za-z._-]{6,64}$/.test(body.id || '') || unb64(body.key || '').length !== 32) return json({ error: 'Phiên bản không hợp lệ.' }, 400);
    await env.DB.prepare('INSERT INTO releases (id, key_b64, note, created_at) VALUES (?, ?, ?, ?) ON CONFLICT (id) DO UPDATE SET key_b64 = excluded.key_b64, note = excluded.note')
      .bind(body.id, body.key, String(body.note || '').slice(0, 200), Date.now()).run();
    return json({ saved: body.id });
  }
  return json({ error: 'Không có thao tác này.' }, 404);
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    try {
      if (url.pathname === '/v1/activate' && request.method === 'POST') return await activate(request, env);
      if (url.pathname === '/health') return json({ ok: true });
      if (url.pathname === '/admin' || url.pathname === '/admin/') {
        return new Response(ADMIN_HTML, { headers: {
          'content-type': 'text/html; charset=utf-8', 'cache-control': 'no-store', 'x-frame-options': 'DENY',
          'content-security-policy': "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'"
        } });
      }
      if (url.pathname.startsWith('/admin/api/')) return await admin(request, env, url);
      return json({ error: 'Không tìm thấy.' }, 404);
    } catch (error) {
      console.error(error);
      return json({ error: 'Máy chủ bản quyền gặp lỗi. Hãy thử lại sau.' }, 500);
    }
  }
};
