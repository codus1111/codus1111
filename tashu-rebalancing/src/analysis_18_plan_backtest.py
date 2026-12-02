"""18차 분석: plan_tomorrow 배분 방식 되짚기 (검증 2026-09~10 평일).

비교 (모두 학습 2025-12~2026-08 평일 부족량 분포로 정하고, 검증 기간 실제 부족량으로 채점, B=3):
  equal     : 학습 평균 부족량 상위 10곳에 4대씩 (실험 17)
  greedy    : plan_tomorrow의 탐욕 배분, 날씨 미반영 (매일 같은 목록)
  greedy_wx : 그날 실제 날씨(재분석, '완벽한 예보' 가정)로 배수 f를 구해 매일 배분
  wx_only_scale : 배치 목록은 greedy와 같고, 날씨가 나쁜 날(f<0.5)은 실은 대수를 반으로 (수거 절약 시나리오)
채점: 하루 덮은 부족량 = Σ min(배치 대수, 실제 부족량), 그리고 실은 대수 중 쓰인 비율.
출력은 집계만.
"""
import os, sys
import duckdb
import numpy as np

sys.stdout.reconfigure(encoding="utf-8")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from plan_tomorrow import deficits, allocate, BANDS  # noqa: E402
from agent_tools import weather_factor  # noqa: E402
from _clean import use_clean  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
con = duckdb.connect(os.path.join(ROOT, "data", "processed", "tashu.duckdb"), read_only=True)
use_clean(con)
C = 40

for band, (h0, h1) in BANDS.items():
    s_tr, _, tr, vol = deficits(band, months=[12, 1, 2, 3, 4, 5, 6, 7, 8], con=con)
    s_te, d_te, te_raw, _ = deficits(band, months=[9, 10], con=con)
    # 검증 행렬을 학습 대여소 순서에 맞춘다 (학습에 없던 대여소는 배치 대상이 아니므로 채점에서도 빠짐)
    ti = {s: i for i, s in enumerate(s_te)}
    te = np.zeros((len(s_tr), len(d_te)))
    for i, s in enumerate(s_tr):
        if s in ti:
            te[i] = te_raw[ti[s]]
    elig = np.where(vol >= 200)[0]
    wx = {r[0]: (r[1], r[2]) for r in con.execute(f"""
        SELECT CAST(ts AS DATE), max(precip), avg(temp) FROM weather
        WHERE hour(ts) BETWEEN {h0} AND {h1} GROUP BY 1""").fetchall()}
    fs = np.array([weather_factor(precip_mm=wx[d][0], temp_c=wx[d][1])["배수"] for d in d_te])

    def score(alloc_by_day):
        got = np.array([np.minimum(alloc_by_day[j], te[:, j]).sum() for j in range(len(d_te))])
        sent = np.array([alloc_by_day[j].sum() for j in range(len(d_te))])
        return got.mean(), got.sum() / sent.sum()

    mean_def = tr.mean(1)
    top = elig[np.argsort(-mean_def[elig], kind="stable")[:10]]
    eq = np.zeros(len(s_tr), int); eq[top] = 4
    g, _ = allocate(tr, C, 1.0, elig=elig)
    res = {"equal": score([eq] * len(d_te)), "greedy": score([g] * len(d_te))}
    cache = {}
    for f in set(fs):
        cache[f] = allocate(tr, C, f, elig=elig)[0]
    res["greedy_wx"] = score([cache[f] for f in fs])
    half = {}
    for f in set(fs):
        half[f] = allocate(tr, C // 2, 1.0, elig=elig)[0] if f < 0.5 else g
    res["wx_only_scale"] = score([half[f] for f in fs])
    bad = fs < 0.5
    print(f"\n## {band} (검증 {len(d_te)}일, 날씨 나쁜 날 f<0.5: {bad.sum()}일, 배수 분포 {sorted(set(fs))})")
    print("| 방법 | 하루 덮은 부족량 | 실은 대수 중 쓰인 비율 | 배치 대여소 수 |")
    print("|---|---|---|---|")
    for k, (m, r) in res.items():
        nst = {"equal": 10, "greedy": int((g > 0).sum())}.get(k, "날마다 다름")
        print(f"| {k} | {m:.1f} | {r:.0%} | {nst} |")
    # 날씨 나쁜 날만 따로: greedy vs greedy_wx
    for name, al in (("greedy", [g] * len(d_te)), ("greedy_wx", [cache[f] for f in fs])):
        if bad.any():
            got = np.mean([np.minimum(al[j], te[:, j]).sum() for j in np.where(bad)[0]])
            print(f"- 날씨 나쁜 날 {name}: 하루 {got:.1f}대 덮음, 그날 전체 부족 {te[:, bad].sum(0).mean():.0f}대")
