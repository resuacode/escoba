// Cálculo del ELO: copia fiel de Assets/_Project/Scripts/Core/Rating/EloCalculator.cs.
// Si se cambia una regla, hay que cambiarla en los dos sitios (los tests de ambos lados usan los mismos casos).

export const INITIAL_RATING = 1000;
export const K_FACTOR = 32;
export const MAX_RATING = 9999;

export function clamp(rating) {
  return Math.max(0, Math.min(MAX_RATING, Math.trunc(rating)));
}

export function applyDelta(rating, delta) {
  return Math.max(0, rating + delta);
}

// Redondeo «lejos de cero» como Math.Round(..., MidpointRounding.AwayFromZero) de C#.
function roundAwayFromZero(value) {
  return value < 0 ? -Math.round(-value) : Math.round(value);
}

function result(a, b, abandoned, scores) {
  if (abandoned[a] !== abandoned[b]) {
    return abandoned[a] ? 0 : 1;
  }
  if (abandoned[a]) {
    return 0.5;
  }
  return scores[a] > scores[b] ? 1 : scores[a] < scores[b] ? 0 : 0.5;
}

/** Indica si la partida puntúa: al menos dos bandos con humanos. */
export function isRated(players) {
  return new Set(players.filter((p) => p.isHuman).map((p) => p.side)).size >= 2;
}

/**
 * Cambio de ELO de cada asiento. players: [{ side, rating, isHuman, abandoned }];
 * sideScores: puntuación final de cada bando. Devuelve un entero por asiento (los bots, 0).
 */
export function computeDeltas(players, sideScores) {
  const sideCount = sideScores.length;
  const humans = new Array(sideCount).fill(0);
  const ratingSum = new Array(sideCount).fill(0);
  const abandoned = new Array(sideCount).fill(false);
  for (const player of players) {
    if (!player.isHuman) {
      continue;
    }
    humans[player.side] += 1;
    ratingSum[player.side] += player.rating;
    abandoned[player.side] = abandoned[player.side] || Boolean(player.abandoned);
  }

  const sideDelta = new Array(sideCount).fill(0);
  for (let a = 0; a < sideCount; a++) {
    if (humans[a] === 0) {
      continue;
    }
    const ratingA = ratingSum[a] / humans[a];
    for (let b = 0; b < sideCount; b++) {
      if (b === a || humans[b] === 0) {
        continue;
      }
      const ratingB = ratingSum[b] / humans[b];
      const expected = 1 / (1 + Math.pow(10, (ratingB - ratingA) / 400));
      sideDelta[a] += K_FACTOR * (result(a, b, abandoned, sideScores) - expected);
    }
  }

  return players.map((player) => {
    if (!player.isHuman) {
      return 0;
    }
    let delta = sideDelta[player.side];
    if (player.abandoned) {
      delta = Math.min(delta, 0);
    } else if (abandoned[player.side]) {
      delta = 0; // El compañero de quien abandona no paga por ello.
    }
    return roundAwayFromZero(delta) + 0; // «+ 0» evita -0.
  });
}
