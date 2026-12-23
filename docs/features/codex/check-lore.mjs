// node docs/features/codex/check-lore.mjs — 파일만 읽고 SQL은 실행하지 않는다.
import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';

const read = path => readFileSync(new URL(path, import.meta.url), 'utf8').replaceAll('\r\n', '\n');
const migration = name => read('../../../supabase/migrations/' + name + '.sql');
const rules = (name, key) => migration(name).split('\n')
    .filter(line => line.includes("'" + key + "'") && line.includes("'{"))
    .map(line => JSON.parse(line.match(/'(\{.*\})'/)[1]));
const catalog = rules('20261222201000_codex_rules', 'codex_items');
const relics = rules('20261222153000_relic_rules', 'relics');
const sql = migration('20261223120000_codex_lore');
const items = JSON.parse(sql.split('$lore$')[1]);
const checks = [...read('verify-lore.sql').matchAll(/\('([^']+)', '([a-f0-9]{64})'\)/g)];
const source = read('content.md');
const paragraphs = [...source.matchAll(/^### (\S+) · [^\n]+\n\n([^\n]+)\n\n> (“[^\n]+”)\n>\n> — 헤파이스토스\n\n\*\*획득 힌트\*\* · ([^\n]+)$/gm)];
const ids = catalog.map(row => row.content_id).sort();
assert.equal(ids.length, 55);
assert.equal(new Set(ids).size, 55);
assert.equal(source.match(/^### /gm).length, 55);
assert.deepEqual(paragraphs.map(m => m[1]).sort(), ids);
assert.deepEqual(items.map(item => item.id).sort(), ids);
assert.deepEqual(checks.map(m => m[1]).sort(), ids);
for (const [, id, description, quote, hint] of paragraphs) {
    const item = items.find(row => row.id === id);
    assert.deepEqual(item, { id, description, quote, hint }, id);
    const digest = createHash('sha256').update([description, quote, hint].join('\n')).digest('hex');
    assert.equal(checks.find(m => m[1] === id)[2], digest, id);
    const rule = catalog.find(row => row.content_id === id);
    if (rule.category === 'equipment') {
        const levels = [...hint.matchAll(/\+(\d+)/g)].map(m => Number(m[1]));
        assert.equal(levels.at(-1), rule.required_level, id);
    }
    if (rule.category === 'relic') {
        const price = relics.find(row => row.relic_id === id).price;
        assert.ok(hint.includes('에테르 ' + price + '개로 구매하세요.'), id);
    }
}
console.log('CDX-32 OK — 55종, 문구 165개, 검증 SQL, 장비 등록 단계와 유물 가격 일치');
