create role anon;
create role authenticated;
create schema auth;
create table auth.users(id uuid primary key,email text,raw_user_meta_data jsonb);
create table auth.sessions(id uuid primary key,user_id uuid,created_at timestamptz,updated_at timestamptz);
create function auth.jwt() returns jsonb language sql stable as $$
    select current_setting('request.jwt.claims')::jsonb
$$;
create function auth.uid() returns uuid language sql stable as $$
    select (auth.jwt()->>'sub')::uuid
$$;
