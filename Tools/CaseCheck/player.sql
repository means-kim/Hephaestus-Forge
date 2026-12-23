select setseed(0.31);
select set_config('request.jwt.claims', jsonb_build_object('sub',gen_random_uuid(),'session_id',gen_random_uuid(),'role','authenticated')::text,false);
insert into auth.users values(auth.uid(),'case01@example.invalid','{}');
insert into auth.sessions values((auth.jwt()->>'session_id')::uuid,auth.uid(),now(),now());
select public.initialize_player(gen_random_uuid());
