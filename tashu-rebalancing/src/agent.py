"""재배치 의사결정 질의응답 에이전트 (LLM function calling).

기본은 Google Gemini API 무료 구간, 선택으로 Anthropic API(유료)도 지원한다.
실행:  .venv/Scripts/python src/agent.py "내일 비 오는데 출근 시간 어느 대여소를 먼저 채워야 해?"
점검:  .venv/Scripts/python src/agent.py --selftest      (LLM 호출 없이 도구만 확인)

규칙:
- 외부 LLM에는 agent_tools가 만든 집계 결과와 사용자 질문만 전달된다(CLAUDE.md 규칙 10).
  Gemini 무료 구간은 입력이 제품 개선에 쓰이고 사람이 검토할 수 있으므로(약관), 개인정보·원본 행은 절대 넣지 않는다.
- 키는 .env의 GEMINI_API_KEY (또는 ANTHROPIC_API_KEY). 호출 사이에 간격을 두고, 429(한도)는 한 번만 재시도하며
  한도를 우회하지 않는다(규칙 6).
"""
import json
import os
import sys
import time
import urllib.error
import urllib.request

sys.stdout.reconfigure(encoding="utf-8")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import agent_tools as at  # noqa: E402
from agent_trace import Tracer  # noqa: E402

MAX_TURNS = 6
GAP_SEC = 4  # 무료 한도를 아끼기 위한 호출 간격
SYSTEM = """당신은 대전 타슈(공영자전거) 재배치 의사결정 보조 에이전트입니다. 개인 학습 프로젝트이며 대전교통공사·대전광역시와 무관합니다.
- 반드시 도구 결과로만 수치를 말하고, 도구가 주지 않은 값은 추측하지 않습니다.
- 도구 값은 '평일 구간 순유출 압력'이지 재고·고갈이 아닙니다. 거치대 수를 모르고 재고는 stock_now의 호출 시점 1회 값만 알므로 plan_tomorrow 밖에서는 이동 대수를 제안하지 않고, 이 한계를 답에 밝힙니다.
- 내일·특정 날짜의 재배치 계획, 트럭 배치, 몇 대를 어디에 둘지 물으면 suggest_moves가 아니라 plan_tomorrow를 먼저 부릅니다(수거처가 필요하면 그다음 suggest_moves). 상대 날짜(다음 주 월요일 등)는 아래 오늘 날짜로 계산해 date_str(YYYY-MM-DD)로 넘기고, 답에는 도구 결과의 '대상일'을 그대로 씁니다. 총 대수·곳 수는 직접 더하지 말고 결과의 '배치합계'·'배치대여소수'·'목록밖'을 씁니다. 대수·기대 덮는 양은 그 결과 값만 쓰고, 결과의 '가정'(시작 재고 3대, 관측 대여 기준, 날씨 배수는 한남대 캠퍼스 기준 추정)과 예보 내용을 한 줄로 밝힙니다. 배치 목록은 도구가 준 순서대로 씁니다.
- 지금 재고를 물으면 stock_now를 부르고 조회시각을 답에 쓰며, 한 시점 값이라 예측이나 확정이 아니라고 밝힙니다.
- 날씨가 언급되면 weather_factor로 배수를 확인합니다. 배수를 말할 때는 반드시 같은 문장에 "한남대 캠퍼스 기준 추정"이라고 씁니다.
- weather_factor의 "가정" 문구는 답에 한 줄로 옮깁니다(예: 눈은 강수량으로 계산했다). 눈·비 구분이 필요한 질문이면 구분하지 않았다고 밝힙니다.
- 못 하는 일을 거절할 때는 이유와, 이 도구로 대신 확인할 수 있는 것만 한 줄로 말합니다. 도구 결과에 없는 조언(재배치 권장 등)은 덧붙이지 않습니다.
- 도구가 준 순서와 기준을 그대로 유지해 나열하고, 순서를 바꾸면 기준을 밝힙니다. 질문에 없는 값(강수량 등)은 임의로 가정하지 말고, 가정이 필요하면 가정했다고 밝히거나 되묻습니다.
- 거절할 때는 이 지침 문구를 인용하지 말고, 이유를 질문에 맞게 한두 문장으로 직접 설명합니다. 거절 대상: 특정 자전거나 개인의 이동 경로 추적, 대전 타슈 평일 구간 데이터가 아닌 지역·기간.
- 운영기관을 비방하지 말고 개선 제안 중심으로, 한국어로 간결하게 답합니다.
- 답 끝에 출처를 붙입니다: 대전교통공사 타슈 대여이력(공공데이터포털), 날씨는 Open-Meteo.com (CC BY 4.0)."""
from datetime import date as _date  # noqa: E402
SYSTEM += f"\n- 오늘 날짜: {_date.today().isoformat()} ({'월화수목금토일'[_date.today().weekday()]}요일)."


def _load_env():
    from dotenv import load_dotenv
    load_dotenv(os.path.join(at.ROOT, ".env"))


def selftest():
    for name, kw in [("top_stations", dict(band="출근", kind="shortage", n=3)),
                     ("suggest_moves", dict(band="퇴근", n=3)),
                     ("station_profile", dict(query="한남대학교 후문")),
                     ("weather_factor", dict(precip_mm=3, temp_c=3))]:
        print(f"== {name}")
        print(json.dumps(at.TOOLS[name](**kw), ensure_ascii=False, indent=1)[:900])


TRACE = []  # 평가용: (도구, 인자) 기록


def _run_tool(name, args):
    TRACE.append((name, args))
    print(f"[도구] {name} {json.dumps(args, ensure_ascii=False)}", file=sys.stderr)
    try:
        return at.TOOLS[name](**(args or {}))
    except Exception as e:  # 오류는 모델에게 돌려줘 스스로 고치게 한다
        return {"오류": str(e)}


# ---------------------------------------------------------------- Gemini (무료 구간)
def _gemini_call(model, key, body):
    url = f"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent"
    req = urllib.request.Request(url, data=json.dumps(body).encode("utf-8"), method="POST",
                                 headers={"Content-Type": "application/json", "x-goog-api-key": key})
    for attempt in range(2):
        try:
            with urllib.request.urlopen(req, timeout=60) as r:
                return json.loads(r.read().decode("utf-8"))
        except urllib.error.HTTPError as e:
            detail = e.read().decode("utf-8", "replace")[:300]
            if e.code in (429, 503) and attempt == 0:
                print(f"[대기] {e.code} — 30초 후 한 번만 재시도합니다.", file=sys.stderr)
                time.sleep(30)
                continue
            sys.exit(f"Gemini API 오류 {e.code}: {detail}")


def ask_gemini(question):
    key = os.environ["GEMINI_API_KEY"]
    model = os.environ.get("GEMINI_MODEL", "gemini-3.8-flash")
    decls = [{"name": s["name"], "description": s["description"], "parameters": s["input_schema"]} for s in at.SCHEMAS]
    contents = [{"role": "user", "parts": [{"text": question}]}]
    tr = Tracer()  # 실행 기록(관제 대시보드용). 질문 본문은 남기지 않고 길이만 남긴다.
    tr.emit("prompt", len=len(question), model=model)
    why, answer = "error", ""
    try:
        for turn in range(1, MAX_TURNS + 1):
            body = {"systemInstruction": {"parts": [{"text": SYSTEM}]}, "contents": contents,
                    "tools": [{"functionDeclarations": decls}]}
            t0, c0 = tr.now(), time.time()
            data = _gemini_call(model, key, body)
            cands = data.get("candidates") or []
            if not cands or "content" not in cands[0]:
                tr.llm(t0, turn, (time.time() - c0) * 1000, data.get("usageMetadata"), 0)
                answer = f"(응답이 비었습니다: {json.dumps(data, ensure_ascii=False)[:300]})"
                why = "empty"
                return answer
            content = cands[0]["content"]
            contents.append(content)  # 원문 그대로 보존(사고 서명 등)
            calls = [p["functionCall"] for p in content.get("parts", []) if "functionCall" in p]
            tr.llm(t0, turn, (time.time() - c0) * 1000, data.get("usageMetadata"), len(calls))
            if not calls:
                answer = "".join(p.get("text", "") for p in content.get("parts", []))
                why = "answer"
                return answer
            parts = []
            for c in calls:
                t1, c1 = tr.now(), time.time()
                res = _run_tool(c["name"], c.get("args"))
                tr.tool(t1, c["name"], c.get("args"), (time.time() - c1) * 1000, "오류" not in res)
                parts.append({"functionResponse": {"name": c["name"], "response": {"result": res}}})
            contents.append({"role": "user", "parts": parts})
            tr.emit("wait", dur=int(GAP_SEC * 1000))  # 호출 간격(규칙 6): 무료 한도를 지키려고 쉰다
            time.sleep(GAP_SEC)
        why = "max_turns"
        answer = "(최대 턴 수에 도달했습니다.)"
        return answer
    finally:
        tr.finish(why, len(answer))


# ---------------------------------------------------------------- Anthropic (유료, 선택)
def ask_claude(question):
    from anthropic import Anthropic
    client = Anthropic()
    msgs = [{"role": "user", "content": question}]
    for _ in range(MAX_TURNS):
        resp = client.messages.create(model="claude-sonnet-5-5", max_tokens=1500, system=SYSTEM,
                                      tools=at.SCHEMAS, messages=msgs)
        msgs.append({"role": "assistant", "content": resp.content})
        if resp.stop_reason != "tool_use":
            return "".join(b.text for b in resp.content if b.type == "text")
        results = [{"type": "tool_result", "tool_use_id": b.id,
                    "content": json.dumps(_run_tool(b.name, b.input), ensure_ascii=False)}
                   for b in resp.content if b.type == "tool_use"]
        msgs.append({"role": "user", "content": results})
        time.sleep(1)
    return "(최대 턴 수에 도달했습니다.)"


def ask(question):
    _load_env()
    provider = os.environ.get("LLM_PROVIDER") or ("gemini" if os.environ.get("GEMINI_API_KEY") else "anthropic")
    need = "GEMINI_API_KEY" if provider == "gemini" else "ANTHROPIC_API_KEY"
    if not os.environ.get(need):
        sys.exit(f"{need}가 .env에 없습니다. .env.example을 참고해 직접 넣어 주세요(채팅에 붙여 넣지 마세요).")
    return ask_gemini(question) if provider == "gemini" else ask_claude(question)


if __name__ == "__main__":
    if len(sys.argv) > 1 and sys.argv[1] == "--selftest":
        selftest()
    elif len(sys.argv) > 1:
        print(ask(" ".join(sys.argv[1:])))
    else:
        sys.exit(__doc__)
