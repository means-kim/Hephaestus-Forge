module.exports = async ctx => {
    const {exec,one,verify,ref,unknown,check,fixed,assert} = ctx
    await verify('shop','SHOP_OK')
    await verify('game-flow','RUN_OK')
    await verify('game-flow/verify-recovery','RECOVERY_OK')
    await verify('enhance','ENHANCE_OK')
    ref('TC01 TC02','game-flow','FAIL CURRENCY','시작 1000 G, 0에테르')
    ref('EX30 TC05','game-flow','FAIL KEEP','이어하기 후 77 G 유지')
    ref('EX20','shop','PARTIAL_PURCHASE','구매 중 손상 감지, 잔액·통계·등록 롤백')
    ref('TC36','shop','NORMAL','가격 1 차감, 잔액 8')
    ref('TC38','shop','PAID','유료 갱신 1 차감')
    ref('TC39','shop','FREE','무료 갱신, 에테르 유지')
    ref('EX09 TC13','enhance','SB02','무료 대성공 환급 0')
    ref('EX16 TC23 TC67','enhance','FINAL_PROTECT','0 G 최종 판정 및 방어')
    ref('TC19','enhance','SUCCESS','1000→990')
    ref('TC27','enhance','IDEMPOTENT','동일 요청 응답, 버전 한 번 증가')
    const recovery = (ids,m,v)=>ref(ids,'game-flow/verify-recovery',m,v)
    recovery('EX40 TC71','FAIL GAME_OVER','exhausted, game_over')
    recovery('TC66','SB02','무료 보유 시 ready')
    recovery('TC68','SELL_ACTIVE','판매 후 ready')
    recovery('TC69','SELL_STORED','보관 장비 판매 후 ready')
    recovery('TC72','GOLD','10 G, 0에테르 ready')
    ref('TC70','enhance','R08','잔액 0에서 R08 무료 강화','회생 수단 R08 무료 강화')
    unknown('EX18 EX21 EX22 EX23 EX24 EX25 EX26 EX27 EX28 TC37 TC41 TC42 TC43 TC44 TC45 TC46 TC47 TC48 TC49 TC50 TC51 TC52 TC53 TC62 TC63','Unity 조작·표시 확인 필요')
    unknown('EX38 TC73 TC74','지급·소비 후 새 세션 복원은 TC75에서 확인, 연출 중 실제 강제 종료는 미확인')
    unknown('EX36 TC65','집계 화면의 0 분모 처리 확인 필요')
    const {go,prep,balance,save,sell,error} = await require('./play.cjs')(ctx)
    const {request,reconnect}=require('./request.cjs')(ctx)
    const {randomUUID}=require('node:crypto')
    await exec('savepoint reconnect')
    await prep(15)
    await request('sell_equipment',{equipment_id:(await save()).equipment_state.instance_id},{replay:true})
    await exec("select set_config('test.result','failure',true),set_config('test.delta','0',true)")
    await request('enhance_equipment',{equipment_id:(await save()).equipment_state.instance_id,buff_timer:null},{replay:true})
    const settled=await balance()
    assert(settled.run_stats.gold_spent>0 && settled.gold>1000000)
    const same=[]
    for(let i=0;i<2;i++){
        const restored=await reconnect()
        assert.deepEqual([restored.currency.gold,restored.currency.ether],[settled.gold,settled.ether])
        same.push(require('node:util').isDeepStrictEqual(await balance(),settled))
    }
    check('TC75','판매·소비 후 새 모의 세션 2회 재접속, 잔액·회차·누적 통계 불변',same,[true,true])
    await exec('rollback to reconnect; release reconnect')
    // 정상 제약의 거절부터 검사한다. 그 뒤 메모리 DB의 이 분기에서만 손상 행을 만든다.
    await exec('savepoint corrupt')
    for(const unit of ['gold','ether']){
        const table='game_saves_current_'+unit+'_check'
        const damage='update game_saves set current_'+unit+'=-1'
        assert((await error(damage)).includes(table))
        await request('load_game',{mode:'sync',execution_id:randomUUID()},{load:true})
        const before=await balance()
        await exec('set constraints all immediate; alter table game_saves drop constraint '+table+'; '+damage)
        assert.equal(await one('select _save_valid(g) from game_saves g'),false)
        const failed=await request('update_play_state',{},{success:false})
        assert.deepEqual([failed.error_code,failed.state_changes.save_recovery],['SAVE_FAILED','reload_required'])
        const restored=await request('load_game',{mode:'resume',execution_id:randomUUID()},{load:true})
        assert.equal(restored.result.save_recovered,true)
        assert.deepEqual(await balance(),before)
    }
    check('EX37','음수 골드·에테르 CHECK 거절 후 제약을 임시 해제해 손상 주입, 재조회·백업 복구 후 유효',
        await one('select _save_valid(g) from game_saves g'),true)
    await exec('rollback to corrupt; release corrupt')
    const spend = n=>"select _currency_spend(auth.uid(),'gold',"+n+",'enhancement_cost')"
    const earn = (n,kind='gold')=>"select _currency_earn(auth.uid(),'"+kind+"',"+n+",'great_success_refund')"
    check('EX01','-1 지급',await error(earn(-1)),'INVALID_AMOUNT')
    check('EX11 TC26','-1 차감',await error(spend(-1)),'INVALID_AMOUNT')
    const first = await balance()
    check('EX29 TC54','최초 누적 획득',first.lifetime_stats.gold_earned,1000)
    await one(earn(0))
    check('EX02','0 G 지급 전후 동일',JSON.stringify(await balance())===JSON.stringify(first),true)
    await one(spend(500))
    check('TC55','누적 지출',(await balance()).lifetime_stats.gold_spent,500)
    const sync = "select _handle_load_game(auth.uid(),null,jsonb_build_object('mode','sync','execution_id',gen_random_uuid()))"
    const beforeSync=await balance()
    await one(sync); await one(sync)
    check('TC64','두 번 동기화 후 통계 동일',await balance().then(b=>JSON.stringify(b)===JSON.stringify(beforeSync)),true)
    const init = async (g,e)=>{
        await exec("update game_runs set run_statistics=run_statistics-'is_initial_reward_granted'")
        return one('select _currency_init_run(auth.uid(),$1,$2)',[g,e])
    }
    const bonus=await init(4000,8)
    check('TC03 TC04','도감 보너스 4000·8',[bonus.gold,bonus.ether,bonus.run_stats.sale_ether_earned],[5000,8,0])
    const cap=await init(100000000000,1000)
    check('TC07 TC16','지급 함수 상한 주입',[cap.gold,cap.ether],[99999999999,999])
    const full = await one(earn(30))
    check('EX05 EX10 TC59','상한에서 환급 실수령·누적 변화',[full.actual,(await balance()).run_stats.gold_earned-cap.run_stats.gold_earned],[0,0])
    check('TC34','999에서 추가 지급',(await one(earn(1,'ether'))).actual,0)
    await exec('update game_saves set current_ether=995,current_gold=99999999998')
    const g=await one(earn(10)), e=await one(earn(10,'ether'))
    assert.deepEqual([g.current,g.overflow,e.current,e.overflow],[99999999999,9,999,6])
    unknown('EX03 TC17','상한 99,999,999,999 G, 9 소실 확인. 화면 안내 미확인')
    unknown('EX04 TC33','995+10 → 999, 6 소실 확인. 화면 안내 미확인')
    check('EX32 TC58','실수령 에테르·통계 증가',[e.actual,(await balance()).run_stats.ether_earned-cap.run_stats.ether_earned],[4,4])
    await init(0,0)
    await prep(0,0,[],[],0,9)
    check('EX12 TC21','부족 거절·잔액',[await one("select pg_temp.err(auth.uid(),false)"),(await balance()).gold],['INSUFFICIENT_GOLD',9])
    await prep(0,0,[],[],0,10)
    await go('failure')
    check('EX14 TC20 TC24','잔액·통계',[(await balance()).gold,(await balance()).run_stats.gold_spent],[0,10])
    await prep(0,0,['R08'],[],0,0)
    await go('great_success',2)
    check('EX15 TC22 TC57','무료 후 잔액·누적 소비',[(await balance()).gold,(await balance()).run_stats.gold_spent],[0,10])
    await prep(50)
    await go('destroy')
    check('TC25','+50 파괴 비용',1000000-(await balance()).gold,1174)
    await exec("update balance_rules set rule_data=jsonb_set(rule_data,'{cost}','1000') where content_id='enhance_costs' and rule_level=0")
    await prep(0)
    const prior = (await balance()).run_stats
    await go('great_success',2)
    const after = (await balance()).run_stats
    check('EX31 TC12 TC56','소비·획득 증분',[after.gold_spent-prior.gold_spent,after.gold_earned-prior.gold_earned],[1000,300])
    await prep(10,10)
    const free=(await sell()).result
    check('EX07 TC11','무상 판매',[free.total_gold,free.total_ether],[0,0])
    const prices=[]
    for(const [id,lv,ether] of [['EX08 TC28',14,0],['TC29',15,1],['TC30',20,2],['TC31',50,8],['TC32',99,17]]) {
        await prep(lv)
        const prev=await balance()
        const sale=(await sell()).result
        check(id,'+'+lv+' 에테르',sale.total_ether,ether)
        assert.equal((await balance()).gold-prev.gold,sale.sold[0].gold)
        prices.push(sale.total_gold)
    }
    await prep(15)
    const old = (await balance()).ether
    const auto=(await sell('auto')).result
    check('EX17 TC08 TC09','수동과 자동 동일 골드·갱신·에테르 증분',[auto.total_gold===prices[1],auto.is_shop_refreshed,(await balance()).ether-old],[true,true,1])
    for(let i=0;i<2;i++) {await prep(14+i); await exec('select _storage_store_active(auth.uid(),'+i+')')}
    const batch=(await sell('bulk',(await save()).inventory_state.map(x=>x.instance_id))).result
    check('TC10','두 개별 판매 합과 차이',batch.total_gold-prices[0]-prices[1],0)
    await prep(15,0,['R03'])
    const boosted=(await sell()).result
    check('TC14 TC35','R03 골드 반올림·에테르',[boosted.total_gold,boosted.total_ether],[Math.round(prices[1]*1.25),1])
    await fixed('_sell_prices(jsonb,jsonb,numeric)',"current_setting('test.draw')::numeric")
    const extra=[]
    for(const d of [0.1999,0.2]) {
        await exec("select set_config('test.draw','"+d+"',true)")
        await prep(15,0,['R09'])
        extra.push((await sell()).result.total_gold)
    }
    check('TC15','R09 0.1999·0.2',extra,[Math.round(prices[1]*1.5),prices[1]])
    await prep(0)
    await exec("update game_saves set current_ether=0,shop_state=shop_state||'{\"free_refresh_remaining\":0}'")
    const state=await save()
    const slot=state.shop_state.products.find(p=>!p.is_purchased)
    const payload={slot_index:slot.slot_index,relic_id:slot.relic_id,shop_version:state.shop_state.shop_version}
    for(const type of ['purchase_relic','refresh_shop']) {
        const err=await error("select _handle_"+type+"(auth.uid(),run_id,'"+JSON.stringify(payload)+"') from game_saves")
        assert.equal(err,'INSUFFICIENT_ETHER')
    }
    check('EX13 TC40','구매·갱신 거절 후 잔액',(await balance()).ether,0)
    await exec('update game_saves set current_ether=50')
    const req=await one('select gen_random_uuid()')
    const buy=()=>one("select purchase_relic($1,$2,(auth.jwt()->>'session_id')::uuid,$3,$4)",[req,state.run_id,state.save_version,payload])
    const receipt=await buy()
    assert(receipt.success,receipt.error_code)
    assert.deepEqual(await buy(),receipt)
    check('EX19','동일 요청 재전송 후 구매 수',(await save()).shop_state.purchase_count,1)
    await prep(15)
    const s=await save()
    const saleId=await one('select gen_random_uuid()')
    const sale=()=>one("select sell_equipment($1,$2,(auth.jwt()->>'session_id')::uuid,$3,$4)",[saleId,s.run_id,s.save_version,{equipment_id:s.equipment_state.instance_id}])
    const a=await sale()
    assert(a.success,a.error_code)
    assert.deepEqual(await sale(),a)
    check('EX06 TC18','중복 판매 후 에테르 증분',(await balance()).ether-s.current_ether,1)
    await prep(0,0,[],[],0,0)
    await exec('update game_saves set current_ether=0')
    const lifetime=(await balance()).lifetime_stats
    const finish = "select _flow_after_request('refresh_shop',auth.uid(),'{}','{\"result\":{},\"state_changes\":{}}')"
    assert.equal((await one(finish)).result.run_result.status,'game_over')
    const result = sync.replace("'sync'","'check'")
    assert.deepEqual(await one(result),await one(result))
    await one("select _handle_start_game(auth.uid(),null,jsonb_build_object('execution_id',gen_random_uuid()))")
    const fresh=await balance()
    check('EX33 EX34 EX35 EX39 TC06 TC60 TC61','게임 오버·반복 조회·재시작 후 회차 소비·누적 소비 증분·지급 일치',
        [fresh.run_stats.gold_spent,fresh.lifetime_stats.gold_spent-lifetime.gold_spent,
        fresh.lifetime_stats.gold_earned-lifetime.gold_earned===fresh.gold,fresh.gold>=1000],[0,0,true,true])
}
