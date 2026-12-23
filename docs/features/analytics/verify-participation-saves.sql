-- ANA-02: 같은 계정이 같은 난수로 같은 행동을 할 때 필수 저장과 응답이 참여 상태와 관계없이 같은지 확인한다.
-- 상태마다 하위 거래에서 실행하고 되돌린 뒤 비교한다. 마지막에도 예외를 던져 전부 롤백한다. 성공하면 PARTICIPATION_SAVES_OK rollback이다.
do $test$
declare
  u uuid:=gen_random_uuid(); s uuid:=gen_random_uuid(); aid uuid; st text; t text; n int; logs int;
  r uuid; ver bigint; eq uuid; shop jsonb; v jsonb; act text; snap jsonb; answers jsonb; base jsonb; done text[];
  -- 회차·장비·요청의 ID, 그것이 섞인 해시와 되돌려도 계속 커지는 번호는 실행할 때마다 다르므로 지우고 비교한다.
  id constant text:='[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}';
begin
  insert into auth.users(id,email) values(u,u::text||'@rollback.invalid');
  insert into auth.sessions(id,user_id,created_at) values(s,u,now());
  perform set_config('request.jwt.claims',jsonb_build_object('sub',u,'session_id',s,'role','authenticated')::text,true);
  insert into public.profiles(player_id,login_id) values(u,'Log'||left(replace(u::text,'-',''),10)) returning analytics_player_id into aid;
  insert into public.active_sessions(player_id,session_id) values(u,s);
  insert into public.player_progress(player_id) values(u);
  insert into public.player_statistics(player_id) values(u);
  insert into public.analytics_preferences(player_id) values(u);
  update public.player_progress set tutorial_state='{"completed":["T01"]}' where player_id=u;

  -- 첫 두 번은 같은 상태다. 여기서 다르면 참여가 아니라 시험의 난수나 시각이 원인이다.
  foreach st in array array['pending','pending','declined','accepted'] loop
    begin
      if st<>'pending' then
        update public.analytics_preferences set participation_status=st,notice_version='2026-12-23',selected_at=now() where player_id=u;
      end if;
      -- 처음과 최종 강화 직전에만 고정한다. 분석이 난수를 쓰면 그 뒤의 판정과 상품이 달라진다.
      perform setseed(0.31);
      answers:='[]'; done:='{}';
      foreach act in array array['start','enhance','enhance','lock','buy','move','refresh','store','enhance','swap','sell_batch',
          'enhance','enhance','enhance','enhance','sell','enhance','save','reject','final','resume','enhance','game_over','start','enhance','finish'] loop
        select run_id,save_version,(equipment_state->>'instance_id')::uuid,shop_state into r,ver,eq,shop from public.game_saves where player_id=u;
        -- 한 거래 안에서는 시각이 멈춰 있어 강화 간격 제한에 걸리므로 앞 요청을 1초 전으로 옮긴다.
        update public.processed_requests set processed_at=now()-interval '1 second' where player_id=u;
        if act='buy' then
          update public.game_saves set current_ether=100 where player_id=u;
        elsif act in ('store','swap','sell') then
          -- 장비 단계만 올려 보관과 판매가 가능한 상태로 맞춘다.
          update public.game_saves set current_gold=100000,current_level=20,highest_level=20,
            equipment_state=equipment_state||'{"current_level":20,"highest_level":20,"equipment_id":"EQ-005"}' where player_id=u;
        elsif act='final' then
          update public.game_saves set current_level=99,highest_level=99,play_state=play_state||jsonb_build_object('paused_equipment_id',eq),
            equipment_state=equipment_state||'{"current_level":99,"highest_level":99,"equipment_id":"EQ-020"}' where player_id=u;
          -- 클리어하면 회차가 끝나므로 파괴가 나오는 난수를 고른다.
          for i in 1..1000 loop
            perform setseed(i/1000.0);
            if random()>.95 then perform setseed(i/1000.0); exit; end if;
          end loop;
        elsif act='game_over' then
          update public.game_saves set current_gold=0,current_ether=0,current_level=0,inventory_state='[]',relic_state='[]',
            equipment_state=equipment_state||'{"current_level":0}' where player_id=u;
        elsif act='finish' then
          -- 재화가 없고 팔 장비만 남은 상태에서만 포기할 수 있다.
          update public.game_saves set current_gold=0,current_ether=0,current_level=10,highest_level=10,
            equipment_state=equipment_state||'{"current_level":10,"highest_level":10,"equipment_id":"EQ-003"}' where player_id=u;
        end if;
        v:=case act
          when 'start' then public.start_game(gen_random_uuid(),null,s,null,jsonb_build_object('execution_id',s))
          when 'enhance' then public.enhance_equipment(gen_random_uuid(),r,s,ver,jsonb_build_object('equipment_id',eq,'buff_timer',null))
          when 'reject' then public.enhance_equipment(gen_random_uuid(),r,s,ver-1,jsonb_build_object('equipment_id',eq,'buff_timer',null))
          when 'final' then public.enhance_final(gen_random_uuid(),r,s,ver,
            jsonb_build_object('equipment_id',eq,'attempt_id',gen_random_uuid(),'buff_timer',null))
          when 'lock' then public.toggle_shop_lock(gen_random_uuid(),r,s,ver,jsonb_build_object('shop_version',shop->'shop_version',
            'slot_index',0,'relic_id',shop#>'{products,0,relic_id}'))
          when 'buy' then public.purchase_relic(gen_random_uuid(),r,s,ver,jsonb_build_object('shop_version',shop->'shop_version',
            'slot_index',0,'relic_id',shop#>'{products,0,relic_id}'))
          when 'move' then public.move_relic(gen_random_uuid(),r,s,ver,'{"from_slot":0,"to_slot":1}')
          when 'refresh' then public.refresh_shop(gen_random_uuid(),r,s,ver,jsonb_build_object('shop_version',shop->'shop_version'))
          when 'store' then public.store_equipment(gen_random_uuid(),r,s,ver,jsonb_build_object('slot_index',0,'equipment_id',eq))
          when 'swap' then public.store_equipment(gen_random_uuid(),r,s,ver,jsonb_build_object('slot_index',1,'equipment_id',eq))
          when 'sell' then public.sell_equipment(gen_random_uuid(),r,s,ver,jsonb_build_object('equipment_id',eq))
          when 'sell_batch' then public.sell_equipment_batch(gen_random_uuid(),r,s,ver,(select jsonb_build_object('equipment_ids',
            jsonb_path_query_array(inventory_state,'$[*].instance_id')) from public.game_saves where player_id=u))
          when 'save' then public.update_play_state(gen_random_uuid(),r,s,null,'{"play_time":{"elapsed_ms":60000,"active_ms":30000}}')
          when 'resume' then public.load_game(gen_random_uuid(),null,s,null,jsonb_build_object('execution_id',gen_random_uuid(),'mode','resume'))
          when 'game_over' then public.load_game(gen_random_uuid(),null,s,null,jsonb_build_object('execution_id',s,'mode','sync'))
          when 'finish' then public.finish_run(gen_random_uuid(),r,s,ver,'{}')
        end;
        -- 버전이 어긋난 요청만 거절된다.
        if (v->>'success'='true') is distinct from (act<>'reject') then raise exception 'FAIL ACTION % % %',st,act,v->>'error_code'; end if;
        answers:=answers||jsonb_build_array(jsonb_build_object(act,v));
      end loop;

      -- 유저별 필수 저장 전체. 참여 설정만 다를 수 있다.
      snap:=jsonb_build_object('answers',answers);
      for t in select c.table_name from information_schema.columns c join information_schema.tables b using(table_schema,table_name)
          where c.table_schema='public' and c.column_name='player_id' and b.table_type='BASE TABLE' and c.table_name<>'analytics_preferences'
          order by 1 loop
        execute format('select jsonb_agg(x order by x) from (select regexp_replace((to_jsonb(a)-array[''confirmed_hash'',''request_fingerprint'',''entry_id''])::text,%L,''ID'',''g'') x from public.%I a where player_id=$1) y',id,t)
          into v using u;
        snap:=snap||jsonb_build_object(t,v);
        if v is not null then done:=done||t; end if;
      end loop;
      snap:=regexp_replace(snap::text,id,'ID','g')::jsonb;
      if not done @> array['game_runs','game_saves','player_progress','player_statistics','processed_requests'] then
        raise exception 'FAIL TABLES %',done;
      end if;

      -- 선택적 기록 7종은 참여했을 때만 남는다.
      logs:=0;
      foreach t in array array['enhancement_logs','sale_logs','currency_logs','destruction_logs','game_events','network_logs','error_logs'] loop
        execute format('select count(*) from public.%I where analytics_player_id=$1',t) into n using aid;
        logs:=logs+n;
      end loop;
      if (logs>0) is distinct from (st='accepted') then raise exception 'FAIL LOGS % %',st,logs; end if;
      raise exception 'UNDO';
    exception when raise_exception then if sqlerrm<>'UNDO' then raise; end if;
    end;

    base:=coalesce(base,snap);
    for t in select key from jsonb_each(base) loop
      if snap->t is distinct from base->t then
        raise exception 'FAIL SAME % %',st,t using detail=right((base->t)::text,900)||E'\n'||right((snap->t)::text,900);
      end if;
    end loop;
  end loop;
  raise exception 'PARTICIPATION_SAVES_OK rollback' using detail=format('tables %s, logs %s',array_to_string(done,','),logs);
end $test$;
