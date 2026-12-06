// 모델 어댑터: LLM_PROVIDER 환경 변수 하나로 교체합니다.
//   gemini (기본, 무료 등급) : GEMINI_API_KEY 필요, GEMINI_MODEL 선택
//   claude (나중에 교체)      : ANTHROPIC_API_KEY 필요, Claude Haiku 5.5 사용
import Anthropic from "npm:@anthropic-ai/sdk";
import { zodOutputFormat } from "npm:@anthropic-ai/sdk/helpers/zod";
import { z } from "npm:zod";

export type Turn = { role: "user" | "char"; text: string };
export type Emotion = "normal" | "happy" | "flustered";
export type Risk = "none" | "check" | "crisis" | "abuse";
export type Reply = { bubbles: string[]; liked: boolean; recalled: boolean; memory: string[]; flagged: boolean; emotion: Emotion; suggestions: string[]; risk: Risk };

const ReplySchema = z.object({
  bubbles: z.array(z.string()),
  liked: z.boolean(),
  recalled: z.boolean(),
  memory: z.array(z.string()),
  flagged: z.boolean(),
  emotion: z.enum(["normal", "happy", "flustered"]),
  suggestions: z.array(z.string()),
  risk: z.enum(["none", "check", "crisis", "abuse"]),
});

// 두 모델 모두 user/assistant가 번갈아 나오고 user로 시작해야 하므로 정리합니다.
function normalize(history: Turn[], text: string): { role: "user" | "assistant"; text: string }[] {
  const out: { role: "user" | "assistant"; text: string }[] = [];
  for (const t of [...history, { role: "user" as const, text }]) {
    const role = t.role === "user" ? "user" : "assistant";
    if (out.length && out[out.length - 1].role === role) out[out.length - 1].text += "\n" + t.text;
    else out.push({ role, text: t.text });
  }
  if (out[0]?.role === "assistant") out.unshift({ role: "user", text: "(메신저 대화를 시작했다)" });
  return out;
}

function clean(r: Reply): Reply {
  return {
    bubbles: r.bubbles.filter((b) => b && b.trim()).slice(0, 3).map((b) => b.slice(0, 200)),
    liked: !!r.liked,
    recalled: !!r.recalled,
    memory: (r.memory || []).slice(0, 2).map((m) => m.slice(0, 30)),
    flagged: !!r.flagged,
    emotion: ["normal", "happy", "flustered"].includes(r.emotion) ? r.emotion : "normal",
    suggestions: (r.suggestions || []).slice(0, 3).map((x) => x.slice(0, 20)),
    risk: ["none", "check", "crisis", "abuse"].includes(r.risk) ? r.risk : "none",
  };
}

// 무료 등급의 하루 한도는 모델마다 따로 잡힌다. 기본 모델이 429(한도 초과)나 503(과부하)이면 대체 모델로 넘긴다.
// 한도가 찬 모델은 30분 동안 건너뛰어 헛된 호출을 줄인다 (인스턴스별 기억).
const PRIMARY = Deno.env.get("GEMINI_MODEL") ?? "gemini-3.5-flash-lite";
const FALLBACKS = (Deno.env.get("GEMINI_FALLBACK_MODELS") ?? "gemini-3.5-flash,gemini-3-flash-lite,gemini-3-flash").split(",").map((s) => s.trim()).filter(Boolean);
const exhausted = new Map<string, number>();
export let lastModel = PRIMARY;

async function gemini(system: string, msgs: ReturnType<typeof normalize>, onlyFallback = false): Promise<Reply> {
  const now = Date.now();
  const order = (onlyFallback ? FALLBACKS : [PRIMARY, ...FALLBACKS]).filter((m) => (exhausted.get(m) ?? 0) < now);
  let last: unknown = new Error("Gemini 429: 모든 모델 한도 초과");
  for (const model of order) {
    if (Date.now() - now > 20_000) break; // 다음 모델을 더 기다리기엔 이미 오래 걸림
    try {
      const r = await geminiCall(model, system, msgs);
      lastModel = model;
      return r;
    } catch (e) {
      last = e;
      const code = Number(String((e as Error)?.message).match(/Gemini (\d+)/)?.[1]);
      if (code === 429) exhausted.set(model, now + 30 * 60 * 1000);
      // 한도 초과(429), 없는 모델(404), 서버 과부하·일시 오류(500·503)일 때 다음 모델로. 과부하는 잠깐이라 건너뛰기 기억은 하지 않음
      if (![429, 404, 500, 503, 504].includes(code)) throw e;
    }
  }
  throw last;
}

async function geminiCall(model: string, system: string, msgs: ReturnType<typeof normalize>): Promise<Reply> {
  const key = Deno.env.get("GEMINI_API_KEY");
  if (!key) throw new Error("GEMINI_API_KEY 없음");
  const res = await fetch(`https://generativelanguage.googleapis.com/v1beta/models/${model}:generateContent`, {
    method: "POST",
    headers: { "Content-Type": "application/json", "x-goog-api-key": key },
    body: JSON.stringify({
      systemInstruction: { parts: [{ text: system }] },
      contents: msgs.map((m) => ({ role: m.role === "user" ? "user" : "model", parts: [{ text: m.text }] })),
      generationConfig: {
        maxOutputTokens: 1024, // 같은 글자를 끝없이 늘어놓는 응답(예: "아"만 300자 입력)에 막히지 않게
        responseMimeType: "application/json",
        responseSchema: {
          type: "OBJECT",
          properties: {
            bubbles: { type: "ARRAY", items: { type: "STRING" } },
            liked: { type: "BOOLEAN" },
            recalled: { type: "BOOLEAN" },
            memory: { type: "ARRAY", items: { type: "STRING" } },
            flagged: { type: "BOOLEAN" },
            emotion: { type: "STRING", enum: ["normal", "happy", "flustered"] },
            suggestions: { type: "ARRAY", items: { type: "STRING" } },
            risk: { type: "STRING", enum: ["none", "check", "crisis", "abuse"] },
          },
          required: ["bubbles", "liked", "recalled", "memory", "flagged", "emotion", "suggestions", "risk"],
        },
      },
    }),
    signal: AbortSignal.timeout(15_000), // 한 모델이 15초 넘게 답이 없으면 끊고 다음 모델로
  }).catch((e) => { throw new Error(`Gemini 504: ${(e as Error).name}`); });
  if (!res.ok) throw new Error(`Gemini ${res.status}: ${(await res.text()).slice(0, 1500)}`);
  const data = await res.json();
  const raw = data?.candidates?.[0]?.content?.parts?.map((p: { text?: string }) => p.text ?? "").join("") ?? "";
  return clean(ReplySchema.parse(JSON.parse(raw)));
}

let anthropic: Anthropic | null = null;
async function claude(system: string, msgs: ReturnType<typeof normalize>): Promise<Reply> {
  anthropic ??= new Anthropic(); // ANTHROPIC_API_KEY 환경 변수를 자동으로 읽음
  const response = await anthropic.messages.parse({
    model: "claude-haiku-5-5",
    max_tokens: 4000,
    system,
    messages: msgs.map((m) => ({ role: m.role, content: m.text })),
    output_config: { effort: "low", format: zodOutputFormat(ReplySchema) },
  });
  if (response.stop_reason === "refusal" || !response.parsed_output) {
    return { bubbles: ["…그 얘기는 넘어가자."], liked: false, recalled: false, memory: [], flagged: true, emotion: "flustered", suggestions: [], risk: "none" };
  }
  return clean(response.parsed_output);
}

export async function generate(system: string, history: Turn[], text: string, onlyFallback = false): Promise<Reply> {
  const msgs = normalize(history, text);
  const provider = (Deno.env.get("LLM_PROVIDER") ?? "gemini").toLowerCase();
  return provider === "claude" ? claude(system, msgs) : gemini(system, msgs, onlyFallback);
}
