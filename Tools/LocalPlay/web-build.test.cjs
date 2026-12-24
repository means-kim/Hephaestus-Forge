const assert = require('node:assert/strict')
const {blockers} = require('./web-build.cjs')

const ids = ['A-01', 'A-02']
const open = '- [ ] A-01 WebGL과 에디터 확인\n'
const done = '- [x] A-02 회귀 통과\n'
const only = '  - **빌드 전용** 실제 플레이어에서만 확인할 항목\n'
assert.deepEqual(blockers(open + done, ids), ['A-01'])
assert.deepEqual(blockers(open + done + only, ids), ['A-01'])
assert.deepEqual(blockers(open + only + done, ids), [])
assert.deepEqual(blockers(open.replace('[ ]', '[x]') + done, ids), [])
assert.throws(() => blockers(done, ids))
assert.throws(() => blockers(open + done + done, ids))
assert.throws(() => blockers(open.replace('01', '03') + done, ids))
console.log('LOCAL_WEB_GATE_OK')
