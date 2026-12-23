const {random,choose,mean,pct,table}=require('./sim-math.cjs')
const assert=require('node:assert/strict')

// 지수 경주의 범주별 당첨 확률은 남은 범주의 상대 가중치다.
function drawBuffs(rules,drop,rng,start=0,s04=false) {
    const pool=rules.buff_definitions.filter(b=>!(s04 && b.buff_id==='B08') &&
        !(start>=Math.floor(drop.levelAtBreak*0.8) && b.buff_id==='B07'))
    const ids=[]
    while(ids.length<drop.count && pool.length) {
        const categories=[...new Set(pool.map(b=>b.category))]
        const cat=ids.length<drop.guaranteed_special && categories.includes('special')?
            'special':choose(categories,c=>drop.weights[c],rng)
        const candidates=pool.filter(b=>b.category===cat)
        const pick=candidates[Math.floor(rng()*candidates.length)]
        ids.push(pick.buff_id)
        pool.splice(pool.indexOf(pick),1)
    }
    return ids
}

function report(rules,lines) {
    const rng=random(50401),n=10000
    const ids=rules.buff_definitions.map(b=>b.buff_id)
    const rows=[]
    for(const band of rules.buff_drop_rules) {
        const counts=Object.fromEntries(ids.map(id=>[id,0]))
        let special=0
        for(let i=0;i<n;i++){
            const level=band.min_level+Math.floor(rng()*(band.max_level-band.min_level+1))
            const picked=drawBuffs(rules,{...band,levelAtBreak:level},rng)
            assert.equal(new Set(picked).size,band.count)
            for(const id of picked) counts[id]++
            if(band.min_level===99) assert(['B05','B07'].includes(picked[0]))
            if(picked.includes('B05') || picked.includes('B07')) special++
        }
        assert.equal(Object.values(counts).reduce((s,x)=>s+x),band.count*n)
        if(band.min_level===99) assert.equal(special,n)
        rows.push([band.min_level+'~'+band.max_level,band.level,band.count,pct(special,n),...ids.map(id=>pct(counts[id],n))])
    }
    lines.push('## BUF-38 모의 지급과 복구','',
        '구간마다 보상 자격이 있는 파괴 10,000건을 독립 추첨했다. 시드는 50401이다. 구간 안의 파괴 단계는 균등하고, 신규 장비 +0, S04 비활성으로 뒀다. +1의 B07은 목표가 0이어서 제외했다. 각 열은 한 파괴에서 해당 ID가 한 번 이상 나올 확률이다. 중복 없이 여러 개를 지급하므로 합이 100%를 넘을 수 있다.')
    table(lines,['파괴 단계','Lv.','개수','특수 ≥1'],rows.map(r=>r.slice(0,4)))
    for(const start of [0,4]) table(lines,['파괴 단계',...ids.slice(start,start+4)],
        rows.map(r=>[r[0],...r.slice(4+start,8+start)]))
    const recovery=[]
    for(const level of [30,60,99]) for(const inherit of [false,true]) for(const b07 of [false,true]) {
        const rule=rules.buff_drop_rules.find(b=>level>=b.min_level && level<=b.max_level)
        const bonus=b07?rules.buff_levels.find(b=>b.buff_id==='B07' && b.level===rule.level).effect_value:0
        const target=Math.floor(level*0.8),attempts=[]
        for(let i=0;i<n;i++){
            let lv=inherit?Math.floor(level/2):0
            for(let step=1;step<=500;step++){
                const r=rules.enhance_probabilities[lv], x=rng()
                if((inherit && step===1) || x<r.great_success) lv+=rules.delta(true,rng)
                else if(x>=1-r.destroy) break
                else if(x<r.great_success+r.success) lv+=1+bonus
                else if(x>=1-r.destroy-r.great_failure) lv+=rules.delta(false,rng)
                else if(x>=1-r.destroy-r.great_failure-r.slip) lv--
                lv=Math.max(0,lv)
                if(lv>=target){attempts.push(step);break}
            }
        }
        recovery.push([level,target,inherit?'계승+SB04':'없음',bonus,attempts.length,pct(attempts.length,n),
            mean(attempts),mean(attempts.map(x=>x*0.45))])
    }
    lines.push('파괴 후 80% 복구까지 기본 확률을 사용해 조합별 10,000회씩 시뮬레이션했다. S05의 계승·첫 대성공과 B07의 일반 성공 추가 상승만 분리했다. 재파괴 또는 500회에서 중단하고 재화·다른 보너스·연출은 제외했다. 시간은 성공 건의 시도당 0.45초 가정이다. 실제 장착에 필요한 R17 등의 효과는 이 비교에서 제외했다.')
    table(lines,['파괴','목표','S05 효과','B07 추가 단계','도달 건','도달률','도달 시도 수','도달 초'],recovery)
    const timer=[]
    for(const b of rules.buff_levels.filter(b=>b.buff_id==='B02')) for(const growth of [0,0.25]) {
        const ms=Math.round(b.duration_ms*(1+growth))
        timer.push([b.level,growth?'25%':'0%',ms,...[200,450,800].map(dt=>Math.ceil(ms/dt))])
    }
    lines.push('B02는 0ms에 첫 입력을 받고 잔여 시간이 양수인 동안 일반 강화를 반복한다고 가정했다. 중간 파괴·보장·상한이 없을 때 효과를 적용할 수 있는 최대 횟수다. 표의 간격은 차감되는 시간만 포함한다. 응답 대기는 제외하며 이 산술 상한에는 추정 오차가 없다.')
    table(lines,['Lv.','성장','지속 ms','200ms','450ms','800ms'],timer)
    const effective=[]
    for(const [level,growth,ms] of timer) {
        const add=rules.buff_levels.find(b=>b.buff_id==='B02' && b.level===level).effect_value
        const samples=[200,450,800].map(dt=>{
            const counts=[]
            for(let i=0;i<n;i++) {
                let lv=0,uses=0
                for(let elapsed=0;elapsed<ms && lv<99;elapsed+=dt) {
                    const b=rules.enhance_probabilities[lv]
                    const [g,s,slip,bigFail,d]=rules.rates(b,{great:add})
                    if(g>b.great_success) uses++
                    const x=rng()
                    if(x<g) lv+=rules.delta(true,rng)
                    else if(x<g+s) lv++
                    else if(x>=1-d) break
                    else if(x>=1-d-bigFail) lv=Math.max(0,lv+rules.delta(false,rng))
                    else if(x>=1-d-bigFail-slip) lv=Math.max(0,lv-1)
                }
                counts.push(uses)
            }
            return mean(counts)
        })
        effective.push([level,growth,...samples])
    }
    lines.push('B02 단독 지급 후 +0에서 시작해 조건별 10,000건을 반복했다. 대성공 확률이 실제로 올라가는 일반 시도만 세고 재파괴·+99·만료 중 처음 발생한 조건에서 멈췄다. 골드 제약은 없다.')
    table(lines,['Lv.','성장','유효 200ms','유효 450ms','유효 800ms'],effective)
}
module.exports={drawBuffs,report}
