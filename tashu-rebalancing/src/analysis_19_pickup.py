"""19차 분석: 아침 배치 40대를 '어디서 가져오나' (수거처 짝짓기) — 실험 17·18의 다음 과제.

방법 (출근 7~9시, 트럭 1대 40대, 시작 재고 B=3 가정은 실험 17과 같다)
- 배치: plan_tomorrow의 탐욕 배분(날씨 미반영, 학습 2025-12~2026-08 평일).
- 수거 후보: 전날(다음 날이 평일인 일~목) 오후·저녁(15~24시)에 반납이 대여보다 많아 자전거가 쌓인 대여소.
  (하루 전체로 보면 꾸준히 쌓이는 대여소는 없었다: 하루 순유입 하위 25%가 1대 이상인 곳 0곳. 그래서 트럭이 밤사이 가져가는 저녁 쌓임을 쓴다.)
  가져갈 수 있는 대수 = 학습 기간 '전날 15~24시 순유입(반납-대여)'의 하위 25% 값(4일 중 3일은 그만큼 쌓였다), 곳당 최대 10대.
  다음 날 출근 때 스스로 비는 곳은 뺀다(학습 평일 중 출근 순유출 ≥5인 날이 10% 이상이면 제외).
- 짝짓기: 배치 1대마다 가장 가까운 수거처에서 가져온다(직선거리, 남은 대수 안에서, 짧은 쌍부터).
- 검증(2026-09~10, 다음 날이 평일인 날): 정한 수거처에 그 전날 실제로 쌓인 대수로 '가져올 수 있었던 비율'을 채점하고,
  가져온 뒤 다음 날 출근 때 그 수거처가 비게 되는 날의 비율(실제 순유출 + 가져간 대수 - B > 0)을 본다.
  비교: 수거처를 쌓임과 무관하게 배치 대여소에서 가까운 순으로 고른 경우.
출력은 대여소 단위 집계뿐(이용 200건 미만 제외, 대여소 이름은 유형만 출력하지 않고 개수·거리만).
"""
import math
import os
import sys

import duckdb
import numpy as np

sys.stdout.reconfigure(encoding="utf-8")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from plan_tomorrow import deficits, allocate  # noqa: E402
from _clean import use_clean  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
con = duckdb.connect(os.path.join(ROOT, "data", "processed", "tashu.duckdb"), read_only=True)
use_clean(con)
C, B, CAP, MIN_VOL = 40, 3, 10, 200
TRAIN, TEST = [12, 1, 2, 3, 4, 5, 6, 7, 8], [9, 10]

coord = {r[0]: (r[1], r[2]) for r in con.execute("SELECT id, lat, lon FROM stations WHERE lat IS NOT NULL").fetchall()}


def km(a, b):
    (la1, lo1), (la2, lo2) = coord[a], coord[b]
    p = math.pi / 180
    h = math.sin((la2 - la1) * p / 2) ** 2 + math.cos(la1 * p) * math.cos(la2 * p) * math.sin((lo2 - lo1) * p / 2) ** 2
    return 12742 * math.asin(math.sqrt(h))


def prev_day_inflow(months):
    """(sid, 다음날 d) -> 전날 15~24시 순유입(반납-대여). 전날이 일~목인 경우만 = 다음날이 평일."""
    m = ",".join(map(str, months))
    rows = con.execute(f"""
      SELECT sid, d + 1 AS nd, sum(returns - rentals) FROM flows
      WHERE h >= 15 AND dayofweek(d) BETWEEN 0 AND 4 AND month(d + 1) IN ({m})
      GROUP BY sid, d""").fetchall()
    return rows


def morning_out(months):
    m = ",".join(map(str, months))
    return con.execute(f"""
      WITH x AS (SELECT sid, d, sum(rentals - returns) OVER (PARTITION BY sid, d ORDER BY h) cum, rentals + returns v
                 FROM flows WHERE h BETWEEN 7 AND 9 AND dayofweek(d) BETWEEN 1 AND 5 AND month(d) IN ({m}))
      SELECT sid, d, max(cum), sum(v) FROM x GROUP BY sid, d""").fetchall()


# 1) 배치 (실험 18과 같은 탐욕 배분)
s_tr, _, tr, vol = deficits("출근", months=TRAIN, con=con)
elig = np.where(vol >= MIN_VOL)[0]
g, _ = allocate(tr, C, 1.0, elig=elig)
place = {s_tr[i]: int(g[i]) for i in np.where(g > 0)[0] if s_tr[i] in coord}

# 2) 수거 후보
mo_tr = morning_out(TRAIN)
mvol, mbad, mdays = {}, {}, {}
for s, d, mx, v in mo_tr:
    mvol[s] = mvol.get(s, 0) + v; mdays[s] = mdays.get(s, 0) + 1; mbad[s] = mbad.get(s, 0) + (mx >= 5)
inf_tr = {}
for s, nd, v in prev_day_inflow(TRAIN):
    inf_tr.setdefault(s, []).append(v)
supply = {}
for s, vs in inf_tr.items():
    if s in place or s not in coord or mvol.get(s, 0) < MIN_VOL or len(vs) < 50:
        continue
    if mbad.get(s, 0) / max(mdays.get(s, 1), 1) >= 0.10:
        continue
    q = int(np.floor(np.percentile(vs, 25)))
    if q >= 1:
        supply[s] = min(q, CAP)


def match(place, supply):
    """배치 1대마다 가까운 수거처. 반환 [(수거처, 배치처, 대수, km)]"""
    pairs = sorted((km(a, b), a, b) for a in supply for b in place)
    left_s, left_p, out = dict(supply), dict(place), []
    for dkm, a, b in pairs:
        k = min(left_s[a], left_p[b])
        if k > 0:
            out.append((a, b, k, dkm)); left_s[a] -= k; left_p[b] -= k
    return out


plan = match(place, supply)
# 비교: 쌓임과 무관하게 배치처에서 가까운 대여소(이용 200건 이상, 배치처 아님)에서 곳당 최대 10대
near_pool = {s: CAP for s in mvol if s in coord and s not in place and mvol[s] >= MIN_VOL}
naive = match(place, near_pool)


def evaluate(plan, months):
    infl = {(s, nd): v for s, nd, v in prev_day_inflow(months)}
    mo = {(s, d): mx for s, d, mx, _ in morning_out(months)}
    days = sorted({d for (_, d) in mo})
    take = {}
    for a, _, k, _ in plan:
        take[a] = take.get(a, 0) + k
    got, hurt, tot = 0, 0, 0
    for d in days:
        for a, k in take.items():
            got += min(k, max(0, infl.get((a, d), 0))); tot += k
            hurt += (mo.get((a, d), 0) + k - B > 0)
    return got / tot, hurt / (len(days) * len(take)), len(days)


for name, p in (("쌓이는 곳에서 (실험 19)", plan), ("가까운 아무 곳에서 (비교)", naive)):
    n_bikes = sum(k for *_, k, _ in p)
    dist = np.array([dk for *_, k, dk in p for _ in range(k)])
    avail, hurt, nd = evaluate(p, TEST)
    print(f"\n## {name}")
    print(f"- 배치 {sum(place.values())}대 중 수거처를 찾은 대수: {n_bikes}대, 수거처 {len({a for a, *_ in p})}곳")
    print(f"- 1대당 직선거리: 평균 {dist.mean():.2f}km, 중앙값 {np.median(dist):.2f}km, 최대 {dist.max():.2f}km")
    print(f"- 검증({nd}일): 전날 실제로 쌓여 가져올 수 있었던 비율 {avail:.0%}")
    print(f"- 검증: 가져간 뒤 다음 날 출근 때 그 수거처가 비게 되는 (수거처×날) 비율 {hurt:.0%}")

print(f"\n수거 후보 대여소 수(조건 통과): {len(supply)}곳, 가져갈 수 있는 합계 {sum(supply.values())}대")

# 관제센터 재배치 기록 규모(운영 측도 옮기고 있다는 근거, 평일 하루 평균)
r = con.execute("""SELECT avg(o), avg(i) FROM (SELECT d, sum(ctrl_out) o, sum(ctrl_in) i FROM flows
                   WHERE dayofweek(d) BETWEEN 1 AND 5 GROUP BY d)""").fetchone()
print(f"\n관제센터 기록(평일 하루 평균): 반출 {r[0]:.0f}건, 반입 {r[1]:.0f}건")


# 민감도: 수거 조건을 느슨하게 했을 때
def build_supply(bad_th, pct):
    out = {}
    for s, vs in inf_tr.items():
        if s in place or s not in coord or mvol.get(s, 0) < MIN_VOL or len(vs) < 50:
            continue
        if mbad.get(s, 0) / max(mdays.get(s, 1), 1) >= bad_th:
            continue
        q = int(np.floor(np.percentile(vs, pct)))
        if q >= 1:
            out[s] = min(q, CAP)
    return out


print("\n## 민감도 (수거 조건)")
print("| 다음 날 출근 때 비는 날 비율 상한 | 쌓인 대수 기준 | 후보 곳 | 찾은 대수/40 | 평균 거리 | 가져올 수 있었던 비율 | 수거처가 다음 날 비게 되는 비율 |")
print("|---|---|---|---|---|---|---|")
for bad_th in (0.10, 0.30, 1.01):
    for pct in (25, 50):
        sp = build_supply(bad_th, pct)
        p = match(place, sp)
        if not p:
            print(f"| {bad_th:.0%} | 하위 {pct}% | {len(sp)} | 0 | - | - | - |"); continue
        dist = np.array([dk for *_, k, dk in p for _ in range(k)])
        a, h, _ = evaluate(p, TEST)
        lab = "제한 없음" if bad_th > 1 else f"{bad_th:.0%}"
        print(f"| {lab} | 하위 {pct}% | {len(sp)} | {sum(k for *_, k, _ in p)} | {dist.mean():.2f}km | {a:.0%} | {h:.0%} |")

# 저녁에 쌓이는 곳은 누구인가: 다음 날 아침 스스로 비는 곳과 얼마나 겹치나
acc = [s for s, vs in inf_tr.items() if len(vs) >= 50 and mvol.get(s, 0) >= MIN_VOL and np.percentile(vs, 25) >= 1]
short = [s for s in acc if mbad.get(s, 0) / max(mdays.get(s, 1), 1) >= 0.10]
print(f"\n저녁(15~24시)에 4일 중 3일 1대 이상 쌓이는 대여소 {len(acc)}곳 중 다음 날 출근 때 비는 날이 10% 이상인 곳 {len(short)}곳 ({len(short)/max(len(acc),1):.0%})")
inplace = [s for s in acc if s in place]
print(f"그중 아침 배치 목록 자체에 든 곳 {len(inplace)}곳")
