// 아스테라 익명 플레이 기록 수집: 이벤트 묶음을 받아 검사한 뒤 play_events 테이블에 넣는다
// 브라우저는 sendBeacon(text/plain)으로 보내므로 CORS 사전 요청이 없다. 대신 Origin 헤더로 허용 주소를 확인한다.
const ALLOWED = Deno.env.get("ALLOWED_ORIGIN");
const DB = Deno.env.get("SUPABASE_URL") + "/rest/v1/play_events";
const KEY = Deno.env.get("SUPABASE_SERVICE_ROLE_KEY") ?? "";

const CORS = {
  "Access-Control-Allow-Origin": ALLOWED ?? "*",
  "Access-Control-Allow-Headers": "content-type",
  "Access-Control-Allow-Methods": "POST, OPTIONS",
};
const reply = (status: number) => new Response(null, { status, headers: CORS });

// 앱이 남기는 이벤트 이름만 받는다 (proto/index.html의 track 호출과 같은 목록)
const TYPES = new Set([
  "open", "visit", "send", "affinity", "error", "risk", "flagged", "hook", "stageUp",
  "episodeOpen", "choice", "episodeDone", "main", "episodeUnlock", "prologueReplay", "profile", "onboardPick",
]);
const UUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

// 아주 단순한 속도 제한 (인스턴스별, 분당 30묶음)
const hits = new Map<string, number[]>();
function limited(ip: string): boolean {
  const now = Date.now();
  const list = (hits.get(ip) ?? []).filter((t) => now - t < 60_000);
  list.push(now);
  hits.set(ip, list);
  return list.length > 30;
}

Deno.serve(async (req) => {
  if (req.method === "OPTIONS") return reply(204);
  if (req.method !== "POST") return reply(405);
  if (ALLOWED && req.headers.get("origin") !== ALLOWED) return reply(403);
  const ip = req.headers.get("x-forwarded-for")?.split(",")[0] ?? "unknown";
  if (limited(ip)) return reply(429);

  let body: Record<string, unknown>;
  try { body = JSON.parse(await req.text()); } catch { return reply(400); }
  const uid = String(body.uid ?? ""), session = String(body.session ?? "");
  if (!UUID.test(uid) || !UUID.test(session) || !Array.isArray(body.events)) return reply(400);
  const mode = body.mode === "llm" ? "llm" : "demo";
  const dev = body.dev === true;
  const now = Date.now();

  const rows = body.events.slice(0, 50).flatMap((e: Record<string, unknown>) => {
    const type = String(e?.type ?? "");
    if (!TYPES.has(type)) return [];
    const data = (e.data && typeof e.data === "object") ? e.data : {};
    if (JSON.stringify(data).length > 400) return []; // 짧은 숫자·ID만 오도록 (대화 내용이 섞이면 버림)
    const t = Number(e.t);
    const at = Number.isFinite(t) && Math.abs(now - t) < 7 * 86400000 ? t : now;
    return [{ uid, session, type, data, mode, dev, client_at: new Date(at).toISOString() }];
  });
  if (!rows.length) return reply(204);

  const r = await fetch(DB, {
    method: "POST",
    headers: { apikey: KEY, Authorization: "Bearer " + KEY, "Content-Type": "application/json", Prefer: "return=minimal" },
    body: JSON.stringify(rows),
  });
  if (!r.ok) { console.error(r.status, await r.text()); return reply(502); }
  return reply(204);
});
