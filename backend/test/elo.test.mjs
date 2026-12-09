// Mismos casos que Assets/_Project/Tests/EditMode/Rating/EloCalculatorTests.cs: si divergen, el servidor
// y el cliente calcularían ELO distinto.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { computeDeltas, isRated, applyDelta } from '../src/elo.js';

const human = (side, rating = 1000, abandoned = false) => ({ side, rating, isHuman: true, abandoned });
const bot = (side) => ({ side, rating: 0, isHuman: false, abandoned: false });

test('dos jugadores iguales: el ganador se lleva K/2', () => {
  assert.deepEqual(computeDeltas([human(0), human(1)], [30, 21]), [16, -16]);
});

test('el más fuerte gana menos que el más débil y es suma cero', () => {
  const strongWins = computeDeltas([human(0, 1400), human(1, 1000)], [30, 21]);
  const weakWins = computeDeltas([human(0, 1400), human(1, 1000)], [21, 30]);
  assert.ok(strongWins[0] < 16);
  assert.ok(weakWins[1] > 16);
  assert.equal(strongWins[0] + strongWins[1], 0);
});

test('tablas entre iguales no mueven nada', () => {
  assert.deepEqual(computeDeltas([human(0), human(1)], [21, 21]), [0, 0]);
});

test('con tres y cuatro jugadores se gana más', () => {
  assert.deepEqual(computeDeltas([human(0), human(1), human(2)], [30, 20, 10]), [32, 0, -32]);
  const four = computeDeltas([human(0), human(1), human(2), human(3)], [30, 20, 10, 5]);
  assert.equal(four[0], 48);
  assert.equal(four[3], -48);
});

test('los bots no puntúan y no aportan', () => {
  assert.deepEqual(computeDeltas([human(0), bot(1)], [30, 5]), [0, 0]);
  assert.deepEqual(computeDeltas([human(0), human(1), bot(2)], [10, 20, 30]), [-16, 16, 0]);
  assert.equal(isRated([human(0), bot(1)]), false);
  assert.equal(isRated([human(0), human(1), bot(2)]), true);
});

test('parejas: la media del bando y el mismo cambio para los dos', () => {
  const deltas = computeDeltas([human(0, 1000), human(1, 1100), human(0, 1200), human(1, 1100)], [30, 12]);
  assert.deepEqual(deltas, [16, -16, 16, -16]);
});

test('abandono: pierde aunque fuera ganando, el compañero no paga', () => {
  assert.deepEqual(computeDeltas([human(0, 1000, true), human(1)], [50, 3]), [-16, 16]);
  assert.deepEqual(computeDeltas([human(0, 1000, true), human(1), human(0), human(1)], [40, 10]), [-16, 16, 0, 16]);
});

test('abandono con tres humanos: los otros dos compiten entre sí', () => {
  assert.deepEqual(computeDeltas([human(0), human(1, 1000, true), human(2)], [20, 30, 25]), [0, -32, 32]);
});

test('el ELO nunca baja de 0', () => {
  assert.equal(applyDelta(10, -50), 0);
  assert.equal(applyDelta(1000, 16), 1016);
});
