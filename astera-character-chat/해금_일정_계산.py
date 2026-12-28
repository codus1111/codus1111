# 유저 유형마다 무엇이 며칠째에 열리는지 계산한다. 점수, 단계, 조건은 프로토타입 코드에서 읽으므로 코드를 고치면 표도 따라 바뀐다.
# 실행: python 해금_일정_계산.py
import pathlib, re
R = pathlib.Path(__file__).resolve().parent / 'proto'
html, chars, story = [(R / f).read_text(encoding='utf-8') for f in ('index.html', 'characters.js', 'story.js')]
STAGE = [int(x) for x in re.findall(r'min:\s*(\d+)', re.search(r'const STAGES = \[(.*?)\];', chars, re.S)[1])]
rule = {k: int(v) for k, v in re.findall(r'(\w+):(\d+)', re.search(r'const RULE = \{(.*?)\}', html)[1])}
EPS = [(t, {k: int(v) for k, v in re.findall(r'(\w+): (\d)', n)}) for t, n in re.findall(r"id: '\w+', title: '([^']+)'[^\n]*?need: \{([^}]*)\}", story)]
FINALE = int(re.search(r'needPairs: (\d)', story)[1]); DAILY = len(re.findall(r"id: 'd\d+'", story))
PAIRS = [('serafin', 'kaien'), ('noel', 'iris')]; NAME = dict(serafin='세라핀', kaien='카이엔', noel='노엘', iris='이리스')
assert 'x.need && (S.seenEp' in html, '1부 마지막 화가 세는 이야기가 바뀌었습니다'; SEE = int(re.search(r'seenN >= (\d)', html)[1])   # 1부 마지막 화는 need가 있는 이야기(EPS)를 몇 개 봐야 열린다
assert 'some(c => c.stage >= 2)' in html and 'm].stage >= 1)' in html, '단톡 조건이 바뀌었습니다. new()도 고치세요'
assert len(STAGE) == 5 and len(EPS) >= 10 and DAILY, '코드에서 조건을 읽지 못했습니다'
def day(turns): return rule['firstOfDay'] + min(rule['dailyTurnCap'], rule['perTurn'] * turns)   # 보너스를 뺀 하루 점수
USERS = {'최애 한 명 (세라핀, 하루 10턴)': {'serafin': 10}, '같은 조 두 명 (각 10턴)': {'serafin': 10, 'kaien': 10}, '다른 조 두 명 (각 10턴)': {'serafin': 10, 'noel': 10}, '네 명 고르게 (각 5턴)': dict.fromkeys(NAME, 5)}
now = lambda s: all(max(s[m] for m in p) >= 2 for p in PAIRS)
new = lambda s: now(s) or max(s.values()) >= 2 or all(max(s[m] for m in p) >= 1 for p in PAIRS)
for who, turns in USERS.items():
    aff = dict.fromkeys(NAME, 0); seen = set(); quiet = []; print(f'\n■ {who}')
    for d in range(1, 22):
        for c, t in turns.items(): aff[c] += day(t)
        s = {c: max(i for i, m in enumerate(STAGE) if a >= m) for c, a in aff.items()}
        got = [f'{NAME[c]} {i + 1}단계 이야기' for c in turns for i in range(1, s[c] + 1)] + [t for t, n in EPS if all(s[c] >= v for c, v in n.items())]
        if now(s): got.append('단톡(전 조건)')
        if new(s): got.append('단톡')
        if all(max(s[m] for m in p) >= FINALE for p in PAIRS) and sum(g in dict(EPS) for g in got) >= SEE: got.append('1부 마지막 화')
        fresh = [g for g in got if g not in seen]; seen.update(fresh)
        if fresh: print(f'  {d}일째: ' + ', '.join(fresh))
        else: quiet.append(d)
    print(f'  새로 열리는 이야기가 없는 날(첫 7일): {[d for d in quiet if d <= 7]}   21일 안에 안 열림: ' + (', '.join([t for t, n in EPS if t not in seen] + [x for x in ('단톡(전 조건)', '단톡', '1부 마지막 화') if x not in seen]) or '없음'))
print(f'\n매일 열리는 일상: {DAILY}편. 단계 점수 {STAGE}')
