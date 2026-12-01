-- CloneVoice license server (Cloudflare D1 / SQLite)
CREATE TABLE IF NOT EXISTS licenses (
  id TEXT PRIMARY KEY,
  key_hash TEXT NOT NULL UNIQUE,          -- HMAC-SHA256(KEY_PEPPER, key): the key itself is never stored
  key_hint TEXT NOT NULL,                 -- last 5 characters, to recognise a key in the admin page
  customer TEXT NOT NULL DEFAULT '',
  contact TEXT NOT NULL DEFAULT '',
  note TEXT NOT NULL DEFAULT '',
  status TEXT NOT NULL DEFAULT 'active',  -- active | revoked
  fp TEXT,                                -- JSON array of 4 hashed machine components, null until activated
  created_at INTEGER NOT NULL,
  activated_at INTEGER,
  last_seen INTEGER,
  last_ip TEXT,
  app_version TEXT,
  revoked_at INTEGER,
  revoked_reason TEXT,
  replaced_by TEXT
);

-- One AES-256 key per app build: the encrypted engine of that build opens only with it.
CREATE TABLE IF NOT EXISTS releases (
  id TEXT PRIMARY KEY,
  key_b64 TEXT NOT NULL,
  note TEXT NOT NULL DEFAULT '',
  created_at INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS events (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  license_id TEXT,
  type TEXT NOT NULL,
  detail TEXT,
  ip TEXT,
  at INTEGER NOT NULL
);
CREATE INDEX IF NOT EXISTS events_license ON events (license_id, at);

-- Per-IP attempt counter (hourly window) against key guessing.
CREATE TABLE IF NOT EXISTS attempts (
  ip TEXT NOT NULL,
  window INTEGER NOT NULL,
  count INTEGER NOT NULL,
  PRIMARY KEY (ip, window)
);
