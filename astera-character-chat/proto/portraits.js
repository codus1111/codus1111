// 아스테라 캐릭터 초상화 — 외부 이미지 없이 SVG 코드로 그림
// portrait(id, emotion, form) → SVG 문자열
// emotion: 'normal' | 'happy' | 'flustered'
// form (세라핀만): 'cat' | 'human' | 'sword'

const INK = '#2b2433';

function eyes(emo, color, opts = {}) {
  const y = opts.y ?? 57, xs = opts.xs ?? [40, 60], big = opts.big ?? 1;
  if (emo === 'happy') {
    return xs.map(x => `<path d="M${x - 4.5} ${y + 1} Q${x} ${y - 4.5} ${x + 4.5} ${y + 1}" fill="none" stroke="${INK}" stroke-width="2" stroke-linecap="round"/>`).join('');
  }
  if (emo === 'flustered') {
    const [l, r] = xs;
    return `<path d="M${l - 4} ${y - 3.5} L${l + 3} ${y} L${l - 4} ${y + 3.5}" fill="none" stroke="${INK}" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/>
      <path d="M${r + 4} ${y - 3.5} L${r - 3} ${y} L${r + 4} ${y + 3.5}" fill="none" stroke="${INK}" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/>`;
  }
  return xs.map(x => `
    <ellipse cx="${x}" cy="${y}" rx="${4.4 * big}" ry="${5.6 * big}" fill="${INK}"/>
    <ellipse cx="${x}" cy="${y + 0.8}" rx="${3.3 * big}" ry="${4.3 * big}" fill="${color}"/>
    ${opts.slit ? `<ellipse cx="${x}" cy="${y + 0.6}" rx="${0.9 * big}" ry="${3.6 * big}" fill="${INK}"/>` : `<ellipse cx="${x}" cy="${y + 1.6}" rx="${1.9 * big}" ry="${2.4 * big}" fill="${INK}" opacity=".55"/>`}
    <circle cx="${x - 1.5 * big}" cy="${y - 2.2 * big}" r="${1.5 * big}" fill="#fff"/>
    <circle cx="${x + 1.6 * big}" cy="${y + 2.4 * big}" r="${0.7 * big}" fill="#fff" opacity=".8"/>
    ${opts.lid ? `<path d="M${x - 5.2} ${y - 2.8} L${x + 5.2} ${y - 2.8}" stroke="${opts.lid}" stroke-width="3.4" stroke-linecap="round"/>` : ''}
    <path d="M${x - 5} ${y - 4.6} Q${x} ${y - 7.6} ${x + 5} ${y - 4.6}" fill="none" stroke="${INK}" stroke-width="1.6" stroke-linecap="round"/>`).join('');
}

function mouth(emo, base = 'smile') {
  if (emo === 'happy') return `<path d="M45.5 66 Q50 72.5 54.5 66 Z" fill="#c4545a"/><path d="M47.5 69.3 Q50 70.8 52.5 69.3" fill="none" stroke="#f08d8f" stroke-width="1.2"/>`;
  if (emo === 'flustered') return `<path d="M45 68 q2.5 -2.2 5 0 q2.5 2.2 5 0" fill="none" stroke="${INK}" stroke-width="1.5" stroke-linecap="round"/>`;
  if (base === 'flat') return `<path d="M47 68 L53 68" stroke="${INK}" stroke-width="1.5" stroke-linecap="round"/>`;
  if (base === 'smirk') return `<path d="M45.5 67 Q51 70.5 55 64.8" fill="none" stroke="${INK}" stroke-width="1.6" stroke-linecap="round"/>`;
  return `<path d="M47 67 Q50 69.5 53 67" fill="none" stroke="${INK}" stroke-width="1.5" stroke-linecap="round"/>`;
}

function blush(emo) {
  const o = emo === 'flustered' ? .85 : emo === 'happy' ? .6 : .35;
  const lines = emo === 'flustered' ? `<path d="M33 63 l2 -2 M36 63 l2 -2 M62 63 l2 -2 M65 63 l2 -2" stroke="#e0707a" stroke-width="1" stroke-linecap="round"/>` : '';
  const sweat = emo === 'flustered' ? `<path d="M75 40 q-3 5 0 7 q3 -2 0 -7 Z" fill="#9fd3f0" stroke="#5aa7d6" stroke-width=".6"/>` : '';
  return `<ellipse cx="35.5" cy="64" rx="4.6" ry="2.4" fill="#f59ca4" opacity="${o}"/><ellipse cx="64.5" cy="64" rx="4.6" ry="2.4" fill="#f59ca4" opacity="${o}"/>${lines}${sweat}`;
}

function face(skin) {
  return `<rect x="45" y="72" width="10" height="9" fill="${skin}"/>
    <path d="M28 52 Q28 31 50 31 Q72 31 72 52 Q72 72 56 77.5 Q50 80 44 77.5 Q28 72 28 52 Z" fill="${skin}"/>
    <ellipse cx="28.5" cy="58" rx="2.6" ry="4" fill="${skin}"/><ellipse cx="71.5" cy="58" rx="2.6" ry="4" fill="${skin}"/>`;
}

function wrap(bg, inner, extra = '') {
  return `<svg viewBox="0 0 100 100" xmlns="http://www.w3.org/2000/svg" width="100%" height="100%">${extra}<rect width="100" height="100" fill="${bg}"/>${inner}</svg>`;
}

const PORTRAITS = {
  serafinHuman(emo) {
    const skin = '#fbe9e4', hair = '#e4e6f2', shade = '#b8bdd8';
    const tips = emo === 'flustered' ? 1 : .55;
    return wrap('#dfe2f3', `
      <circle cx="16" cy="18" r="1.5" fill="#fff6c8"/><circle cx="84" cy="26" r="1.2" fill="#fff6c8"/><circle cx="80" cy="12" r="0.9" fill="#fff"/>
      <path d="M22 54 Q18 22 50 19 Q82 22 78 54 L84 100 L64 100 L68 60 L32 60 L36 100 L16 100 Z" fill="${hair}" stroke="${shade}" stroke-width=".8"/>
      <path d="M22 100 Q24 82 50 80 Q76 82 78 100 Z" fill="#2f3560"/>
      <path d="M41 80 L50 90 L59 80" fill="none" stroke="#e9c76a" stroke-width="1.6"/>
      ${face(skin)}
      <path d="M26 50 Q27 27 50 26 Q73 27 74 50 Q68 41 62 45 Q58 34 51 43 Q45 34 39 45 Q32 40 26 50 Z" fill="${hair}" stroke="${shade}" stroke-width=".8"/>
      <path d="M27.5 47 Q26 60 30 72 L32 72 Q29.5 60 31 48 Z M72.5 47 Q74 60 70 72 L68 72 Q70.5 60 69 48 Z" fill="${hair}" stroke="${shade}" stroke-width=".7"/>
      <path d="M38 30 Q44 27 50 28" fill="none" stroke="#fff" stroke-width="1.6" stroke-linecap="round" opacity=".9"/>
      ${eyes(emo, '#e2b443')}${blush(emo)}${mouth(emo, 'flat')}
      <g opacity="${tips}"><path d="M18 100 l4 -9 l4 9 Z M80 100 l-4 -9 l-4 9 Z" fill="#fff3b0"/><circle cx="70" cy="64" r="1.3" fill="#fff3b0"/><circle cx="30" cy="64" r="1.3" fill="#fff3b0"/></g>`);
  },
  serafinCat(emo) {
    const fur = '#dfe2ee', shade = '#b3b9d3';
    return wrap('#e8e6f4', `
      <circle cx="18" cy="20" r="1.4" fill="#fff6c8"/><circle cx="82" cy="16" r="1.1" fill="#fff6c8"/>
      <ellipse cx="50" cy="100" rx="34" ry="20" fill="${fur}" stroke="${shade}" stroke-width=".8"/>
      <path d="M78 96 Q94 84 88 66 Q86 60 82 64 Q88 78 74 90 Z" fill="${fur}" stroke="${shade}" stroke-width=".8"/>
      <circle cx="87" cy="64" r="2.2" fill="#fff3b0" opacity=".9"/>
      <path d="M25 46 L27 16 L46 32 Z" fill="${fur}" stroke="${shade}" stroke-width=".8"/><path d="M29 40 L30 23 L40 32 Z" fill="#f5b8c4"/>
      <path d="M75 46 L73 16 L54 32 Z" fill="${fur}" stroke="${shade}" stroke-width=".8"/><path d="M71 40 L70 23 L60 32 Z" fill="#f5b8c4"/>
      <ellipse cx="50" cy="56" rx="28" ry="25" fill="${fur}" stroke="${shade}" stroke-width=".8"/>
      <path d="M44 34 Q50 31 56 34 M46 38 Q50 36 54 38" fill="none" stroke="${shade}" stroke-width="1.4" stroke-linecap="round"/>
      <path d="M50 26 l1.4 3 l3.2 .4 l-2.4 2.2 l.7 3.2 l-2.9 -1.6 l-2.9 1.6 l.7 -3.2 l-2.4 -2.2 l3.2 -.4 Z" fill="#f2cf5b"/>
      ${eyes(emo, '#e2b443', { slit: true, big: 1.12 })}
      <path d="M48 63 L52 63 L50 65.5 Z" fill="#f08a9e"/>
      ${emo === 'happy' ? `<path d="M50 65.5 Q47 70 44 67 M50 65.5 Q53 70 56 67" fill="none" stroke="${INK}" stroke-width="1.3" stroke-linecap="round"/><path d="M47.5 67.5 Q50 71 52.5 67.5 Z" fill="#e47586"/>`
        : emo === 'flustered' ? `<path d="M45 69 q2.5 -2 5 0 q2.5 2 5 0" fill="none" stroke="${INK}" stroke-width="1.3" stroke-linecap="round"/>`
        : `<path d="M50 65.5 Q47.5 69 45 67.5 M50 65.5 Q52.5 69 55 67.5" fill="none" stroke="${INK}" stroke-width="1.3" stroke-linecap="round"/>`}
      <path d="M22 60 L36 62 M22 66 L36 65 M78 60 L64 62 M78 66 L64 65" stroke="${shade}" stroke-width=".9" stroke-linecap="round"/>
      ${blush(emo)}`);
  },
  serafinSword() {
    return wrap('#1e2246', `
      <circle cx="50" cy="50" r="42" fill="url(#glow)"/>
      ${[[18,20],[80,18],[14,70],[86,74],[70,88],[28,90]].map(([x,y]) => `<circle cx="${x}" cy="${y}" r="1.3" fill="#fff6c8"/>`).join('')}
      <path d="M50 8 L56 22 L56 66 L50 72 L44 66 L44 22 Z" fill="#f4f6ff" stroke="#fff3b0" stroke-width="1.2"/>
      <path d="M50 12 L50 68" stroke="#c9d0f5" stroke-width="1.2"/>
      <path d="M32 70 Q50 64 68 70 L66 74 Q50 69 34 74 Z" fill="#e9c76a"/>
      <rect x="47" y="73" width="6" height="15" rx="2" fill="#4a3c7a"/>
      <circle cx="50" cy="91" r="4" fill="#e9c76a"/><circle cx="50" cy="91" r="1.8" fill="#fff3b0"/>`,
      `<defs><radialGradient id="glow"><stop offset="0" stop-color="#fff3b0" stop-opacity=".85"/><stop offset=".55" stop-color="#9aa6ff" stop-opacity=".35"/><stop offset="1" stop-color="#1e2246" stop-opacity="0"/></radialGradient></defs>`);
  },
  kaien(emo) {
    const skin = '#f2cfae', hair = '#6b4430', shade = '#4a2e20';
    return wrap('#f1e1d3', `
      <path d="M24 54 Q20 22 50 18 Q80 22 76 54 L72 44 L28 44 Z" fill="${hair}"/>
      <path d="M20 100 Q22 81 50 79 Q78 81 80 100 Z" fill="#2f3a56"/>
      <path d="M50 80 L50 100" stroke="#cfd5e6" stroke-width="1.2"/>
      <path d="M26 92 L36 84 M74 92 L64 84" stroke="#fff" stroke-width="2.2" opacity=".85"/>
      <path d="M43 79 L50 86 L57 79" fill="none" stroke="#1f2740" stroke-width="2"/>
      ${face(skin)}
      <path d="M25 48 L30 30 L36 38 L42 22 L49 35 L56 20 L61 35 L68 26 L75 48 Q68 38 61 41 Q50 37 39 41 Q31 39 25 48 Z" fill="${hair}" stroke="${shade}" stroke-width=".8"/>
      <path d="M40 27 Q46 24 50 27" fill="none" stroke="#a87358" stroke-width="1.5" stroke-linecap="round"/>
      <path d="M34 47.5 L45 46.5 M55 46.5 L66 47.5" stroke="${shade}" stroke-width="2.2" stroke-linecap="round"/>
      ${eyes(emo, '#9a6233')}${blush(emo)}${mouth(emo, 'smirk')}
      <path d="M32 59 L36.5 63.5 M33.5 63 L35 61.5" stroke="#d99a8a" stroke-width="1.1" stroke-linecap="round"/>`);
  },
  noel(emo) {
    const skin = '#fbe7da', hair = '#4f9384', shade = '#356b5f';
    return wrap('#dcefe9', `
      <path d="M50 23 Q53 9 62 12 Q55 14 53 23" fill="${hair}" stroke="${shade}" stroke-width=".8"/>
      <path d="M23 56 Q20 25 50 21 Q80 25 77 56 Q79 64 73 67 L27 67 Q21 64 23 56 Z" fill="${hair}" stroke="${shade}" stroke-width=".8"/>
      <path d="M20 100 Q22 81 50 79 Q78 81 80 100 Z" fill="#ece3cc"/>
      <path d="M36 82 L50 92 L64 82 L60 79 L50 86 L40 79 Z" fill="#3e3a5c"/>
      <path d="M50 92 l1.2 2.6 l2.8 .3 l-2.1 1.9 l.6 2.8 l-2.5 -1.4 l-2.5 1.4 l.6 -2.8 l-2.1 -1.9 l2.8 -.3 Z" fill="#e9c76a"/>
      ${face(skin)}
      <path d="M26 51 Q25 28 50 27 Q75 28 74 51 Q70 42 64 46 Q61 37 55 44 Q50 35 45 44 Q39 37 36 46 Q30 42 26 51 Z" fill="${hair}" stroke="${shade}" stroke-width=".8"/>
      <path d="M39 31 Q45 28 50 29" fill="none" stroke="#8cc9b9" stroke-width="1.5" stroke-linecap="round"/>
      ${eyes(emo, '#3f8a77')}${blush(emo)}${mouth(emo)}
      <circle cx="40" cy="57.5" r="7.6" fill="#fff" fill-opacity=".14" stroke="#6b5640" stroke-width="1.5"/>
      <circle cx="60" cy="57.5" r="7.6" fill="#fff" fill-opacity=".14" stroke="#6b5640" stroke-width="1.5"/>
      <path d="M47.6 57 Q50 55.4 52.4 57" fill="none" stroke="#6b5640" stroke-width="1.4"/>
      <path d="M35.5 53 L38.5 51.5" stroke="#fff" stroke-width="1.2" stroke-linecap="round" opacity=".8"/>`);
  },
  iris(emo) {
    const skin = '#fbe8e0', hair = '#5c3f71', shade = '#3f2a50';
    return wrap('#ebe1f1', `
      <path d="M23 58 Q19 23 50 20 Q81 23 77 58 L78 76 L64 76 L64 50 L36 50 L36 76 L22 76 Z" fill="${hair}" stroke="${shade}" stroke-width=".8"/>
      <path d="M20 100 Q22 81 50 79 Q78 81 80 100 Z" fill="#fff"/>
      <path d="M20 100 Q22 82 40 80 L46 100 Z M80 100 Q78 82 60 80 L54 100 Z" fill="#3d8b77"/>
      <path d="M44 80 L50 87 L56 80" fill="none" stroke="#c9ccd6" stroke-width="1.2"/>
      <rect x="61" y="88" width="10" height="5" rx="1" fill="#fff" stroke="#2c6b5a" stroke-width=".6"/>
      ${face(skin)}
      <path d="M26 48 Q26 26 50 25 Q74 26 74 48 L67 47 L64 42 L60 47 L40 47 L36 42 L33 47 Z" fill="${hair}" stroke="${shade}" stroke-width=".8"/>
      <path d="M38 30 Q44 27.5 50 28" fill="none" stroke="#9a7bb0" stroke-width="1.5" stroke-linecap="round"/>
      <rect x="64" y="33" width="9" height="2.6" rx="1.2" fill="#e9c76a" transform="rotate(-25 68 34)"/>
      ${eyes(emo, '#8a63b8', emo === 'normal' ? { lid: skin } : {})}${blush(emo)}${mouth(emo, 'flat')}`);
  },
};

function serafinForm(stage) { return stage >= 3 ? 'human' : 'cat'; }

function portraitSvg(id, emo, stage, form) {
  if (id === 'serafin') {
    const f = form || serafinForm(stage);
    if (f === 'sword') return PORTRAITS.serafinSword();
    return f === 'human' ? PORTRAITS.serafinHuman(emo) : PORTRAITS.serafinCat(emo);
  }
  return PORTRAITS[id] ? PORTRAITS[id](emo) : '';
}

// 생성 이미지 파일명 (이미지_생성_가이드.md 4장). 예: img/kaien_happy.png, img/serafin_human_normal.png
function portraitFile(id, emo, stage, form) {
  if (id === 'serafin') {
    const f = form || serafinForm(stage);
    return f === 'sword' ? 'img/serafin_sword.png?v=2' : `img/serafin_${f}_${emo}.png`;
  }
  return `img/${id}_${emo}.png`;
}

// 채팅 배경용 세로 원본 (img/full/*.jpg)
function portraitFullFile(id, emo, stage, form) {
  return portraitFile(id, emo, stage, form).replace('img/', 'img/full/').replace('.png', '.jpg');
}

// proto/img/ 에 이미지가 있으면 그걸 덮어 보여 주고, 없으면 SVG 그림이 그대로 보임
function portrait(id, emotion = 'normal', stage = 0, form) {
  const emo = ['normal', 'happy', 'flustered'].includes(emotion) ? emotion : 'normal';
  const svg = portraitSvg(id, emo, stage, form);
  if (!svg) return '';
  // 해당 표정 이미지가 없으면 같은 모습의 기본(normal) 이미지 → 그것도 없으면 SVG
  const src = portraitFile(id, emo, stage, form), fb = portraitFile(id, 'normal', stage, form);
  const onerr = src === fb ? 'this.remove()' : `if(this.dataset.fb){this.remove()}else{this.dataset.fb=1;this.src='${fb}'}`;
  return `<div style="position:relative;width:100%;height:100%">${svg}<img src="${src}" alt="" onerror="${onerr}" style="position:absolute;inset:0;width:100%;height:100%;object-fit:cover;object-position:center 20%"></div>`;
}
