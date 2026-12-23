module.exports = async ctx => {
    const {exec,one,verify,ref,unknown,check,assert}=ctx
    await verify('storage','STORAGE_OK')
    await verify('enhance','ENHANCE_OK')
    await verify('game-flow/verify-recovery','RECOVERY_OK')
    const storage=(ids,marker,actual)=>ref(ids,'storage',marker,actual)
    const enhance=(ids,marker,actual,change)=>ref(ids,'enhance',marker,actual,change)
    storage('TC01','BAD_ELIGIBILITY','지급 단계 +0·+10에서 NOT_STORABLE')
    storage('TC03 TC04','STORE %','+99가 4번 슬롯으로 이동, 새 활성 UUID 지급')
    storage('TC06','FULL','5칸 채운 뒤 빈칸 없음, 점유 슬롯 덮어쓰기 거절')
    storage('TC09','SWAP99','보관 시 B04·B07 해제 2건, 다시 꺼내도 버프 없음')
    enhance('TC10','\'STORE\'','목표 +15 도달 시 +15 보관과 신규 +0 지급')
    enhance('EX05 TC13','AUTO_SELL','만석에서 판매 수익과 신규 활성 장비 확인')
    enhance('EX06 EX07 TC14 TC15',"'PAUSE'",'+97에서 대성공 +5가 +99로 제한되고 자동 처리 대신 입력 정지')
    enhance('EX10 TC16',"'CLEAR'",'최종 성공 시 +100 클리어, 자동 처리 없음','일반 강화는 최대 +99, 최종 성공만 클리어')
    enhance('TC17','NO_AUTO','목표 +60에서 +61로 진행 시 자동 처리 없음')
    storage('TC18 TC22 TC24 TC26','SWAP99','+99와 +15 UUID 교환, R19 사용 이력 보존 및 콤보 0')
    ref('EX22 TC59','game-flow/verify-recovery','SWAP_FINAL','보관 +99 교체로 회생 가능, 게임 오버 보류')

    unknown('EX01 EX02','지급 단계 이하 서버 거절 확인, 안내 표시 미확인')
    unknown('EX04','FULL과 OVERWRITE에서 만석·덮어쓰기 거절 확인, 선택 화면 미확인')
    unknown('EX08 TC33','고단계 판매 확인 팝업과 +99 특별 경고 확인 필요')
    unknown('EX11 EX12','BAD_FROM에서 잘못된 슬롯 거절, 화면 복귀 미확인')
    unknown('EX13 EX14 EX15 EX16 EX17 TC20 TC21 TC37','Unity 입력 잠금·확인창·취소 확인 필요')
    unknown('EX19','TARGET_CHANGED에서 대상 불일치 거절과 저장 보존 확인, UI 갱신 미확인')
    unknown('EX21 TC55','이어하기 응답은 대조했으나 실제 연출 중 강제 종료 미확인')
    unknown('TC30 TC31','전체 선택 버튼과 빈칸 제외 화면 확인 필요')
    unknown('TC38 TC39 TC40 TC42 TC43 TC44','Unity 드래그와 취소·입력 확인 필요')
    unknown('TC41','move_storage_slot의 교환·재전송과 새 실행 2회 복원 확인, 실제 드래그 미확인')
    unknown('TC45 TC46 TC47 TC48 TC49 TC50 TC51 TC52','Unity 연출 시간과 입력·음향 확인 필요')

    const {save,prep,go,target,error}=await require('./play.cjs')(ctx)
    const {request,resume,restart}=require('./request.cjs')(ctx)
    const active=async()=> (await save()).equipment_state.instance_id
    const inventory=()=>one('select _equipment_snapshot(auth.uid())')
    const store=async (slot,extra={})=>request('store_equipment',
        {equipment_id:await active(),slot_index:slot,...extra},{replay:true})
    const swap=(slot,id,success=true)=>request('swap_equipment',
        {equipment_id:id,slot_index:slot},{replay:success,success})
    const batch=(ids,success=true)=>request('sell_equipment_batch',{equipment_ids:ids},{replay:success,success})
    const arrange=async (level,slot)=>{
        await prep(level)
        const id=await active()
        await store(slot)
        return id
    }

    await prep(9,10)
    const dropped=await save()
    assert.equal(dropped.equipment_state.highest_level,10)
    assert(dropped.highest_level>=10)
    check('TC02','지급 +10에서 +9로 하락',await error('select _storage_store_active(auth.uid(),0)'),'NOT_STORABLE')
    const first=await arrange(12,3)
    const refused=[]
    for(const lv of [10,9]){
        await prep(lv,10)
        const before=await inventory()
        const response=await swap(3,first,false)
        assert.deepEqual(await inventory(),before)
        refused.push(response.error_code)
    }
    check('TC19','지급 +10과 하락 +9 교체 거절·위치 보존',refused,['INVALID_EQUIPMENT','INVALID_EQUIPMENT'])
    await prep(12)
    const before=await inventory()
    const invalid=await request('store_equipment',{equipment_id:await active(),slot_index:5},{success:false})
    const empty=await swap(2,first,false)
    assert.deepEqual(await inventory(),before)
    check('EX03','빈 2번 교체 거절·위치 불변',empty.error_code,'INVALID_EQUIPMENT')
    check('EX18','범위 밖 5번 거절·위치 불변',invalid.error_code,'INVALID_REQUEST')
    const funds=async()=>one('select jsonb_build_array(current_gold,current_ether) from game_saves')
    const money=await funds()
    await store(0)
    check('TC05','보관 전후 골드·에테르 일치',await funds(),money)
    check('TC08','보관 전 콤보 4, 보관 후',(await save()).current_combo,0)
    const copies=(await save()).inventory_state
    check('TC07','같은 +12 장비 수·고유 UUID 수',
        [copies.filter(x=>x.current_level===12 && x.equipment_id===copies[0].equipment_id).length,
            new Set(copies.map(x=>x.instance_id)).size],[2,2])

    await target(15)
    await prep(14)
    const passed=await go('great_success',3)
    check('TC11 TC12','0·3 점유, 목표 +15를 넘은 +14→+17 자동 처리',
        [passed.result.level_after,passed.result.auto_action.type,passed.result.auto_action.slot_index],[17,'stored',1])
    await prep(17,0,['R02','R15'])
    await exec(`update game_saves set equipment_state=equipment_state||'{"highest_level":22,"used_effects":["R19"]}',highest_level=22`)
    const prev=await save()
    const outgoing=await active()
    const swapped=await swap(3,first)
    const after=await save()
    check('TC25','교체 재전송 후 신규 지급 ID·활성 ID 일치·보관 수',
        [swapped.result.new_equipment_id,await active()===first,after.inventory_state.length],[null,true,3])
    check('TC27','교체 전후 장착 2종의 UUID·충전·슬롯 포함 전체 일치',
        [prev.relic_state.length,JSON.stringify(prev.relic_state)===JSON.stringify(after.relic_state)],[2,true])
    const restored=await resume()
    check('TC23','교체 뒤 새 실행의 보관 장비 현재·최고 단계와 이력',
        [restored.storage[3].current_level,restored.storage[3].highest_level,restored.storage[3].used_effects],[17,22,['R19']])
    check('TC53 TC54','이어하기의 5칸 단계와 빈칸',restored.storage.map(x=>x?.current_level??null),[12,17,null,17,null])
    const ids=x=>[x.active_equipment,...x.storage.filter(Boolean)].map(e=>e.instance_id).sort()
    const expected=[outgoing,...prev.inventory_state.map(e=>e.instance_id)].sort()
    assert.equal(new Set(expected).size,4)
    check('TC56 TC57','교체 재전송과 이어하기 후 전체 UUID 집합 동일·중복 없음',
        [JSON.stringify(ids(restored))===JSON.stringify(expected),new Set(ids(restored)).size],[true,4])

    await exec('update game_saves set current_gold=0,current_ether=0,current_combo=4')
    const sold=await request('sell_equipment',{equipment_id:restored.storage[1].instance_id},{replay:true})
    const left=await inventory()
    check('TC28 TC58','골드·에테르 0에서 보관품 개별 판매, 양수 수익·빈칸',
        [sold.result.sale_type,sold.result.total_gold>0,left.storage[1]],['stored',true,null])
    check('TC34 TC35','보관품 판매 후 활성 UUID 동일·콤보·뒤 슬롯 유지',
        [await active()===first,(await save()).current_combo,left.storage[3].instance_id===outgoing],[true,4,true])
    const selected=[left.storage[0].instance_id,outgoing]
    const bulk=await batch(selected)
    check('TC29 EX20','선택 판매 재전송 후 판매 수와 빈 슬롯 수',
        [bulk.result.sold.length,(await inventory()).storage.filter(x=>x===null).length],[2,5])

    const full=[]
    for(const i of [0,1,2,3,4]) full.push(await arrange(i===4?99:15,i))
    await prep(12)
    const prior=await inventory()
    const rejected=await batch([full[0],full[4]],false)
    assert.equal(rejected.error_code,'INVALID_EQUIPMENT')
    assert.deepEqual(await inventory(),prior)
    unknown('EX09 TC32','+99 포함 일괄 판매 RPC 전체 거절과 장비 보존 확인, 선택 제외 UI 미확인')
    const stored=await active()
    const version=(await save()).save_version
    const result=await store(1,{sell_equipment_id:full[1]})
    const final=await inventory()
    const issued=result.result.new_equipment_id
    const replaced=[issued,stored,full[0],...full.slice(2)].sort()
    assert.deepEqual(ids(final),replaced)
    assert.equal(new Set(replaced).size,6)
    check('TC36','만석 판매 후 보관 재전송, 새 UUID·보관 위치·활성 ID 일치·총 버전 증가',
        [!ids(prior).includes(issued),final.storage[1].instance_id===stored,
            final.active_equipment.instance_id===issued,(await save()).save_version-version],[true,true,true,1])
    const move={from_slot:0,to_slot:1,source_equipment_id:full[0],target_equipment_id:stored}
    const moved=await request('move_storage_slot',move,{replay:true})
    const positions=[stored,full[0],...full.slice(2)]
    assert.deepEqual(moved.state_changes.storage.map(x=>x.instance_id),positions)
    for(let i=0;i<2;i++){
        const again=await resume()
        assert.deepEqual(again.storage.map(x=>x.instance_id),positions)
        assert.equal(again.active_equipment.instance_id,issued)
    }
    assert.deepEqual((await restart()).storage,[null,null,null,null,null])
    await exec('rollback')
}
