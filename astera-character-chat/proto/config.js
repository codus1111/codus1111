// 서버 함수 주소를 넣으면 LLM 모드, 비워 두면 체험 모드(미리 쓴 대사)로 동작합니다.
// 예: apiUrl: 'https://<프로젝트ID>.supabase.co/functions/v1/astera-chat'
window.ASTERA_CONFIG = {
  apiUrl: 'https://yedsgvkmdecsrwrynuks.supabase.co/functions/v1/astera-chat',
  anonKey: '', // Supabase 프로젝트의 anon 공개 키 (비밀 키 아님)
  // 익명 플레이 기록을 받을 서버 함수. 비워 두면 기록은 브라우저 안에만 남음
  eventsUrl: 'https://yedsgvkmdecsrwrynuks.supabase.co/functions/v1/astera-events',
  dailyMana: 20, // 하루 자유 입력 횟수 ("계약의 마력")
};
