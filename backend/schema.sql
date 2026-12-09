-- Esquema de la base D1 del ranking de Escoba.
-- Aplicar con: npx wrangler d1 execute escoba-ratings --remote --file=schema.sql

CREATE TABLE IF NOT EXISTS players (
  id          TEXT PRIMARY KEY,            -- GUID anónimo del dispositivo (32 hex)
  rating      INTEGER NOT NULL DEFAULT 1000,
  matches     INTEGER NOT NULL DEFAULT 0,
  secret_hash TEXT,                        -- SHA-256 del secreto del dispositivo (se fija en el primer uso)
  updated_at  INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS matches (
  id         TEXT PRIMARY KEY,             -- hash del compromiso de semilla (64 hex)
  status     TEXT NOT NULL,                -- finalizing | finalized | disputed | unrated
  created_at INTEGER NOT NULL,
  result     TEXT                          -- JSON con los cambios de ELO (solo finalized)
);

CREATE TABLE IF NOT EXISTS reports (
  match_id   TEXT NOT NULL,
  reporter   TEXT NOT NULL,
  canonical  TEXT NOT NULL,                -- informe en forma canónica (JSON)
  created_at INTEGER NOT NULL,
  PRIMARY KEY (match_id, reporter)
);

-- Baneos: SHA-256 (hex) del identificador del jugador. Se gestionan a mano con wrangler.
CREATE TABLE IF NOT EXISTS bans (
  hash       TEXT PRIMARY KEY,
  reason     TEXT,
  created_at INTEGER NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_players_rating ON players (rating DESC);
CREATE INDEX IF NOT EXISTS idx_reports_created ON reports (created_at);
