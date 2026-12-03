-- 익명 플레이 기록: 이름·이메일·대화 내용 없이, 브라우저마다 만든 랜덤 ID와 게임 이벤트만 저장
create table if not exists public.play_events (
  id         bigint generated always as identity primary key,
  uid        uuid        not null,          -- 브라우저마다 한 번 만드는 랜덤 ID (사람을 알아볼 수 없음)
  session    uuid        not null,          -- 페이지를 열 때마다 새로 만드는 ID
  type       text        not null,          -- open, visit, send, stageUp, episodeDone ...
  data       jsonb       not null default '{}',
  mode       text        not null default 'demo', -- llm | demo
  dev        boolean     not null default false,  -- 개발·시연 도구를 켠 상태였는지 (내 테스트 걸러내기)
  client_at  timestamptz not null,
  created_at timestamptz not null default now()
);
create index if not exists play_events_uid_idx  on public.play_events (uid);
create index if not exists play_events_type_idx on public.play_events (type, created_at);

-- 브라우저에서 직접 읽고 쓰지 못하게 막음. 기록은 astera-events 서버 함수(service role)만 넣음
alter table public.play_events enable row level security;
-- 이 프로젝트는 새 테이블에 API 역할 권한이 자동으로 붙지 않으므로 서버 함수 역할에만 직접 준다
grant select, insert on public.play_events to service_role;
