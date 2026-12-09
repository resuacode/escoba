// Validación del informe de una partida y consenso entre los informes de los jugadores.
// Es lógica pura (sin Cloudflare) para poder probarla con `node --test`.

const HEX32 = /^[0-9a-f]{32}$/;
const HEX64 = /^[0-9a-f]{64}$/;

export const MAX_BODY_BYTES = 4096;

export function isPlayerId(value) {
  return typeof value === 'string' && HEX32.test(value);
}

export function isMatchId(value) {
  return typeof value === 'string' && HEX64.test(value);
}

/**
 * Valida el cuerpo de un informe. Devuelve { matchId, reporter, report, canonical } o { error }.
 *
 * Formato:
 * {
 *   matchId: "<64 hex>",           // hash del compromiso de semilla de la partida (el mismo para todos)
 *   reporter: "<32 hex>",          // quien informa
 *   teams: false,
 *   participants: [{ seat: 0, playerId: "<32 hex>"|"", human: true }, ...],  // 2-4, por orden de asiento
 *   scores: [30, 12],              // puntuación final por bando (jugadores, o 2 parejas)
 *   abandoned: [1]                 // asientos de humanos que se fueron
 * }
 */
export function validateReport(body) {
  if (body === null || typeof body !== 'object') {
    return { error: 'cuerpo no válido' };
  }
  const { matchId, reporter, teams, participants, scores, abandoned } = body;
  if (!isMatchId(matchId)) {
    return { error: 'matchId no válido' };
  }
  if (!isPlayerId(reporter)) {
    return { error: 'reporter no válido' };
  }
  if (typeof teams !== 'boolean') {
    return { error: 'teams no válido' };
  }
  if (!Array.isArray(participants) || participants.length < 2 || participants.length > 4) {
    return { error: 'participants no válido' };
  }
  if (teams && participants.length !== 4) {
    return { error: 'las parejas exigen 4 jugadores' };
  }

  const seen = new Set();
  const cleanParticipants = [];
  for (let i = 0; i < participants.length; i++) {
    const p = participants[i];
    if (p === null || typeof p !== 'object' || p.seat !== i || typeof p.human !== 'boolean') {
      return { error: 'participante no válido' };
    }
    const playerId = p.playerId === '' || p.playerId === undefined ? '' : p.playerId;
    if (playerId !== '' && !isPlayerId(playerId)) {
      return { error: 'playerId no válido' };
    }
    if (playerId !== '') {
      if (seen.has(playerId)) {
        return { error: 'playerId repetido' };
      }
      seen.add(playerId);
    }
    cleanParticipants.push({ seat: i, playerId: p.human ? playerId : '', human: p.human });
  }

  const sideCount = teams ? 2 : participants.length;
  if (
    !Array.isArray(scores) ||
    scores.length !== sideCount ||
    !scores.every((s) => Number.isInteger(s) && s >= 0 && s <= 1000)
  ) {
    return { error: 'scores no válido' };
  }

  if (!Array.isArray(abandoned) || abandoned.length > participants.length) {
    return { error: 'abandoned no válido' };
  }
  const gone = [...new Set(abandoned)].sort((a, b) => a - b);
  if (
    gone.length !== abandoned.length ||
    !gone.every((seat) => Number.isInteger(seat) && seat >= 0 && seat < participants.length && cleanParticipants[seat].human)
  ) {
    return { error: 'abandoned no válido' };
  }

  const me = cleanParticipants.find((p) => p.human && p.playerId === reporter);
  if (!me || gone.includes(me.seat)) {
    return { error: 'el informante no es un participante que siguiera en la partida' };
  }

  const report = { teams, participants: cleanParticipants, scores, abandoned: gone };
  return { matchId, reporter, report, canonical: JSON.stringify(report) };
}

/** Jugadores que deben informar para cerrar la partida: los humanos que no se fueron. */
export function requiredReporters(report) {
  return report.participants
    .filter((p) => p.human && !report.abandoned.includes(p.seat))
    .map((p) => p.playerId);
}

/**
 * Decide el estado de la partida con los informes recibidos ({ reporter, canonical }).
 * - 'unrated': algún humano no tiene identificador (no se puede puntuar).
 * - 'disputed': dos informes de jugadores necesarios no coinciden.
 * - 'pending': faltan informes.
 * - 'agreed': todos los necesarios coinciden.
 */
export function evaluateConsensus(report, canonical, reports) {
  if (report.participants.some((p) => p.human && p.playerId === '')) {
    return 'unrated';
  }
  const required = requiredReporters(report);
  const byReporter = new Map(reports.map((r) => [r.reporter, r.canonical]));
  for (const id of required) {
    const theirs = byReporter.get(id);
    if (theirs !== undefined && theirs !== canonical) {
      return 'disputed';
    }
  }
  return required.every((id) => byReporter.has(id)) ? 'agreed' : 'pending';
}

/** Jugadores puntuables del informe, con los niveles que guarda el servidor (ratingOf(playerId) → número). */
export function ratedPlayers(report, ratingOf) {
  return report.participants.map((p) => ({
    side: report.teams ? p.seat % 2 : p.seat,
    rating: p.human ? ratingOf(p.playerId) : 0,
    isHuman: p.human,
    abandoned: report.abandoned.includes(p.seat),
  }));
}
