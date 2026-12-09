import { test } from 'node:test';
import assert from 'node:assert/strict';
import { evaluateConsensus, ratedPlayers, requiredReporters, validateReport } from '../src/report.js';

const A = 'a'.repeat(32);
const B = 'b'.repeat(32);
const C = 'c'.repeat(32);
const MATCH = 'f'.repeat(64);

function body(overrides = {}) {
  return {
    matchId: MATCH,
    reporter: A,
    teams: false,
    participants: [
      { seat: 0, playerId: A, human: true },
      { seat: 1, playerId: B, human: true },
    ],
    scores: [30, 12],
    abandoned: [],
    ...overrides,
  };
}

test('un informe correcto se valida y se normaliza', () => {
  const parsed = validateReport(body());
  assert.equal(parsed.error, undefined);
  assert.equal(parsed.report.participants.length, 2);
  assert.equal(typeof parsed.canonical, 'string');
});

test('los informes de dos jugadores con el mismo contenido tienen la misma forma canónica', () => {
  const fromA = validateReport(body());
  const fromB = validateReport(body({ reporter: B }));
  assert.equal(fromA.canonical, fromB.canonical);
});

test('se rechazan datos mal formados', () => {
  assert.ok(validateReport(null).error);
  assert.ok(validateReport(body({ matchId: 'xyz' })).error);
  assert.ok(validateReport(body({ reporter: 'no' })).error);
  assert.ok(validateReport(body({ scores: [1] })).error);
  assert.ok(validateReport(body({ scores: [1, -5] })).error);
  assert.ok(validateReport(body({ abandoned: [5] })).error);
  assert.ok(validateReport(body({ teams: true })).error, 'parejas exigen 4');
  assert.ok(validateReport(body({ reporter: C })).error, 'el informante debe participar');
  assert.ok(
    validateReport(
      body({
        participants: [
          { seat: 0, playerId: A, human: true },
          { seat: 1, playerId: A, human: true },
        ],
      }),
    ).error,
    'identificadores repetidos',
  );
});

test('quien abandonó no puede informar', () => {
  assert.ok(validateReport(body({ abandoned: [0] })).error);
});

test('consenso: faltan informes, coinciden o discrepan', () => {
  const { report, canonical } = validateReport(body());
  assert.equal(evaluateConsensus(report, canonical, [{ reporter: A, canonical }]), 'pending');
  assert.equal(
    evaluateConsensus(report, canonical, [
      { reporter: A, canonical },
      { reporter: B, canonical },
    ]),
    'agreed',
  );
  assert.equal(
    evaluateConsensus(report, canonical, [
      { reporter: A, canonical },
      { reporter: B, canonical: canonical.replace('30', '31') },
    ]),
    'disputed',
  );
});

test('con un abandono solo informan los que siguen', () => {
  const { report, canonical } = validateReport(body({ abandoned: [1] }));
  assert.deepEqual(requiredReporters(report), [A]);
  assert.equal(evaluateConsensus(report, canonical, [{ reporter: A, canonical }]), 'agreed');
});

test('un humano sin identificador deja la partida sin puntuar', () => {
  const parsed = validateReport(
    body({
      participants: [
        { seat: 0, playerId: A, human: true },
        { seat: 1, playerId: '', human: true },
      ],
    }),
  );
  assert.equal(evaluateConsensus(parsed.report, parsed.canonical, []), 'unrated');
});

test('ratedPlayers usa los niveles del servidor y reparte los bandos', () => {
  const { report } = validateReport(body());
  const players = ratedPlayers(report, (id) => (id === A ? 1200 : 900));
  assert.deepEqual(
    players.map((p) => [p.side, p.rating, p.isHuman, p.abandoned]),
    [
      [0, 1200, true, false],
      [1, 900, true, false],
    ],
  );
});
