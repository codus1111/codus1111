"""17차 분석: 재배치 효과 시뮬레이션 (대여소-일 단위 부족량을 얼마나 덮는가).

질문: 구간 시작 전에 트럭 1대가 C대를 상위 K곳에 나눠 채우면, 검증 기간(2026-09~10 평일)의
      부족량 중 얼마를 덮는가? 우리 순위가 단순 기준선·무작위보다 나은가?

부족량 정의 (대여소 s, 날 d, 구간 [h0, h1]):
  cum(h) = 구간 시작부터 h시까지 누적 (대여 - 반납)
  peak   = max(0, max_h cum(h))           # 구간 중 가장 많이 빠져나간 순간의 순유출
  deficit(B) = max(0, peak - B)            # 구간 시작 재고가 B대였다면 모자랐을 대수
  덮은 양 = min(배치 대수, deficit)
B(시작 재고)는 모르므로 0/3/5로 민감도를 본다. 시간 단위라 시간 안의 순서는 반영하지 못한다(과소추정).
관측된 대여는 이미 자전거가 있어서 일어난 것이라 '못 빌린 수요'가 아니라 '압력'이다.

순위 방법 (모두 학습 기간 2025-12~2026-08 평일만 사용):
  pressure : 실험 06 부족 압력(순유출 >= 5대인 날 비율)
  mean_net : 구간 평균 순유출 (실험 06 기준선)
  mean_def : 학습 기간 평균 deficit(B) — 시뮬레이션 목표와 같은 양을 직접 순위화
  busy_vol/busy_rent : 학습 기간 이용량(대여+반납)/대여 건수 상위 ('붐비는 곳' 기준선, 검수 #10)
  random   : 이용 충분 대여소 중 무작위 (200회 평균)
  oracle   : 검증 기간 평균 deficit(B) 상위 (미래를 아는 상한, 참고용)
배분: 상위 K곳에 C/K대씩 균등. (비례 배분은 'mean_def_prop'으로 따로 본다.)
출력은 대여소 수·대수 합계 같은 집계만. 개별 대여소 이름은 내지 않는다.
"""
import os, random, sys
import duckdb
import numpy as np

sys.stdout.reconfigure(encoding="utf-8")
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
con = duckdb.connect(os.path.join(ROOT, "data", "processed", "tashu.duckdb"), read_only=True)
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from _clean import use_clean  # noqa: E402
use_clean(con)

T, MIN_VOL = 5, 200
BANDS = {"출근(7~9시)": (7, 9), "퇴근(15~18시)": (15, 18)}
CAPS = (20, 40)          # 트럭 1대 적재 가정 (대)
KS = (5, 10, 20)
BS = (0, 3, 5)
rng = random.Random(17)  # numpy.random은 이 PC 보안 정책에 막힘


def band_peaks(h0, h1):
    """평일 대여소-일 peak 누적 순유출과 학습/검증 구분, 학습 이용량."""
    rows = con.execute(f"""
    WITH x AS (
      SELECT sid, d, h, sum(rentals - returns) OVER (PARTITION BY sid, d ORDER BY h) cum,
             rentals + returns vol, rentals - returns net
      FROM flows WHERE h BETWEEN {h0} AND {h1} AND dayofweek(d) BETWEEN 1 AND 5)
    SELECT sid, d, month(d) mo, greatest(0, max(cum)) peak, sum(net) net, sum(vol) vol
    FROM x GROUP BY sid, d""").fetchall()
    return rows


def run(band, h0, h1):
    rows = band_peaks(h0, h1)
    sids = sorted({r[0] for r in rows})
    ix = {s: i for i, s in enumerate(sids)}
    tr_days = sorted({r[1] for r in rows if r[2] <= 8 or r[2] == 12})
    te_days = sorted({r[1] for r in rows if r[2] in (9, 10)})
    tdi = {d: i for i, d in enumerate(te_days)}
    n = len(sids)
    tr_rent = np.zeros(n); tr_vol = np.zeros(n); tr_hit = np.zeros(n); tr_net = np.zeros(n)
    tr_peak = [[] for _ in range(n)]
    te_peak = np.zeros((n, len(te_days)))  # 행이 없는 날 = 이용 0 = peak 0
    for sid, d, mo, peak, net, vol in rows:
        i = ix[sid]
        if mo <= 8 or mo == 12:
            tr_vol[i] += vol; tr_rent[i] += (vol + net) / 2; tr_hit[i] += net >= T; tr_net[i] += net; tr_peak[i].append(peak)
        elif mo in (9, 10):
            te_peak[i, tdi[d]] = peak
    ntr = len(tr_days)
    tr_peak_full = np.zeros((n, ntr))
    for i in range(n):  # 기록 없는 날은 0으로 채운다
        tr_peak_full[i, :len(tr_peak[i])] = tr_peak[i]
    elig = np.where(tr_vol >= MIN_VOL)[0]

    print(f"\n## {band}  (대여소 {n}곳, 이용충분 {len(elig)}곳, 학습 {ntr}일, 검증 {len(te_days)}일)")
    for B in BS:
        te_def = np.maximum(0, te_peak - B)
        total = te_def.sum()
        tr_def_mean = np.maximum(0, tr_peak_full - B).mean(1)
        print(f"\n### 시작 재고 가정 B={B}: 검증 기간 전체 부족량 {total:,.0f}대-일 "
              f"(평일 하루 {total/len(te_days):,.0f}대, 부족>0 대여소-일 {(te_def>0).sum():,})")
        scores = {
            "pressure": tr_hit / ntr,
            "mean_net": tr_net / ntr,
            "mean_def": tr_def_mean,
            "oracle": te_def.mean(1),
            "busy_vol": tr_vol,    # 이용량(대여+반납) 상위 = '그냥 붐비는 곳'
            "busy_rent": tr_rent,  # 대여 건수 상위
        }

        def cover(top, alloc):
            # top: 대여소 인덱스, alloc: 대여소별 배치 대수 → 검증 기간 일평균 덮은 양
            got = np.minimum(alloc[:, None], te_def[top]).sum(0)
            return got.mean()

        print("| 방법 | " + " | ".join(f"C={C},K={K}" for C in CAPS for K in KS) + " |")
        print("|---|" + "---|" * (len(CAPS) * len(KS)))
        res = {}
        for name in ["pressure", "mean_net", "mean_def", "mean_def_prop", "busy_vol", "busy_rent", "random", "oracle"]:
            cells = []
            for C in CAPS:
                for K in KS:
                    if name == "random":
                        v = np.mean([cover(np.array(rng.sample(list(elig), K)), np.full(K, C / K))
                                     for _ in range(200)])
                    else:
                        sc = scores["mean_def" if name == "mean_def_prop" else name]
                        top = elig[np.argsort(-sc[elig], kind="stable")[:K]]
                        if name == "mean_def_prop":
                            w = sc[top]; alloc = C * w / w.sum() if w.sum() else np.full(K, C / K)
                        else:
                            alloc = np.full(K, C / K)
                        v = cover(top, alloc)
                    res[(name, C, K)] = v
                    cells.append(f"{v:.1f} ({v/C:.0%})")
            print(f"| {name} | " + " | ".join(cells) + " |")
        daily = total / len(te_days)
        print(f"- 하루 전체 부족량 대비: 트럭 1대(C=40,K=10) pressure {res[('pressure',40,10)]/daily:.1%}, "
              f"mean_def {res[('mean_def',40,10)]/daily:.1%}, random {res[('random',40,10)]/daily:.1%}, "
              f"oracle {res[('oracle',40,10)]/daily:.1%}")
        # 부족이 상위에 얼마나 몰렸나: 검증 기간 부족량 상위 몇 % 대여소가 절반을 차지하나
        s = np.sort(te_def.sum(1))[::-1]; cs = np.cumsum(s) / max(s.sum(), 1)
        k50 = int(np.searchsorted(cs, 0.5)) + 1
        print(f"- 부족량 절반을 차지하는 대여소 수: {k50}곳 (부족>0 대여소 {(s>0).sum()}곳 중)")
        if B == 3:  # 몇 대 넘게 실으면 남는가 (C=40,K=10 기준, 배치 대수 중 쓰이지 않은 비율)
            top = elig[np.argsort(-scores["mean_def"][elig], kind="stable")[:10]]
            got = np.minimum(4, te_def[top]).sum(0).mean()
            print(f"- mean_def 상위 10곳에 4대씩: 실은 40대 중 평균 {got:.1f}대가 부족을 덮고 "
                  f"{40-got:.1f}대는 그 구간에 필요 없었음")


for b, (h0, h1) in BANDS.items():
    run(b, h0, h1)


# 규모 곡선: 대여소당 4대씩, 트럭 적재 40대 단위로 늘릴 때 하루 부족량(B=3)을 얼마나 덮나 (mean_def 순위)
def scale_curve(band, h0, h1, B=3, per=4):
    rows = band_peaks(h0, h1)
    sids = sorted({r[0] for r in rows}); ix = {s: i for i, s in enumerate(sids)}
    te_days = sorted({r[1] for r in rows if r[2] in (9, 10)}); tdi = {d: i for i, d in enumerate(te_days)}
    n = len(sids); tr_sum = np.zeros(n); tr_vol = np.zeros(n)
    te = np.zeros((n, len(te_days)))
    for sid, d, mo, peak, net, vol in rows:
        i = ix[sid]
        if mo <= 8 or mo == 12:
            tr_sum[i] += max(0, peak - B); tr_vol[i] += vol
        elif mo in (9, 10):
            te[i, tdi[d]] = max(0, peak - B)
    elig = np.where(tr_vol >= MIN_VOL)[0]
    order = elig[np.argsort(-tr_sum[elig], kind="stable")]
    daily = te.sum(0).mean()
    print(f"\n## 규모 곡선 {band} (B={B}, 대여소당 {per}대, 하루 부족량 {daily:,.0f}대)")
    print("| 트럭(40대) | 대여소 수 | 덮은 양/일 | 하루 부족량 대비 | 실은 대수 중 쓰인 비율 |")
    print("|---|---|---|---|---|")
    for trucks in (1, 2, 3, 5, 10):
        K = trucks * 40 // per
        got = np.minimum(per, te[order[:K]]).sum(0).mean()
        print(f"| {trucks} | {K} | {got:.1f} | {got/daily:.1%} | {got/(K*per):.0%} |")


for b, (h0, h1) in BANDS.items():
    scale_curve(b, h0, h1)
