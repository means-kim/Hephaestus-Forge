const fs=require('node:fs')
const path=require('node:path')
const assert=require('node:assert/strict')
const {PGlite}=require('@electric-sql/pglite')
const root=path.resolve(__dirname,'../..')
const read=f=>fs.readFileSync(path.join(root,f),'utf8').replaceAll('\r','')
async function load() {
    const db=new PGlite()
    const one=async(sql,args=[])=>Object.values((await db.query(sql,args)).rows[0])[0]
    await db.exec(read('Tools/CaseCheck/auth.sql'))
    const dir='supabase/migrations/'
    const files=fs.readdirSync(path.join(root,dir)).filter(f=>f.endsWith('.sql')).sort()
    for(const f of files) await db.exec(read(dir+f))
    await db.exec(read('Tools/CaseCheck/player.sql'))
    const t=await one(`select jsonb_object_agg(content_id,items) from
        (select content_id,jsonb_agg(rule_data order by rule_level) items
        from balance_rules where balance_version_id='0.1.0' group by content_id) x`)
    assert.equal(t.enhance_probabilities.length,100)
    assert.equal(t.codex_items.length,55)
    const deltas=[false,true].map(g=>t.enhance_level_deltas.filter(d=>d.result_type===(g?'great_success':'great_failure')))
    t.delta=(great,rng)=>choose(deltas[+great],d=>d.weight,rng).level_delta
    await db.exec('begin')
    try {
        await db.exec(read('docs/features/codex/verify.sql'))
        assert.fail('CODEX_OK 누락')
    } catch(e) {
        assert.equal(e.message,'CODEX_OK rollback')
    } finally { await db.exec('rollback') }
    const start=await one("select start_game(gen_random_uuid(),null,(auth.jwt()->>'session_id')::uuid,null,jsonb_build_object('execution_id',gen_random_uuid()))")
    assert.equal(start.success,true)
    assert.equal(start.state_changes.currency.gold,t.currency_config[0].initial_gold)
    const roll=await one("select pg_get_functiondef('_enhance_roll(jsonb)'::regprocedure)")
    assert(roll.includes('random()'))
    await db.exec(roll.replace('random()','0.45::numeric'))
    const enhanced=await one(`select enhance_equipment(gen_random_uuid(),run_id,(auth.jwt()->>'session_id')::uuid,
        save_version,jsonb_build_object('equipment_id',equipment_state->'instance_id','buff_timer',null)) from game_saves`)
    assert.equal(enhanced.success,true,JSON.stringify(enhanced.error))
    t.firstGold=enhanced.state_changes.currency.gold
    assert([1000,1000-t.enhance_costs[0].cost].includes(t.firstGold))
    assert.equal(await one('select current_level from game_saves'),1)
    for(const b of t.enhance_probabilities) {
        const plans=[[{},{}]]
        if([20,80,99].includes(b.level)) plans.push(
            [{success_add:.05,break_reductions:[.25,.3]},{success:.05,keep:.75*.7}],
            [{great_success_add:.2,break_add:.075},{great:.2,risk:.075}],
            [{max_success_rate_override:.98,success_add:.15},{s01:true,success:.15}],
            [{is_guaranteed_full:true},{guarantee:true}])
        for(const [mods,input] of plans) {
            const actual=await one('select _enhance_rates($1,$2,$3)',[b,t.enhance_config[0],JSON.stringify([mods])])
            const model=rates(b,input)
            ;['great_success','success','slip','great_failure','destroy'].forEach((k,i)=>
                assert(Math.abs(actual[k]-model[i])<.000101,JSON.stringify({b,mods,k,actual,model})))
        }
    }
    await db.exec("update game_saves set equipment_state=jsonb_set(equipment_state,'{current_level}','0'),current_level=0")
    for(const b of t.buff_drop_rules) {
        await db.exec("update game_saves set destruction_buffs='[]'")
        await one('select _buff_generate(auth.uid(),$1,0,false)',[b.max_level])
        const picked=await one('select destruction_buffs from game_saves')
        assert.equal(picked.length,b.count)
        assert.equal(new Set(picked.map(p=>p.buff_id)).size,b.count)
        assert(picked.every(p=>p.level===b.level))
        if(b.max_level===99) assert(['B05','B07'].includes(picked[0].buff_id))
    }
    await db.close()
    console.log(files.length,'migrations, CODEX_OK, start_game, enhance_equipment, 112 rates, 7 drops')
    return t
}
const {choose,random,pct,mean,quantile,table}=require('./sim-math.cjs')
const {rates,run,growth}=require('./sim-play.cjs')
const {report}=require('./sim-buff.cjs')
const n=300
function sample(t,mode,cap,seed) {
    const rows=[]
    const cfg=t.codex_config[0]
    for(let i=0;i<n;i++) {
        const rng=random(seed+i)
        const a=new Set(mode==='full'?t.codex_items.map(v=>v.content_id):[])
        const r={records:{},censored:false}
        for(let j=1;j<=cap;j++) {
            const result=run(t,a,rng,mode)
            if(j===1) r.first=result
            if(result.status==='clear') r.records.clear??=j
            const g=growth(t,a)
            for(const [k,v] of Object.entries(g.counts)) if(v===cfg[k+'_target']) r.records[k]??=j
            if(g.full) r.records.full??=j
            if(mode==='collect'?g.full:r.records.clear) break
            if(result.status==='limit') { r.censored=true; break }
        }
        rows.push(r)
    }
    return rows
}
function stats(rows,key) {
    const hits=rows.map(r=>r.records[key]).filter(Boolean)
    return [hits.length,pct(hits.length,n),mean(hits),quantile(hits,.5),quantile(hits,.95),n-hits.length]
}
function timeStats(rows,label) {
    const done=rows.map(r=>r.first).filter(r=>r.status!=='limit')
    return [.2,.45,.8].map((dt,i)=>{
        const times=done.map(x=>x.minutes[i])
        return [label,dt*1000,done.length,mean(times),quantile(times,.5),quantile(times,.95),
            pct(times.filter(x=>x>=10 && x<=20).length,times.length)]
    })
}
async function main() {
    const begin=performance.now(),t=await load()
    const full=growth(t,new Set(t.codex_items.map(v=>v.content_id)))
    const last=t.shop_probability_table.at(-1)
    assert.deepEqual([full.gold,full.ether,full.buff,last.rare_weight+full.rare,last.legendary_weight+full.legend],[5000,8,.25,50,35])
    const buff=[]
    report({...t,rates},buff)
    const flow=sample(t,'flow',20,61000)
    const quit=sample(t,'quit',20,61000)
    const rich=sample(t,'full',1,62000)
    const collect=sample(t,'collect',80,35000)
    for(const rows of [flow,quit,rich,collect]) {
        assert.equal(rows.length,n)
        assert(rows.every(r=>r.first.minutes.every(x=>Number.isFinite(x) && x>0)))
    }
    const comparison='PGlite에서 밸런스 0.1.0의 규칙표를 읽었다. 공개 RPC 표본은 가짜 계정의 start_game 1회(1,000G)와 enhance_equipment 1회(추첨값 0.45, +1, '+t.firstGold+'G)다. 내부 함수 _enhance_rates의 기본 100단계와 보정 12조건에서 결과별 연속 확률과 SQL의 차이는 0.000101 미만이었다. 이 표본은 아래 반복 횟수에 포함하지 않았다.'
    const interval='대괄호는 95% 신뢰 구간이다. 비율은 Wilson 구간(단위 %), 평균은 표본 표준오차의 ±1.96배로 근사했다. 중앙값과 P95는 표본 분위수다. 모형 내 추첨 오차만 나타내며 전략·규칙 근사에 따른 오차는 포함하지 않는다.'
    const header=(id,title)=>['# '+id+' '+title,'','**로컬 모의 추정** · 실사용자와 운영 서버는 미확인이다. [재현 절차](../../../Tools/CaseCheck/README.md)','','## 서버 함수 대조','',comparison,'',interval,'']
    function save(name,lines) {
        const file='docs/qa/cases/'+name+'.md'
        const content=lines.join('\n').trimEnd()+'\n'
        if(process.argv.includes('--write')) fs.writeFileSync(path.join(root,file),content)
        else assert(read(file)===content,file+' 재현 실패')
    }
    const buf=header('BUF-38','파괴 버프 지급·복구')
    table(buf,['사례 ID','기대값','실제값','판정'],[
        ['BUF-38 지급','구간별 개수·등급 일치, 중복 없음, +99 첫 특수 보장','_buff_generate 구간 상단별 1건씩 7건 일치, 모형 +99에서 10,000건 모두 특수 포함','통과'],
        ['BUF-38 복구','S05·B07 조합과 B02 유효 시도 수 비교','아래 독립 모의 비교 완료, 실제 이용량 미측정','미확인'],
        ['BUF-38 로그','미리보기·재전송 중복 없는 사용량','참여자 game_events 미수집','미확인']])
    save('buff-sim',buf.concat(buff))

    const strategy=[
        '## 모형의 판매와 구매','',
        '시작 목표는 +20이다. 목표 이상에서 개별 판매하고 판매 후 잔액이 1,500 / 5,000 / 30,000 / 150,000 / 450,000G 이상이면 다음 목표를 각각 +30 / +50 / +65 / +80 / +100으로 바꾼다. 최상위 구간에서는 +99에서 최종 강화한다. 잔액이 낮아지면 목표도 낮춘다.',
        '',
        '시작 에테르가 있거나 판매로 에테르를 얻으면 상점 3칸에서 살 수 있는 유물을 순서대로 산다. 회차 최고 단계와 도감 보정으로 등급을 뽑고 시작 및 첫 에테르 판매에서는 첫 칸을 일반으로 둔다. 5칸이 차면 가장 낮은 우선순위를 더 높은 것과 교체한다. 기본 우선순위는 R17, R10, R20, R18, R11, R04, R13, R01, R06, R12, R14, R02, R03, R08, R09, R19, R16, R07, R05, R15다. 보관·수동 갱신·잠금은 사용하지 않는다.',
        '',
        '골드와 무료 강화가 떨어지면 판매로 회생을 시도한다. 팔 수 있는 수익 장비가 없고 초기화로도 감당하기 어렵다면 중단한다. 이는 회생 경로 전수 검사나 서버의 게임 오버 판정과 다르다. 강화 2,000회에서 한도에 걸린 계정은 이후 추적을 멈춘다. 한도는 게임 규칙에 넣지 않았다.',
        '',
        '도감 등록만 다음 회차로 넘겨 영구 보상을 계산한다. 확정안에 맞춰 신규 계정 첫 강화는 무료 일반 성공으로 뒀다. '+(t.firstGold===1000?'':'T01 적용 전인 로컬 RPC의 10G 차감과 구분한다. ')+
        '규칙표의 비용·판매가·상승량·확률·버프를 쓰되 R15 증폭, SB01~03 대기 효과와 일부 시너지 부가 효과를 생략했다. R07·R18·R19 누적, 보호 순서, 횟수 버프 소비, 교체와 상점 생성은 근사했다. 서버에서 같은 경로를 재생한 값은 아니다.','']
    const timeHeader=['조건','입력 ms','종료 건','평균 분','중앙 분','P95 분','10~20분 비율']
    const statsHeader=['조건','도달 명','전체 중 도달률','도달자 평균 회차','중앙 회차','P95 회차','미도달 명']
    const timing='회차 시간은 시작 5초부터 +100 확정 또는 중단까지의 전체 시간 근사치다. 같은 경로에 입력 하한 200ms, 보통 450ms, 느림 800ms를 적용하고 구매당 각각 0·2·5초를 더했다. 판매 0.2초, 10단위 상승 통과 0.5초, 파괴 1.5초(최종 3초), +99 진입 3초(반복 1초), 최종 홀드 1.5초를 가정했다. 서버 대기, 회생 검사, 도움말과 추가 연출은 제외했다. 경로 내 B02는 450ms 기준으로 고정했다.'
    const game=header('FLW-61','회차 시간과 첫 엔딩')
    table(game,['사례 ID','기대값','실제값','판정'],[
        ['FLW-61 시간','평균 10~20분','판매 회생, 보통 조작의 종료된 첫 회차 평균 '+timeStats(flow,'')[1][3]+'분','미확인'],
        ['FLW-61 엔딩','평균 2~3회, 첫 회차도 가능','판매 회생에서 '+flow.filter(r=>r.records.clear===1).length+'명 첫 회차 도달, 도달자 평균 '+stats(flow,'clear')[2]+'회','미확인'],
        ['FLW-61 회생','실제 검사 지연 기록','클라이언트와 실제 서버 지연을 측정하지 않음','미확인']])
    game.push('## 신규 계정 300명씩 두 전략 비교','',
        '각 전략에서 계정별 시드 61000~61299, 최대 20회차다. 판매 회생과 달리 포기 전략에서는 골드와 무료 강화가 떨어지는 즉시 중단한다. 첫 회차 시간은 한도에 걸리지 않은 종료 건만 포함한다. 목표에 맞춰 종료하거나 성공을 강제하지 않았다.','',timing)
    table(game,timeHeader,[...timeStats(flow,'판매 회생'),...timeStats(quit,'포기')])
    const modes=[['판매 회생',flow],['포기',quit]]
    table(game,statsHeader,modes.map(([k,v])=>[k,...stats(v,'clear')]))
    table(game,['전략','1회 이내','2회 이내','3회 이내','첫 회차 중단 명','강화 한도 명'],modes.map(([k,v])=>[k,
        ...[1,2,3].map(c=>pct(v.filter(x=>x.records.clear<=c).length,n)),
        v.filter(x=>x.first.status==='stop').length,v.filter(x=>x.censored).length]))
    game.push('누적 비율은 300명 중 해당 시점까지 도달이 확인된 비율이다. 한도 도달자도 분모에 남아 있다. 두 전략에서 보통 조작 첫 회차 평균은 목표보다 짧다. 엔딩까지의 회차 수는 자금 부족 때의 선택에 민감하다. 특히 포기 전략은 20회 내 미도달자가 있어 도달자 평균을 전체 평균으로 해석할 수 없다.','')
    save('game-flow',game.concat(strategy))

    const codex=header('CDX-35','도감 완성과 영구 성장')
    table(codex,['사례 ID','기대값','실제값','판정'],[
        ['CDX-35 보상','완성 계정 5,000G·8에테르·+99 희귀와 전설 합 85%·버프 +25%','기존 [verify.sql](../../features/codex/verify.sql)의 NEXT_RUN 등 재실행, 모형도 5,000G·8에테르·50%+35%·25%','통과'],
        ['CDX-35 회차','55종 등록까지 평균 회차','도달자 평균 '+stats(collect,'full')[2]+'회, 실제 수집 난이도 미측정','미확인']])
    codex.push('## 신규 계정 수집 전략','',
        '계정 300명, 시드 35000~35299, 최대 80회차다. S01부터 번호순으로 아직 등록하지 않은 첫 시너지의 재료를 우선하고, 그다음 미등록 유물과 기본 우선순위를 적용한다. 발견은 제외한다. 직접 강화로 넘어간 장비, 구매한 유물, 동시에 장착한 시너지, 지급된 파괴 버프를 등록한다. 회차 안에 완성한 경우 그 회차를 센다.')
    table(codex,statsHeader,[['장비 21','equipment'],['유물 20','relic'],['시너지 6','synergy'],['버프 8','buff'],['전체 55','full']].map(([k,v])=>[k,...stats(collect,v)]))
    codex.push('전체 미도달 중 강화 한도에 걸린 계정은 '+collect.filter(r=>r.censored).length+'명이다. 나머지는 80회차까지 관찰했다. 시너지 재료를 의도적으로 모으는 전략에 한정된 결과로, 일반 이용자의 수집 난이도 조정 근거로 쓰려면 실제 등록 순서와 상점 갱신·교체 행동을 먼저 확인해야 한다. 기획과 수치는 변경하지 않았다.','',
        '## 도감 완성 후 별도 표본','',
        '55종을 모두 등록한 계정 300명으로 시작해 기본 우선순위로 한 회차씩 진행했다. 시드는 62000~62299다. 엔딩 도달률은 '+pct(rich.filter(r=>r.first.status==='clear').length,n)+'다. 한도에 걸린 회차는 시간에서 제외했다.','',timing)
    table(codex,timeHeader,timeStats(rich,'완성 후'))
    save('codex',codex.concat(strategy))
    const seconds=(performance.now()-begin)/1000
    assert(seconds<60,'60초 초과')
    console.log('BUF-38 / FLW-61 / CDX-35',seconds.toFixed(2)+'s')
}
main().catch(e=>{console.error(e);process.exitCode=1})
