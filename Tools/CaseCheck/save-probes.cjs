// 빈 PGlite 전용. 두 모의 계정은 auth.users와 auth.sessions에만 준비한다.
const assert=require('node:assert/strict')
const {randomUUID:id}=require('node:crypto')
const {isDeepStrictEqual:equal}=require('node:util')

module.exports=async ({db,check,unknown,balance})=>{
    const exec=q=>db.exec(q)
    const rows=async(q,p=[])=>(await db.query(q,p)).rows
    const one=async(q,p)=>Object.values((await rows(q,p))[0])[0]
    const save=()=>one('select to_jsonb(g) from game_saves g where player_id=auth.uid()')
    const backup=()=>one('select (select snapshot from save_backups where player_id=auth.uid())')
    const entries=()=>one('select jsonb_agg(to_jsonb(c) order by content_id) from codex_entries c where player_id=auth.uid()')
    const stats=()=>one('select to_jsonb(s) from player_statistics s where player_id=auth.uid()')
    const growth=()=>one('select _codex_growth(auth.uid())')
    const account=()=>({uid:id(),session:id(),execution:id()})
    const a=account(),b=account()
    async function login(user){
        await one("select set_config('request.jwt.claims',$1,false)",[JSON.stringify({sub:user.uid,session_id:user.session,role:'authenticated'})])
    }
    async function init(user,name,display){
        await login(user)
        await rows('insert into auth.users values($1,$2,$3)',[user.uid,name+'@example.invalid',{login_id:display}])
        await rows('insert into auth.sessions values($1,$2,now(),now())',[user.session,user.uid])
        const init=await one('select initialize_player(gen_random_uuid())')
        assert.deepEqual([init.success,init.result.session_id,init.result.profile.login_id],
            [true,user.session,display.toLowerCase()===name?display:name])
        await exec(`update player_progress set tutorial_state='{"completed":["T01"]}' where player_id=auth.uid()`)
        await rpc('start_game',{execution_id:user.execution})
    }
    // 원래 요청의 ID·회차·버전·본문을 유지한다. 응답 유실은 첫 응답을 사용하지 않고 같은 요청을 보내 모의한다.
    async function call(fn,payload,st={},req=id()){
        return one(`select public.${fn}($1,$2,(auth.jwt()->>'session_id')::uuid,$3,$4)`,
            [req,st.run_id??null,st.save_version??null,JSON.stringify(payload)])
    }
    async function rpc(...args){
        const response=await call(...args)
        assert(response.success,args[0]+' '+response.error_code)
        return response
    }
    const load=(mode='resume')=>rpc('load_game',{mode,execution_id:id()})
    async function replay(...args){
        const v=await rpc(...args)
        const state=await snapshot()
        assert.deepEqual(await rpc(...args),v,args[0]+' 응답')
        assert.deepEqual(await snapshot(),state,args[0]+' 재전송')
        return v
    }
    const snapshot=()=>one(`select jsonb_build_array(to_jsonb(g),to_jsonb(r),to_jsonb(p),to_jsonb(s),
        (select to_jsonb(b) from save_backups b where b.player_id=g.player_id),
        (select jsonb_agg(to_jsonb(c) order by content_id) from codex_entries c where c.player_id=g.player_id),
        (select jsonb_agg(to_jsonb(q) order by request_id) from processed_requests q where q.player_id=g.player_id))
        from game_saves g join game_runs r using(player_id,run_id) join player_progress p using(player_id)
        join player_statistics s using(player_id) where g.player_id=auth.uid()`)
    async function isolated(fn){
        await exec('begin')
        try {await fn()} finally {await exec('rollback')}
    }
    await exec('grant usage on schema auth to authenticated')
    await init(b,'caseb','Other')
    await init(a,'casea','CaseA')
    const lastCategory=await require('./save-edges.cjs')({exec,rows,one,login,a,b,isolated,call,rpc,save,snapshot})
    unknown(11,'5초 장비 → 10초 유물 → 최초 요청 재전송. 전체 10초·실제 5초·누적 10초·읽음 유지, 마지막 탭 '+lastCategory,
        '변경분을 5초마다 저장','실제 주기·종료 직전 전송 미확인. [지연 재전송 관찰](remaining.md)')
    await isolated(()=>require('./role-probes.cjs')({exec,rows,one,login,a,b}))
    const initial=await save()
    assert.equal(initial.schema_version,1)
    assert.deepEqual((await rows('select game_version_id,balance_version_id from game_runs where player_id=auth.uid()'))[0],
        {game_version_id:'0.1.0',balance_version_id:balance})
    const start=await entries()
    assert(start.some(c=>c.content_id==='EQ-001' && c.status==='registered'))
    await exec("update game_saves set save_version=152 where player_id=auth.uid()")
    const prev=await save()
    const hit={equipment_id:prev.equipment_state.instance_id,buff_timer:null}
    const first=id()
    await exec('select setseed(0.31)')
    const v=await replay('enhance_equipment',hit,prev,first)
    const after=await save()
    check(8,'v152에서 +0 강화 후 응답과 저장을 대조','10G 차감, 응답 단계 일치, v153',
        [prev.current_gold-after.current_gold,after.current_level===v.result.level_after,after.save_version],[10,true,153])
    check(9,'같은 요청 ID로 응답 유실 재전송','응답과 DB 동일, 확정 행 1건',
        await one('select count(*) from processed_requests where request_id=$1',[first]),1)
    const stale=await call('enhance_equipment',hit,prev)
    check(12,'v152로 다른 강화 요청','충돌 후 v153 상태 유지',[stale.error_code,equal(await save(),after)],['VERSION_CONFLICT',true])
    check('BK-01','같은 회차 v152→153, 재전송과 버전 충돌 후 직전 백업 원문 비교','이전 저장과 일치하는 백업 1개',
        [await one('select count(*) from save_backups where player_id=auth.uid()'),equal(await backup(),prev)],[1,true])
    check(21,'미참여 상태에서 시작·강화·재전송','회차 이벤트와 강화 로그 0건',
        await one(`select jsonb_build_array((select count(*) from game_events where run_id=$1),
            (select count(*) from enhancement_logs where run_id=$1))`,[initial.run_id]),[0,0])

    await isolated(async()=>{
        const newer=id()
        await rows("insert into auth.sessions values($1,$2,now()+interval '1 minute',now())",[newer,a.uid])
        await login({...a,session:newer})
        assert.equal((await one('select initialize_player(gen_random_uuid())')).success,true)
        await login(a)
        const cached=await call('enhance_equipment',hit,prev,first)
        assert.deepEqual([cached.error_code,cached.result,cached.state_changes],['SESSION_REPLACED',null,{}])
        const old=await call('update_play_state',{play_time:{elapsed_ms:500,active_ms:0}},after)
        const oldHit=await call('enhance_equipment',hit,after)
        check(6,'같은 계정의 최신 세션 활성화 뒤 이전 세션에서 시간 저장과 강화','두 요청 거절, 현재 저장 유지',
            [old.error_code,oldHit.error_code,equal(await save(),after)],['SESSION_REPLACED','SESSION_REPLACED',true])
    })
    await isolated(async()=>{
        const before=await snapshot()
        await rows('delete from auth.sessions where id=$1',[a.session])
        await exec('set local role authenticated')
        await require('./expired-rpc.cjs')({one,run_id:after.run_id,save_version:after.save_version,session:a.session})
        const cached=await call('enhance_equipment',hit,prev,first)
        assert.deepEqual([cached.error_code,cached.result,cached.state_changes],['AUTH_REQUIRED',null,{}])
        await exec('reset role')
        assert.deepEqual(await snapshot(),before)

        const session=id()
        await rows('insert into auth.sessions values($1,$2,now()+interval \'1 minute\',now())',[session,a.uid])
        await login({...a,session})
        await exec('set local role authenticated')
        const init=await one('select initialize_player(gen_random_uuid())')
        assert.deepEqual([init.result.session_id,init.save_version],[session,after.save_version])
        const restored=await load()
        assert.equal(restored.result.run.run_id,after.run_id)
        await exec('reset role')
        const current=await save()
        assert.deepEqual([current.current_gold,current.equipment_state],[after.current_gold,after.equipment_state])
        const resumed=await snapshot()
        await exec('set local role authenticated')
        assert.deepEqual(await call('enhance_equipment',hit,prev,first),v)
        await exec('reset role')
        assert.deepEqual(await snapshot(),resumed)
        console.log('SESSION_REPLAY_OK')
    })
    unknown(18,'모의 세션 만료 후 확정 응답 차단, 새 세션 재개 후 동일 강화 응답과 저장 불변 확인','만료 세션 쓰기 거절과 재인증 후 복구','실제 토큰 갱신과 재인증 확인 필요')
    await isolated(async()=>{
        await exec("update balance_versions set is_active=false; insert into balance_versions(balance_version_id,change_reason,is_active) values('qa-empty','새 버전 모형',true)")
        const loaded=await load()
        check(24,'규칙 없는 새 버전을 활성화한 뒤 과거 회차 재개','기존 '+balance+' 회차와 강화 미리보기 유지',
            [loaded.result.run.balance_version_id,loaded.result.run.run_id===prev.run_id,!!loaded.state_changes.enhance.preview],
            [balance,true,true])
    })
    await isolated(async()=>{
        await exec("update analytics_preferences set participation_status='accepted',notice_version='2026-12-23',selected_at=now() where player_id=auth.uid(); update game_runs set is_test=true where player_id=auth.uid()")
        await load()
        const flags=await one("select jsonb_agg(is_test) from game_events where run_id=$1 and event_type='run_resume'",[prev.run_id])
        assert.deepEqual(flags,[true])
        await rpc('enhance_equipment',{equipment_id:(await save()).equipment_state.instance_id,buff_timer:null},await save())
        await rpc('start_game',{execution_id:id()},await save())
        const regular=await save()
        await rpc('enhance_equipment',{equipment_id:regular.equipment_state.instance_id,buff_timer:null},regular)
        for(const table of ['enhancement_logs','currency_logs']){
            const flags=await rows(`select distinct is_test,run_id from ${table} where run_id in ($1,$2) order by is_test`,
                [prev.run_id,regular.run_id])
            assert.deepEqual(flags,[{is_test:false,run_id:regular.run_id},{is_test:true,run_id:prev.run_id}],table)
        }
        unknown(22,'모의 테스트 회차 재개와 강화·재화 로그 true, 교체 후 일반 회차 강화·재화 로그 false','개발자 조작 회차 전체와 기록을 분리','실제 개발자 조작으로 회차가 표시되는지는 미확인')
    })

    // 같은 회차에서 내용 변화가 없는 동기화로 현재 장비와 같은 백업을 만든다.
    for(const [i,kind] of ['정상','없음','손상'].entries()) await isolated(async()=>{
        await load('sync')
        const ok=await save()
        const good=await backup()
        assert.equal(good.run_id,ok.run_id)
        assert.equal(good.player_id,ok.player_id)
        assert.equal(good.save_version,ok.save_version-1)
        assert.deepEqual(good.equipment_state,ok.equipment_state)
        if(i===1) await exec('delete from save_backups where player_id=auth.uid()')
        if(i===2) await exec("update save_backups set snapshot='{}' where player_id=auth.uid()")
        const prior=await backup()
        await exec(`update game_saves set equipment_state=equipment_state||'{"equipment_id":"EQ-999"}' where player_id=auth.uid()`)
        const corrupt=await save()
        const response=await call('load_game',{mode:'resume',execution_id:id()})
        const current=await save()
        const stored=await backup()
        const returned=response.state_changes?.active_equipment?.equipment_id??null
        const data=[response.success,returned,current.equipment_state.equipment_id,stored?.equipment_state?.equipment_id??null]
        const original=ok.equipment_state.equipment_id
        const wanted=i===0?[true,original,original,original]:[false,null,'EQ-999',null]
        data.push(equal(stored,prior))
        wanted.push(true)
        if(i===0){
            data.push(current.save_version>=ok.save_version,equal(current.equipment_state,ok.equipment_state))
            wanted.push(true,true)
        } else {
            data.push(equal(current,corrupt))
            wanted.push(true)
        }
        check('BK-0'+(i+2),'존재하지 않는 EQ-999로 현재 장비 참조 변경, 백업 '+kind+' 상태에서 resume',
            i===0?'성공·응답과 저장 및 백업 EQ-001·백업 보존·버전 비감소·장비 원문 일치':'거절·응답 장비 없음·손상본 유지·백업 장비 없음·백업 불변·현재 저장 불변',data,wanted)
    })

    // 완성 직전 계정에서 구매 한 번으로 R07과 S01을 등록한다. 기존 DUAL 시험과 달리 공개 RPC의 영속화 단계마다 실패시킨다.
    await exec(`insert into codex_entries(player_id,category,content_id,status,is_new)
        select auth.uid(),d->>'category',d->>'content_id','registered',true from _codex_rules(auth.uid(),'codex_items') d
        where d->>'category' in ('relic','synergy') and d->>'content_id' not in ('R07','S01')
        on conflict(player_id,content_id) do update set status='registered',is_new=true;
        select _relic_equip(auth.uid(),'R01',0,1);
        select _relic_equip(auth.uid(),'R06',1,1);
        update game_saves set current_ether=10,shop_state=shop_state||'{"products":[
            {"slot_index":0,"relic_id":"R07","is_locked":true,"is_purchased":false},
            {"slot_index":1,"relic_id":"R10","is_locked":false,"is_purchased":false},
            {"slot_index":2,"relic_id":"R19","is_locked":false,"is_purchased":false}]}' where player_id=auth.uid();
        select _codex_discover_relics(auth.uid());
        create function pg_temp.fail_save() returns trigger language plpgsql as $$
        begin raise exception using errcode='ZX001', message=tg_table_name; end $$;`)
    const offer=await save()
    const purchase=['purchase_relic',{shop_version:offer.shop_state.shop_version,slot_index:0,relic_id:'R07'},offer,id()]
    const base=await snapshot()
    const stages=[
        ['game_saves','update of current_ether','new.current_ether < old.current_ether','구매 비용 차감'],
        ['codex_entries','insert or update',"new.content_id='R07' and new.status='registered'",'유물 등록'],
        ['game_saves','update of shop_state',"(new.shop_state->>'free_refresh_remaining')::int=1",'완성 보상 지급'],
        ['save_backups','insert or update','true','백업 저장'],
        ['processed_requests','insert','true','확정 응답 저장']
    ]
    for(const [i,[table,event,condition,title]] of stages.entries()){
        await exec(`create trigger save_probe after ${event} on public.${table}
            for each row when (${condition}) execute function pg_temp.fail_save()`)
        try {
            await assert.rejects(call(...purchase),e=>e.code==='ZX001' && e.message===table)
        } finally {await exec('drop trigger save_probe on public.'+table)}
        check('CDX-0'+(i+1),title+' 직후 강제 예외','오류 발생 후 저장·회차·진행·통계·백업·도감·요청 일치',equal(await snapshot(),base),true)
    }
    const oldBook=await growth()
    await replay(...purchase)
    const bought=await save()
    const newBook=await growth()
    check('CDX-06','장애 제거 뒤 같은 구매 재시도와 성공 응답 재전송','1회 차감, 2종 등록, 무료 1회, 버전 +1',
        [offer.current_ether-bought.current_ether,newBook.registered-oldBook.registered,
            bought.shop_state.free_refresh_remaining,bought.save_version-offer.save_version],[1,2,1,1])
    const savedBook=await entries()
    assert(savedBook.some(c=>c.content_id==='S01' && c.status==='registered'))
    const loaded=await load()
    check(13,'R07 구매 직후 새 실행 ID로 이어하기','구매한 칸과 상품 3개 동일',
        equal(loaded.state_changes.shop.slots,bought.shop_state.products),true)

    // 다른 계정의 행을 읽는 시험은 모의 로그인 역할로 실행한다.
    await login(b)
    const bBefore=await snapshot()
    await exec('set role authenticated')
    try {
        const own=await rows('select distinct player_id from codex_entries')
        assert.deepEqual(own,[{player_id:b.uid}])
        for(const table of ['game_saves','save_backups','processed_requests']){
            await assert.rejects(rows('select * from '+table),e=>e.code==='42501')
        }
        await assert.rejects(rows("update codex_entries set is_new=false where player_id=$1",[a.uid]),e=>e.code==='42501')
        const other=await call(...purchase)
        const foreign=await call('purchase_relic',purchase[1],offer)
        check(5,'B 로그인 역할로 A의 도감·저장·백업·요청 원문 접근 후 A 요청 ID와 회차 사용',
            '본인 도감만 조회, 원문 접근과 쓰기 차단, 확정 응답 비공개',
            [other.error_code,foreign.error_code,other.result,foreign.result],['REQUEST_CONFLICT','INVALID_GAME_STATE',null,null])
    } finally {await exec('reset role')}
    const second=await save()
    assert.deepEqual(second,bBefore[0])
    assert.deepEqual(await entries(),bBefore[5])
    await login(a)
    check('CDX-07','B 접근 전후 두 계정의 도감 원문과 B 저장 비교','A·B 도감 및 B 저장 불변',equal(await entries(),savedBook),true)

    await isolated(async()=>{
        const prior=await growth()
        await exec(`select _codex_register_buffs(auth.uid(),'[{"buff_id":"B01"}]',1);
            select _codex_apply_progress(auth.uid(),array['B01'],'buff',true)`)
        const before=await growth()
        const added=await one(`select _codex_register_buffs(auth.uid(),'[{"buff_id":"B01"}]',3)`)
        await load()
        const entry=(await entries()).find(x=>x.content_id==='B01')
        check('CDX-08','B01 1레벨 읽음 후 3레벨만 추가하고 재실행','최초 1종, 추가 0종, 종류 수 유지, 레벨 보존, NEW 해제 유지',
            [before.registered-prior.registered,added.length,(await growth()).registered-before.registered,
                entry.acquired_levels,entry.highest_level,entry.is_new],[1,0,0,[1,3],3,false])
    })
    const seller=await save()
    const sale=await replay('sell_equipment',{equipment_id:seller.equipment_state.instance_id},seller,id())
    check(10,'구매와 판매를 각각 재전송, 매번 전체 응답·DB 대조','구매·판매 각각 버전 +1, 중복 지급 없음',
        [bought.save_version-offer.save_version,sale.save_version-seller.save_version],[1,1])
    await load()
    check('CDX-09','장비 판매 후 새 실행으로 조회','기존 장비 UUID 교체, 영구 도감 원문 보존',
        [(await save()).equipment_state.instance_id!==seller.equipment_state.instance_id,equal(await entries(),savedBook)],[true,true])

    await isolated(async()=>{
        await exec(`update game_saves set current_level=0,current_gold=0,current_ether=0,relic_state='[]',pending_effects='[]',
            equipment_state=equipment_state||'{"current_level":0}' where player_id=auth.uid()`)
        const old=await stats()
        const end=await load('sync')
        assert.equal(end.result.run_result.status,'game_over')
        const unconfirmed=await load('check')
        const confirm=['update_ending_phase',{phase:'confirmed',run_id:seller.run_id},{},id()]
        await replay(...confirm)
        const done=await load('check')
        check('CDX-10','게임 오버 직후 조회, 결과 확인 응답 유실·재전송 뒤 다시 조회','결과→없음, 종료 1회, 도감 유지',
            [unconfirmed.result.run_result.ending_phase,done.result.run_result,
                (await stats()).total_game_overs-old.total_game_overs,equal(await entries(),savedBook)],['result',null,1,true])
    })

    const equipment_id=id()
    await rows(`update game_saves set current_level=99,highest_level=99,relic_state='[]',pending_effects='[]',
        play_state=play_state||jsonb_build_object('paused_equipment_id',$1::uuid),
        equipment_state=equipment_state||jsonb_build_object('instance_id',$1::uuid,'current_level',99,
            'highest_level',99,'initial_level',0,'equipment_id','EQ-020') where player_id=auth.uid()`,[equipment_id])
    const oldStats=await stats()
    const seed=await one('select n from generate_series(1,1000) n where (select random() from setseed(n/1000.0)) between 0.18 and 0.22 limit 1')
    await one('select setseed($1)',[seed/1000])
    const final=['enhance_final',{equipment_id,attempt_id:id(),buff_timer:null},await save(),id()]
    const win=await replay(...final)
    const book=await entries()
    assert.equal(win.result.level_after,100)
    const phases=[(await load('check')).result.run_result]
    for(const phase of ['ending','credits','result','confirmed']){
        const step=['update_ending_phase',{run_id:seller.run_id,phase},{},id()]
        const accepted=await replay(...step)
        if(phase==='credits') await isolated(async()=>{
            // 종료 단계는 공통 run_id 대신 본문에 회차를 담는다. B도 결과 확인 직전으로 만든다.
            const owner=await snapshot()
            await login(b)
            await exec("update game_saves set current_gold=0,current_ether=0 where player_id=auth.uid()")
            assert.equal((await load('sync')).result.run_result.ending_phase,'result')
            const other=await snapshot()
            const confirm={run_id:seller.run_id,phase:'confirmed'}
            await exec('set local role authenticated')
            const copied=await call(...step)
            const foreign=await call('update_ending_phase',confirm)
            await exec('reset role')
            assert.deepEqual([copied.error_code,copied.result,copied.save_version,copied.state_changes],
                ['REQUEST_CONFLICT',null,null,{}])
            assert.deepEqual([foreign.error_code,foreign.result,foreign.state_changes],['INVALID_GAME_STATE',null,{}])
            const changed=await snapshot()
            assert.deepEqual(changed.slice(0,6),other.slice(0,6))
            assert.equal(changed[6].length,other[6].length+1)
            await login(a)
            assert.deepEqual(await snapshot(),owner)
            await rpc('update_ending_phase',{run_id:seller.run_id,phase:'result'})
            const next=await rpc('start_game',{execution_id:id()})
            const current=await snapshot()
            assert.notEqual(current[0].run_id,seller.run_id)
            assert.deepEqual(await call(...step),accepted)
            assert.deepEqual(await snapshot(),current)
            assert.equal((await call('update_ending_phase',confirm)).error_code,'INVALID_GAME_STATE')
            assert.deepEqual((await snapshot()).slice(0,6),current.slice(0,6))
            assert.equal(next.save_version,current[0].save_version)
            console.log('ENDING_OWNER_OK')
        })
        phases.push((await load('check')).result.run_result?.ending_phase??null)
    }
    assert.deepEqual(await rpc(...final),win)
    check(19,'최종 강화 응답 재전송 후 단계별 재조회와 최종 요청 재전송','확정 결과 유지, 클리어 1회',
        [(await save()).current_level,(await stats()).total_clears-oldStats.total_clears],[100,1])
    check(20,'엔딩 단계 재전송 후 EQ-021과 전체 도감 비교','최종 장비 등록 1건, 영구 도감 불변',
        [book.filter(c=>c.content_id==='EQ-021' && c.status==='registered').length,equal(book,await entries())],[1,true])
    check('CDX-11','초심 탄생·본편·크레딧·결과·확인 후 새 실행 ID로 check','Q20·21에 따라 복귀 단계만 반환',
        phases,[null,'ending','credits','result',null])
}
