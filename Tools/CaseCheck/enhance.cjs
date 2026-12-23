module.exports = async ctx => {
    const {verify,one,exec,check,ref,unknown,fixed} = ctx
    await verify('enhance','ENHANCE_OK')
    // 유료 강화용 계정을 준비하기 전에 별도 계정으로 첫 무료 강화와 두 번째 비용을 확인한다.
    await verify('game-flow/verify-first-enhance','FIRST_OK')
    await verify('game-flow/verify-recovery','RECOVERY_OK')
    await verify('storage','STORAGE_OK')
    const existing = (ids,marker,actual,change)=>ref(ids,'enhance',marker,actual,change)
    existing('EX03 EX40 TC18 TC81','PAUSE','+97에 +5, +99 정지','일반 상승은 +99 정지, 최종 성공만 +100')
    existing('EX18 TC37','SB02','무료 대성공 비용·반환 0')
    existing('EX19 TC38','R08','잔액 0, R08 사용')
    existing('EX26 TC19','BREAK','R19 재사용 불가, 파괴 후 새 UUID와 Lv.3 버프')
    existing('EX31 TC63','CODEX_26','+13→26, EQ-004~006 등록')
    existing('EX35 TC68','AUTO_SELL','만석에서 자동 판매, 새 장비 지급')
    existing('EX38 TC76','CLEAR','+100, 클리어 참, 자동 처리 없음')
    existing('EX39 TC74','PAUSE','+99 정지 및 장비 ID 보존')
    existing('EX41 TC39','FINAL_PROTECT','0골드에서 최종 판정 및 R11 사용')
    existing('EX43','MAX_LEVEL_REACHED','추가 시도 거절')
    existing('TC11 TC41','SUCCESS','+0→1, 콤보 1')
    existing('TC42','GREAT','콤보 4→6')
    existing('TC45','S03','R11 방어, 콤보 4 유지')
    existing('TC66 TC70','STORE','목표 +15 연속 5회, 슬롯 0~4')
    existing('TC88','IDEMPOTENT','동일 RPC 응답, 단계와 버전 한 번 증가')
    ref('EX29 TC53','storage','SWAP99','재장착 시 R19 사용 이력 유지, 콤보 0')
    ref('EX45 TC87','game-flow/verify-recovery','BROKE','자산 소진, exhausted 및 마감')
    ref('TC86','game-flow/verify-recovery','SELL_STORED','보관 장비 판매 후 ready')
    unknown('EX04 TC31','POOR에서 서버 INSUFFICIENT_GOLD 확인, 화면 안내 미확인')
    unknown('EX05 EX06 EX07 EX08 EX09 EX10 EX11 EX12 EX32 EX33 EX34 TC01 TC02 TC03 TC04 TC05 TC06 TC07 TC08 TC09 TC10 TC30 TC54 TC55 TC56 TC57 TC58 TC59 TC60 TC61 TC82 TC84','Unity 입력·표시·연출 확인 필요')
    unknown('EX44 TC85','실행 강제 종료와 실제 재접속 필요')
    unknown('EX27 EX28 TC49','현재 지급 가능한 안전 구간 효과가 없어 미확인')

    const config = "(select rule_data from balance_rules where content_id='enhance_config' and balance_version_id='0.1.0')"
    const base = {great_success:0.1,success:0.4,failure:0.2,slip:0.1,great_failure:0.1,destroy:0.1}
    const rates = (mods,changes={}) => one('select _enhance_normal_rates($1,'+config+',$2)',
        [JSON.stringify({...base,...changes}),JSON.stringify([mods])])
    const pair = p=>[p.success,p.destroy]
    const final = async mods => pair(await one('select _enhance_final_rates('+config+',$1)',[JSON.stringify([mods])]))
    check('TC77','기본 성공·파괴',await final({}),[0.8,0.2])
    check('TC78','성공 +0.1',await final({success_add:0.1}),[0.9,0.1])
    check('TC79','파괴 100% 감소',await final({break_reductions:[1]}),[0.95,0.05])
    const high = await rates({success_add:1},{failure:0.3,destroy:0})
    check('EX13 TC21','상한 적용 후 일반·대성공',[high.success,high.great_success],[0.85,0.1])
    const low = await rates({},{success:0.2,failure:0.4})
    check('EX14 TC22','하한 적용 후 일반·대성공',[low.success,low.great_success],[0.3,0.1])
    check('EX15 TC28','파괴 +0.3',(await rates({break_add:0.3})).destroy,0.2)
    check('EX16 TC29','이동할 실패 없음',pair(await rates({success_add:1},{success:0.8,failure:0,slip:0,great_failure:0})),[0.8,0.1])
    const p = await rates({success_add:0.2})
    check('TC25 TC26','성공·실패·미끄러짐·대실패·파괴',[p.success,p.failure,p.slip,p.great_failure,p.destroy],[0.6,0.1,0.05,0.05,0.1])
    check('TC27','파괴 절반 감소',pair(await rates({break_reductions:[0.5]})),[0.45,0.05])
    check('TC23','일반 보장',pair(await rates({guaranteed_success:true})),[0.85,0],'ADR §2.9 일반 보장은 대성공 포함 95%, B05만 100%')
    const sum = r=>Math.round(Object.values(r).reduce((a,b)=>a+b)*10000)
    check('EX17 TC24','합계 1만분율',[sum(await rates({},{failure:0.19})),sum(p)],[10000,10000])
    await fixed('_enhance_roll(jsonb)',"current_setting('test.draw')::numeric")
    const draws = []
    for (const n of [0,0.0999,0.1,0.5,0.7,0.8,0.9,0.9999]) {
        await one("select set_config('test.draw',$1,false)",[String(n)])
        draws.push(await one('select _enhance_roll($1)',[base]))
    }
    ctx.assert.deepEqual(draws,['great_success','great_success','success','failure','slip','great_failure','destroy','destroy'])
    const {prep,go,save,target,sell,error} = await require('./play.cjs')(ctx)
    check('EX01','장비 비움',await error("select _enhance_check(jsonb_populate_record(g,'{\"equipment_state\":{}}'),jsonb_build_object('equipment_id',gen_random_uuid()),false) from game_saves g"),'NO_ACTIVE_EQUIPMENT')
    await prep(0)
    check('EX02 TC16','0에서 미끄러짐',(await go('slip')).result.level_after,0)
    await prep(1)
    check('TC17','+1에서 -5',(await go('great_failure',-5)).result.level_after,0)
    await prep(0,0,[],[],4,10)
    const fail = (await go('failure')).result
    ctx.assert.equal(fail.actual_cost,10)
    check('EX21 TC13 TC32 TC43','단계·잔액·콤보',[fail.level_after,(await save()).current_gold,fail.new_combo],[0,0,0])
    await prep(10)
    const slip = await go('slip')
    check('TC14 TC34 TC44','단계·다음 비용·콤보',[slip.result.level_after,slip.state_changes.enhance.preview.cost,slip.result.new_combo],[9,24,0])
    const up = await go('success')
    check('EX20 TC33 TC35 TC40','+9→10 다음 비용',up.state_changes.enhance.preview.cost,26,'임시 M(10)=1.0, 25.937… 반올림 26')
    for (const [kind,min,max,id] of [['great_success',2,5,'TC12'],['great_failure',-5,-2,'TC15']]) {
        const bounds = []
        for (const delta of [min,max]) {
            await prep(10)
            const r = (await go(kind,delta)).result
            ctx.assert.equal(r.actual_cost,26)
            bounds.push([r.level_after,r.refund_gold])
        }
        check(id,'양 끝 변동량 주입, 단계·환급',bounds,kind==='great_success'?[[12,8],[15,8]]:[[5,0],[8,0]])
    }
    await prep(60,0,['R11','R18'])
    const prot = await go('destroy')
    check('EX23 EX24 EX25 TC47 TC48','방어·후순위 충전·콤보·버프 수',[prot.result.protection.source_id,prot.state_changes.relics[1].current_charges,prot.result.new_combo,prot.state_changes.buffs.length],['R11',2,4,0])
    await prep(60)
    const broken = await go('destroy')
    check('TC46','콤보·버프 지급',[broken.result.new_combo,broken.state_changes.buffs.length>0],[0,true])
    await prep(99,0,['R11'],[],4,0)
    await go('destroy',null,true)
    const win = await go('success',null,true)
    check('EX42 TC80','재도전 비용·단계',[win.result.actual_cost,win.result.level_after],[0,100])
    check('TC83','+100 등록',JSON.stringify(win.result.codex_events).includes('EQ-021'),true)
    await prep(50)
    check('TC62','하락 후 장비',(await go('slip')).state_changes.active_equipment.equipment_id,'EQ-010')
    await prep(5)
    await sell()
    check('TC50','판매 후 콤보',(await save()).current_combo,0)
    await target(5)
    await prep(4,5)
    check('EX37 TC71','지급 단계 도달',(await go('success')).result.auto_action,null)
    await prep(4)
    check('TC67','+4→6',(await go('great_success',2)).result.auto_action.type,'stored')
    for (const [type,id] of [['stored','TC51'],['bulk','TC52']]) {
        await prep(6)
        await exec('select _storage_store_active(auth.uid(),1); update game_saves set current_combo=4')
        const item = (await save()).inventory_state.find(s=>s.slot_index===1)
        await sell(type,[item.instance_id])
        check(id,'보관 장비 판매 후 콤보',(await save()).current_combo,4)
    }
    await target(95)
    await prep(94)
    check('TC75','+94→99',(await go('great_success',5)).result.auto_action.type,'paused','확정본 §1 +99 무조건 정지')
    await exec("update balance_rules set rule_data=jsonb_set(rule_data,'{base_initial_level}','12') where content_id='equipment_config'")
    await target(8)
    await prep(12)
    const old = (await save()).inventory_state.length
    await exec("delete from codex_entries where category='equipment'")
    await sell()
    const fresh = await save()
    check('EX30 EX36 TC20 TC64 TC69','기본값 12 주입 후 지급·보관 증분·상위 등록',[fresh.current_level,fresh.inventory_state.length-old,await one("select count(*) from codex_entries where content_id in ('EQ-002','EQ-003')")],[10,0,0])
    await exec("update balance_rules set rule_data=jsonb_set(rule_data,'{cost}','100') where content_id='enhance_costs' and rule_level=0")
    await prep(0,0,[],[],0,100)
    const paid = await go('great_success',2)
    ctx.assert.equal(paid.result.actual_cost,100)
    check('EX22 TC36','100 지불 후 환급·회생 판정',[paid.result.refund_gold,await one("select _flow_evaluate(auth.uid())->>'status'")],[30,'ready'])
    await exec("update game_saves set inventory_state='[]'")
    for(let i=0;i<5;i++) {await prep(2); await exec('select _storage_store_active(auth.uid(),'+i+')')}
    for(const lv of [14,15]){
        await target(lv)
        await prep(lv-1)
        const s = (await go('success')).result.auto_action.sale
        check(lv===14?'TC73':'TC72','자동 판매 골드 양수·에테르·갱신',[s.total_gold>0,s.total_ether,s.is_shop_refreshed],[true,lv-14,lv===15])
    }
    await exec("update game_saves set inventory_state='[]'")
    await target(90)
    await prep(9)
    await go('success')
    const reached=(await save()).equipment_state
    ctx.assert(reached.evolution_history.includes(2) && reached.special_attempt_history.includes(10))
    await exec('select _storage_store_active(auth.uid(),0)')
    await prep(11)
    await require('./request.cjs')(ctx).request('swap_equipment',
        {slot_index:0,equipment_id:reached.instance_id},{replay:true})
    const back=(await save()).equipment_state
    check('TC65','+10 보관·재장착·교체 재전송 뒤 UUID·외형·최초 도전 이력',
        [back.instance_id===reached.instance_id,back.evolution_history,back.special_attempt_history],
        [true,reached.evolution_history,reached.special_attempt_history])
}
