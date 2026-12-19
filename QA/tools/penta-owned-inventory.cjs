'use strict';
// Resolve SQL through its existing strict parent/label/image ownership checker
// once. Its immutable Docker ID remains recognizable during owned removal.
// Re-resolving after cleanup starts races docker ps against docker inspect.
const a = require('node:assert/strict');
function createGuard(before, infrastructureIds, resolveOwnedSql) {
  const baseline = structuredClone(before), infrastructure = [...infrastructureIds];
  a.equal(new Set(infrastructure).size, infrastructure.length);
  a.ok(infrastructure.every(id => !baseline.some(row => row.id === id)));
  let sqlId = null;
  return {
    check(inventory) {
      if (sqlId === null) {
        const sql = resolveOwnedSql(); // Existing authoritative QA ownership check.
        if (sql) {
          a.match(sql.id, /^[0-9a-f]{64}$/);
          a.ok(!baseline.some(row => row.id === sql.id) && !infrastructure.includes(sql.id));
          sqlId = sql.id;
        }
      }
      a.deepEqual(inventory().filter(row => !infrastructure.includes(row.id) && row.id !== sqlId), baseline,
        'Original containers changed or an unexpected container appeared');
      return sqlId;
    }
  };
}
module.exports = { createGuard };
