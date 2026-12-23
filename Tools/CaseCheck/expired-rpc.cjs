// API-01 원본 19개 중 initialize_player만 요청 ID 하나를 받는다.
const assert=require('node:assert/strict')
const {randomUUID:id}=require('node:crypto')

module.exports=async({one,run_id,save_version,session})=>{
    const common=['start_game','load_game','enhance_equipment','enhance_final','sell_equipment',
        'sell_equipment_batch','store_equipment','swap_equipment','purchase_relic','move_relic',
        'refresh_shop','toggle_shop_lock','update_target_level','check_recovery','finish_run',
        'update_play_state','submit_events','reset_game_data']
    const extra=['move_storage_slot','update_ending_phase','update_analytics_participation']
    function rejected(name,request,response){
        assert.equal(typeof response.message,'string',name)
        assert.deepEqual(response,{success:false,request_id:request,save_version:null,result:null,
            state_changes:{},error_code:'AUTH_REQUIRED',message:response.message},name)
    }
    const init=id()
    rejected('initialize_player',init,await one('select public.initialize_player(p_request_id=>$1)',[init]))
    for(const name of [...common,...extra]){
        const request=id()
        const response=await one(`select public.${name}(p_request_id=>$1,p_run_id=>$2,
            p_session_id=>$3,p_expected_version=>$4,p_payload=>$5)`,[request,run_id,session,save_version,{}])
        rejected(name,request,response)
    }
    console.log('EXPIRED_RPC_OK',1+common.length,'+',extra.length)
}
