# 밸런스 점검. 게임 실행 파일을 여러 개 동시에 띄워 첫 밤부터 끝까지 플레이하고 결과를 모은다. 규칙은 게임 것을 그대로 쓴다.
# 실행: python balance.py 조각수 조각당판수 [방식 번호...]   표만 바꿨을 때는 다시 빌드하지 않아도 된다.
import sys, os, subprocess, tempfile, pathlib, collections
from concurrent.futures import ThreadPoolExecutor
R = pathlib.Path(__file__).resolve().parents[1]; parts, games = int(sys.argv[1]), int(sys.argv[2]); styles = [int(x) for x in sys.argv[3:]] or range(9)
tmp = pathlib.Path(tempfile.mkdtemp()); env = dict(os.environ); env.setdefault('TABLES', str(R / 'Assets/Resources/tables'))
def run(j):
    k, p = j; f = tmp / f'{k}_{p}.txt'
    subprocess.run([str(R / 'Build/Astera/Astera.exe'), '-batchmode', '-nographics', '-logFile', str(f) + '.log', '-balance', str(f), str(k), str(1 + p * games), str(games)], env=env, timeout=600)
    if not f.exists(): sys.exit('실패: ' + pathlib.Path(str(f) + '.log').read_text(encoding='utf-8', errors='replace')[-1500:])
    return k, f.read_text(encoding='utf-8')
got = collections.defaultdict(list)
with ThreadPoolExecutor(int(os.environ.get('JOBS', 12))) as ex:
    for k, t in ex.map(run, [(k, p) for p in range(parts) for k in styles]): got[k].append(t)
for k in styles:
    s = collections.defaultdict(lambda: collections.defaultdict(lambda: [0] * 5)); g = [0] * 3
    for t in got[k]:
        for l in t.strip().split('\n'):
            c = l.split('\t')
            if c[0] == '방식': name = c[1]
            elif c[0] == '판': g = [a + int(b) for a, b in zip(g, c[1:])]
            else:
                for i, v in enumerate(c[2:]): s[c[0]][c[1]][i] += float(v)
    print(f'{name}: 45밤 안에 끝까지 {100 * g[1] / g[0]:.0f}%, 평균 {g[2] / g[0]:.1f}밤 ({g[0]}판)')
    print('  첫 도전 승률 ' + ' | '.join(f'{n} {100 * v[2] / min(g[0], v[0]):.0f}% Lv{v[3] / v[0]:.1f} {v[4] / max(1, v[1]):.1f}R' for n, v in s['밤'].items() if v[0]))
    if k in (1, 2, 8):
        m = s['막음']; tot = sum(v[0] for v in m.values()) or 1; print(f"  카이엔이 대신 맞은 피해 {100 * m['막음'][0] / tot:.0f}% (적이 준 피해 중)")
        for t in ('피해', '행동', '약속'):
            tot = sum(v[0] for v in s[t].values()); print(f'  {t} ' + ' / '.join(f'{n} {100 * v[0] / tot:.0f}%' + (f'(성공 {100 * s["지킴"][n][0] / v[0]:.0f}%)' if t == '약속' else '') for n, v in sorted(s[t].items(), key=lambda x: -x[1][0])))
