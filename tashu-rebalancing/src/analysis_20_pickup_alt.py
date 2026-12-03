"""20차 분석: '어디서 가져오나'를 다른 방법으로 (실험 19 후속).

A. 관제센터 기록이 운영 측 재배치인가: 관제센터로 찍힌 대여·반납의 이용시간·거리·시간대를 일반 이용과 비교.
B. 실제 밤 재고 여유분: 타슈 앱 API 밤 스냅샷(23시대)의 대여소별 재고에서 다음 날 아침 그 대여소가 스스로 쓸 몫을 빼고 남는 대수.
   스스로 쓸 몫 = 겨울(12~2월) 평일 출근 7~9시 누적 순유출 최댓값의 75% 분위(B=0). 남는 대수가 1대 이상인 곳을 수거 후보로 하고,
   실험 18 출근 배치 40대와 직선거리로 짝짓는다(실험 19와 같은 방식). 배치 대여소 자체의 밤 재고도 본다.
C. 출근 중 릴레이: 7~8시에 자전거가 쌓이는 곳(캠퍼스·연구단지 등)에서 8시에 실어 8~9시에 비는 곳으로.
   가져갈 대수 = 학습 기간 7~8시 순유입의 하위 25%(곳당 최대 10), 9시 이후 그곳 자체가 비지 않도록 8~9시 순유출이 있는 곳은 제외.
   채울 곳 = 8~9시 부족(누적 순유출 최댓값-0)이 반복되는 곳(탐욕 배분 40대). 검증 2026-09~10 평일.
출력은 대여소 단위 집계만(이름 없음).
"""
import json
import math
import os
import sys

import duckdb
import numpy as np

sys.stdout.reconfigure(encoding="utf-8")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from plan_tomorrow import deficits, allocate  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
con = duckdb.connect(os.path.join(ROOT, "data", "processed", "tashu.duckdb"), read_only=True)
C, CAP, MIN_VOL = 40, 10, 200
TRAIN, TEST = [12, 1, 2, 3, 4, 5, 6, 7, 8], [9, 10]
coord = {r[0]: (r[1], r[2]) for r in con.execute("SELECT id, lat, lon FROM stations WHERE lat IS NOT NULL").fetchall()}


def km(a, b):
    (la1, lo1), (la2, lo2) = coord[a], coord[b]
    p = math.pi / 180
    h = math.sin((la2 - la1) * p / 2) ** 2 + math.cos(la1 * p) * math.cos(la2 * p) * math.sin((lo2 - lo1) * p / 2) ** 2
    return 12742 * math.asin(math.sqrt(h))


def match(place, supply):
    pairs = sorted((km(a, b), a, b) for a in supply for b in place if a in coord and b in coord)
    ls, lp, out = dict(supply), dict(place), []
    for dk, a, b in pairs:
        k = min(ls[a], lp[b])
        if k > 0:
            out.append((a, b, k, dk)); ls[a] -= k; lp[b] -= k
    return out


def summary(p):
    if not p:
        return "0대"
    dist = np.array([dk for *_, k, dk in p for _ in range(k)])
    return (f"{sum(k for *_, k, _ in p)}대, 수거처 {len({a for a, *_ in p})}곳, 1대당 직선거리 평균 {dist.mean():.2f}km"
            f" · 중앙값 {np.median(dist):.2f}km · 최대 {dist.max():.2f}km")


# ── A. 관제센터 기록의 성격
print("## A. 관제센터로 찍힌 기록은 무엇인가")
print("| 구분 | 건수 | 이용시간 중앙값(분) | 평균 거리(km) | 상대편 대여소 수 |")
print("|---|---|---|---|---|")
for lab, w in (("일반 대여·반납", "NOT ctrl_rent AND NOT ctrl_ret"), ("관제센터에서 대여", "ctrl_rent AND NOT ctrl_ret"),
               ("관제센터로 반납", "ctrl_ret AND NOT ctrl_rent")):
    n, m, k, o = con.execute(f"""SELECT count(*), median(minutes), avg(km),
        count(DISTINCT CASE WHEN ctrl_rent THEN ret_id ELSE rent_id END) FROM rentals WHERE {w}""").fetchone()
    print(f"| {lab} | {n:,} | {m:.0f} | {k:.2f} | {o:,} |")
prof = con.execute("""SELECT h, sum(rentals) r, sum(ctrl_out) o FROM flows WHERE dayofweek(d) BETWEEN 1 AND 5 GROUP BY h ORDER BY h""").fetchall()
r = np.array([x[1] for x in prof], float); o = np.array([x[2] for x in prof], float)
print(f"- 시간대별 모양 상관(일반 대여 vs 관제센터 대여, 0~23시): {np.corrcoef(r, o)[0, 1]:.2f}")
print(f"- 새벽 0~6시 비중: 일반 {r[:7].sum() / r.sum():.1%}, 관제센터 {o[:7].sum() / o.sum():.1%}")

# ── B. 실제 밤 재고 여유분
print("\n## B. 실제 밤 재고(앱 API 23시대 스냅샷)로 본 여유분")
s_tr, _, tr, vol = deficits("출근", months=TRAIN, con=con)
elig = np.where(vol >= MIN_VOL)[0]
g, _ = allocate(tr, C, 1.0, elig=elig)
place = {s_tr[i]: int(g[i]) for i in np.where(g > 0)[0]}
need_rows = con.execute("""
  WITH x AS (SELECT sid, d, sum(rentals - returns) OVER (PARTITION BY sid, d ORDER BY h) cum, rentals + returns v
             FROM flows WHERE h BETWEEN 7 AND 9 AND dayofweek(d) BETWEEN 1 AND 5 AND month(d) IN (12, 1, 2))
  SELECT sid, quantile_cont(m, 0.75), sum(sv) FROM (SELECT sid, d, greatest(0, max(cum)) m, sum(v) sv FROM x GROUP BY sid, d)
  GROUP BY sid""").fetchall()
need = {s: q for s, q, _ in need_rows}
wvol = {s: v for s, _, v in need_rows}
snaps = [json.loads(l) for l in open(os.path.join(ROOT, "data", "processed", "stock_log.jsonl"), encoding="utf-8")]
snaps = [x for x in snaps if x["t"][11:13] in ("22", "23")]
for sn in snaps:
    st = {k: v for k, v in sn["stock"].items()}
    tot = sum(st.values())
    dow = "월화수목금토일"[sn["dow"]]
    print(f"\n### 스냅샷 {sn['t'][:16]} ({dow}) · 앱에 보이는 자전거 {tot:,}대, 0대인 곳 {sum(1 for v in st.values() if v == 0)}곳")
    # 배치 대여소 자체의 밤 재고
    p_have = sum(min(st.get(s, 0), place[s]) for s in place)
    p_zero = sum(1 for s in place if st.get(s, 0) == 0)
    supply = {}
    for s, v in st.items():
        if s in place or s not in coord or s not in need:
            continue
        left = int(v - math.ceil(need[s]))
        if left >= 1:
            supply[s] = min(left, CAP)
    # 그 밤 배치 대여소에 이미 있는 대수만큼은 덜 가져와도 된다
    # 실제로 모자랄 대수 = 아침 필요량(겨울 75% 분위) - 밤 재고. 배치 목록 밖에서도 같은 기준으로 센다.
    short_all = {s: int(math.ceil(need[s]) - st.get(s, 0)) for s in need
                 if s in coord and wvol.get(s, 0) >= MIN_VOL and math.ceil(need[s]) - st.get(s, 0) >= 1}
    gap = {s: min(short_all[s], CAP) for s in place if s in short_all}
    top_short = dict(sorted(short_all.items(), key=lambda x: -x[1])[:40])
    print(f"  · 밤 재고로도 아침에 모자랄 대여소(겨울 출근 기준) {len(short_all)}곳, 모자라는 합계 {sum(short_all.values())}대; "
          f"배치 목록 {len(place)}곳 중 그런 곳 {len(gap)}곳")
    print("  · 배치 목록 대여소별 (밤 재고, 아침 필요량): " + ", ".join(f"({st.get(s, 0)}, {math.ceil(need.get(s, 0))})" for s in place))
    p = match(place, supply)
    pg = match(gap, supply)
    print(f"- 아침에 스스로 쓸 몫을 빼고 남는 대여소 {len(supply)}곳, 남는 합계 {sum(supply.values())}대 (곳당 최대 10대로 자름)")
    print(f"- 배치 목록 {len(place)}곳(40대) 중 그 밤 0대인 곳 {p_zero}곳")
    print(f"- 40대 전부 가져오기: {summary(p)}")
    print(f"- 배치 목록에서 실제로 모자랄 {sum(gap.values())}대만 가져오기: {summary(pg)}")
    # 밤 재고 기준으로 가장 많이 모자랄 곳들(곳당 최대 10대, 합계 40대까지)에 채우기
    tgt, left = {}, C
    for s_, k in sorted(short_all.items(), key=lambda x: -x[1]):
        if left <= 0:
            break
        t = min(k, CAP, left); tgt[s_] = t; left -= t
    sup_b = {k: v for k, v in supply.items() if k not in tgt}
    print(f"- 밤 재고 기준 가장 모자랄 곳 {len(tgt)}곳 {sum(tgt.values())}대 채우기: {summary(match(tgt, sup_b))}")
    print(f"  · 그 {len(tgt)}곳 중 실험 18 배치 목록과 겹치는 곳 {len(set(tgt) & set(place))}곳")

# ── C. 출근 중 릴레이
print("\n## C. 출근 중 릴레이 (7~8시에 쌓인 곳 → 8~9시에 비는 곳)")


def hourly(months, h0, h1):
    m = ",".join(map(str, months))
    return con.execute(f"""SELECT sid, d, sum(returns - rentals) FROM flows
        WHERE h BETWEEN {h0} AND {h1} AND dayofweek(d) BETWEEN 1 AND 5 AND month(d) IN ({m}) GROUP BY sid, d""").fetchall()


def late_def(months):
    m = ",".join(map(str, months))
    return con.execute(f"""
      WITH x AS (SELECT sid, d, sum(rentals - returns) OVER (PARTITION BY sid, d ORDER BY h) cum, rentals + returns v
                 FROM flows WHERE h BETWEEN 8 AND 9 AND dayofweek(d) BETWEEN 1 AND 5 AND month(d) IN ({m}))
      SELECT sid, d, greatest(0, max(cum)), sum(v) FROM x GROUP BY sid, d""").fetchall()


early = {}
for s, d, v in hourly(TRAIN, 7, 7):
    early.setdefault(s, []).append(v)
later = {}
for s, d, v in hourly(TRAIN, 8, 9):
    later.setdefault(s, []).append(v)
ld = late_def(TRAIN)
sids = sorted({r[0] for r in ld}); days = sorted({r[1] for r in ld})
si = {s: i for i, s in enumerate(sids)}; di = {d: i for i, d in enumerate(days)}
mat = np.zeros((len(sids), len(days))); lv = np.zeros(len(sids))
for s, d, v, u in ld:
    mat[si[s], di[d]] = v; lv[si[s]] += u
el = np.where(lv >= MIN_VOL)[0]
g2, _ = allocate(mat, C, 1.0, elig=el)
place2 = {sids[i]: int(g2[i]) for i in np.where(g2 > 0)[0]}
sup2 = {}
for s, vs in early.items():
    if s in place2 or s not in coord or len(vs) < 50:
        continue
    q = int(np.floor(np.percentile(vs, 25)))
    if q >= 1 and np.median(later.get(s, [0])) >= 0:  # 8~9시에도 자전거가 빠지지 않는 곳만
        sup2[s] = min(q, CAP)
p2 = match(place2, sup2)
print(f"- 수거 후보 {len(sup2)}곳, 가져갈 수 있는 합계 {sum(sup2.values())}대 / 채울 곳 {len(place2)}곳 40대")
print(f"- 짝짓기: {summary(p2)}")
# 검증
e_te = {(s, d): v for s, d, v in hourly(TEST, 7, 7)}
l_te = {(s, d): v for s, d, v in hourly(TEST, 8, 9)}
d_te = {(s, d): v for s, d, v, _ in late_def(TEST)}
tdays = sorted({d for (_, d) in d_te})
take, give = {}, {}
for a, b, k, _ in p2:
    take[a] = take.get(a, 0) + k; give[b] = give.get(b, 0) + k
avail = sum(min(k, max(0, e_te.get((a, d), 0))) for d in tdays for a, k in take.items()) / (sum(take.values()) * len(tdays))
used = sum(min(k, d_te.get((b, d), 0)) for d in tdays for b, k in give.items()) / (sum(give.values()) * len(tdays))
hurt = sum((l_te.get((a, d), 0) - k < 0) for d in tdays for a, k in take.items()) / (len(take) * len(tdays))
print(f"- 검증({len(tdays)}일): 8시에 실제로 쌓여 있던 비율 {avail:.0%}, 실은 자전거가 8~9시 빈자리와 겹친 비율 {used:.0%},"
      f" 가져간 곳이 9시까지 모자라게 되는 (곳×날) 비율 {hurt:.0%}")
far = [dk for *_, k, dk in p2 for _ in range(k) if dk > 3]
print(f"- 3km 넘는 짝: {len(far)}대")
