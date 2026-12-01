// Creates the license signing key pair and the two server secrets.
// Usage: node scripts/generate-keys.mjs <output-folder>
// Keep the output folder private and backed up: losing SIGNING_KEY means every app build must be re-released.
import { mkdirSync, writeFileSync, existsSync } from 'node:fs';
import { join } from 'node:path';
import { webcrypto as crypto, randomBytes } from 'node:crypto';

const out = process.argv[2];
if (!out) { console.error('Usage: node scripts/generate-keys.mjs <output-folder>'); process.exit(1); }
if (existsSync(join(out, 'signing-key.jwk.json'))) { console.error('Keys already exist in ' + out + ' — refusing to overwrite.'); process.exit(1); }
mkdirSync(out, { recursive: true });

const pair = await crypto.subtle.generateKey({ name: 'ECDSA', namedCurve: 'P-256' }, true, ['sign', 'verify']);
const privateJwk = await crypto.subtle.exportKey('jwk', pair.privateKey);
const publicSpki = Buffer.from(await crypto.subtle.exportKey('spki', pair.publicKey)).toString('base64');
const token = (n) => randomBytes(n).toString('base64url');

writeFileSync(join(out, 'signing-key.jwk.json'), JSON.stringify(privateJwk));
writeFileSync(join(out, 'public-key.spki.b64'), publicSpki);
writeFileSync(join(out, 'key-pepper.txt'), token(32));
writeFileSync(join(out, 'admin-token.txt'), token(24));
console.log('Public key (goes into the app):\n' + publicSpki);
console.log('\nWrote signing-key.jwk.json, key-pepper.txt and admin-token.txt to ' + out);
