# 플레이 테스트 기록 분석. 테스터마다 받은 플레이기록 폴더의 .tsv 를 모아 가설별 숫자를 낸다.
# 실행: python playlog.py 기록폴더 [기록폴더 ...]   (폴더 하나가 테스터 한 명)
import sys, csv, pathlib, collections

def load(folder):
    rows = []
    for f in sorted(pathlib.Path(folder).glob('*.tsv')):
        with open(f, encoding='utf-8-sig', newline='') as h:
            for r in csv.reader(h, delimiter='\t'):
                if r and r[0] != '시각': rows.append(r + [''] * (9 - len(r)))
    return rows

def battles(rows):
    """'끝' 줄까지를 전투 하나로 묶고, 그 안을 라운드별로 나눈다."""
    out, cur = [], []
    for r in rows:
        cur.append(r)
        if r[4] == '끝': out.append(cur); cur = []
    return out

def pct(a, b): return f'{100 * a / b:.0f}% ({a}/{b})' if b else '- (0)'

def report(name, rows):
    bs = battles(rows); print(f'\n== {name}: 전투 {len(bs)}번')
    c = collections.Counter()
    for b in bs:
        end = b[-1]; c['결과 ' + end[5]] += 1
        if end[8] == '다시': c['다시 나간 밤'] += 1; c['다시 나간 밤 별 셋'] += end[6] == '★★★'
        rounds = collections.defaultdict(list)
        for r in b[:-1]: rounds[r[3]].append(r)
        for rs in rounds.values():
            kind = lambda k: [r for r in rs if r[4] == k]
            acts, intents = kind('행동'), kind('의도')
            for p in kind('약속'): c['라운드'] += 1; c['약속 안 함'] += p[5] == '없음'
            for j in kind('판정'): c['판정 ' + j[5]] += 1
            # 순서: 새벽 가르기를 그로기인 적에게 썼나
            for a in acts:
                if a[6] == '새벽 가르기': c['새벽 가르기'] += 1; c['새벽 가르기 그로기'] += a[8] == '그로기'
            # 표식: 표식이 있는 라운드에 파수를 공격했나
            if kind('표식'):
                c['표식 라운드'] += 1; c['표식 라운드 파수 공격'] += any(a[7].startswith('마탑 파수') for a in acts)
            # 감찰 기록: 쓴 뒤 같은 라운드에 동료가 같은 대상을 쳤나
            for i, a in enumerate(acts):
                if a[6] == '감찰 기록':
                    c['감찰 기록'] += 1; c['감찰 기록 뒤 같은 대상 공격'] += any(x[7] == a[7] for x in acts[i + 1:])
            # 카이엔: 동료를 노린 큰 공격(200% 이상)을 막았나
            guards = {a[7] for a in acts if a[6] == '대신 맞을게'}
            for t in intents:
                if t[7] not in ('카이엔', '전체') and float(t[8] or 0) >= 2:
                    c['큰 공격'] += 1; c['큰 공격 막음'] += t[7] in guards
                    if t[6] == '강제 계약': c['강제 계약'] += 1; c['강제 계약 막음'] += t[7] in guards
    print('  결과', {k[3:]: v for k, v in c.items() if k.startswith('결과 ')})
    print('  약속을 안 한 라운드', pct(c['약속 안 함'], c['라운드']), '/ 지킨 판정', pct(c['판정 지킴'], c['판정 지킴'] + c['판정 깸']))
    print('  [순서] 새벽 가르기를 그로기인 적에게', pct(c['새벽 가르기 그로기'], c['새벽 가르기']))
    print('  [표식] 표식이 있는 라운드에 파수를 공격', pct(c['표식 라운드 파수 공격'], c['표식 라운드']))
    print('  [감찰] 감찰 기록 뒤 같은 라운드에 같은 대상을 공격', pct(c['감찰 기록 뒤 같은 대상 공격'], c['감찰 기록']))
    print('  [카이엔] 동료를 노린 큰 공격을 막음', pct(c['큰 공격 막음'], c['큰 공격']), '/ 강제 계약', pct(c['강제 계약 막음'], c['강제 계약']))
    print('  [별] 이미 지킨 밤에 다시 나감', c['다시 나간 밤'], '번, 그중 별 셋', c['다시 나간 밤 별 셋'], '번')

everyone = []
for folder in sys.argv[1:]:
    rows = load(folder); everyone += rows; report(pathlib.Path(folder).name, rows)
if len(sys.argv) > 2: report('모두', everyone)
