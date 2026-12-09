// Worker de Cloudflare para el ranking de Escoba: niveles ELO por identificador anónimo, partidas
// cerradas por consenso entre los informes de los jugadores y lista de baneos.
// Sin cuentas ni datos personales: el jugador es un GUID aleatorio y un secreto que solo conoce su dispositivo.

import { applyDelta, clamp, computeDeltas, INITIAL_RATING, isRated, MAX_RATING } from './elo.js';
import {
  evaluateConsensus,
  isPlayerId,
  MAX_BODY_BYTES,
  ratedPlayers,
  validateReport,
} from './report.js';

const CORS = {
  'access-control-allow-origin': '*',
  'access-control-allow-methods': 'GET, POST, OPTIONS',
  'access-control-allow-headers': 'content-type, x-player-secret',
  'access-control-max-age': '86400',
};

function json(data, status = 200, headers = {}) {
  return new Response(JSON.stringify(data), {
    status,
    headers: { 'content-type': 'application/json; charset=utf-8', ...CORS, ...headers },
  });
}

async function sha256Hex(text) {
  const bytes = new TextEncoder().encode(text);
  const hash = await crypto.subtle.digest('SHA-256', bytes);
  return [...new Uint8Array(hash)].map((b) => b.toString(16).padStart(2, '0')).join('');
}

export default {
  async fetch(request, env) {
    if (request.method === 'OPTIONS') {
      return new Response(null, { status: 204, headers: CORS });
    }
    const url = new URL(request.url);
    try {
      if (request.method === 'GET' && url.pathname === '/v1/health') {
        return json({ ok: true });
      }
      if (request.method === 'GET' && url.pathname === '/v1/ratings') {
        return await getRatings(url, env);
      }
      if (request.method === 'GET' && url.pathname === '/v1/bans') {
        return await getBans(env);
      }
      if (request.method === 'POST' && url.pathname === '/v1/players/register') {
        return await postRegister(request, env);
      }
      if (request.method === 'POST' && url.pathname === '/v1/matches/report') {
        return await postReport(request, env);
      }
      return json({ error: 'no encontrado' }, 404);
    } catch (error) {
      console.error(error);
      return json({ error: 'error interno' }, 500);
    }
  },
};

/** GET /v1/ratings?ids=a,b,c (máx. 4): nivel y partidas de cada jugador (1000 y 0 si no existe). */
async function getRatings(url, env) {
  const ids = (url.searchParams.get('ids') ?? '').split(',').filter(Boolean);
  if (ids.length === 0 || ids.length > 4 || !ids.every(isPlayerId)) {
    return json({ error: 'ids no válidos' }, 400);
  }
  const ratings = [];
  for (const id of ids) {
    const row = await env.DB.prepare('SELECT rating, matches FROM players WHERE id = ?').bind(id).first();
    ratings.push({ id, rating: row ? row.rating : INITIAL_RATING, matches: row ? row.matches : 0 });
  }
  return json({ ratings }, 200, { 'cache-control': 'no-store' });
}

/** GET /v1/bans: hashes SHA-256 de los identificadores baneados. */
async function getBans(env) {
  const { results } = await env.DB.prepare('SELECT hash FROM bans ORDER BY hash').all();
  return json({ hashes: results.map((r) => r.hash) }, 200, { 'cache-control': 'public, max-age=60' });
}

/** Comprueba (o fija en el primer uso) el secreto de un jugador. */
async function authenticate(env, playerId, secret) {
  if (typeof secret !== 'string' || secret.length < 16 || secret.length > 128) {
    return false;
  }
  const hash = await sha256Hex(secret);
  const row = await env.DB.prepare('SELECT secret_hash FROM players WHERE id = ?').bind(playerId).first();
  if (!row) {
    await env.DB.prepare(
      'INSERT OR IGNORE INTO players (id, rating, matches, secret_hash, updated_at) VALUES (?, ?, 0, ?, ?)',
    )
      .bind(playerId, INITIAL_RATING, hash, Date.now())
      .run();
    const again = await env.DB.prepare('SELECT secret_hash FROM players WHERE id = ?').bind(playerId).first();
    return again !== null && again.secret_hash === hash;
  }
  if (row.secret_hash === null || row.secret_hash === '') {
    // Jugador creado por una partida de otro (sin secreto aún): este dispositivo lo reclama.
    await env.DB.prepare("UPDATE players SET secret_hash = ? WHERE id = ? AND (secret_hash IS NULL OR secret_hash = '')")
      .bind(hash, playerId)
      .run();
    const claimed = await env.DB.prepare('SELECT secret_hash FROM players WHERE id = ?').bind(playerId).first();
    return claimed.secret_hash === hash;
  }
  return row.secret_hash === hash;
}

async function isBanned(env, playerId) {
  const row = await env.DB.prepare('SELECT 1 AS banned FROM bans WHERE hash = ?')
    .bind(await sha256Hex(playerId))
    .first();
  return row !== null;
}

/**
 * POST /v1/players/register { playerId }: fija el secreto del dispositivo (cabecera X-Player-Secret). El juego lo
 * llama al arrancar, antes de compartir el identificador en ninguna sala, para que nadie pueda reclamarlo antes.
 */
async function postRegister(request, env) {
  const text = await request.text();
  if (text.length > MAX_BODY_BYTES) {
    return json({ error: 'cuerpo demasiado grande' }, 413);
  }
  let body;
  try {
    body = JSON.parse(text);
  } catch {
    return json({ error: 'JSON no válido' }, 400);
  }
  if (body === null || typeof body !== 'object' || !isPlayerId(body.playerId)) {
    return json({ error: 'playerId no válido' }, 400);
  }
  if (!(await authenticate(env, body.playerId, request.headers.get('x-player-secret')))) {
    return json({ error: 'secreto no válido' }, 403);
  }
  return json({ ok: true });
}

/** POST /v1/matches/report: un jugador informa del resultado; la partida se cierra cuando todos coinciden. */
async function postReport(request, env) {
  const text = await request.text();
  if (text.length > MAX_BODY_BYTES) {
    return json({ error: 'cuerpo demasiado grande' }, 413);
  }
  let body;
  try {
    body = JSON.parse(text);
  } catch {
    return json({ error: 'JSON no válido' }, 400);
  }
  const parsed = validateReport(body);
  if (parsed.error) {
    return json({ error: parsed.error }, 400);
  }
  const { matchId, reporter, report, canonical } = parsed;

  if (!(await authenticate(env, reporter, request.headers.get('x-player-secret')))) {
    return json({ error: 'secreto no válido' }, 403);
  }
  if (await isBanned(env, reporter)) {
    return json({ error: 'baneado' }, 403);
  }

  const existing = await env.DB.prepare('SELECT status, result FROM matches WHERE id = ?').bind(matchId).first();
  if (existing) {
    return matchResponse(existing.status, existing.result); // Idempotente: repetir el informe devuelve el resultado.
  }

  // Una partida con un baneado entre los humanos no puntúa para nadie (él no puede informar y bloquearía el consenso).
  for (const p of report.participants) {
    if (p.human && p.playerId !== '' && (await isBanned(env, p.playerId))) {
      await closeMatch(env, matchId, 'unrated', null);
      return matchResponse('unrated', null);
    }
  }

  await env.DB.prepare('INSERT OR REPLACE INTO reports (match_id, reporter, canonical, created_at) VALUES (?, ?, ?, ?)')
    .bind(matchId, reporter, canonical, Date.now())
    .run();
  const { results } = await env.DB.prepare('SELECT reporter, canonical FROM reports WHERE match_id = ?')
    .bind(matchId)
    .all();

  const verdict = evaluateConsensus(report, canonical, results);
  if (verdict === 'pending') {
    return json({ status: 'pending' }, 202);
  }
  if (verdict === 'disputed' || verdict === 'unrated') {
    await closeMatch(env, matchId, verdict, null);
    return matchResponse(verdict, null);
  }

  // 'agreed': se puntúa con los niveles que guarda el servidor, nunca con los que declaren los clientes.
  const humanIds = report.participants.filter((p) => p.human).map((p) => p.playerId);
  const ratingById = new Map();
  for (const id of humanIds) {
    const row = await env.DB.prepare('SELECT rating FROM players WHERE id = ?').bind(id).first();
    ratingById.set(id, row ? row.rating : INITIAL_RATING);
  }
  const players = ratedPlayers(report, (id) => ratingById.get(id));
  if (!isRated(players)) {
    await closeMatch(env, matchId, 'unrated', null);
    return matchResponse('unrated', null);
  }
  const deltas = computeDeltas(players, report.scores);

  // Quien cierra primero gana: si otro informe llegó a la vez, su fila en matches ya existe.
  const claim = await env.DB.prepare('INSERT OR IGNORE INTO matches (id, status, created_at, result) VALUES (?, ?, ?, NULL)')
    .bind(matchId, 'finalizing', Date.now())
    .run();
  if (!claim.meta || claim.meta.changes !== 1) {
    const other = await env.DB.prepare('SELECT status, result FROM matches WHERE id = ?').bind(matchId).first();
    return matchResponse(other ? other.status : 'pending', other ? other.result : null);
  }

  const outcome = { players: [] };
  const statements = [];
  report.participants.forEach((p, index) => {
    if (!p.human) {
      return;
    }
    const delta = deltas[index];
    const before = ratingById.get(p.playerId);
    outcome.players.push({ playerId: p.playerId, delta, rating: applyDelta(before, delta) });
    statements.push(
      env.DB.prepare(
        `INSERT INTO players (id, rating, matches, updated_at) VALUES (?1, ?2, 1, ?3)
         ON CONFLICT(id) DO UPDATE SET
           rating = MAX(0, MIN(${MAX_RATING}, players.rating + ?4)),
           matches = players.matches + 1,
           updated_at = ?3`,
      ).bind(p.playerId, clamp(INITIAL_RATING + delta), Date.now(), delta),
    );
  });
  statements.push(
    env.DB.prepare('UPDATE matches SET status = ?, result = ? WHERE id = ?').bind('finalized', JSON.stringify(outcome), matchId),
  );
  statements.push(env.DB.prepare('DELETE FROM reports WHERE match_id = ?').bind(matchId));
  await env.DB.batch(statements);
  return matchResponse('finalized', JSON.stringify(outcome));
}

async function closeMatch(env, matchId, status, result) {
  await env.DB.prepare('INSERT OR IGNORE INTO matches (id, status, created_at, result) VALUES (?, ?, ?, ?)')
    .bind(matchId, status, Date.now(), result)
    .run();
}

function matchResponse(status, result) {
  const body = { status };
  if (result) {
    body.result = JSON.parse(result);
  }
  return json(body, status === 'finalized' || status === 'unrated' ? 200 : status === 'disputed' ? 409 : 202);
}
