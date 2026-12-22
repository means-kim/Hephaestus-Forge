-- CORE-03: DB-01 §26 순서로 공통 13개와 분석 7개 테이블을 만든다.

-- 1~3. 버전과 기획 데이터
create table public.game_versions (
  version_id text primary key,
  schema_version integer not null check (schema_version > 0),
  description text not null,
  is_active boolean not null default false,
  released_at timestamptz not null default now()
);

create table public.balance_versions (
  balance_version_id text primary key,
  previous_version_id text references public.balance_versions,
  change_reason text not null,
  change_summary jsonb not null default '{}',
  is_active boolean not null default false,
  created_at timestamptz not null default now()
);
-- 새 게임에 적용할 활성 밸런스는 하나뿐이다.
create unique index balance_versions_one_active on public.balance_versions (is_active) where is_active;

create table public.balance_rules (
  rule_id bigint generated always as identity primary key,
  balance_version_id text not null references public.balance_versions,
  system_type text not null check (system_type in
    ('enhancement', 'equipment', 'sale', 'currency', 'relic', 'synergy', 'buff', 'shop', 'codex', 'game_start', 'input')),
  content_id text not null,
  rule_level integer not null default 0,
  rule_data jsonb not null,
  created_at timestamptz not null default now(),
  unique (balance_version_id, system_type, content_id, rule_level)
);

-- 4~8. 계정과 영구 기록
create table public.profiles (
  player_id uuid primary key references auth.users on delete cascade,
  login_id text not null check (login_id ~ '^[A-Za-z0-9]{4,16}$'),
  analytics_player_id uuid not null unique default gen_random_uuid(),
  is_developer boolean not null default false,
  created_at timestamptz not null default now(),
  last_login_at timestamptz,
  updated_at timestamptz not null default now()
);
-- 최초 표기는 유지하고 중복은 대소문자 구분 없이 막는다.
create unique index profiles_login_id_lower on public.profiles (lower(login_id));

create table public.player_progress (
  player_id uuid primary key references public.profiles on delete cascade,
  tutorial_state jsonb not null default '{}' check (jsonb_typeof(tutorial_state) = 'object'),
  presentation_state jsonb not null default '{}' check (jsonb_typeof(presentation_state) = 'object'),
  completed_categories jsonb not null default '[]' check (jsonb_typeof(completed_categories) = 'array'),
  is_codex_complete boolean not null default false,
  last_codex_category text,
  target_level smallint check (target_level between 1 and 99),
  target_enabled boolean not null default false,
  updated_at timestamptz not null default now()
);

create table public.codex_entries (
  entry_id bigint generated always as identity primary key,
  player_id uuid not null references public.profiles on delete cascade,
  category text not null,
  content_id text not null,
  status text not null check (status in ('discovered', 'registered')),
  highest_level smallint check (highest_level between 1 and 5),
  acquired_levels jsonb not null default '[]' check (jsonb_typeof(acquired_levels) = 'array'),
  is_new boolean not null default false,
  updated_at timestamptz not null default now(),
  unique (player_id, content_id)
);

create table public.player_statistics (
  player_id uuid primary key references public.profiles on delete cascade,
  total_runs bigint not null default 0 check (total_runs >= 0),
  total_play_ms bigint not null default 0 check (total_play_ms >= 0),
  total_attempts bigint not null default 0 check (total_attempts >= 0),
  total_destructions bigint not null default 0 check (total_destructions >= 0),
  total_game_overs integer not null default 0 check (total_game_overs >= 0),
  total_abandons integer not null default 0 check (total_abandons >= 0),
  total_clears integer not null default 0 check (total_clears >= 0),
  highest_level smallint not null default 0 check (highest_level between 0 and 100),
  highest_sale_price bigint not null default 0 check (highest_sale_price >= 0),
  max_combo integer not null default 0 check (max_combo >= 0),
  fastest_clear_ms bigint check (fastest_clear_ms >= 0),
  updated_at timestamptz not null default now()
);

-- 선택 전(pending)에는 안내문 버전과 선택 시각이 없다.
create table public.analytics_preferences (
  player_id uuid primary key references public.profiles on delete cascade,
  participation_status text not null default 'pending' check (participation_status in ('pending', 'accepted', 'declined')),
  notice_version text,
  selected_at timestamptz,
  updated_at timestamptz not null default now(),
  check (participation_status = 'pending' or num_nulls(notice_version, selected_at) = 0)
);

-- 9~11. 회차와 저장
create table public.game_runs (
  run_id uuid primary key default gen_random_uuid(),
  player_id uuid not null references public.profiles on delete cascade,
  game_version_id text not null references public.game_versions,
  balance_version_id text not null references public.balance_versions,
  test_round integer,
  test_group text,
  is_test boolean not null default false,
  status text not null default 'in_progress' check (status in ('in_progress', 'game_over', 'abandoned', 'cleared', 'replaced')),
  end_reason text,
  started_at timestamptz not null default now(),
  ended_at timestamptz,
  elapsed_ms bigint not null default 0 check (elapsed_ms >= 0),
  active_ms bigint not null default 0 check (active_ms between 0 and elapsed_ms),
  clear_ms bigint check (clear_ms >= 0),
  initial_state jsonb not null,
  final_state jsonb,
  run_statistics jsonb not null default '{}' check (jsonb_typeof(run_statistics) = 'object'),
  resume_count integer not null default 0 check (resume_count >= 0),
  statistics_applied boolean not null default false,
  unique (player_id, run_id),
  check ((status = 'in_progress') = (ended_at is null))
);
-- 계정당 진행 중인 회차는 최대 하나다.
create unique index game_runs_one_in_progress on public.game_runs (player_id) where status = 'in_progress';

-- (player_id, run_id)로 참조해 다른 계정의 회차를 연결하지 못하게 한다.
create table public.game_saves (
  player_id uuid primary key references public.profiles on delete cascade,
  run_id uuid not null unique,
  save_version bigint not null default 1 check (save_version >= 1),
  schema_version integer not null check (schema_version > 0),
  game_state text not null,
  current_gold bigint not null check (current_gold between 0 and 99999999999),
  current_ether integer not null check (current_ether between 0 and 999),
  current_level smallint not null check (current_level between 0 and 100),
  highest_level smallint not null check (highest_level between current_level and 100),
  current_combo integer not null default 0 check (current_combo >= 0),
  forge_stage smallint not null default 1 check (forge_stage between 1 and 8),
  equipment_state jsonb not null check (jsonb_typeof(equipment_state) = 'object'),
  inventory_state jsonb not null default '[]'
    check (case when jsonb_typeof(inventory_state) = 'array' then jsonb_array_length(inventory_state) <= 5 else false end),
  relic_state jsonb not null default '[]'
    check (case when jsonb_typeof(relic_state) = 'array' then jsonb_array_length(relic_state) <= 5 else false end),
  destruction_buffs jsonb not null default '[]',
  pending_effects jsonb not null default '[]',
  shop_state jsonb not null check (jsonb_typeof(shop_state) = 'object'),
  play_state jsonb not null default '{}' check (jsonb_typeof(play_state) = 'object'),
  ending_phase text,
  updated_at timestamptz not null default now(),
  foreign key (player_id, run_id) references public.game_runs (player_id, run_id) on delete cascade
);

create table public.save_backups (
  player_id uuid primary key references public.profiles on delete cascade,
  run_id uuid not null,
  save_version bigint not null check (save_version >= 1),
  snapshot jsonb not null check (jsonb_typeof(snapshot) = 'object'),
  created_at timestamptz not null default now(),
  foreign key (player_id, run_id) references public.game_runs (player_id, run_id) on delete cascade
);

-- 12~13. 세션과 중복 요청
create table public.active_sessions (
  player_id uuid primary key references public.profiles on delete cascade,
  session_id uuid not null unique,
  session_version bigint not null default 1 check (session_version >= 1),
  created_at timestamptz not null default now(),
  last_active_at timestamptz not null default now()
);

create table public.processed_requests (
  request_id uuid primary key,
  player_id uuid not null references public.profiles on delete cascade,
  run_id uuid,
  request_type text not null,
  request_fingerprint text not null,
  response_data jsonb not null,
  save_version bigint,
  processed_at timestamptz not null default now(),
  foreign key (player_id, run_id) references public.game_runs (player_id, run_id) on delete cascade
);

-- 14~20. 분석 로그. 게임 데이터와 삭제가 서로 번지지 않게 외래키를 두지 않는다.
-- 공통 컬럼은 테이블을 만든 뒤 한 번에 더한다.
create table public.enhancement_logs (
  request_id uuid not null,
  attempt_number bigint not null,
  equipment_instance_id uuid not null,
  equipment_id text not null,
  initial_level smallint not null,
  level_before smallint not null,
  level_after smallint not null,
  level_delta smallint not null,
  gold_before bigint not null,
  gold_after bigint not null,
  base_cost bigint not null,
  actual_cost bigint not null,
  is_free boolean not null,
  free_source text,
  combo_before integer not null,
  combo_after integer not null,
  initial_result text not null,
  final_result text not null,
  destruction_protected boolean not null default false,
  drop_protected boolean not null default false,
  is_final boolean not null default false,
  is_tutorial boolean not null default false,
  highest_level smallint not null,
  input_interval_ms bigint,
  base_probabilities jsonb not null,
  final_probabilities jsonb not null,
  active_effects jsonb not null default '[]',
  triggered_effects jsonb not null default '[]',
  probability_modifiers jsonb not null default '[]'
);

create table public.sale_logs (
  equipment_instance_id uuid not null,
  equipment_id text not null,
  sale_level smallint not null,
  equipment_grade text not null,
  initial_level smallint not null,
  equipment_lifetime_ms bigint,
  equipment_attempts bigint not null,
  equipment_total_cost bigint not null,
  base_price bigint not null,
  final_price bigint not null,
  bonus_data jsonb not null default '{}',
  ether_earned integer not null,
  gold_before bigint not null,
  gold_after bigint not null,
  sale_source text not null,
  batch_id uuid,
  is_auto boolean not null,
  is_batch boolean not null,
  has_reward boolean not null
);

-- lost_amount: 상한 때문에 받지 못한 양. DB-01 §19의 "별도로 구분"을 위해 더한 컬럼이다.
create table public.currency_logs (
  source_event_id uuid not null,
  currency_type text not null check (currency_type in ('gold', 'ether')),
  change_type text not null,
  amount_before bigint not null,
  delta_amount bigint not null,
  amount_after bigint not null,
  lost_amount bigint not null default 0 check (lost_amount >= 0),
  source_system text not null,
  source_content_id text,
  check (amount_before + delta_amount = amount_after)
);

create table public.destruction_logs (
  equipment_instance_id uuid not null,
  destroyed_level smallint not null,
  equipment_grade text not null,
  highest_level smallint not null,
  gold_at_destruction bigint not null,
  ether_at_destruction integer not null,
  active_relics jsonb not null default '[]',
  active_synergies jsonb not null default '[]',
  previous_buffs jsonb not null default '[]',
  reward_buffs jsonb not null default '[]',
  new_initial_level smallint not null,
  inherited boolean not null default false,
  first_retry_ms bigint,
  recovery_50_ms bigint,
  recovery_80_ms bigint,
  recovery_100_ms bigint,
  recovery_attempts bigint not null default 0,
  recovery_gold_cost bigint not null default 0,
  recovery_details jsonb not null default '{}',
  repeated_destructions integer not null default 0,
  recovery_status text not null
);

create table public.game_events (
  event_type text not null,
  system_type text not null,
  content_id text,
  request_id uuid,
  event_data jsonb not null default '{}'
);

create table public.network_logs (
  request_id uuid not null,
  request_type text not null,
  attempt_index integer not null,
  sent_at timestamptz not null,
  received_at timestamptz,
  latency_ms bigint,
  response_code integer,
  is_success boolean not null,
  is_timeout boolean not null default false,
  retry_count integer not null default 0,
  input_block_ms bigint,
  error_type text
);

create table public.error_logs (
  request_id uuid,
  system_type text not null,
  game_state text,
  current_level smallint,
  error_type text not null,
  error_message text,
  response_code integer,
  network_state text,
  stack_trace text,
  previous_action text,
  build_type text
);

-- DB-01 §16 공통 컬럼. 로그인 전에도 생길 수 있는 통신·오류 로그만 식별자를 비울 수 있다.
do $$
declare t text;
begin
  foreach t in array array['enhancement_logs', 'sale_logs', 'currency_logs', 'destruction_logs', 'game_events', 'network_logs', 'error_logs'] loop
    execute format('alter table public.%I
      add log_id bigint generated always as identity primary key,
      add event_id uuid not null unique,
      add analytics_player_id uuid,
      add run_id uuid,
      add event_sequence bigint,
      add event_source text not null check (event_source in (''client'', ''server'')),
      add occurred_at timestamptz not null,
      add elapsed_ms bigint check (elapsed_ms >= 0),
      add active_ms bigint check (active_ms >= 0),
      add is_test boolean not null default false,
      add created_at timestamptz not null default now()', t);
  end loop;
  foreach t in array array['enhancement_logs', 'sale_logs', 'currency_logs', 'destruction_logs'] loop
    execute format('alter table public.%I alter analytics_player_id set not null, alter run_id set not null, '
      'alter event_sequence set not null, alter elapsed_ms set not null, alter active_ms set not null', t);
  end loop;
end $$;
alter table public.game_events alter analytics_player_id set not null, alter event_sequence set not null;

-- DB-01 §24 인덱스. 고유 제약과 겹치는 것은 만들지 않는다.
create index on public.game_runs (player_id, started_at);
create index on public.game_runs (balance_version_id, test_round);
create index on public.processed_requests (player_id, processed_at);
create index on public.enhancement_logs (run_id, attempt_number);
create index on public.enhancement_logs (level_before, initial_result);
create index on public.sale_logs (run_id, sale_level);
create index on public.currency_logs (run_id, currency_type);
create index on public.destruction_logs (run_id, destroyed_level);
create index on public.game_events (run_id, event_type);
create index on public.network_logs (request_id, attempt_index);
create index on public.error_logs (occurred_at, error_type);

-- 수정 시각 자동 기록
create function public._set_updated_at() returns trigger
language plpgsql set search_path = '' as $$
begin
  new.updated_at := now();
  return new;
end $$;

do $$
declare t text;
begin
  foreach t in array array['profiles', 'player_progress', 'codex_entries', 'player_statistics', 'analytics_preferences', 'game_saves'] loop
    execute format('create trigger set_updated_at before update on public.%I for each row execute function public._set_updated_at()', t);
  end loop;
end $$;

-- 접근 권한: 모두 막은 뒤 DB-01 §25의 조회만 연다. 쓰기는 검증된 RPC로만 한다.
do $$
declare t text;
begin
  for t in select tablename from pg_catalog.pg_tables where schemaname = 'public' loop
    execute format('alter table public.%I enable row level security', t);
    execute format('revoke all on public.%I from public, anon, authenticated', t);
  end loop;
end $$;
revoke all on function public._set_updated_at() from public, anon, authenticated;
-- 앞으로 만드는 테이블도 기본으로 막는다.
alter default privileges in schema public revoke all on tables from anon, authenticated;

grant select (player_id, login_id, created_at, last_login_at) on public.profiles to authenticated;
grant select on public.player_progress, public.codex_entries, public.player_statistics, public.analytics_preferences to authenticated;
grant select (run_id, player_id, game_version_id, balance_version_id, status, end_reason, started_at, ended_at,
  elapsed_ms, active_ms, clear_ms, final_state, run_statistics, resume_count) on public.game_runs to authenticated;
grant select on public.game_versions, public.balance_rules to authenticated;
grant select (balance_version_id, is_active, created_at) on public.balance_versions to authenticated;

do $$
declare t text;
begin
  foreach t in array array['profiles', 'player_progress', 'codex_entries', 'player_statistics', 'analytics_preferences', 'game_runs'] loop
    execute format('create policy select_own on public.%I for select to authenticated using (player_id = (select auth.uid()))', t);
  end loop;
end $$;

create policy select_all on public.game_versions for select to authenticated using (true);
create policy select_all on public.balance_versions for select to authenticated using (true);
-- 활성 버전과 내 회차가 쓰는 버전의 규칙만 읽는다.
create policy select_needed on public.balance_rules for select to authenticated using (
  balance_version_id in (
    select v.balance_version_id from public.balance_versions v where v.is_active
    union
    select r.balance_version_id from public.game_runs r where r.player_id = (select auth.uid())
  )
);
