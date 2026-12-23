module.exports = async ctx => {
    const {exec,one,verify,ref,unknown,check,fixed,assert}=ctx
    await verify('enhance','ENHANCE_OK')
    ref('TC29','enhance','STORE','첫 빈 슬롯 보관')
    ref('TC30','enhance','AUTO_SELL','만석 자동 판매')
    ref('EX23 TC43','enhance','PAUSED_REJECT','+99 정지 후 일반 강화 거절')
    ref('EX24 TC45','enhance','CLEAR','+100 클리어, 자동 처리 없음')
    unknown('EX02 EX03 EX13 EX14 EX15 EX18 EX25 TC01 TC02 TC03 TC04 TC27 TC33 TC40 TC41 TC46 TC47','Unity 입력·연출·팝업 확인 필요')
    unknown('TC39','Unity 화면 확인 필요','+49도 귀속 효과 소멸 시 확인, 그 외 즉시')
    unknown('EX26 TC48','실제 강제 종료·복원 필요')
    const {prep,sell,save,go,target,error}=await require('./play.cjs')(ctx)
    check('EX01','없는 UUID 판매',await error("select _sell_core(auth.uid(),'active',array[gen_random_uuid()])"),'EQUIPMENT_NOT_FOUND')
    await prep(100)
    check('EX17','+100 판매',await error("select _sell_core(auth.uid(),'active',array[(equipment_state->>'instance_id')::uuid]) from game_saves"),'LEVEL_NOT_SELLABLE')
    await prep(10,10,['R03','R09'])
    const before=await save()
    const free=(await sell()).result
    check('EX04 EX05 TC05 TC06 TC10','지급 단계 판매 골드·추가 발동·장비 교체·콤보',
        [free.total_gold,free.sold[0].extra_triggered,free.new_equipment_id!==before.equipment_state.instance_id,(await save()).current_combo],[0,false,true,0])
    await prep(9,10)
    check('TC11','하락 후 판매',(await sell()).result.total_gold,0)
    const prices=await one("select jsonb_agg(rule_data order by rule_level) from balance_rules where content_id='sell_price_table' and balance_version_id='0.1.0'")
    check('TC13','등급 경계 배율',[0,5,15,30,50,75].map(i=>prices[i].grade_multiplier),[1,1.2,1.5,2,3,5])
    check('TC14','가격 하락 구간 수와 §6.7 가격표',[prices.filter((p,i)=>i>0 && p.base_sell_price<prices[i-1].base_sell_price).length,prices.slice(17,26).map(p=>p.base_sell_price)],[0,[650,750,900,1500,1550,1600,1700,1850,2100]])
    const version=async()=> (await save()).shop_state.shop_version
    for(const [ids,lv,count] of [['EX07 EX08 TC19 TC25',14,0],['EX09 TC12 TC20 TC26',15,1],['TC21',20,2],['TC22',50,8],['TC23',99,17]]){
        await prep(lv,10)
        const v=await version()
        const sale=(await sell()).result
        check(ids,'가격표 일치·에테르·갱신 수',[sale.total_gold===prices[lv].base_sell_price,sale.total_ether,(await version())-v],[true,count,Number(count>0)])
    }
    await prep(15)
    const auto=(await sell('auto')).result
    check('TC09 TC31','+15 자동과 수동 기본가 차·에테르',[auto.total_gold-prices[15].base_sell_price,auto.total_ether],[0,1])
    await prep(15)
    await exec("select _relic_equip(auth.uid(),'R03',0,1); select _relic_equip(auth.uid(),'R13',1,4)")
    check('TC15 TC18','직전 R03·R13 장착 배율',(await sell()).result.sold[0].bonus_multiplier,2.1875)
    await prep(60)
    await exec('update game_saves set current_ether=995')
    const overflow=(await sell()).result
    assert.deepEqual([overflow.total_ether,overflow.ether_overflow,(await save()).current_ether],[4,6,999])
    unknown('EX12 TC24','995에서 +10, 999와 소실 6 확인. 화면 안내 미확인')
    await target(10)
    await prep(9,10)
    check('EX22 TC32','최초 단계 재도달',(await go('success')).result.auto_action,null)
    await target(95)
    await prep(94)
    check('TC44','+94→99',(await go('great_success',5)).result.auto_action.type,'paused','확정본과 SYS-01에 따라 +99 정지')
    await prep(99)
    const key=(await save()).equipment_state.instance_id
    await exec('select _storage_store_active(auth.uid(),0)')
    assert.equal(await error("select _sell_core(auth.uid(),'bulk',array['"+key+"'::uuid])"),'BULK_CONTAINS_MAX_LEVEL')
    unknown('EX16 TC42','서버 일괄 거절 확인, UI 선택 차단 미확인')
    await prep(2)
    const eq=(await save()).equipment_state.instance_id
    await sell('stored',[key])
    check('EX21 TC07 TC08','활성 장비 유지·콤보',[(await save()).equipment_state.instance_id===eq,(await save()).current_combo],[true,4])
    for(let i=0;i<5;i++){await prep(15+i);await exec('select _storage_store_active(auth.uid(),'+i+')')}
    const v=await version()
    const sold=(await sell('bulk',(await save()).inventory_state.map(i=>i.instance_id))).result
    check('EX20 TC34 TC35','999 보유, 판매 수·잔여·갱신·실수령',[sold.sold.length,(await save()).inventory_state.length,(await version())-v,sold.total_ether],[5,0,1,0])
    // 판매용 소모 유물은 아직 없다. 함수의 보정 입력에 시험용 효과를 넣는다.
    await exec('create temporary sequence draws')
    await fixed('_sell_prices(jsonb,jsonb,numeric)',"(case when nextval('pg_temp.draws')%2=1 then 0.1999 else 0.2 end)")
    const items=[1,3,5,2,4].map(i=>({level:15+i,base_price:100*i,base_ether:1}))
    const quote=mods=>one('select _sell_prices($1,$2,3)',[JSON.stringify(items),{extra_ether:0,...mods}])
    const priced=await quote({sale_bonuses:[1,1],extra_chances:[{chance:0.2,amount:1}]})
    check('EX10 EX11 TC16 TC17 TC28 TC37','3배 상한, 장비별 0.1999·0.2 교대',priced.map(p=>[p.gold,p.ether]),[[3000,1],[1200,1],[1800,1],[600,1],[600,1]])
    const limited=await quote({consumable_sales:[{relic_id:'fixture',value:1,remaining_uses:3}]})
    check('EX19 TC36','소모 3회 주입, 가격 내림차순',limited.map(p=>p.gold),[1000,800,600,200,100])
    unknown('EX06 TC38','소모형 판매 유물 미출시. 무상 판매의 일반 보너스·추첨 제외만 확인')
}
