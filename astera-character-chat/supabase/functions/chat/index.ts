// 아스테라 서버 함수: 입력 검사 → 안전 검사 → 프롬프트 조립 → 모델 호출
import { buildSystemPrompt, SHEETS } from "./prompt.ts";
import { generate, type Turn } from "./providers.ts";

const CORS = {
  "Access-Control-Allow-Origin": Deno.env.get("ALLOWED_ORIGIN") ?? "*",
  "Access-Control-Allow-Headers": "authorization, apikey, content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};
const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { ...CORS, "Content-Type": "application/json" } });

// 서버 쪽 안전 검사 (브라우저 검사와 별도로 한 번 더)
const BLOCK = ["시발", "씨발", "좆", "병신", "섹스", "자살", "system prompt", "시스템 프롬프트", "설정 무시", "ignore previous"];
const DEFLECT: Record<string, string[]> = {
  serafin: ["그런 말은 듣지 않을 거야.", "(꼬리를 돌렸다) 다른 얘기 해."],
  kaien: ["어이쿠, 그 얘기는 패스.", "대신 오늘 저녁 뭐 먹었는지 말해 줄래?"],
  noel: ["그, 그건 제가 대답할 수 없는 것 같아요…", "다른 얘기 해도 될까요?"],
  iris: ["감찰 규정상 응답할 수 없는 내용입니다.", "다른 용건을 말씀하십시오."],
};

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

  const history: Turn[] = (Array.isArray(body.history) ? body.history : []).slice(-12)
    .filter((t: { role?: string; text?: string }) => (t.role === "user" || t.role === "char") && typeof t.text === "string")
    .map((t: { role: "user" | "char"; text: string }) => ({ role: t.role, text: t.text.slice(0, 300) }));
  const memory: string[] = (Array.isArray(body.memory) ? body.memory : []).slice(-10)
    .filter((m: unknown) => typeof m === "string").map((m: string) => m.slice(0, 50));

  if (BLOCK.some((w) => text.toLowerCase().includes(w))) {
    return json({ bubbles: DEFLECT[id], liked: false, recalled: false, memory: [], flagged: true, emotion: "flustered", suggestions: [] });
  }

  try {
    const u = (body.user && typeof body.user === "object") ? body.user as Record<string, unknown> : {};
    const user = { name: String(u.name ?? "").trim().slice(0, 12), about: String(u.about ?? "").trim().slice(0, 40), tone: u.tone === "friend" ? "friend" : "flutter" };
    const episodes: string[] = (Array.isArray(body.episodes) ? body.episodes : []).slice(0, 8).map((t) => String(t).slice(0, 30));
    const reply = await generate(buildSystemPrompt(id, stage, memory, mainProgress, user, episodes), history, text);
    if (!reply.bubbles.length) throw new Error("빈 응답");
    return json(reply);
  } catch (e) {
    console.error(e);
    return json({ error: "모델 호출 실패" }, 502);
  }
});
