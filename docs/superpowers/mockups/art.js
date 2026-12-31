// Placeholder cutout art. Every fighter is a <symbol> tinted through --tint.
const DEFS = `<svg width="0" height="0" style="position:absolute"><defs>
<filter id="sticker" x="-15%" y="-15%" width="130%" height="130%">
  <feMorphology in="SourceAlpha" operator="dilate" radius="4" result="o"/>
  <feFlood flood-color="#f3ecd8"/><feComposite in2="o" operator="in" result="p"/>
  <feMerge><feMergeNode in="p"/><feMergeNode in="SourceGraphic"/></feMerge>
</filter>
<radialGradient id="meat" cx=".38" cy=".3" r=".8"><stop offset="0" stop-color="#a8623a"/><stop offset=".55" stop-color="#7d4022"/><stop offset="1" stop-color="#4e2412"/></radialGradient>
<pattern id="quilt" width="80" height="80" patternUnits="userSpaceOnUse">
  <rect width="80" height="80" fill="#d97b29"/><rect width="40" height="40" fill="#d2c9ad"/><rect x="40" y="40" width="40" height="40" fill="#101416"/>
  <path d="M40 0l40 40V0zM0 40l40 40H0z" fill="#a84f1c"/><path d="M20 8l12 12-12 12L8 20z" fill="#d97b29"/><path d="M60 48l12 12-12 12-12-12z" fill="#3f7f95"/>
  <path d="M40 0v80M0 40h80M0 0h80M0 0v80" stroke="#f3ecd8" stroke-width="1.6" stroke-dasharray="5 4" fill="none"/>
</pattern>

<symbol id="meatball" viewBox="0 0 200 220">
  <g fill="none" stroke="#e8cf8a" stroke-width="11" stroke-linecap="round">
    <path d="M36 118C8 126 6 152 20 166"/><path d="M164 112c28-6 30-34 16-48"/><path d="M76 172c-4 14-4 20-6 30"/><path d="M126 172c4 14 6 20 8 30"/></g>
  <g fill="#101416"><path d="M44 200h34v16H38c-4-8 0-14 6-16z"/><path d="M124 200h30c8 2 12 8 8 16h-38z"/></g>
  <circle cx="20" cy="170" r="13" fill="#f3ecd8" stroke="#101416" stroke-width="4"/><circle cx="180" cy="58" r="13" fill="#f3ecd8" stroke="#101416" stroke-width="4"/>
  <path d="M100 26c22-6 44 6 54 22 18 10 24 32 18 52 6 22-6 46-24 56-14 18-40 24-58 16-24 2-44-14-52-32-14-16-14-42-2-58 6-28 34-54 64-56z" fill="url(#meat)" stroke="#2b1208" stroke-width="5"/>
  <path d="M100 28c22-6 42 4 52 20 10 6 17 15 19 26-8-4-10 12-19 8-8-3-8-14-16-12-9 2-6 24-17 24s-8-22-18-24-10 14-19 14-8-16-17-15-10 16-20 12c6-26 28-50 55-53z" fill="var(--tint,#c8321f)" stroke="#2b1208" stroke-width="4"/>
  <g fill="#4e2412"><circle cx="54" cy="136" r="5"/><circle cx="146" cy="140" r="6"/><circle cx="92" cy="164" r="4"/></g>
  <g fill="#7ea04a"><path d="M84 40l10-5 3 8-9 4z"/><path d="M126 48l9 1-3 8-8-3z"/><path d="M60 150l9-3 1 7-8 2z"/></g>
  <g fill="#fff" stroke="#101416" stroke-width="9"><rect x="44" y="86" width="50" height="38" rx="9"/><rect x="108" y="86" width="50" height="38" rx="9"/></g>
  <path d="M94 100q7-6 14 0" stroke="#101416" stroke-width="8" fill="none"/><circle cx="76" cy="106" r="8" fill="#101416"/><circle cx="130" cy="106" r="8" fill="#101416"/>
  <path d="M46 78l40-2M160 74l-42 0" stroke="#2b1208" stroke-width="8" stroke-linecap="round"/>
  <path d="M74 140q28 18 54-2" stroke="#2b1208" stroke-width="7" fill="none" stroke-linecap="round"/><path d="M88 146l12 3-1 8-10-2z" fill="#fff"/>
</symbol>

<symbol id="driver" viewBox="0 0 200 220">
  <path d="M74 160l-8 42M122 160l12 42" stroke="#2d3e55" stroke-width="26" stroke-linecap="round"/>
  <path d="M46 200h32v16H40c-2-8 0-14 6-16zM122 200h30c8 2 10 8 8 16h-38z" fill="#f3ecd8" stroke="#101416" stroke-width="4"/>
  <path d="M60 96q40-14 78 0l8 76q-46 12-92 0z" fill="var(--tint,#2f7de1)" stroke="#101416" stroke-width="5"/>
  <path d="M98 92v82" stroke="#101416" stroke-width="4"/><path d="M58 128h84l1 12H57z" fill="#f3ecd8"/>
  <circle cx="102" cy="146" r="34" fill="none" stroke="#101416" stroke-width="10"/><path d="M70 146h64M102 146v32" stroke="#101416" stroke-width="8"/><circle cx="102" cy="146" r="9" fill="#d97b29" stroke="#101416" stroke-width="3"/>
  <path d="M62 106q-24 24 8 40M136 106q26 24-2 40" stroke="var(--tint,#2f7de1)" stroke-width="20" fill="none" stroke-linecap="round"/>
  <circle cx="70" cy="146" r="11" fill="#d99a72" stroke="#101416" stroke-width="4"/><circle cx="134" cy="146" r="11" fill="#d99a72" stroke="#101416" stroke-width="4"/>
  <path d="M66 46q34-22 68 0l-2 34q-10 22-32 22T68 80z" fill="#d99a72" stroke="#101416" stroke-width="5"/>
  <path d="M56 46q2-34 46-34 42 0 42 30l18 8q-2 8-14 6l-92 0z" fill="#3b3f42" stroke="#101416" stroke-width="5"/><path d="M58 40q42-10 86 0" stroke="#101416" stroke-width="4" fill="none"/>
  <path d="M68 58h28q0 18-14 18T68 58zM104 58h28q-2 18-14 18t-14-18z" fill="#58b8d6" stroke="#101416" stroke-width="5"/>
  <path d="M82 86q9-8 18 0 9-8 18 0-8 8-18 4-10 4-18-4z" fill="#4e2412"/>
</symbol>

<symbol id="ev" viewBox="0 0 260 130">
  <path d="M14 92q-6-30 14-36l30-6 26-30q6-8 18-8h70q14 0 22 10l24 28 24 6q12 4 10 36z" fill="#8fd3c8" stroke="#101416" stroke-width="6"/>
  <path d="M74 50l20-24q4-4 10-4h28v28zM142 22h28q8 0 13 6l18 22h-59z" fill="#22343b" stroke="#101416" stroke-width="4"/>
  <path d="M14 92h238v8H18z" fill="#101416"/><rect x="236" y="62" width="14" height="10" rx="3" fill="#ffe9a8" stroke="#101416" stroke-width="3"/>
  <path d="M136 60l-14 20h12l-6 16 20-24h-13l7-12z" fill="#f2c230" stroke="#101416" stroke-width="3"/>
  <g fill="#101416"><circle cx="64" cy="98" r="24"/><circle cx="200" cy="98" r="24"/></g><g fill="#d2c9ad"><circle cx="64" cy="98" r="10"/><circle cx="200" cy="98" r="10"/></g>
</symbol>

<symbol id="blank" viewBox="0 0 200 220">
  <path d="M100 18c28 0 42 22 40 44-1 14-8 22-12 28 26 8 40 30 42 60l-22 6-8-18 4 76H56l4-76-8 18-22-6c2-30 16-52 42-60-4-6-11-14-12-28-2-22 12-44 40-44z" fill="none" stroke="currentColor" stroke-width="4" stroke-dasharray="11 8" stroke-linejoin="round"/>
</symbol>
<symbol id="box" viewBox="0 0 200 220"><rect x="30" y="50" width="140" height="160" fill="var(--tint)"/></symbol>

<symbol id="clock" viewBox="0 0 24 24"><circle cx="12" cy="12" r="10" fill="var(--face,#101416)" stroke="var(--rim,#d97b29)" stroke-width="3.4"/><path d="M12 6.6V12l3.6-3.4" stroke="var(--rim,#d97b29)" stroke-width="2.6" fill="none" stroke-linecap="round"/></symbol>
</defs></svg>`;

const cut = (id, tint, style = '', cls = '') =>
  `<svg class="cut ${cls}" viewBox="${id === 'ev' ? '0 0 260 130' : '0 0 200 220'}" style="--tint:${tint};${style}" aria-hidden="true"><use href="#${id}"/></svg>`;

const sag = (x, y, w, h, n) => { // blanket hem with a hanging scalloped edge
  let d = `M${x} ${y}H${x + w}V${y + h}`; const s = w / n;
  for (let i = 0; i < n; i++) d += `q${-s / 2} ${16 + (i % 3) * 5} ${-s} 0`;
  return d + 'z';
};
const ledge = (x, y, w) => `<path d="${sag(x, y, w, 20, Math.round(w / 40))}" fill="url(#quilt)" stroke="#101416" stroke-width="5"/><path d="M${x - 5} ${y}h${w + 10}" stroke="#f3ecd8" stroke-width="9" stroke-linecap="round"/>`;

const STAGES = {
  standard: { name: 'Standard stage', plats: [[330, 372, 170], [780, 372, 170], [555, 262, 170]], main: [250, 490, 780] },
  big: { name: 'Big stage', plats: [[190, 392, 170], [920, 392, 170], [420, 300, 160], [700, 300, 160], [560, 196, 160]], main: [110, 500, 1060] },
};
const stageArt = key => {
  const s = STAGES[key], [x, y, w] = s.main;
  let ticks = ''; for (let i = 0; i < 12; i++) ticks += `<path d="M640 88v${i % 3 ? 16 : 34}" transform="rotate(${i * 30} 640 290)"/>`;
  return `<svg class="scene" viewBox="0 0 1280 720" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
  <defs><linearGradient id="dusk" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2a2430"/><stop offset=".6" stop-color="#7d3f3a"/><stop offset="1" stop-color="#c8643f"/></linearGradient></defs>
  <rect width="1280" height="720" fill="url(#dusk)"/>
  <g opacity=".5"><circle cx="640" cy="290" r="236" fill="#3a2a31" stroke="#a5563a" stroke-width="20"/><g stroke="#a5563a" stroke-width="12" stroke-linecap="round">${ticks}<path d="M640 290V150M640 290l92-86" stroke-width="20"/></g></g>
  <path d="M0 610q160-70 330-20t360-10 330 0 260-30v170H0z" fill="#3b2226"/>
  <path d="${sag(x + 60, y + 30, w - 120, 90, Math.round(w / 90))}" fill="#4a2a20" stroke="#101416" stroke-width="5"/>
  <path d="${sag(x, y, w, 52, Math.round(w / 56))}" fill="url(#quilt)" stroke="#101416" stroke-width="6"/>
  <path d="M${x - 6} ${y}h${w + 12}" stroke="#f3ecd8" stroke-width="12" stroke-linecap="round"/>
  ${s.plats.map(p => ledge(...p)).join('')}</svg>`;
};
