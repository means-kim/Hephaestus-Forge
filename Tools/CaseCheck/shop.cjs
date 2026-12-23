module.exports = async ctx => {
    const {exec,one,verify,ref,unknown,check,assert}=ctx
    const recovery='game-flow/verify-recovery'
    await verify('shop','SHOP_OK')
    await verify(recovery,'RECOVERY_OK')
    const shop=(ids,marker,result,change)=>ref(ids,'shop',marker,result,change)
    shop('TC01 TC02','INITIAL','초기 3칸, 일반 포함, 버전 1')
    shop('TC03','AUTO','첫 판매 에테르 조건에서 일반 포함','판매 에테르 첫 실수령 때 보장')
    shop('EX05 TC05 TC19','OWNED','보유 5종 제외, 구매 완료 슬롯 갱신')
    shop('TC07','LEVEL %','최고 +0~99 전 단계의 6구간 가중치 일치')
    shop('EX06 TC09','REDISTRIBUTION','희귀만 남은 후보에서 희귀 선택')
    shop('EX08 TC20','AUTO','자동 갱신 후 1번 잠금 상품 그대로 유지')
    shop('EX20 TC30','SHORT_POOL_CHANGED','후보 부족 거절 후 재화와 저장 전체 동일')
    shop('TC23 TC27','PAID','잠금 유지, 무료 소진 후 10→9, 누적 지출 1')
    shop('EX03 TC33','CANNOT_LOCK_PURCHASED','구매한 상품 잠금 거절')
    shop('TC34 TC38 TC39','NORMAL','가격 0 요청에도 1 차감, 0번 장착과 잠금 해제')
    shop('EX02 TC43','ALREADY_PURCHASED','동일 상품 재구매 거절')
    shop('EX14 TC44 TC50','REPLACE %','반환 4, 가격 1, 잔액 999, 초과 3, S01 활성')
    shop('TC51','PENDING_LOST','해제 목록 [S01], 미사용 SB01 유지')
    ref('EX24 TC54',recovery,'BUY_R08','구매 후 강화 가능, 게임 오버 보류')
    ref('TC55',recovery,'MOVED','7G에서 R02·R15 인접 후 강화 가능')
    ref('TC56',recovery,'REPLACE_THEN_REFRESH','반환 차액으로 갱신 가능, 단독 환급 제외')
    ref('TC57',recovery,'REPLACE_R19','비용 증가 R19 교체 후 강화 가능')
    ref('TC58',recovery,'PAID_REFRESH','유료 2개와 무료 잔여·1개 허용, 무료·0개·교체 불가 제외','갱신 뒤 구매 여력 기준')
    ref('TC59',recovery,'FAIL GAME_OVER','갱신 뒤 회생 불가 시 종료, 중복 종료 없음')
    ref('TC60',recovery,'USELESS_SHOP','진행 불가 상품만 남으면 종료')
    unknown('EX10 EX21 EX22 EX23 TC26 TC29 TC40 TC41 TC47 TC48 TC52 TC53','Unity 버튼·입력·팝업·효과 비교와 연출 확인 필요')
    unknown('TC21','AUTO에서 has_new=true 확인, 배지 미확인')
    unknown('TC22','SEEN에서 최신 버전의 해제 확인, 실제 진입 요청 연결 미확인')
    unknown('EX25 TC61','회생 안내와 포기 확인 화면 미확인','상점 닫기는 회생 안내로 복귀, 포기 때 별도 확인')
    unknown('EX26 TC62','LAST_CHANCE 판정 확인, 경고 표시 미확인')
    unknown('TC63 TC64 TC65 TC66 TC67 TC68 TC69 TC70 TC71 TC72 TC73 TC74 TC75','Unity 화면·입력·음향 확인 필요')

    const {save,prep,sell}=await require('./play.cjs')(ctx)
    const {request,resume,restart}=require('./request.cjs')(ctx)
    const snapshot=()=>one('select _shop_snapshot(auth.uid())')
    const products=async()=> (await snapshot()).slots
    const version=async()=> (await snapshot()).shop_version
    const ids=slots=>slots.map(s=>s.relic_id)
    const item=async index=>({shop_version:await version(),slot_index:index,relic_id:(await products())[index].relic_id})
    const lock=async i=>request('toggle_shop_lock',await item(i),{replay:true})
    const buy=async i=>request('purchase_relic',await item(i),{replay:true})
    const refresh=async(success=true)=>request('refresh_shop',{shop_version:await version()},{success,replay:success})
    const ether=async()=> (await save()).current_ether
    const setOffers=async tags=>one(`select _shop_store(auth.uid(),shop_state||jsonb_build_object('products',$1::jsonb)) from game_saves`,
        [JSON.stringify(tags.map((relic_id,slot_index)=>({slot_index,relic_id,is_purchased:false,is_locked:false})))])
    const isolate=async test=>{
        await exec('savepoint sample')
        await test()
        await exec('rollback to sample; release sample')
    }

    // 메모리 DB에서 등급 난수와 정렬 시드를 고정하고 추첨 후보와 가중치를 기록한다.
    await isolate(async()=>{
        await prep(99)
        await prep(14)
        const weights=await one("select _shop_weights(_shop_rules(auth.uid(),'shop_probability_table'),0,0)")
        check('TC08','최고 +99 유지, 현재 +14의 일반·희귀·전설',[weights.common,weights.rare,weights.legendary],[30,40,30])
        const draw=await one("select pg_get_functiondef('_shop_draw(jsonb,jsonb)'::regprocedure)")
        assert(draw.includes('roll double precision := random()'))
        await exec(`create temporary table draws(pool jsonb,weights jsonb);
            create function pg_temp.roll(pool jsonb,weights jsonb) returns double precision language plpgsql as $$
            begin
                insert into pg_temp.draws values(pool,weights);
                perform setseed(0.31);
                return current_setting('test.roll')::double precision;
            end $$;
            set local test.roll='0.4';`)
        await exec(draw.replace('roll double precision := random()','roll double precision := pg_temp.roll(p_pool,p_weights)'))
        const generate=type=>one('select _shop_generate(auth.uid(),$1,false)',[type])
        await setOffers(['R01','R02','R03'])
        const legendary=await generate('manual')
        check('TC10','최고 +99, 등급 난수 0.4',[legendary.new_legendary_count,legendary.is_triple_legendary],[3,true])
        await exec("set local test.roll='0.1'")
        await generate('auto')
        check('TC28','수동·자동 각 3회에 전달된 가중치와 기준 일치',
            await one("select count(*) from draws where weights = '{\"common\":30,\"rare\":40,\"legendary\":30}'"),6)
        await exec("select _relic_equip(auth.uid(),'R01',0,1); select _relic_equip(auth.uid(),'R08',1,1); truncate draws")
        await generate('manual')
        const candidates=()=>one(`select count(*) from jsonb_array_elements((select pool from draws limit 1)) x
            where x->>'relic_id' in ('R01','R08')`)
        const held=await candidates()
        await exec("select _relic_remove(auth.uid(),0,'replace'); select _relic_remove(auth.uid(),1,'consumed'); truncate draws")
        await generate('manual')
        check('TC06','R01 교체·R08 소모 처리 전후 첫 추첨 후보에 포함된 두 유물 수',[held,await candidates()],[0,2])
        const common=ids(await products())
        await setOffers(common.slice().reverse())
        await exec('truncate draws')
        await generate('manual')
        check('TC12','매번 같은 세 상품, 21개 목록의 추첨 호출 수',await one('select count(*) from draws'),63,'최초 1회와 재추첨 최대 20회')
        await exec(`truncate draws; select setseed(0.31)`)
        await exec(draw)
        const seeded=await generate('manual')
        await setOffers(ids(seeded.slots).reverse())
        await exec('select setseed(0.31)')
        const next=await generate('manual')
        check('EX07 TC11','같은 시드로 직전 목록의 역순을 뽑은 뒤 조합 변경',
            ids(seeded.slots).sort().join()!==ids(next.slots).sort().join(),true)
    })

    await isolate(async()=>{
        const sale=async(level,initial=0,type='active')=>{
            await prep(level,initial)
            const a=(await save()).equipment_state.instance_id
            if(type==='stored') await exec('select _storage_store_active(auth.uid(),0)')
            const v=await version()
            await sell(type,[a])
            return await version()-v
        }
        check('TC14','활성 +14 판매 버전 증가',await sale(14),0)
        check('EX17 TC15','지급 +15 그대로 판매 버전 증가',await sale(15,15),0)
        check('TC13','활성 +15 판매 버전 증가',await sale(15),1)
        check('TC16','보관 +14·+15 각각 버전 증가',[await sale(14,0,'stored'),await sale(15,0,'stored')],[0,1])
        for(const i of [0,1]){
            await prep(15+i)
            await exec('select _storage_store_active(auth.uid(),'+i+')')
        }
        await exec('update game_saves set current_ether=999')
        const v=await version()
        const batch=await sell('bulk',(await save()).inventory_state.map(x=>x.instance_id))
        check('EX15 EX16 TC17 TC18','999에서 +15·16 일괄 판매 건수·잔액·버전 증가',
            [batch.result.sold.length,await ether(),await version()-v],[2,999,1])
    })

    await isolate(async()=>{
        await exec('update game_saves set current_ether=0')
        const fail=await refresh(false)
        await exec(`update game_saves set shop_state=shop_state||'{"free_refresh_remaining":1,"free_refresh_granted_max":1}'`)
        await refresh()
        check('EX19 TC25','잔액 0, 무료 없음·1회 보유 시 결과와 남은 횟수',
            [fail.error_code,await ether(),(await snapshot()).free_refresh_remaining],['INSUFFICIENT_ETHER',0,0],
            '무료 횟수도 없을 때만 잔액 부족으로 거절')
        await setOffers(['R01','R02','R03'])
        await exec("select _relic_equip(auth.uid(),'R17',0,8)")
        const result=await request('purchase_relic',{...await item(0),replace_relic_slot:0},{replay:true})
        check('EX11 EX12 EX13 TC45 TC46','빈칸 4개와 잔액 0에서 R17 교체, 반환·가격·잔액',
            [result.result.refund,result.result.price,await ether()],[4,1,3])
    })
    const active=[]
    for(const slot of [0,2]) await isolate(async()=>{
        await setOffers(['R07','R02','R03'])
        await prep(10,0,['R01','R06','R17','R04','R05'])
        await exec('update game_saves set current_ether=10')
        const v=await request('purchase_relic',{...await item(0),replace_relic_slot:slot})
        active.push(v.state_changes.synergy.active_ids.includes('S01'))
    })
    check('TC49','R07 구매로 R01 또는 R17 교체 후 S01 활성',active,[false,true])

    await exec('update game_saves set current_ether=30')
    await lock(0)
    check('TC31','잠금 재전송 후 잔액·잠금',[await ether(),(await products())[0].is_locked],[30,true])
    await lock(1)
    check('EX09 TC32','0번에서 1번으로 변경',(await products()).map(x=>x.is_locked),[false,true,false])
    const locked=(await products())[1].relic_id
    const paid=[],unique=[]
    for(let i=0;i<3;i++){
        await refresh()
        paid.push(await ether())
        assert.equal((await products())[1].relic_id,locked)
        unique.push(new Set(ids(await products())).size)
    }
    check('TC24','유료 갱신 3회 후 잔액, 각 요청 재전송',paid,[29,28,27])
    check('EX04 TC04 TC36','잠금 유지, 3회 각각의 고유 상품 수',unique,[3,3,3])
    await buy(0)
    const before=await snapshot()
    const restored=await resume()
    check('EX18 TC35 TC76 TC77 TC78 TC82','새 실행에서 상품 전체 동일·구매·잠금·버전',
        [JSON.stringify(before)===JSON.stringify(restored.shop),restored.shop.slots[0].is_purchased,
            restored.shop.slots[1].is_locked,restored.shop.shop_version],[true,true,true,4])
    assert.equal((await save()).relic_state.length,1)
    assert.equal(await ether(),27-(await one("select (r->>'price')::int from _relic_rules(auth.uid(),'relics') r where r->>'relic_id'=$1",[before.slots[0].relic_id])))
    unknown('EX27 TC79','구매 재전송과 새 실행에서 지급 1건 확인, 연출 중 강제 종료 미확인')
    unknown('TC80','갱신 재전송 후 새 실행에서 3회분과 구매액 차감 유지, 실제 강제 종료 미확인')
    await buy(1)
    await buy(2)
    const sold=await snapshot()
    check('EX01 TC42','한 목록 구매 완료 수·장착 수',[sold.slots.filter(x=>x.is_purchased).length,(await save()).relic_state.length],[3,3])
    check('TC81','각 거래 재전송 후 회차 구매·수동 갱신 횟수',[sold.purchase_count,sold.refresh_count],[3,3])
    await refresh()
    await lock(2)
    const reset=(await restart()).shop
    check('TC37 TC83','새 회차 버전·구매·갱신·지출·잠금 또는 구매된 칸',
        [reset.shop_version,reset.purchase_count,reset.refresh_count,reset.spent_ether,
            reset.slots.filter(x=>x.is_locked || x.is_purchased).length],[1,0,0,0,0])
    await exec('rollback')
}
