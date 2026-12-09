// Banea o desbanea un identificador de jugador en la base D1 de producción.
//   npm run ban -- <playerId> "motivo"      → banea
//   npm run unban -- <playerId>             → levanta el baneo
// Se guarda solo el SHA-256 del identificador (el mismo cálculo que usa el Worker y el juego).
import { createHash } from 'node:crypto';
import { spawnSync } from 'node:child_process';

const [mode, playerId, ...rest] = process.argv.slice(2);
if (!['ban', 'unban'].includes(mode) || !/^[0-9a-f]{32}$/.test(playerId ?? '')) {
  console.error('Uso: node scripts/ban.mjs ban|unban <playerId de 32 hex> [motivo]');
  process.exit(1);
}

const hash = createHash('sha256').update(playerId).digest('hex');
const reason = rest.join(' ').replaceAll("'", "''").slice(0, 200);
const sql =
  mode === 'ban'
    ? `INSERT OR REPLACE INTO bans (hash, reason, created_at) VALUES ('${hash}', '${reason}', ${Date.now()})`
    : `DELETE FROM bans WHERE hash = '${hash}'`;

const npx = process.platform === 'win32' ? 'npx.cmd' : 'npx';
const result = spawnSync(npx, ['wrangler', 'd1', 'execute', 'escoba-ratings', '--remote', '--command', sql], {
  stdio: 'inherit',
  shell: process.platform === 'win32',
});
process.exit(result.status ?? 1);
