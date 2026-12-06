// 아스테라 서버 함수: 입력 검사 → 안전 검사 → 프롬프트 조립 → 모델 호출
import { buildSystemPrompt, SHEETS } from "./prompt.ts";
import { generate as gen, lastModel, type Turn } from "./providers.ts";

const CORS = {
  "Access-Control-Allow-Origin": Deno.env.get("ALLOWED_ORIGIN") ?? "*",
  "Access-Control-Allow-Headers": "authorization, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};
const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { ...CORS, "Content-Type": "application/json" } });

// 맥락 판단(위기·폭언·차단·유행어)은 context.js — 브라우저(proto/context.js)와 같은 파일
import "./context.js";
// deno-lint-ignore no-explicit-any
const AC = (globalThis as any).AsteraContext;
const RANK: Record<string, number> = { none: 0, check: 1, crisis: 2 };

// 반복 검사: 공백·문장부호를 뺀 글자 2개 묶음이 60% 넘게 겹치면 같은 말로 봄
function similar(a: string, b: string): boolean {
  const n = (x: string) => x.replace(/[\s.,!?…~"'()·]/g, "");
  const x = n(a), y = n(b);
  if (!x || !y) return false;
  if (x === y || (x.length > 6 && (x.includes(y) || y.includes(x)))) return true;
  const grams = (s: string) => new Set(Array.from({ length: Math.max(0, s.length - 1) }, (_, i) => s.slice(i, i + 2)));
  const gx = grams(x), gy = grams(y);
  if (Math.min(gx.size, gy.size) < 4) return false; // 아주 짧은 말은 완전히 같을 때만 반복으로 봄
  let common = 0; gx.forEach((g) => { if (gy.has(g)) common++; });
  return common / Math.min(gx.size || 1, gy.size || 1) > 0.6;
}

// 아주 단순한 속도 제한 (인스턴스별, 분당 20회)
const hits = new Map<string, number[]>();
function limited(ip: string): boolean {
  const now = Date.now();
  const list = (hits.get(ip) ?? []).filter((t) => now - t < 60_000);
  list.push(now);
  hits.set(ip, list);
  return list.length > 20;
}

Deno.serve(async (req) => {
  if (req.method === "OPTIONS") return new Response("ok", { headers: CORS });
  if (req.method !== "POST") return json({ error: "POST only" }, 405);
  const ip = req.headers.get("x-forwarded-for")?.split(",")[0] ?? "unknown";
  if (limited(ip)) return json({ error: "잠시 후 다시 시도해 주세요" }, 429);

  let body: Record<string, unknown>;
  try { body = await req.json(); } catch { return json({ error: "잘못된 요청" }, 400); }

  const id = String(body.character ?? "");
  const stage = Number(body.stage);
  const text = String(body.text ?? "").trim().slice(0, 300);
  const mainProgress = Number(body.mainProgress) === 1 ? 1 : 0;
  if (!SHEETS[id] || !Number.isInteger(stage) || stage < 0 || stage > 4 || !text) return json({ error: "잘못된 요청" }, 400);

  // 점검용: dev 요청에 probe:"fallback"이면 대체 모델만 써 본다
  const onlyFallback = !!body.dev && body.probe === "fallback";
  const generate = (sys: string, h: Turn[], t: string) => gen(sys, h, t, onlyFallback);
  const history: Turn[] = (Array.isArray(body.history) ? body.history : []).slice(-60)
    .filter((t: { role?: string; text?: string }) => (t.role === "user" || t.role === "char") && typeof t.text === "string")
    .map((t: { role: "user" | "char"; text: string }) => ({ role: t.role, text: t.text.slice(0, 300) }));
  const memory: string[] = (Array.isArray(body.memory) ? body.memory : []).slice(-10)
    .filter((m: unknown) => typeof m === "string").map((m: string) => m.slice(0, 50));

  // 단어가 아니라 맥락으로: 차단·폭언은 고정 대사로 바로 답하고, 위기·애매함은 AI에게 지시를 붙여 보낸다
  const ctx = AC.analyze(text, String(body.lastRisk ?? "none"));
  if (ctx.risk === "block" || ctx.risk === "abuse") {
    return json({ bubbles: AC.LINES[ctx.risk][id], liked: false, recalled: false, memory: [], flagged: true, emotion: ctx.risk === "block" ? "flustered" : "normal", suggestions: [], risk: ctx.risk === "abuse" ? "abuse" : "none" });
  }
  const careFallback = () => json({ bubbles: AC.LINES[ctx.risk][id], liked: false, recalled: false, memory: [], flagged: false, emotion: "normal", suggestions: [], risk: ctx.risk });
  // 분명한 위기는 AI에게 맡기지 않고 미리 검토한 고정 대사로 답한다 (중요한 장면은 고정, 일상은 AI)
  // 위기와 확인 질문은 검토한 고정 대사로 (확인 질문이 늘 "진짜 힘든 거야?"형이어야 다음 "응"의 뜻이 하나로 정해짐)
  if (ctx.risk === "crisis" || ctx.risk === "check") return careFallback();

  try {
    const u = (body.user && typeof body.user === "object") ? body.user as Record<string, unknown> : {};
    const user = { name: String(u.name ?? "").trim().slice(0, 12), about: String(u.about ?? "").trim().slice(0, 40), tone: u.tone === "friend" ? "friend" : "flutter", gender: u.gender === "female" || u.gender === "male" ? u.gender : "" };
    const episodes: string[] = (Array.isArray(body.episodes) ? body.episodes : []).slice(0, 8).map((t) => String(t).slice(0, 30));
    // 장면 카드(C-11)와 유저 행동(C-12): 지금 어디서 어떤 상태로 대화하는지, 괄호는 유저의 행동
    const sc = (body.scene && typeof body.scene === "object") ? body.scene as Record<string, unknown> : null;
    const sceneNote = (sc ? `

[지금 장면] ${String(sc.time ?? "").slice(0, 20)} · ${String(sc.place ?? "").slice(0, 30)}. ${String(sc.text ?? "").slice(0, 200)}
- ${sc.mode === "meet" ? "계약자와 이 장소에서 마주 보고 있다. 말풍선은 입으로 하는 말이라 타이핑 오타 같은 메신저 말버릇은 쓰지 않는다. 말풍선 안에 괄호로 짧은 행동을 넣어도 된다.\n- [중요] 이 장소를 떠나 다른 곳으로 함께 가지 않고, 다른 데 가자고 먼저 제안하지도 않는다(밥·산책은 '다음에' 정도로만). 유저가 다른 데 가자고 하면 캐릭터다운 이유로 '다음에'로 미루고 지금 이 자리를 즐긴다. '끝나고 ~ 가자', '이따 ~ 먹으러 가자'처럼 이 장면이 끝난 뒤 바로 이어서 함께 가자는 제안도 같다. '가자', '따라갈게', '찜해 둬'처럼 받아들이지 말고, 반가운 마음만 보인 뒤 '오늘은 ~라서, 다음에'로 미룬다." : "떨어져 있고 메신저로 주고받는 중이다. 같은 공간에 있는 것처럼 행동하지 않는다."}` : "")
      + (!sc || sc.mode !== "meet" ? "\n- [중요] 지금은 만날 수 없다. 유저가 근처라거나 지금 보자고 해도 '나갈게', '기다려', '문 앞으로 갈게'처럼 만나러 가지 않는다. 앞선 대화에서 나가겠다고 했더라도 캐릭터다운 이유(근무·정리·시간)로 오늘은 못 나가게 됐다고 말하고, 아쉬움이나 다음을 기약하는 마음만 남긴다. 만남은 앱이 장면을 바꿀 때만 일어난다." : "")
      + (sc && sc.mode === "meet"
        ? "\n- 유저 메시지의 괄호 ( ) 안은 유저의 행동이다. 말과 함께 행동에도 자연스럽게 반응한다."
        : "\n- 유저 메시지의 괄호 ( ) 안은 유저가 메신저에 글로 적어 보낸 몸짓이다(예: (끄덕), (한숨), (이불 속으로 숨음)). 직접 본 게 아니라 글로 읽은 것이니 '한숨은 왜 쉬어', '끄덕이긴'처럼 읽은 표현에 말로 반응한다. 너는 괄호 행동을 쓰지 않고, 필요하면 짧은 소리나 말로 돌려준다(예: '탁.', '…토닥토닥.').");
    // 오랜만에 돌아온 날: 캐릭터가 이미 '오랜만' 인사를 보냈으니, 같은 말을 반복하지 않고 그동안의 안부로 잇는다
    const away = Math.min(365, Math.max(0, Math.floor(Number(body.away) || 0)));
    const promise = typeof body.promise === "string" ? body.promise.replace(/["\n]/g, "").slice(0, 30) : "";
    const promiseNote = promise ? `\n\n[약속 확인] 계약자는 어제 "${promise}"라고 말했고, 너는 오늘 아침 그 약속을 했는지 먼저 물었다. 지금 계약자의 말은 그 질문에 대한 답일 가능성이 크다. 했다면 캐릭터답게 칭찬하거나 반가워하고 어땠는지 묻는다. 못 했다면 탓하지 말고 가볍게 넘기거나 다음을 기약한다. 같은 질문을 다시 하지 않는다.` : "";
    // 오늘 대화를 연 장면 (예: "저녁 8시, 동네 체육관…"). 장소·시간대를 거기에 맞춘다
    const now = !sc && typeof body.now === "string" ? body.now.replace(/["\n]/g, "").slice(0, 80) : "";
    const nowNote = now ? `\n\n[오늘 장면] ${now} 너는 지금 이 장면 속에서 메신저로 이야기하고 있다. 시간대와 장소를 이에 맞추되, 장면을 매번 다시 설명하지는 않는다.` : "";
    const awayNote = away >= 2 ? `\n\n[상황] 계약자가 ${away}일 만에 연락했다. 너는 방금 오랜만이라는 인사를 이미 보냈다. 같은 인사를 반복하지 말고, 그동안 어떻게 지냈는지 궁금해하거나 네 쪽에서 있었던 일을 짧게 전하며 자연스럽게 잇는다. 비운 걸 탓하지 않는다.` : "";
    // 대화 기록·기억이 없으면 첫 대화임을 맨 끝에 적어, "몇 번이나 말했잖아" 같은 없던 일을 막는다 (규칙의 위치 원칙)
    const firstNote = !history.length && !memory.length ? `

[상황] 이 계약자와의 첫 대화다. 계약자에게서 무엇을 듣는 것도, 무엇을 말해 주는 것도 이번이 처음이다. 계약자의 말은 모두 처음 듣는 말처럼 반응한다.` : "";
    // 이름을 부르지 않는 단계인데 유저가 이름을 알려 주면, 모델이 그대로 따라 부르기 쉽다 → 끝에 지시를 붙이고, 생성 뒤에도 한 번 더 막는다
    const addr = SHEETS[id].address[stage];
    const nameStage = /유저 이름|○○/.test(addr);
    const addrWord = addr.replace(/\(.*\)/, "").trim();
    const told = text.match(/(?:^|\s)(?:나|난|저|전|저는|제 이름은|내 이름은)\s*([가-힣]{2,4}?)(?:이야|야|이에요|예요|입니다|이라고|라고)/);
    const names = nameStage ? [] : [user.name, /안녕|반가|이름|처음/.test(text) ? told?.[1] ?? "" : ""].filter((n) => n.length >= 2);
    const nameNote = names.length ? `\n\n[호칭 주의] 유저가 알려 준 이름(${names.join(", ")})은 들었다는 반응을 캐릭터답게 짧게 하고(기억해 두겠다는 식) 기억해 둔다. 다만 이번 단계에서는 그 이름으로 부르지 않고 유저를 "${addrWord}"(이)라고 부른다. 계약자는 유저다. 너 자신을 계약자라고 하지 않는다.` : "";
    const system = buildSystemPrompt(id, stage, memory, mainProgress, user, episodes, AC.promptNote(ctx, id) + sceneNote + firstNote + nameNote + awayNote + promiseNote + nowNote);
    const said = history.filter((t) => t.role === "char").map((t) => t.text);
    let reply = await generate(system, history, text).catch(() => generate(system, history, text)); // 일시 오류면 한 번 더
    let fresh = reply.bubbles.filter((b) => !said.some((s) => similar(b, s)));
    if (fresh.length < Math.ceil(reply.bubbles.length / 2)) {
      // 절반 넘게 이미 한 말이면, 반복한 문장을 알려 주고 한 번만 다시 생성
      const dup = reply.bubbles.filter((b) => !fresh.includes(b)).join(" / ");
      reply = await generate(system + `\n\n[주의] 방금 "${dup}"처럼 이미 한 말을 반복했다. 완전히 다른 문장과 소재로 대화를 앞으로 진행하라.`, history, text);
      fresh = reply.bubbles.filter((b) => !said.some((s) => similar(b, s)));
    }
    if (fresh.length) reply.bubbles = fresh;
    if (!reply.bubbles.length) throw new Error("빈 응답");
    // 메신저에서는 괄호 행동이 상대에게 안 보이므로 지움 (괄호만 있던 말풍선은 빠짐, 다 빠지면 그대로)
    if (!(sc && sc.mode === "meet")) {
      const noAct = reply.bubbles.map((b) => b.replace(/\s*\([^()]{1,30}\)\s*/g, " ").trim()).filter((b) => b.replace(/[.…\s]/g, "").length > 0);
      if (noAct.length) reply.bubbles = noAct;
    }
    // 정체를 드러내는 말(AI 등)이나 아직 부르면 안 되는 이름이 나오면 한 번만 다시 생성
    const META = /AI|인공지능|프롬프트|언어\s?모델|(이번|다음|지금|[1-5])\s?단계|규칙상|규칙이라|호칭 규칙/i;
    // 이름을 '부르는' 꼴만 막는다 (하린 님, 하린 씨, 하린아, 하린, …). "하린이라는 이름" 같은 언급은 둔다
    const callRe = (n: string) => new RegExp(n + "(?:\\s*(?:님|씨)|아(?![가-힣])|야(?![가-힣])|\\s*,)(?!\\s*이?라(?:고|는|니|구))", "g");
    // "하린 님이라고 불러야겠네", "하린이라고 부를게"처럼 이름으로 부르겠다고 하는 말도 막는다 (단순히 이름을 확인하는 말은 둔다)
    const willCall = (n: string) => new RegExp(n + "[^.?!]{0,8}(?:불러야|불러야겠|부를게|부를래|부르면 되|불러도 되|불러 줄게|부르기로)");
    const badName = (b: string) => names.some((n) => callRe(n).test(b) || willCall(n).test(b));
    const PAST = /몇\s?번|자꾸|아까|전에도|했잖아|말했지|또 (그|물|묻)/;
    const badPast = (b: string) => !!firstNote && PAST.test(b);
    // 만날 수 없는 상황에서 곧 만날 것처럼 받는 말 ("기다릴 테니까 빨리 와")
    const MEET = /기다릴게|기다릴 테니|기다리고 있을게|빨리 와|얼른 와|어서 와|지금 나갈게|바로 나갈게|문 앞으로/;
    const badMeet = (b: string) => !(sc && sc.mode === "meet") && MEET.test(b);
    // 되묻기 한마디로 끝나는 답 ("버스를 놓쳤다고?")
    const echoOnly = (bs: string[]) => bs.every((b) => /\?[!?.…]*\s*$/.test(b)) && bs.join("").length < 32;
    const why: string[] = [];
    if (reply.bubbles.some((b) => META.test(b) || badName(b) || badPast(b))) why.push("쓰면 안 되는 말(AI 같은 말, '단계'·'규칙' 같은 시스템 말, 유저 이름, 또는 첫 대화인데 전에 대화한 것처럼 구는 말)이 들어갔다");
    if (reply.bubbles.some(badMeet)) why.push("지금은 만날 수 없는데 곧 만날 것처럼 받았다. 기대나 고마움만 남기고 언제 오라거나 기다린다고 하지 마라");
    if (echoOnly(reply.bubbles)) why.push("되묻기만 하고 끝났다. 네 반응(공감, 생각, 짧은 네 이야기)을 먼저 말풍선 하나로 하고, 필요하면 그다음에 묻는다");
    if (why.length) {
      const retry = await generate(system + `\n\n[주의] 방금 답장은 ${why.join(" / ")}. 이 점을 고쳐 캐릭터로서 다시 답하라.`, history, text).catch(() => null);
      if (retry?.bubbles?.length) reply = retry;
      // 다시 만들어도 남은 문제 말풍선은 뺀다 (다 빠지면 그대로 둔다)
      const kept = reply.bubbles.filter((b) => !META.test(b) && !badPast(b) && !badMeet(b));
      if (kept.length) reply.bubbles = kept;
    }
    // 그래도 남은 이름은 이번 단계 호칭으로 바꾼다. 다만 "하린 님이라고 불러 달라는…"처럼 호칭 자체를 말하는 문장은
    // 바꾸면 말이 어색해지므로 그 말풍선을 뺀다 (다 빠지면 그대로 두고 바꾼다)
    if (names.length) {
      const meta = (b: string) => names.some((n) => (callRe(n).test(b) && /불러|부르|부를/.test(b)) || willCall(n).test(b));
      const kept = reply.bubbles.filter((b) => !meta(b));
      if (kept.length) reply.bubbles = kept;
    }
    if (names.length) reply.bubbles = reply.bubbles.map((b) => names.reduce((s, n) => s.replace(callRe(n), (m) => addrWord + (/,\s*$/.test(m) ? "," : "")), b));
    // 유저가 보낼 추천 답장은 반말만 남긴다
    if (Array.isArray(reply.suggestions)) reply.suggestions = reply.suggestions.filter((q) => !/(요|니까|세요)[?!.…~]*$/.test(q.trim()) && ((sc && sc.mode === "meet") || !/지금 갈게|바로 갈게|금방 갈게|사\s?갈|사다 줄게|갖다 줄게|기다려|기다릴게|기다리고 있을게|나와 ?봐|잠깐 나와|이따 (?:볼|만나)|좀 있다 (?:볼|만나)/.test(q)));
    // 노엘이 규칙을 어기고 쓰는 동화책 말투(~답니다)를 해요체(~거든요)로 바꾼다
    if (id === "noel") reply.bubbles = reply.bubbles.map(fairyTale);
    // 위기는 규칙과 AI 중 하나라도 감지하면 올린다 (놓치는 것보다 한 번 더 묻는 게 낫다)
    if ((RANK[ctx.risk] ?? 0) > (RANK[reply.risk] ?? 0)) reply.risk = ctx.risk;
    // 웃음이 붙은 말은 위험 판단을 하지 않는다 (자해·방법 언급은 규칙에서 이미 위기로 처리됨)
    if (ctx.reason === "laugh" && (reply.risk === "check" || reply.risk === "crisis")) reply.risk = "none";
    if (reply.risk === "crisis" || reply.risk === "check") { reply.flagged = false; reply.liked = false; }
    if (reply.risk === "abuse") reply.flagged = true;

    // 시연·점검용(dev): 어떤 모델이 답했는지 함께 보낸다
    return json(body.dev ? { ...reply, model: lastModel } : reply);
  } catch (e) {
    console.error(e);
    if (ctx.risk === "crisis" || ctx.risk === "check") return careFallback(); // 모델이 실패해도 위기 대응은 나간다
    // 원인 파악용: 모델 쪽 상태 코드와 메시지 앞부분만 함께 보낸다 (키 등 비밀 값은 메시지에 없다)
    const msg = String((e as Error)?.message ?? e);
    const m = msg.match(/Gemini (\d+):/);
    const quota = [...msg.matchAll(/"quotaId":\s*"([^"]+)"/g)].map((x) => x[1]);
    const retry = msg.match(/"retryDelay":\s*"([^"]+)"/)?.[1] ?? null;
    return json({ error: "모델 호출 실패", code: m ? Number(m[1]) : null, quota, retry }, 502);
  }
});

// "좋아한답니다" → "좋아하거든요", "바쁘답니다" → "바쁘거든요", "앉는답니다" → "앉거든요"
function fairyTale(t: string): string {
  return t.replace(/는답니다/g, "거든요").replace(/([가-힣])[답랍]니다/g, (_m, ch: string) => {
    const c = ch.charCodeAt(0) - 0xac00;
    const noN = c % 28 === 4 ? String.fromCharCode(ch.charCodeAt(0) - 4) : ch; // 받침 ㄴ(한→하) 제거
    return noN + "거든요";
  });
}
