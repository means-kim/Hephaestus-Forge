// Run from any directory with Node.js. No dependency or network access required.
const fs = require('node:fs');
const path = require('node:path');
const root = path.resolve(__dirname, '../..');
const features = path.join(root, 'docs/features');
const report = path.join(root, 'docs/parallel/progress.md');
const ids = require('./ids.json');
const write = process.argv.includes('--write');
const errors = [];
const seen = new Set();
const counts = new Map();
let total = 0, checked = 0;
const read = file => fs.readFileSync(file, 'utf8').replace(/\r\n/g, '\n');

for (const folder of fs.readdirSync(features)) {
  const file = path.join(features, folder, 'tasks.md');
  if (!fs.existsSync(file)) continue;
  const allowed = new Set(ids[folder]);
  if (!allowed.size || allowed.size !== ids[folder].length) errors.push(folder + ' 기준 목록 확인 필요');
  let done = 0;
  for (const [i, line] of read(file).split('\n').entries()) {
    if (!/^\s*[-*+]\s+\[[ xX]\]/.test(line)) continue;
    const match = /^- \[([ xX])\] (\S+)\s+\S/.exec(line);
    if (!match || !allowed.has(match[2]) || seen.has(match[2])) {
      errors.push(folder + ':' + (i + 1) + ' 중복·미등록 ID 또는 하위 체크박스 ' + line.slice(0, 50));
      continue;
    }
    seen.add(match[2]);
    allowed.delete(match[2]);
    if (match[1] !== ' ') done++;
  }
  if (allowed.size) errors.push(folder + ' 누락 ' + [...allowed].join(', '));
  counts.set(folder, {done, size: ids[folder].length});
  total += ids[folder].length;
  checked += done;
}
for (const name of Object.keys(ids)) if (!counts.has(name)) errors.push(name + ' 작업표 없음');
const old = read(report);
const rows = new Set();
const percent = (done, size) => (100 * done / size).toFixed(1) + '%';
const table = (done, size) => done + ' / ' + size + ' | ' + (size - done) + ' | ' + percent(done, size);
const line = '**' + counts.size + '개 작업표 · 고유 태스크 ' + total + '개 · 완료 ' + checked +
  '개 · 남음 ' + (total - checked) + '개 · ' + percent(checked, total) + '**';
const updated = old.split('\n').map(s => {
  if (s.startsWith('**') && s.includes('개 작업표 · 고유 태스크')) return line;
  const m = /^(\| \[.*?\]\(\.\.\/features\/([^/]+)\/tasks\.md\) \| )[^|]+\|[^|]+\|[^|]+(\|.*)$/.exec(s);
  if (m && counts.has(m[2])) {
    if (rows.has(m[2])) errors.push(m[2] + ' 표 중복');
    rows.add(m[2]);
    const {done, size} = counts.get(m[2]);
    return m[1] + table(done, size) + ' ' + m[3];
  }
  if (s.startsWith('| **고유 태스크 합계**')) {
    return '| **고유 태스크 합계** | ' + table(checked, total) + ' | 검증 기록과 결함은 별도 관리 |';
  }
  return s;
}).join('\n');
if (!updated.includes(line) || rows.size !== counts.size || !updated.includes('| **고유 태스크 합계**')) {
  errors.push('진행표 형식 확인 필요');
}
if (errors.length) {
  console.error(errors.join('\n'));
  process.exit(1);
}
console.log(line);
if (updated !== old) {
  if (!write) {
    console.error('진행표 수치가 다릅니다. node Tools/TaskCheck/check.cjs --write');
    process.exit(1);
  }
  fs.writeFileSync(report, updated);
}
