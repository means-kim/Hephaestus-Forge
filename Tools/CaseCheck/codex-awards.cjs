const assert=require('node:assert/strict')
const {randomUUID:id}=require('node:crypto')

module.exports=({exec,one,save,level,shop,purchase,request,reconnect,registerExcept})=>{
    // CDX-06·SHP-12. 영구 등록된 두 유물은 다음 회차의 장착으로 세지 않는다.
    async function crossRunSynergy(){
        const lineup=['R01','R06','R07']
        async function begin(){
            await level(0,1000,20)
            await shop(lineup)
        }
        async function buy(slot_index,expected,active,discovered=[]){
            const before=await save()
            const {result,state_changes:s}=await purchase({slot_index,relic_id:lineup[slot_index]})
            assert.deepEqual(result.codex_events.flatMap(e=>e.registered_ids).sort(),expected)
            assert.deepEqual(s.synergy.active_ids,active?['S01']:[])
            assert.deepEqual(result.synergy.discovered.slice().sort(),discovered)
            assert(s.enhance.preview && s.buffs)
            const after=await save()
            assert.equal(after.shop_state.purchase_count,before.shop_state.purchase_count+1)
            assert.equal(after.shop_state.spent_ether,before.shop_state.spent_ether+result.price)
            assert.equal(after.current_ether,before.current_ether-result.price)
            assert(after.shop_state.products[slot_index].is_purchased)
        }
        await begin()
        await buy(0,['R01'],false,['S01','S06'])
        await buy(1,['R06'],false,['S03'])
        await request('start_game',{execution_id:id()})
        await begin()
        await buy(2,['R07'],false,['S04'])
        await buy(0,[],false)
        await buy(1,['S01'],true)
        const growth=()=>one('select _codex_growth(auth.uid())')
        const complete=await growth()
        await request('start_game',{execution_id:id()})
        await begin()
        for(const slot of [0,1,2]) await buy(slot,[],slot===2)
        assert.deepEqual(await growth(),complete)
    }

    // CDX-11. 보상 직후 잘못된 상점 버전으로 갱신해도 무료분을 잃지 않는다.
    async function freeRefreshRetry(){
        await registerExcept('','')
        const before=await save()
        assert.equal(before.shop_state.free_refresh_remaining,2)
        const shop_version=before.shop_state.shop_version
        const denied=await request('refresh_shop',{shop_version:shop_version+1},{success:false})
        assert.equal(denied.error_code,'SHOP_CHANGED')
        assert.deepEqual(await save(),before)
        await request('refresh_shop',{shop_version},{replay:true})
        await reconnect()
        const restored=await save()
        assert.equal(restored.shop_state.free_refresh_remaining,1)
        assert.equal(restored.current_ether,before.current_ether)
        await request('start_game',{execution_id:id()})
        assert.equal((await save()).shop_state.free_refresh_remaining,2)
    }

    // CDX-12. 4종을 한 번에 등록해 8종이 되는 추첨을 찾는다. 각 후보는 되돌린다.
    async function buffCompletion(){
        const prior=['B01','B03','B06','B08'].map(buff_id=>({buff_id}))
        await one('select _codex_finalize(auth.uid(),_codex_register_buffs(auth.uid(),$1,1))',[JSON.stringify(prior)])
        const growth=()=>one("select _codex_growth(auth.uid())->'buff_bonus'")
        assert.equal(await growth(),.1)
        for(let i=1;i<=500;i++){
            await exec('savepoint candidate')
            await one('select setseed($1)',[i/500])
            await one('select _buff_generate(auth.uid(),99,0,false)')
            const g=await save()
            const b=Object.fromEntries(g.destruction_buffs.map(x=>[x.buff_id,x]))
            if(b.B02 && b.B04 && b.B05 && b.B07){
                await exec('release candidate')
                assert.equal(await growth(),.25)
                assert.equal(b.B02.duration_ms,18750)
                assert.deepEqual([b.B05.granted_uses,b.B05.remaining_uses],[9,9])
                for(const bound of [b.B04,b.B07]){
                    assert.equal(bound.equipment_instance_id,g.equipment_state.instance_id)
                    assert.equal(bound.granted_uses,undefined)
                    assert.equal(bound.duration_ms,undefined)
                }
                assert.equal(b.B07.target_level,79)
                await reconnect()
                assert.equal(await growth(),.25)
                assert.equal(await one(`select count(*) from codex_entries where category='buff'
                    and highest_level=5 and acquired_levels='[5]'`),4)
                return
            }
            await exec('rollback to candidate; release candidate')
        }
        assert.fail('B02·B04·B05·B07 추첨 시드 없음')
    }

    // CDX-19. 완성 후 각 레벨의 실제 지급값으로 반올림과 귀속 예외를 대조한다.
    async function buffGrowthLevels(){
        const uses={B01:[6,10,13,19,25],B03:[6,10,13,19,25],B05:[1,3,4,6,9],
            B06:[1,3,4,5,6],B08:[1,3,4,6,10]}
        const ids=Object.keys(uses).concat(['B02','B04','B07'])
        await one('select _buff_generate(auth.uid(),1,0,false)')
        const original=(await save()).destruction_buffs
        await one('select _codex_finalize(auth.uid(),_codex_register_buffs(auth.uid(),$1,1))',
            [JSON.stringify(ids.map(buff_id=>({buff_id})))])
        assert.deepEqual((await save()).destruction_buffs,original)
        await one('select setseed(0.125)')
        for(const [i,level] of [14,29,49,74,98].entries()){
            const unseen=new Set(ids)
            for(let draw=0;unseen.size && draw<256;draw++){
                await exec("update game_saves set destruction_buffs='[]'")
                await one('select _buff_generate(auth.uid(),$1,0,false)',[level])
                for(const b of (await save()).destruction_buffs){
                    assert.equal(b.level,i+1)
                    assert.equal(b.granted_uses,uses[b.buff_id]?.[i])
                    assert.equal(b.remaining_uses,b.granted_uses)
                    assert.equal(b.duration_ms,b.buff_id==='B02'?[6250,8750,12500,15000,18750][i]:undefined)
                    unseen.delete(b.buff_id)
                }
            }
            assert.deepEqual([...unseen],[],'Lv.'+(i+1)+' 누락')
        }
    }
    return [crossRunSynergy,freeRefreshRetry,buffCompletion,buffGrowthLevels]
}
