const {choose}=require('./sim-math.cjs')
const {drawBuffs}=require('./sim-buff.cjs')

// SQL의 보정 순서를 따른다. 매번 DB로 왕복하지 않도록 연속 확률로 계산한다.
function rates(b,{success=0,great=0,risk=0,drop=1,keep=1,guarantee=false,s01=false}={}) {
    if(b.level===99) {
        const d=Math.max(.05,(.2-success)*keep)
        return [0,1-d,0,0,d]
    }
    let d=b.destroy*keep,s=b.success+b.destroy-d,g=b.great_success
    const shift=Math.min(risk,s)
    s-=shift
    d+=shift
    const fail=b.failure+b.slip+b.great_failure
    g+=Math.min(great,fail)
    if(guarantee) return [g,1-g,0,0,0]
    let left=Math.max(0,1-g-s-d)
    const add=Math.max(0,Math.min(left,success,.95-g-s))
    s+=add
    left-=add
    const cap=s01?.98:.95
    if(s01 && g+s>=.95 && left+d>1e-12) {
        const extra=Math.min(success-add,left+d,cap-g-s)
        const scale=1-extra/(left+d)
        d*=scale
        left*=scale
        s+=extra
    }
    const total=Math.min(cap,s+g)
    g=Math.min(total,g)
    s=total-g
    d=Math.min(.2,d)
    const low=Math.max(0,.4-total), available=Math.max(0,1-total-d)
    if(available) left*=Math.max(0,1-low/available)
    d-=Math.max(0,low-available)
    const factor=fail?drop*left/fail:0
    return [g,s+low,b.slip*factor,b.great_failure*factor,d]
}

function growth(t,a) {
    const cfg=t.codex_config[0],counts={equipment:0,synergy:0,relic:0,buff:0}
    let gold=t.currency_config[0].initial_gold,rare=0,legend=0,maxR=0,maxL=0
    for(const item of t.codex_items) {
        maxR+=item.rare_weight
        maxL+=item.legendary_weight
        if(!a.has(item.content_id)) continue
        counts[item.category]++
        gold+=item.start_gold
        rare+=item.rare_weight
        legend+=item.legendary_weight
    }
    const full=a.size===t.codex_items.length
    return {counts,full,gold:gold+(counts.equipment===cfg.equipment_target?cfg.equipment_gold:0)+(full?cfg.complete_gold:0),
        ether:counts.synergy*cfg.synergy_ether+(counts.synergy===cfg.synergy_target?cfg.synergy_completion_ether:0),
        rare:rare/maxR*100*cfg.rare_cap,legend:legend/maxL*100*cfg.legendary_cap,
        buff:counts.buff*cfg.buff_bonus+(counts.buff===cfg.buff_target?cfg.buff_completion_bonus:0)}
}

function run(t,a,rng,mode) {
    const collect=mode==='collect',tutorial=a.size===0
    const initial=growth(t,a)
    let gold=initial.gold,ether=initial.ether,lv=0,start=0,high=0,combo=0,failures=0,steps=0
    let r08=0,r11=0,r12=0,r14=0,r18=0,r19=false,sb04=false
    let sales=0,breaks=0,buys=0,animation=5,firstEther=true
    const held=new Map(),has=id=>held.has(id),syn=new Set()
    let buff={},target=20
    a.add('EQ-001')
    function activate() {
        syn.clear()
        for(const s of t.synergies) if(s.required_relic_ids.every(has)){
            syn.add(s.synergy_id)
            a.add(s.synergy_id)
        }
    }
    function shop(guarantee) {
        const band=t.shop_probability_table.find(b=>high<=b.max_level && high>=b.min_level)
        const bonus=growth(t,a)
        const weights={common:band.common_weight-bonus.rare-bonus.legend,
            rare:band.rare_weight+bonus.rare,legendary:band.legendary_weight+bonus.legend}
        const pool=t.relics.filter(r=>!has(r.relic_id)),offers=[]
        for(let i=0;i<3;i++) {
            const grades=Object.keys(weights).filter(k=>pool.some(r=>r.grade===k))
            const grade=guarantee && !i && grades.includes('common')?'common':choose(grades,k=>weights[k],rng)
            const options=pool.filter(r=>r.grade===grade)
            const pick=options[Math.floor(rng()*options.length)]
            pool.splice(pool.indexOf(pick),1)
            offers.push(pick)
        }
        const wanted=collect?t.synergies.find(s=>!a.has(s.synergy_id))?.required_relic_ids:[]
        const priority=['R17','R10','R20','R18','R11','R04','R13','R01','R06','R12','R14','R02','R03','R08','R09','R19','R16','R07','R05','R15']
        const rank=id=>(wanted?.includes(id)?100:0)+(collect && !a.has(id)?40:0)+20-priority.indexOf(id)
        offers.sort((x,y)=>rank(y.relic_id)-rank(x.relic_id))
        for(const r of offers) {
            const id=r.relic_id
            const old=held.size===5?[...held.keys()].sort((x,y)=>rank(x)-rank(y))[0]:null
            const refund=old?Math.floor(held.get(old).price/2):0
            if(ether+refund<r.price || (old && rank(old)>=rank(id))) continue
            if(old) held.delete(old)
            ether+=refund-r.price
            held.set(id,r)
            buys++
            a.add(id)
            if(id==='R08') r08=3
            if(id==='R11') r11=5
            if(id==='R12') r12=0
            if(id==='R14') r14=0
            if(id==='R18') r18=2
            activate()
        }
    }
    function sell() {
        const p=t.sell_price_table[lv]
        const amount=lv>start?p.base_ether_reward:0
        sales++
        if(lv>start) gold=Math.min(t.currency_config[0].max_gold,gold+Math.round(p.base_sell_price*
            (1+.25*has('R03')+.75*has('R13'))*(has('R09') && rng()<.2?1.5:1)))
        if(amount) {
            ether=Math.min(999,ether+amount+2*has('R13'))
            shop(firstEther)
            firstEther=false
        }
        lv=start=combo=0
        r19=sb04=false
        delete buff.B07
        delete buff.B04
        target=gold<1500?20:gold<5000?30:gold<30000?50:gold<150000?65:gold<450000?80:100
    }
    function destroy(inherit) {
        const level=lv,eligible=level>start
        breaks++
        animation+=lv===99?3:1.5
        if(has('R14')) r14=Math.min(.18,r14+.03)
        start=lv=inherit?Math.floor(level/2):0
        sb04=inherit
        r19=false
        buff={}
        if(!eligible) return
        const band=t.buff_drop_rules.find(b=>level>=b.min_level && level<=b.max_level)
        const ids=drawBuffs(t,{...band,levelAtBreak:level},rng,start,syn.has('S04'))
        for(const id of ids) a.add(id)
        const growthFactor=1+growth(t,a).buff
        for(const id of ids){
            const b=t.buff_levels.find(x=>x.buff_id===id && x.level===band.level)
            buff[id]={v:b.effect_value,uses:b.uses?Math.round(b.uses*growthFactor):Infinity,
                ms:Math.round(b.duration_ms*growthFactor),goal:Math.floor(level*.8)}
        }
    }
    function consume(id) {
        if(buff[id] && --buff[id].uses<=0) delete buff[id]
    }
    function result(status) {
        return {status,steps,sales,breaks,buys,high,minutes:[.2,.45,.8].map((dt,i)=>
            (steps*dt+animation+sales*.2+buys*[0,2,5][i])/60)}
    }
    if(ether) shop(true)
    // FLW-22 확정안의 신규 계정 첫 입력은 실제 RPC 표본과 분리한다.
    if(tutorial) steps=combo=high=lv=1
    while(steps<2000) {
        const final=lv===99,inherit=syn.has('S05')
        const cost=Math.round(t.enhance_costs[lv].cost*(100-15*has('R02'))*(100+45*has('R19'))/10000)
        let paid=0
        if(!final && has('R12') && r12===3) r12=0
        else if(gold>=cost) {
            paid=cost
            gold-=paid
            if(paid && has('R12')) r12++
        } else if(has('R08')) {
            if(!--r08) held.delete('R08')
        } else if(mode==='quit') return result('stop')
        else if(lv>start || (lv>0 && gold>=10)) {
            sell()
            continue
        } else return result('stop')
        steps++
        if(final) animation+=1.5
        if(buff.B02) {
            if(buff.B02.ms<=0) delete buff.B02
            else buff.B02.ms-=final?1950:450
        }
        const s01=syn.has('S01'),r17=has('R17'),s04=syn.has('S04')
        const [g,s,slip,bigFail,d]=rates(t.enhance_probabilities[lv],{
            success:.05*has('R01')+.1*s01+(buff.B01?.v||0)+
                (has('R07')?Math.min(.1,Math.floor(failures/5)*.01):0)+.03*syn.has('S06')*Math.floor(combo/5),
            great:.03*has('R04')+.2*r17+.15*syn.has('S02')+(has('R14')?r14:0)+
                (has('R20')?Math.min(.3,combo*.02):0)+(buff.B02?.v||0),
            risk:.075*r17+.05*inherit+.05*syn.has('S02'),
            drop:(has('R05')?.75:1)*(1-(buff.B04?.v||0)),keep:(has('R06')?.75:1)*(1-(buff.B03?.v||0)),
            guarantee:!!buff.B05,s01})
        const x=rng(),before=lv,forced=sb04
        if(!forced) {
            if(final || !buff.B05) {consume('B01');consume('B03')}
            if(!final) consume('B05')
        }
        sb04=false
        if(forced || x<g) {
            lv=Math.min(99,lv+t.delta(true,rng)+5*has('R10')+10*r17+6*(has('R20') && combo>=10)+(buff.B06?.v||0))
            gold+=Math.round(paid*t.enhance_config[0].great_success_refund_rate)
            consume('B06')
        } else if(x<g+s) lv=final?100:Math.min(99,lv+1+(buff.B07?.v||0))
        else if(x>=1-d) {
            if(has('R11')) {
                if(!--r11) held.delete('R11')
            } else if(has('R18') && r18) r18--
            else if(!final && has('R19') && !r19) {lv=Math.floor(lv*.8);r19=true}
            else destroy(inherit)
        } else if(x>=1-d-bigFail-slip && !s04 && !(has('R16') && rng()<.75)) {
            if(buff.B08) consume('B08')
            else lv=Math.max(0,lv+(x>=1-d-bigFail?t.delta(false,rng):-1))
        }
        if(!has('R08') && inherit || !has('R11') && syn.has('S03')) activate()
        if(!final && has('R18') && steps%5===0) r18=Math.min(3,r18+1)
        if(lv>before) {
            combo++
            if(lv<100 && Math.floor(lv/10)>Math.floor(before/10)) animation+=.5
            if(lv===99) animation+=high<99 && !a.has('EQ-021')?3:1
            if(lv>high) {
                for(const e of t.equipment_definitions) if(e.required_level>high && e.required_level<=lv) a.add(e.equipment_id)
                high=lv
            }
        } else {
            combo=0
            if(x>=g+s && x<1-d-bigFail-slip) failures++
        }
        if(buff.B07 && lv>=buff.B07.goal) delete buff.B07
        if(lv===100) return result('clear')
        if(lv>=target && lv>start) sell()
    }
    return result('limit')
}
module.exports={run,growth,rates}
