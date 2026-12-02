"""내일(또는 지정한 평일) 구간 시작 전 재배치 배치 목록 — 실험 17·18.

방법
- 대여소별 평일 하루 부족량 분포: deficit = max(0, 구간 누적 순유출 최댓값 - B), B=3대(실험 17).
- 날씨: Open-Meteo Forecast API로 그날 구간 시각의 예보(강수·기온)를 1회 받아 weather_factor 배수 f를 구한다.
  부족량이 수요에 비례한다고 보고 과거 부족량에 f를 곱한다(가정).
- 배분: 트럭 적재 C대를 1대씩, '그 대여소에 k번째 자전거가 필요했던 날의 비율'이 가장 큰 곳에 준다(탐욕).
  이 비율이 곧 그 자전거가 부족을 덮을 기대값이라 C대 기대 덮음을 최대로 하는 배분이다.
반환은 대여소 단위 집계뿐이며, 이용 200건 미만 대여소는 제외한다(규칙 9). 예보는 저장하지 않는다.
Weather data by Open-Meteo.com (CC BY 4.0).
"""
import json
import os
import urllib.parse
import urllib.request
from datetime import date, datetime, timedelta

import duckdb
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BANDS = {"출근": (7, 9), "퇴근": (15, 18)}
B0, MIN_VOL, CAP, MAX_SHOW = 3, 200, 10, 20
LAT, LON = 36.35, 127.385
_cache = {}


def deficits(band, B=B0, months=None, con=None):
    """평일 대여소×날짜 부족량 행렬. months가 주어지면 그 달만. 반환: sids, days, mat, vol"""
    h0, h1 = BANDS[band]
    con = con or duckdb.connect(os.path.join(ROOT, "data", "processed", "tashu.duckdb"), read_only=True)
    mfilter = f"AND month(d) IN ({','.join(map(str, months))})" if months else ""
    rows = con.execute(f"""
    WITH x AS (SELECT sid, d, rentals + returns vol,
                 sum(rentals - returns) OVER (PARTITION BY sid, d ORDER BY h) cum
               FROM flows WHERE h BETWEEN {h0} AND {h1} AND dayofweek(d) BETWEEN 1 AND 5 {mfilter})
    SELECT sid, d, greatest(0, max(cum) - {B}), sum(vol) FROM x GROUP BY sid, d""").fetchall()
    sids = sorted({r[0] for r in rows}); days = sorted({r[1] for r in rows})
    si = {s: i for i, s in enumerate(sids)}; di = {d: i for i, d in enumerate(days)}
    mat = np.zeros((len(sids), len(days))); vol = np.zeros(len(sids))
    for s, d, v, u in rows:
        mat[si[s], di[d]] = v; vol[si[s]] += u
    return sids, days, mat, vol


def allocate(mat, C, f=1.0, cap=CAP, elig=None):
    """C대를 탐욕 배분. 반환: 대여소별 대수 배열, 기대 덮음 합."""
    n = mat.shape[0]
    adj = mat * f
    # need[s, k] = k+1번째 자전거가 필요했던 날의 비율
    need = np.stack([(adj >= k + 1).mean(1) for k in range(cap)], 1)
    if elig is not None:
        mask = np.zeros(n, bool); mask[elig] = True; need[~mask] = 0
    alloc = np.zeros(n, int); exp = 0.0
    for _ in range(int(C)):
        cand = need[np.arange(n), np.minimum(alloc, cap - 1)] * (alloc < cap)
        s = int(np.argmax(cand))
        if cand[s] <= 0:
            break
        exp += cand[s]; alloc[s] += 1
    return alloc, exp


def forecast(day, h0, h1):
    """대전 한 지점 시간별 예보(1회 호출). 실패하면 None."""
    key = (day.isoformat(), h0, h1)
    if key in _cache:
        return _cache[key]
    q = urllib.parse.urlencode({"latitude": LAT, "longitude": LON, "hourly": "precipitation,temperature_2m",
                                "timezone": "Asia/Seoul", "start_date": day.isoformat(), "end_date": day.isoformat()})
    try:
        with urllib.request.urlopen(f"https://api.open-meteo.com/v1/forecast?{q}", timeout=10) as r:
            h = json.load(r)["hourly"]
    except Exception as e:  # 네트워크·범위 밖 날짜 등
        _cache[key] = None
        return None
    idx = [i for i, t in enumerate(h["time"]) if h0 <= int(t[11:13]) <= h1]
    out = {"최대시간강수mm": max(h["precipitation"][i] or 0 for i in idx),
           "평균기온C": round(sum(h["temperature_2m"][i] for i in idx) / len(idx), 1)}
    _cache[key] = out
    return out


def _next_weekday(d):
    d += timedelta(days=1)
    while d.weekday() >= 5:
        d += timedelta(days=1)
    return d


def plan_tomorrow(band: str = "출근", trucks: int = 1, per_truck: int = 40, date_str: str = ""):
    from agent_tools import weather_factor  # 실험 04 배수를 그대로 쓴다
    if band not in BANDS:
        raise ValueError(f"band는 {list(BANDS)} 중 하나여야 합니다.")
    trucks = max(1, min(int(trucks), 10)); per_truck = max(1, min(int(per_truck), 60))
    day = datetime.strptime(date_str, "%Y-%m-%d").date() if date_str else _next_weekday(date.today())
    h0, h1 = BANDS[band]
    if band not in _cache:
        sids, _, mat, vol = deficits(band)
        meta = {r[0]: r[1] for r in duckdb.connect(os.path.join(ROOT, "data", "processed", "tashu.duckdb"),
                                                    read_only=True).execute("SELECT id, name FROM stations").fetchall()}
        elig = np.where((vol >= MIN_VOL) & np.array([s in meta for s in sids]))[0]
        _cache[band] = (sids, mat, elig, meta)
    sids, mat, elig, meta = _cache[band]
    fc = forecast(day, h0, h1)
    if fc:
        f = weather_factor(precip_mm=fc["최대시간강수mm"], temp_c=fc["평균기온C"])["배수"]
        wnote = f"예보(대전 한 지점) 구간 최대 시간강수 {fc['최대시간강수mm']}mm, 평균기온 {fc['평균기온C']}°C → 수요 배수 {f}"
    else:
        f = 1.0
        wnote = "예보를 받지 못해(범위 밖 날짜·네트워크) 날씨를 반영하지 않았다(배수 1.0)"
    C = trucks * per_truck
    alloc, exp = allocate(mat, C, f, elig=elig)
    _, exp_eq = allocate(mat, C, 1.0, elig=elig)
    order = [i for i in np.argsort(-alloc, kind="stable") if alloc[i] > 0]
    daily_total = (mat[elig] * f).mean(1).sum()
    return {
        "대상일": f"{day.isoformat()} ({'월화수목금토일'[day.weekday()]})",
        "구간": f"{band}({h0}~{h1}시) 시작 전 배치",
        "주의": ("주말·공휴일은 평일 기록 기준이라 맞지 않는다. " if day.weekday() >= 5 else "")
                + "공휴일은 구분하지 않았다.",
        "날씨": wnote,
        "트럭": f"{trucks}대 × {per_truck}대 = {C}대",
        "배치": [{"순위": r + 1, "대여소": meta[sids[i]], "대수": int(alloc[i])} for r, i in enumerate(order[:MAX_SHOW])],
        "배치대여소수": len(order),
        "배치합계": int(alloc.sum()),
        "목록밖": (f"{len(order) - MAX_SHOW}곳 {int(alloc[order[MAX_SHOW:]].sum())}대" if len(order) > MAX_SHOW else "없음"),
        "기대덮는부족량": round(float(exp), 1),
        "실은대수중쓰일비율": f"{exp / C:.0%}" if C else "-",
        "날씨미반영시기대": round(float(exp_eq), 1),
        "하루전체부족량추정": int(round(daily_total)),
        "가정": (f"부족량 = 구간 누적 순유출 최댓값 − 시작 재고 {B0}대(가정). 과거 평일 하루 부족량 분포(2025-12~2026-10)에 "
                 "날씨 배수를 곱했다(부족이 수요에 비례한다는 가정). 배수는 한남대 캠퍼스 기준 추정. 관측 대여 기준이라 "
                 "못 빌린 수요는 빠져 있다. 수거처(과잉 대여소)·이동 시간은 반영하지 않았다(suggest_moves 참고)."),
        "출처": "Weather data by Open-Meteo.com (CC BY 4.0), https://open-meteo.com/",
    }


if __name__ == "__main__":
    import sys
    sys.stdout.reconfigure(encoding="utf-8")
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    print(json.dumps(plan_tomorrow(*(sys.argv[1:2] or ["출근"])), ensure_ascii=False, indent=1))
