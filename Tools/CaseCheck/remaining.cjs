// server-check `5. 빈 PGlite에서 각 사례를 새 모의 계정으로 시작한 뒤 롤백한다.
const {PGlite}=require('@electric-sql/pglite')
const {randomUUID:id}=require('node:crypto')
const assert=require('node:assert/strict')
const fs=require('node:fs')
const path=require('node:path')
const root=path.resolve(__dirname,'../..')
const db=new PGlite()
const exec=q=>db.exec(q)
const run=file=>exec(fs.readFileSync(path.join(root,file),'utf8'))
const rows=async(q,p=[])=>(await db.query(q,p)).rows
async function one(q,p){
    const data=await rows(q,p)
    assert.equal(data.length,1,q)
    return Object.values(data[0])[0]
}
const {prepare,request,reconnect,login}=require('./request.cjs')({one,assert})
const save=()=>one('select to_jsonb(g) from game_saves g')
const valid=async()=>assert.equal(await one('select _save_valid(g) from game_saves g'),true)
const load=async(mode='check')=>request('load_game',{mode,execution_id:id()},{load:true})
const events=type=>one('select count(*) from game_events where event_type=$1',[type])
const equip=(relic,slot,price)=>one('select _relic_equip(auth.uid(),$1,$2,$3)',[relic,slot,price])
async function level(lv,gold,ether=0) {
    await rows(`update game_saves set current_level=$1,highest_level=$1,current_gold=$2,current_ether=$3,
        equipment_state=equipment_state||jsonb_build_object('current_level',$1::smallint,'highest_level',$1::smallint,
        'equipment_id',$4::text)`,[lv,gold,ether,'EQ-'+String(1+Math.floor(lv/5)).padStart(3,'0')])
    await valid()
}
// 시드만 고른다. 추첨 함수, 확률표와 판정 후 처리는 수정하지 않는다.
async function draw(lo,hi) {
    const seed=await one(`select n from generate_series(1,10000) n
        where (select random() from setseed(n/10000.0)) between $1 and $2 limit 1`,[lo,hi])
    assert(Number.isInteger(seed))
    await one('select setseed($1)',[seed/10000])
}
async function chooseRoll(kind) {
    if(kind==='destroy') await draw(.96,.99)
    else {
        const rates=await one("select _enhance_plan(auth.uid(),true)#>'{probabilities,final}'")
        const base=rates.great_success+(kind==='failure'?rates.success:0)
        await draw(base+rates[kind]*.2,base+rates[kind]*.8)
    }
}
async function enhance(kind,final=false) {
    const g=await save()
    const payload={equipment_id:g.equipment_state.instance_id,buff_timer:null}
    if(final) payload.attempt_id=id()
    await chooseRoll(kind)
    const v=await request(final?'enhance_final':'enhance_equipment',payload,{replay:true})
    assert.equal(v.result.initial_result,kind)
    await valid()
    return v
}
async function finish(status) {
    const cleared=status==='cleared'
    const g=await save()
    const phase=cleared?'birth':'result'
    // check는 저장 버전을 올린다. 거절된 요청의 전후는 check가 끝난 상태끼리 비교한다.
    assert.equal(g.ending_phase,phase)
    await valid()
    assert.deepEqual(await rows('select status,end_reason from game_runs'),[{status,end_reason:status}])
    assert.equal(await events(cleared?'run_clear':'run_game_over'),1)
    assert.equal(await events('run_end'),1)
    const end=await one("select event_data from game_events where event_type='run_end'")
    assert.deepEqual([end.reason,end.level,end.gold,end.ether],[status,g.current_level,g.current_gold,g.current_ether])
    const check=await load()
    assert.equal(check.result.run.status,status)
    assert.equal(check.result.run_result?.ending_phase??null,cleared?null:'result')
    const checked=await save()
    assert.deepEqual(checked,{...g,save_version:g.save_version+1})
    const blocked=await request('update_play_state',{play_time:{elapsed_ms:100,active_ms:0}},{success:false})
    assert.equal(blocked.error_code,'INVALID_GAME_STATE')
    assert.deepEqual(await save(),checked)
    for(const next of cleared?['ending','credits','result','confirmed']:['confirmed']) {
        await request('update_ending_phase',{run_id:g.run_id,phase:next},{load:true,replay:true})
        const again=await load()
        assert.equal(again.result.run_result?.ending_phase??null,next==='confirmed'?null:next)
        assert.equal((await save()).ending_phase,next)
        await valid()
    }
    assert.deepEqual(await rows('select total_clears,total_game_overs from player_statistics'),
        [{total_clears:+cleared,total_game_overs:+!cleared}])
    assert.equal(await events('run_end'),1)
}
async function pause() {
    await level(98,100000000)
    const v=await enhance('success')
    const g=await save()
    const eq=g.equipment_state.instance_id
    assert.deepEqual([v.result.auto_action.type,g.current_level,g.play_state.paused_equipment_id],['paused',99,eq])
    const denied=await request('enhance_equipment',{equipment_id:eq,buff_timer:null},{success:false})
    assert.equal(denied.error_code,'INVALID_GAME_STATE')
    assert.deepEqual(await save(),g)
    const resume=await load('resume')
    assert.equal(resume.state_changes.enhance.paused_equipment_id,eq)
    assert.equal(await one('select count(*) from enhancement_logs'),1)
    await valid()
}
async function clear() {
    await pause()
    const g=await save()
    const v=await enhance('success',true)
    const after=await save()
    assert.deepEqual([v.result.actual_cost,v.result.is_cleared,after.current_level,after.current_gold,
        after.equipment_state.equipment_id],[0,true,100,g.current_gold,'EQ-021'])
    assert.deepEqual(await rows('select level_before,level_after,actual_cost,final_result from enhancement_logs where is_final'),
        [{level_before:99,level_after:100,actual_cost:0,final_result:'success'}])
    await finish('cleared')
}
async function broken() {
    await pause()
    const v=await enhance('destroy',true)
    assert.equal(v.result.is_destroyed,true)
    assert.equal(await one("select count(*) from enhancement_logs where is_final and final_result='destroy'"),1)
    assert.equal(v.result.actual_cost,0)
    assert.equal(await one("select count(*) from destruction_logs where destroyed_level=99"),1)
    assert.equal(await events('run_end'),0)
    assert.equal((await load('resume')).result.run.status,'in_progress')
}
async function over() {
    await level(0,10)
    const v=await enhance('failure')
    assert.deepEqual([v.result.actual_cost,v.state_changes.flow.status,(await save()).current_gold],[10,'exhausted',0])
    await finish('game_over')
}
async function shop(ids) {
    const products=ids.map((relic_id,slot_index)=>({slot_index,relic_id,is_locked:false,is_new_slot:true,is_purchased:false}))
    await rows("update game_saves set shop_state=jsonb_set(shop_state,'{products}',$1)",[JSON.stringify(products)])
    await one('select _codex_discover_relics(auth.uid())')
    await valid()
}
const purchase=async({slot_index,relic_id,replace_relic_slot=null})=>
    request('purchase_relic',{shop_version:(await save()).shop_state.shop_version,slot_index,relic_id,replace_relic_slot},{replay:true})
const guide=async()=> (await request('check_recovery',{action:null})).state_changes.flow
async function lastPurchase(){
    await level(0,0,1)
    await shop(['R01','R08','R11'])
    const action={type:'purchase_relic',slot_index:0,relic_id:'R01',replace_relic_slot:null}
    const preview=await request('check_recovery',{action})
    assert.equal(preview.result.is_last_chance,true)
    assert.equal(preview.state_changes.flow.first_action.relic_id,'R08')
    assert.equal((await save()).current_ether,1)
    const paid=await purchase(action)
    assert.deepEqual([paid.state_changes.flow.status,(await save()).current_ether],['exhausted',0])
    await finish('game_over')
}
async function chain(){
    // R19로 비용이 오른 상태. 빈칸에 먼저 사고 다음 구매에서 R19를 교체한다.
    await level(0,10,1)
    await equip('R19',0,10)
    await shop(['R01','R04','R05'])
    let flow=await guide()
    for(const slot of [null,0]){
        assert.deepEqual([flow.status,flow.is_chance,flow.first_action?.type,flow.first_action?.replace_relic_slot],
            ['recoverable',false,'purchase_relic',slot])
        const paid=await purchase(flow.first_action)
        flow=paid.state_changes.flow
        assert.deepEqual(await guide(),flow)
    }
    assert.deepEqual([flow.status,flow.cost,(await save()).shop_state.purchase_count],['ready',10,2])
    await enhance('success')
}
async function saleChance(win) {
    await level(1,0)
    await equip('R19',0,10)
    await equip('R09',3,1)
    await shop(['R11','R12','R13'])
    // 판매 외 경로를 없앤다.
    await exec(`update game_saves set shop_state=jsonb_set(shop_state,'{products}',
        (select jsonb_agg(p||'{"is_purchased":true}') from jsonb_array_elements(shop_state->'products') p))`)
    const f=await guide()
    assert.deepEqual([f.status,f.is_chance,f.first_action?.type],['recoverable',true,'sell_equipment'])
    await draw(...(win?[.01,.1]:[.6,.8]))
    const v=await request('sell_equipment',{equipment_id:f.first_action.equipment_id},{replay:true})
    assert.deepEqual([v.result.total_gold,v.state_changes.flow.cost,v.result.sold[0].extra_triggered],[win?17:11,15,win])
    assert.equal(v.state_changes.flow.status,win?'ready':'exhausted')
    if(!win) await finish('game_over')
}
async function registerExcept(missing,category){
    await rows(`insert into codex_entries(player_id,category,content_id,status,is_new,highest_level,acquired_levels)
        select auth.uid(),d->>'category',d->>'content_id','registered',true,
        case when d->>'category'='buff' then 1 end,case when d->>'category'='buff' then '[1]'::jsonb else '[]'::jsonb end
        from _codex_rules(auth.uid(),'codex_items') d where d->>'content_id'<>$1 and d->>'category'<>$2
        on conflict(player_id,content_id) do update set status='registered'`,[missing,category])
    await one("select _codex_finalize(auth.uid(),'{}')")
}
async function codex(){
    // R07 하나만 없는 54종. 유물과 전체 완성을 같은 거래에서 처리한다.
    await registerExcept('R07','')
    await exec("update game_saves set current_ether=3")
    await shop(['R07','R01','R03'])
    const growth=()=>one('select _codex_growth(auth.uid())')
    assert.equal((await growth()).registered,54)
    const retry=await lost('purchase_relic',{shop_version:(await save()).shop_state.shop_version,
        slot_index:0,relic_id:'R07',replace_relic_slot:null})
    await retry()
    const done=await growth()
    assert.deepEqual([done.registered,done.is_complete,done.free_refresh_max],[55,true,2])
    assert.equal(await events('codex_completed'),1)
    assert.equal(await events('codex_category_completed'),1)
    for(const n of [2,1,0]){
        const g=await save()
        assert.deepEqual([g.shop_state.free_refresh_remaining,g.current_ether],[n,2])
        if(n) await request('refresh_shop',{shop_version:g.shop_state.shop_version},{replay:true})
    }
    await reconnect()
    await retry()
    assert.equal((await save()).shop_state.free_refresh_remaining,0)
    assert.equal(await events('relic_purchase'),1)
    assert.equal(await events('codex_completed'),1)
}
async function lostFinal(){
    await pause()
    const g=await save()
    await draw(.96,.99)
    const retry=await lost('enhance_final',{equipment_id:g.equipment_state.instance_id,attempt_id:id(),buff_timer:null})
    const buffs=(await save()).destruction_buffs
    assert.equal(buffs.length,4)
    assert.equal(await events('buff_acquired'),4)
    assert.equal(await events('buff_level_recorded'),4)
    await reconnect()
    assert.deepEqual((await save()).destruction_buffs,[])
    await retry()
    const removed=await rows("select event_data from game_events where event_type='buff_removed'")
    assert.equal(removed.length,4)
    for(const b of buffs){
        const event=removed.find(x=>x.event_data.instance_id===b.instance_id).event_data
        assert.deepEqual([event.reason,event.before_uses,event.elapsed_ms],['restarted',b.remaining_uses??null,b.elapsed_ms??null])
    }
    assert.equal(await events('buff_triggered'),0)
    assert.equal(await events('buff_consumed'),0)
    // 한 거래에서 now()가 고정되므로 서버 시간 상한에 맞게 모의 회차 시작을 앞당긴다.
    await exec("update game_runs set started_at=now()-interval '5 seconds'")
    await request('update_play_state',{play_time:{elapsed_ms:5000,active_ms:3000}})
    assert.equal(await one('select elapsed_ms from game_runs'),5000)
    const hit=await enhance('success')
    await retry()
    assert.equal(await one('select count(*) from enhancement_logs where is_final'),1)
    assert.deepEqual(await rows(`select destroyed_level,first_retry_ms,recovery_attempts,recovery_gold_cost,
        recovery_50_ms,recovery_80_ms,recovery_100_ms from destruction_logs`),
        [{destroyed_level:99,first_retry_ms:5000,recovery_attempts:1,recovery_gold_cost:hit.result.actual_cost,
            recovery_50_ms:null,recovery_80_ms:null,recovery_100_ms:null}])
}
async function interruptedFinal(){
    await pause()
    const old=await save()
    await draw(.96,.99)
    const retry=await lost('enhance_final',{equipment_id:old.equipment_state.instance_id,attempt_id:id(),buff_timer:null})
    const destruction=()=>one('select to_jsonb(d) from destruction_logs d')
    const initial=await destruction()
    assert.equal(initial.destroyed_level,99)
    assert.equal(initial.recovery_status,'recovering')
    const interruptions=await events('run_interrupted')
    const suspend=await prepare('update_play_state',{suspend:true})
    assert.equal((await suspend()).success,true)
    await reconnect()
    assert.equal((await suspend()).success,true)
    assert.equal(await events('run_suspend'),1)
    assert.equal(await events('run_interrupted'),interruptions)
    assert.equal((await destruction()).recovery_details.last_interruption,'run_suspend')
    // 새 실행에서 check를 두 번 거친 뒤 같은 실행 ID로 재개한다.
    const execution_id=id()
    for(const mode of ['check','check','resume']){
        await request('load_game',{mode,execution_id},{load:true,replay:true})
    }
    assert.equal(await events('run_interrupted'),interruptions+1)
    const paused=await destruction()
    assert.equal(paused.recovery_details.last_interruption,'run_interrupted')
    assert.equal(paused.recovery_status,'recovering')
    assert.equal(paused.first_retry_ms,null)
    await retry()
    const replace=await lost('start_game',{execution_id:id()})
    assert.notEqual((await save()).run_id,old.run_id)
    const closed=await destruction()
    assert.deepEqual([closed.log_id,closed.run_id,closed.recovery_status,closed.recovery_details.end_reason],
        [initial.log_id,old.run_id,'ended','replaced'])
    assert.deepEqual([closed.recovery_attempts,closed.recovery_gold_cost,closed.recovery_50_ms,
        closed.recovery_80_ms,closed.recovery_100_ms],[0,0,null,null,null])
    await enhance('success')
    await replace()
    await retry()
    assert.deepEqual(await destruction(),closed)
    assert.equal(await events('run_end'),1)
}
async function storeBatch(){
    const equipment_ids=[]
    for(let slot_index=0;slot_index<3;slot_index++){
        await level(20,1000,991)
        const equipment_id=(await save()).equipment_state.instance_id
        equipment_ids.push(equipment_id)
        await request('store_equipment',{equipment_id,slot_index})
    }
    return {equipment_ids}
}
async function lateLogFailure(){
    const payload=await storeBatch()
    const before=await save()
    const counts=()=>one(`select jsonb_build_array((select count(*) from game_events),
        (select count(*) from sale_logs),(select count(*) from currency_logs))`)
    const prior=await counts()
    // 시퀀스는 분석 하위 거래가 원복돼도 도달 여부를 확인할 수 있다.
    await exec(`create temporary sequence late_fault;
        create function pg_temp.reject_ether() returns trigger language plpgsql as $fault$
        begin
            if (select count(*) from public.sale_logs where batch_id=new.source_event_id)=3
                and exists(select from public.currency_logs where source_event_id=new.source_event_id and currency_type='gold')
                and exists(select from public.game_events where event_id=new.source_event_id and event_type='equipment_batch_sell')
            then perform nextval('pg_temp.late_fault'); end if;
            raise exception 'TEST_ETHER_FAILURE';
        end $fault$;
        create trigger reject_ether after insert on currency_logs
            for each row when (new.currency_type='ether' and new.change_type='sale')
            execute function pg_temp.reject_ether()`)
    const send=await prepare('sell_equipment_batch',payload)
    const answer=await send()
    assert.equal(answer.success,true)
    assert.equal(await one("select currval('pg_temp.late_fault')"),1)
    assert.deepEqual(await counts(),prior)
    const sold=await save()
    assert.equal(sold.current_ether,997)
    assert.equal(sold.current_gold,before.current_gold+answer.result.total_gold)
    assert.equal(sold.inventory_state.length,0)
    assert.equal(sold.save_version,before.save_version+1)
    assert.deepEqual(await one('select snapshot from save_backups'),before)
    assert.deepEqual(await one('select response_data from processed_requests where request_id=$1',[answer.request_id]),answer)
    await exec('drop trigger reject_ether on currency_logs')
    assert.deepEqual(await send(),answer)
    assert.deepEqual(await save(),sold)
    assert.deepEqual(await counts(),prior)
    await reconnect()
    assert.deepEqual(await send(),answer)
    assert.equal((await save()).current_ether,997)
    assert.equal(await events('equipment_batch_sell'),0)
    assert.equal(await one('select count(*) from sale_logs'),0)
    assert.equal(await one("select count(*) from currency_logs where change_type='sale'"),0)
}
async function batchRefund(){
    const sale=await lost('sell_equipment_batch',await storeBatch())
    await reconnect()
    assert.equal((await save()).current_ether,997)
    await equip('R01',0,1)
    await equip('R06',1,1)
    await equip('R17',2,8)
    await shop(['R07','R02','R03'])
    const payload={slot_index:0,relic_id:'R07',replace_relic_slot:2,shop_version:(await save()).shop_state.shop_version}
    const rejected=await prepare('purchase_relic',payload)
    const refusal=await rejected()
    assert.equal(refusal.error_code,'INVALID_REQUEST')
    assert.equal(await events('relic_remove'),0)
    await equip('R04',3,1)
    await equip('R05',4,1)
    await valid()
    assert.deepEqual(await rejected(),refusal)
    const buy=await lost('purchase_relic',payload)
    assert.equal((await save()).current_ether,999)
    // 유료 갱신으로 에테르를 쓴 뒤 앞선 두 요청을 역순으로 재전송한다.
    await request('refresh_shop',{shop_version:(await save()).shop_state.shop_version})
    await reconnect()
    const g=await save()
    assert.equal(g.current_ether,998)
    assert.equal(g.inventory_state.length,0)
    await buy()
    await sale()
    assert.deepEqual(await rows('select count(*) as items,count(distinct batch_id) as batches from sale_logs where is_batch'),
        [{items:3,batches:1}])
    assert.deepEqual(await rows(`select change_type,amount_before,delta_amount,amount_after,lost_amount
        from currency_logs where currency_type='ether' and change_type in ('sale','relic_refund')
        order by event_sequence`),[
        {change_type:'sale',amount_before:991,delta_amount:6,amount_after:997,lost_amount:0},
        {change_type:'relic_refund',amount_before:997,delta_amount:2,amount_after:999,lost_amount:1}])
    assert.deepEqual(await rows(`select event_type,content_id from game_events
        where event_type in ('relic_remove','synergy_activated') order by event_type`),
        [{event_type:'relic_remove',content_id:'R17'},{event_type:'synergy_activated',content_id:'S01'}])
    assert.equal(await events('relic_purchase'),1)
}
async function consentReplay(){
    const choose=async(status,sequence)=>{
        const v=await request('update_analytics_participation',{status,sequence,notice_version:'2026-12-23'},{load:true})
        assert.equal(v.result.participation_status,status)
    }
    const hit=async()=>lost('enhance_equipment',{equipment_id:(await save()).equipment_state.instance_id,buff_timer:null})
    const tutorial=await hit()
    const first=await save()
    assert.equal(first.current_level,1)
    assert.deepEqual(await rows(`select is_tutorial,free_source,actual_cost,final_result,final_probabilities
        from enhancement_logs`),[{is_tutorial:true,free_source:'T01',actual_cost:0,final_result:'success',
        final_probabilities:{success:1,great_success:0,failure:0,slip:0,great_failure:0,destroy:0}}])
    await request('update_play_state',{suspend:true})
    await choose('declined',1)
    await reconnect()
    await tutorial()
    const count=()=>one('select count(*) from game_events')
    const before=await count()
    await draw(.18,.22)
    const privateHit=await hit()
    const paid=await save()
    assert(paid.current_gold<first.current_gold)
    assert.equal(paid.save_version,first.save_version+2)
    await request('update_play_state',{suspend:true})
    assert.equal(await count(),before)
    assert.equal(await one('select count(*) from enhancement_logs'),1)
    await choose('accepted',1) // 재로그인한 세션의 첫 선택
    await reconnect()
    await privateHit()
    await tutorial()
    assert.equal(await one('select count(*) from enhancement_logs'),1)
    const costs=()=>one("select count(*) from currency_logs where change_type='enhance'")
    assert.equal(await costs(),0)
    assert.equal(await events('run_resume'),1)
    assert.equal(await one('select resume_count from game_runs'),2)
    await enhance('success')
    assert.equal(await one('select count(*) from enhancement_logs where not is_tutorial and actual_cost>0'),1)
    assert.equal(await costs(),1)
}
async function snapshot(){
    const state={}
    for(const table of ['game_saves','save_backups','processed_requests','game_runs','player_statistics',
        'player_progress','analytics_preferences','codex_entries','game_events','sale_logs','currency_logs',
        'enhancement_logs','destruction_logs']){
        state[table]=await rows('select to_jsonb(t) from '+table+' t order by to_jsonb(t)')
    }
    return state
}
async function failCompletion(name,payload){
    const send=await prepare(name,payload)
    const growth=()=>one('select _codex_growth(auth.uid())')
    assert.equal((await growth()).registered,54)
    const before=await snapshot()
    await exec(`savepoint failed_completion;
        create function pg_temp.reject_completion() returns trigger language plpgsql as $fault$
        begin
            if new.request_type='enhance_final' then
                if not exists(select from public.game_runs where run_id=new.run_id and status='cleared')
                    or (select total_clears from public.player_statistics where player_id=new.player_id)<>1
                then raise exception 'MISSING_CLEAR'; end if;
            elsif new.request_type='purchase_relic' then
                if not exists(select from public.game_saves where player_id=new.player_id and current_ether=3
                    and shop_state->>'free_refresh_remaining'='2' and relic_state @> '[{"relic_id":"R07"}]')
                then raise exception 'MISSING_PURCHASE'; end if;
            end if;
            if new.response_data->>'success'='true'
                and (select is_codex_complete from public.player_progress where player_id=new.player_id)
                and (select count(*) from public.codex_entries where player_id=new.player_id and status='registered')=55
            then raise exception using errcode='ZX001',message=new.request_type; end if;
            return new;
        end $fault$;
        create trigger reject_completion after insert on processed_requests
            for each row execute function pg_temp.reject_completion()`)
    if(name==='enhance_final') await draw(.18,.22)
    await assert.rejects(send(),{code:'ZX001',message:name})
    await exec('rollback to failed_completion; release failed_completion')
    assert.deepEqual(await snapshot(),before)
    if(name==='enhance_final') await draw(.18,.22)
    const result=await send()
    assert.equal(result.success,true)
    const done=await growth()
    assert.deepEqual([done.registered,done.is_complete,done.free_refresh_max],[55,true,2])
    assert.equal(await events('codex_completed'),1)
    const after=await snapshot()
    assert.deepEqual(await send(),result)
    assert.deepEqual(await snapshot(),after)
    return result
}
async function finalCompletion(){
    await pause()
    await registerExcept('EQ-021','')
    const g=await save()
    const win=await failCompletion('enhance_final',{equipment_id:g.equipment_state.instance_id,
        attempt_id:id(),buff_timer:null})
    assert.deepEqual([win.result.level_after,win.save_version,(await save()).ending_phase],[100,g.save_version+1,'birth'])
    assert.equal(await one('select total_clears from player_statistics'),1)
    assert.equal(await events('run_clear'),1)
    assert.equal(await events('run_end'),1)
}
async function endingCompletion(){
    await equip('R01',0,1)
    await equip('R06',1,1)
    await exec('update game_saves set current_ether=1')
    await shop(['R07','R02','R03'])
    await purchase({slot_index:0,relic_id:'R07'})
    await pause()
    await registerExcept('EQ-021','')
    const growth=()=>one('select _codex_growth(auth.uid())')
    assert.equal((await growth()).registered,54)
    const g=await save()
    const run_id=g.run_id
    await draw(.18,.22)
    const final=await lost('enhance_final',{equipment_id:g.equipment_state.instance_id,attempt_id:id(),buff_timer:null})
    const closed=await one('select to_jsonb(r) from game_runs r')
    const stats=()=>one("select to_jsonb(s)-'updated_at' from player_statistics s")
    const totals=await stats()
    const state=closed.final_state
    assert.deepEqual([closed.status,closed.statistics_applied,state.level,state.equipment_id,state.active_synergies,
        closed.run_statistics.synergy_activations,totals.total_clears,totals.highest_level],
        ['cleared',true,100,'EQ-021',['S01'],['S01'],1,100])
    const done=await growth()
    assert.deepEqual([done.registered,done.is_complete,done.free_refresh_max],[55,true,2])
    assert.deepEqual(state.codex_growth,done)
    assert.equal((await load()).result.run_result,null)
    const retries=[final]
    for(const phase of ['ending','credits','result','confirmed']){
        retries.push(await lost('update_ending_phase',{run_id,phase},{load:true}))
        await login()
        const report=(await load()).result.run_result
        if(phase==='confirmed') assert.equal(report,null)
        else assert.deepEqual([report.ending_phase,report.run_id,report.final_state,report.statistics],
            [phase,run_id,state,closed.run_statistics])
        assert.deepEqual(await stats(),totals)
        assert.deepEqual(await growth(),done)
        for(const retry of retries) await retry()
    }
    await request('start_game',{execution_id:id()},{load:true})
    const fresh=await save()
    assert.notEqual(fresh.run_id,run_id)
    for(const retry of retries.reverse()) await retry()
    assert.deepEqual(await one('select to_jsonb(r) from game_runs r where run_id=$1',[run_id]),closed)
    assert.deepEqual(await stats(),{...totals,total_runs:2})
    assert.deepEqual(await growth(),done)
    for(const type of ['run_end','run_clear','codex_completed','synergy_activated']) assert.equal(await events(type),1,type)
    assert.equal(await one('select count(*) from enhancement_logs where is_final'),1)
    assert.deepEqual([fresh.current_gold,fresh.current_ether,fresh.shop_state.free_refresh_remaining,
        fresh.current_level,totals.total_attempts],[5000,8,2,0,2])
    assert.deepEqual(await one("select coalesce(run_statistics->'synergy_activations','[]') from game_runs where run_id=$1",
        [fresh.run_id]),[])
    await enhance('success')
    await final()
    assert.equal((await save()).current_level,1)
}
async function replaceCompletion(){
    await registerExcept('R07','')
    await equip('R01',0,1)
    await equip('R06',1,1)
    await equip('R17',2,8)
    await exec('update game_saves set current_ether=0')
    await shop(['R07','R02','R03'])
    const g=await save()
    const buy=await failCompletion('purchase_relic',{slot_index:0,relic_id:'R07',replace_relic_slot:2,
        shop_version:g.shop_state.shop_version})
    const after=await save()
    assert.deepEqual([buy.result.refund,buy.result.price,after.current_ether,after.shop_state.free_refresh_remaining,
        after.save_version],[4,1,3,2,g.save_version+1])
    assert.equal(await events('synergy_activated'),1)
    assert.equal(await events('relic_remove'),1)
}
// 최초 응답은 비교에만 쓴다. 이후 진행은 저장을 다시 읽어 결정한다.
async function lost(name,payload,options){
    const send=await prepare(name,payload,options)
    const first=await send()
    assert.equal(first.success,true,name+' '+first.error_code)
    assert.deepEqual(Object.keys(first).sort(),
        ['error_code','message','request_id','result','save_version','state_changes','success'])
    return async()=>{
        const before=await snapshot()
        assert.deepEqual(await send(),first,name+' delayed replay')
        assert.deepEqual(await snapshot(),before,name+' replay changed data')
    }
}
// QA02 전송 전 차단은 DB 호출이 없다. 실제로 도착한 요청과 처리 후 재전송만 비교한다.
async function hitDelivery(retry){
    await level(40,1000000)
    const before=await save()
    const equipment_id=before.equipment_state.instance_id
    const send=await prepare('enhance_equipment',{equipment_id,buff_timer:null})
    await chooseRoll('success')
    const first=await send()
    assert(first.success,first.error_code)
    assert.deepEqual([first.result.level_after,first.result.actual_cost],[41,453])
    if(retry){
        const committed=await snapshot()
        assert.deepEqual(await send(),first)
        assert.deepEqual(await snapshot(),committed)
    }
    const after=await save()
    assert.deepEqual([after.run_id,after.equipment_state.instance_id,after.current_level,after.current_gold,
        after.save_version],[before.run_id,equipment_id,41,999547,before.save_version+1])
    assert.deepEqual(await one(`select jsonb_build_array(
        (select count(*) from processed_requests where request_type='enhance_equipment'),
        (select count(*) from enhancement_logs),amount_before,delta_amount,amount_after)
        from currency_logs where change_type='enhance' and currency_type='gold'`),[1,1,1000000,-453,999547])
}
async function hitBefore(){await hitDelivery(false)}
async function hitAfter(){await hitDelivery(true)}
async function spentSale(){
    await level(50,1000,995)
    const retry=await lost('sell_equipment',{equipment_id:(await save()).equipment_state.instance_id})
    await reconnect()
    assert.equal((await save()).current_ether,999)
    await shop(['R07','R01','R03'])
    await purchase({slot_index:0,relic_id:'R07'})
    assert.equal((await save()).current_ether,998)
    await retry()
    assert.equal(await one('select count(*) from sale_logs'),1)
    assert.equal(await one("select count(*) from currency_logs where currency_type='ether' and change_type='sale'"),1)
}
async function timerRecovery(){
    const instance_id=id()
    const sample=elapsed_ms=>({instance_id,elapsed_ms})
    const buff={...sample(1000),buff_id:'B02',level:1,acquired_order:1,duration_ms:5000}
    await rows('update game_saves set destruction_buffs=$1::jsonb',[JSON.stringify([buff])])
    const {run_id,play_state:{execution_id}}=await save()
    const sync=()=>request('load_game',{mode:'sync',execution_id},{load:true})
    const version=(await sync()).save_version
    const params=[id(),run_id,JSON.stringify({buff_timer:sample(3000)})]
    const tick=()=>one("select update_play_state($1,$2,(auth.jwt()->>'session_id')::uuid,null,$3)",params)
    const updated=await tick()
    assert.deepEqual([updated.success,updated.save_version],[true,version])
    const current=await save()
    assert.deepEqual(current.destruction_buffs,[{...buff,elapsed_ms:3000}])
    const damage=()=>exec(`update game_saves set equipment_state=equipment_state||'{"equipment_id":"EQ-999"}'`)
    const payload={mode:'resume',execution_id}
    // 버전이 같더라도 더 오래 쓸 수 있는 과거 버프로 되돌리지 않는다.
    await exec('savepoint stale_timer')
    await damage()
    const stale=await request('load_game',payload,{load:true,success:false})
    assert.deepEqual([stale.error_code,stale.state_changes.save_recovery],['SAVE_FAILED','unavailable'])
    assert.deepEqual((await save()).destruction_buffs,current.destruction_buffs)
    await exec('rollback to stale_timer; release stale_timer')
    await sync()
    await damage()
    const restored=await request('load_game',payload,{load:true,replay:true})
    assert.equal(restored.result.save_recovered,true)
    assert.deepEqual((await save()).destruction_buffs,current.destruction_buffs)
    await draw(.18,.22)
    const retry=await lost('enhance_equipment',{equipment_id:current.equipment_state.instance_id,buff_timer:sample(5000)})
    const expired=await save()
    assert.deepEqual(expired.destruction_buffs,[])
    assert.equal((await tick()).success,true)
    assert.deepEqual(await save(),expired)
    await reconnect()
    await retry()
    assert.deepEqual((await save()).destruction_buffs,[])
    assert.deepEqual(await rows(`select event_type,event_data->>'instance_id' as instance_id from game_events
        where content_id='B02' and event_type in ('buff_expired','buff_triggered','buff_removed','buff_consumed')`),
        [{event_type:'buff_expired',instance_id}])
}
async function saleRecovery(){
    await level(50,1000,995)
    const before=await save()
    const retry=await lost('sell_equipment',{equipment_id:before.equipment_state.instance_id})
    const sold=await save()
    assert.equal(sold.current_ether,999)
    assert.notEqual(sold.equipment_state.instance_id,before.equipment_state.instance_id)
    const corrupt=()=>exec(`update game_saves set equipment_state=equipment_state||'{"equipment_id":"EQ-999"}'`)
    const backup=()=>one('select snapshot from save_backups')
    // 판매 전 백업만 남은 경우에는 팔린 장비를 되살리지 않는다.
    assert.deepEqual(await backup(),before)
    await exec('savepoint before_sync')
    await corrupt()
    const damaged=await save()
    const refused=await request('load_game',{mode:'resume',execution_id:id()},{load:true,success:false})
    assert.deepEqual([refused.error_code,refused.state_changes.save_recovery],['SAVE_FAILED','unavailable'])
    await retry()
    assert.deepEqual(await save(),damaged)
    assert.deepEqual(await backup(),before)
    await exec('rollback to before_sync; release before_sync')

    // 같은 판매에서 분기해 판매 후 정상 백업을 만든다.
    await load('sync')
    assert.deepEqual(await backup(),sold)
    await corrupt()
    const resume=await prepare('load_game',{mode:'resume',execution_id:id()},{load:true})
    const restored=await resume()
    assert.equal(restored.result.save_recovered,true)
    const current=await save()
    assert.equal(current.save_version,sold.save_version+2)
    assert.deepEqual([current.equipment_state,current.current_gold,current.current_ether],
        [sold.equipment_state,sold.current_gold,sold.current_ether])
    await reconnect()
    const latest=await save()
    assert.deepEqual(await resume(),restored)
    await retry()
    assert.deepEqual(await save(),latest)
    assert.equal(await one('select count(*) from sale_logs'),1)
    assert.equal(await events('run_resume'),2)
}
async function lostRestart(){
    await level(0,10)
    const old=await save()
    await draw(.96,.99)
    const retryEnd=await lost('enhance_equipment',{equipment_id:old.equipment_state.instance_id,buff_timer:null})
    assert.equal((await load()).result.run.status,'game_over')
    const retryStart=await lost('start_game',{execution_id:id()},{load:true})
    const current=await save()
    assert.notEqual(current.run_id,old.run_id)
    await reconnect()
    await reconnect()
    assert.equal((await save()).run_id,current.run_id)
    await retryStart()
    await retryEnd()
    assert.equal(await one('select count(*) from game_runs'),2)
    assert.equal(await one('select total_game_overs from player_statistics'),1)
    for(const [run,type,count] of [[old.run_id,'run_end',1],[old.run_id,'run_game_over',1],
        [current.run_id,'run_start',1],[current.run_id,'run_restarted',1],[current.run_id,'run_resume',2]]){
        assert.equal(await one('select count(*) from game_events where run_id=$1 and event_type=$2',[run,type]),count,type)
    }
}
async function cap(){
    await level(50,1000,995)
    const sale=await request('sell_equipment',{equipment_id:(await save()).equipment_state.instance_id},{replay:true})
    assert.deepEqual([sale.result.total_ether,sale.result.ether_overflow,(await save()).current_ether],[4,4,999])
    assert.deepEqual(await rows("select amount_before,delta_amount,amount_after,lost_amount from currency_logs where currency_type='ether' and change_type='sale'"),
        [{amount_before:995,delta_amount:4,amount_after:999,lost_amount:4}])
}
async function protectedFinal(){
    await pause()
    await equip('R11',0,4)
    const v=await enhance('destroy',true)
    assert.equal(v.result.protection.source_id,'R11')
    assert.equal(v.result.actual_cost,0)
    const resumed=await load('resume')
    assert.deepEqual([resumed.result.run.status,(await save()).current_level,await events('run_end')],['in_progress',99,0])
    assert.equal(await one('select count(*) from destruction_logs'),0)
    assert.equal(await one('select count(*) from enhancement_logs where is_final and destruction_protected'),1)
}
async function logFailure(){
    // 선택 기록이 실패해도 필수 저장과 요청 재전송은 한 번만 확정된다.
    await exec(`create function pg_temp.reject_log() returns trigger language plpgsql as $fault$
        begin raise exception 'TEST_LOG_FAILURE'; end $fault$;
        create trigger reject_log before insert on enhancement_logs
            for each row execute function pg_temp.reject_log()`)
    const before=await save()
    const v=await enhance('success')
    const after=await save()
    assert.deepEqual([after.current_level,before.current_gold-after.current_gold,
        after.save_version-before.save_version,v.result.actual_cost,await one('select count(*) from enhancement_logs')],
        [1,10,1,10,0])
    await exec('drop trigger reject_log on enhancement_logs')
    await enhance('success')
    assert.equal(await one('select count(*) from enhancement_logs'),1)
}
async function limit(){
    await level(0,0,3)
    await equip('R08',0,1)
    await shop(['R01','R04','R05'])
    // 증폭 해제 뒤 소모 3회인 R08이 남은 상태. 유물은 완성했고 시너지는 미등록이다.
    await exec("update game_saves set relic_state=jsonb_set(relic_state,'{0,consumed_uses}','3')")
    await registerExcept('','synergy')
    assert.equal((await save()).shop_state.free_refresh_remaining,1)
    const t=performance.now()
    const f=await guide()
    console.log('check_recovery local',Math.round(performance.now()-t),'ms')
    assert.deepEqual([f.status,f.is_chance,f.first_action],['recoverable',true,{type:'refresh_shop',ether_cost:0}])
    // 원본 호출을 마친 뒤 메모리 DB의 한도 분기에만 표식을 넣어 실제 도달을 구분한다.
    const def=await one("select pg_get_functiondef('_flow_search(jsonb,boolean)'::regprocedure)")
    const marker="return case when p_allows_chance then v_firsts[2] end;"
    assert(def.includes('for v_index in 1..200 loop') && def.includes(marker))
    await exec('savepoint instrument')
    await exec(def.replace(marker,"raise exception 'LIMIT';"))
    await assert.rejects(one("select _flow_search(_flow_context(auth.uid()),true)"),{code:'P0001',message:'LIMIT'})
    await exec('rollback to instrument; release instrument')
}
async function access(){
    for(const role of ['anon','authenticated']){
        for(const table of ['game_saves','save_backups','processed_requests','game_events',
            'enhancement_logs','sale_logs','currency_logs','destruction_logs']){
            assert.equal(await one("select has_any_column_privilege($1,$2,'select,insert,update') or has_table_privilege($1,$2,'delete')",
                [role,'public.'+table]),false,role+' '+table)
        }
        assert.deepEqual(await rows(`select proname from pg_proc where pronamespace='public'::regnamespace
            and (proname in ('remove_relic','_run_request') or left(proname,5)='_log_')
            and has_function_privilege($1,oid,'execute')`,[role]),[])
    }
    console.log('access OK')
}
async function scenario(name,test) {
    await exec('begin')
    try {
        await run('Tools/CaseCheck/player.sql')
        if(test!==consentReplay) await exec(`update player_progress set tutorial_state='{"completed":["T01"]}'`)
        await exec("update analytics_preferences set participation_status='accepted',selected_at=now(),notice_version='2026-12-23'")
        await request('start_game',{execution_id:id()},{load:true})
        await test()
        await exec('set constraints all immediate')
        await valid()
        console.log(name,'OK')
    } finally {await exec('rollback')}
}
async function main(){
    const start=performance.now()
    await run('Tools/CaseCheck/auth.sql')
    const dir='supabase/migrations/'
    const files=fs.readdirSync(path.join(root,dir)).filter(f=>f.endsWith('.sql')).sort()
    for(const f of files) await run(dir+f)
    const trades=require('./failed-trades.cjs')({exec,rows,one,prepare,request,save,snapshot,level,reconnect,events,
        shop,equip,pause,enhance})
    const sales=require('./sale-replay.cjs')({one,prepare,request,save,snapshot,level,load,events,chooseRoll})
    const currency=require('./currency-replay.cjs')({exec,rows,one,prepare,request,save,snapshot,level,reconnect,
        shop,equip,enhance,draw,chooseRoll})
    const states=require('./enhance-state.cjs')({exec,rows,one,request,save,snapshot,level,reconnect,login,equip,pause,draw,lost,enhance})
    const effects=require('./enhance-effects.cjs')({rows,one,save,level,equip,enhance,request,reconnect,login,draw,pause})
    const book=require('./codex-awards.cjs')({exec,one,save,level,shop,purchase,request,reconnect,registerExcept})
    const tradeAcrossRuns=require('./trade-across-runs.cjs')({one,prepare,request,save,snapshot,level,shop,equip,events,lost})
    const tests=[tradeAcrossRuns,...states,...effects,...book,...currency,...sales,...trades,hitBefore,hitAfter,finalCompletion,endingCompletion,replaceCompletion,timerRecovery,lateLogFailure,batchRefund,
        consentReplay,interruptedFinal,saleRecovery,
        spentSale,lostRestart,lostFinal,clear,broken,protectedFinal,over,
        lastPurchase,chain,codex,cap,logFailure,limit]
    const selected=new Set(process.argv.slice(2))
    // 미해결 집계 비교는 명시적으로 요청할 때만 실행한다.
    if(selected.has('inheritedHit') || selected.has('inheritedBelow')){
        tests.push(...require('../KpiCheck/inherited-recovery.cjs')({exec,rows,request,save,level,reconnect,equip,enhance}))
    }
    for(const name of selected) assert(tests.some(test=>test.name===name),'unknown scenario '+name)
    if(!selected.size) await access()
    for(const test of tests){
        if(!selected.size || selected.has(test.name)) await scenario(test.name,test)
    }
    if(!selected.size){
        for(const win of [true,false]) await scenario('R09 '+(win?'hit':'miss'),()=>saleChance(win))
    }
    for(const table of ['auth.users','game_saves','game_runs','processed_requests','game_events']){
        assert.equal(await one('select count(*) from '+table),0,table+' rollback')
    }
    const ms=Math.round(performance.now()-start)
    console.log(files.length,'migrations',ms,'ms')
    assert(ms<60000)
}
main().catch(e=>{console.error(e.stack,e.where,e.query?.slice(0,250));process.exitCode=1}).finally(()=>db.close())
