'use strict';
const test = require('node:test'), a = require('node:assert/strict');
const { createGuard } = require('./penta-owned-inventory.cjs');
const id = n => String(n).padStart(64, '0');
const row = (n, running = false) => ({ id: id(n), image: 'image-' + n, running });
const before = [row(1)];
test('owned SQL disappearance during cleanup does not rediscover or inspect its deleted ID', () => {
  let discoveries = 0;
  const guard = createGuard(before, [id(2), id(3)], () => {
    a.equal(++discoveries, 1, 'Resolving again would inspect the already removed container');
    return { id: id(4) };
  });
  a.equal(guard.check(() => [...before, row(2, true), row(3, true), row(4, true)]), id(4));
  a.equal(guard.check(() => [...before, row(2, true), row(3, true)]), id(4));
  a.equal(discoveries, 1);
});
test('no SQL yet is allowed, discovery happens when the owned SQL appears', () => {
  let present = false;
  const guard = createGuard(before, [id(2)], () => present ? { id: id(4) } : null);
  a.equal(guard.check(() => [...before, row(2)]), null);
  present = true;
  a.equal(guard.check(() => [...before, row(2), row(4)]), id(4));
});
for (const [name, current] of [
  ['unexpected container', [...before, row(8)]],
  ['original start', [row(1, true)]],
  ['original removal', []],
  ['original image replacement', [{ ...row(1), image: 'changed' }]],
  ['additional SQL after owned SQL cleanup', [...before, row(5)]]
]) test(name + ' is still rejected', () => {
  const guard = createGuard(before, [id(2)], () => ({ id: id(4) }));
  guard.check(() => [...before, row(4)]);
  a.throws(() => guard.check(() => current));
});
test('SQL ownership resolver failures are never swallowed', () => {
  const guard = createGuard(before, [id(2)], () => { throw Error('wrong parent or image'); });
  a.throws(() => guard.check(() => before), /wrong parent/);
});
test('SQL cannot claim an original container or a malformed ID', () => {
  for (const sqlId of [id(1), 'not-a-docker-id']) {
    const guard = createGuard(before, [id(2)], () => ({ id: sqlId }));
    a.throws(() => guard.check(() => before));
  }
});
test('infrastructure cannot mask an original container', () => {
  a.throws(() => createGuard(before, [id(1)], () => null));
});
