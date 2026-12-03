-- 아스테라 플레이 통계: Supabase 대시보드 → SQL Editor에 붙여 넣고 필요한 블록만 실행
-- 모든 쿼리는 시연 도구를 켠 기록(dev)을 뺀다. 날짜는 한국 시간 기준.

-- 1. 전체 요약: 방문자 수, 대화를 한 번이라도 보낸 사람, 총 대화 턴
select
  count(distinct uid)                                         as visitors,
  count(distinct uid) filter (where type = 'send')            as chatters,
  count(*)            filter (where type = 'send')            as turns,
  count(distinct uid) filter (where type = 'stageUp')         as reached_stage_up,
  count(distinct uid) filter (where type = 'main')            as finished_part1
from play_events where not dev;

-- 2. 날짜별 방문자(DAU)와 대화 턴
select (client_at at time zone 'Asia/Seoul')::date as day,
       count(distinct uid) as dau,
       count(*) filter (where type = 'send') as turns
from play_events where not dev
group by 1 order by 1;

-- 3. 첫 방문 깔때기: 첫 방문 → 프로필 → 첫 캐릭터 선택 → 첫 대화 → 호감도 단계 상승 → 1부 완료
with u as (
  select uid,
    bool_or(type = 'open')        as opened,
    bool_or(type = 'profile')     as profiled,
    bool_or(type = 'onboardPick') as picked,
    bool_or(type = 'send')        as sent,
    bool_or(type = 'stageUp')     as staged,
    bool_or(type = 'main')        as part1
  from play_events where not dev group by uid
)
select count(*) filter (where opened) as "1_첫방문",
       count(*) filter (where opened and profiled) as "2_프로필",
       count(*) filter (where opened and picked) as "3_캐릭터선택",
       count(*) filter (where opened and sent) as "4_첫대화",
       count(*) filter (where opened and staged) as "5_단계상승",
       count(*) filter (where opened and part1) as "6_1부완료"
from u;

-- 4. 재방문율: 첫 방문 다음 날(D1), 7일 안에 다시 온 비율
with d as (
  select uid, (client_at at time zone 'Asia/Seoul')::date as day
  from play_events where not dev group by 1, 2
), f as (select uid, min(day) as first_day from d group by uid)
select count(*) as cohort,
       round(100.0 * count(*) filter (where exists (select 1 from d where d.uid = f.uid and d.day = f.first_day + 1)) / nullif(count(*), 0), 1) as d1_pct,
       round(100.0 * count(*) filter (where exists (select 1 from d where d.uid = f.uid and d.day between f.first_day + 1 and f.first_day + 7)) / nullif(count(*), 0), 1) as d7_any_pct
from f where first_day <= (now() at time zone 'Asia/Seoul')::date - 1;

-- 5. 캐릭터별: 첫 선택, 대화 턴, 빠른 답장 비율, 단계 상승
select data->>'id' as character,
       count(*) filter (where type = 'onboardPick') as first_pick,
       count(*) filter (where type = 'send') as turns,
       round(100.0 * count(*) filter (where type = 'send' and (data->>'quick')::boolean) / nullif(count(*) filter (where type = 'send'), 0), 1) as quick_pct,
       count(*) filter (where type = 'stageUp') as stage_ups
from play_events where not dev and data ? 'id' and type in ('onboardPick', 'send', 'stageUp')
group by 1 order by turns desc;

-- 6. 유입 경로 (링크에 ?src=instagram 을 붙여 올리면 instagram으로 잡힘)
select coalesce(nullif(data->>'ref', ''), '(직접)') as source, count(distinct uid) as visitors
from play_events where not dev and type = 'visit'
group by 1 order by 2 desc;

-- 7. 안전 장치가 걸린 횟수 (위기·확인·폭언·차단)
select data->>'risk' as risk, count(*) from play_events
where not dev and type = 'risk' group by 1 order by 2 desc;
