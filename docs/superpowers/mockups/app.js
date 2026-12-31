document.getElementById('defs').innerHTML = DEFS;
const $ = (s, r = document) => r.querySelector(s), $$ = (s, r = document) => [...r.querySelectorAll(s)];
const stage = $('#stage'), clamp = (v, a, b) => Math.max(a, Math.min(b, v));

/* Sample data. Handles are made up. */
const TINTS = ['#e8352e', '#2f7de1', '#f2c230', '#3daa5c', '#9b5de0', '#f08bc0', '#27b7b7', '#e9e4d4'];
const CAST = { meatball: 'Meatball with Glasses', driver: 'The Driver' };
const P = [
  { n: 'bigspoon', f: 'meatball', ping: 0, ready: true, pct: 47, lives: 3 },
  { n: 'GravyDad', f: 'driver', ping: 34, ready: true, pct: 112, lives: 2 },
  { n: 'kegstand_kev', f: 'driver', ping: 58, ready: true, pct: 8, lives: 4 },
  { n: 'naptime', f: 'meatball', ping: 141, ready: false, pct: 163, lives: 1 },
  { n: 'burrito_bo', f: 'meatball', ping: 41, ready: true, pct: 71, lives: 1 },
  { n: 'mothman', f: 'driver', ping: 66, ready: true, pct: 0, lives: 0 },
  { n: 'softserve', f: 'driver', ping: 29, ready: true, pct: 95, lives: 2 },
  { n: 'uncle_rob', f: 'meatball', ping: 88, ready: true, pct: 24, lives: 2 },
].map((p, i) => ({ ...p, c: TINTS[i] }));
const S = { fighter: 'meatball', tint: 0, ready: false, lives: 4, mins: 8, stage: 'standard', lives8: 2, stage8: 'big', copied: false,
  tab: 'controls', upJump: false, full: true, vol: { Everything: 80, Music: 55, 'Hits and voices': 90 }, listen: null,
  dummies: 2, dmg: 60, hits: true, paused: true, frame: 8, pf: 'meatball', pstage: 'standard', code: '' };
const BINDS = [['Move', 'A and D', 'Left stick'], ['Jump', 'Space', 'A'], ['Attack', 'J', 'X'], ['Special', 'K', 'B'],
  ['Shield', 'L', 'Right trigger'], ['Grab', 'I', 'Right bumper'], ['Smash attack', 'U', 'Right stick']];

/* Shared pieces */
const ink = (k, st) => `<i class="ink ${k}" style="${st}"></i>`;
const back = (floor = 64, wedge = '') => `<div class="ground"></div><div class="wedge ${wedge}"></div><div class="floor" style="height:${floor + 40}px;clip-path:polygon(0 40px,100% 0,100% 100%,0 100%)"></div>`;
const keys = (a, r = '') => `<div class="keys ${r}">${a.map(([k, t]) => `<span><kbd>${k}</kbd>${t}</span>`).join('')}</div>`;
const title = t => `<h1 class="shout tilt" style="left:48px;top:44px;font-size:58px;color:#fff;isolation:isolate;padding:16px 40px">${ink('stroke', 'inset:-34px -70px -32px -70px')}${t}</h1>`;
const item = (t, go, x = '') => `<button class="item ${x.includes('m!') ? 'm' : ''}" ${go ? `data-go="${go}"` : ''} ${x.replace('m!', '')}>${t}</button>`;
const heat = p => p < 40 ? '#fff' : p < 80 ? '#ffd76a' : p < 120 ? '#ff9a3d' : '#ff4a3a';
const clocks = n => Array(n).fill('<svg><use href="#clock"/></svg>').join('');
const stepper = (k, v, lo, hi, l) => `<span class="step" role="group" aria-label="${l}"><button data-step="${k},-1" ${v <= lo ? 'disabled' : ''} aria-label="Fewer">-</button><b>${v}</b><button data-step="${k},1" ${v >= hi ? 'disabled' : ''} aria-label="More">+</button></span>`;
const toggle = (k, l) => `<button class="tog" role="switch" aria-checked="${S[k]}" aria-label="${l}" data-tog="${k}"></button>`;

const hud = (list, eight) => `<div class="hud ${eight ? 'eight' : ''}">${list.map(p => `<div class="pl ${p.lives ? '' : 'out'}" style="--c:${p.c};--heat:${heat(p.pct)}">
  ${ink('stroke', '')}<div class="face">${cut(p.f, p.c)}</div>
  <div class="lv">${clocks(p.lives)}</div><div class="pct">${p.lives ? `${p.pct}<small>%</small>` : 'Out'}</div><div class="nm">${p.n}</div></div>`).join('')}</div>`;
const fighter = (p, x, y, o = {}) => `<div style="left:${x - 50}px;top:${y - 110}px;width:100px">
  ${cut(o.f || p.f, p.c, `width:100px;height:110px;transform:${o.flip ? 'scaleX(-1)' : ''} rotate(${o.r || 0}deg)`)}
  <div class="tag" style="--c:${p.c};position:absolute;left:-40px;width:180px;top:-32px">${p.n}</div></div>`;
const offscreen = (p, side, y) => `<div class="off ${side}" style="--c:${p.c};${side === 'L' ? 'left' : 'right'}:30px;top:${y}px">${cut(p.f, p.c)}</div>`;
const debug = rows => `<table class="debug">${rows.map(r => `<tr>${r.map(c => `<td>${c}</td>`).join('')}</tr>`).join('')}</table>`;
const poof = (x, y, s = 1) => `<svg style="left:${x - 60 * s}px;top:${y - 60 * s}px;width:${120 * s}px" viewBox="0 0 120 120"><path d="M60 2l12 32 30-18-14 32 32 10-32 12 16 32-32-16-10 32-14-32-30 16 14-32L0 60l32-12L18 18l30 16z" fill="#fff" stroke="#101416" stroke-width="5"/><path d="M60 28l7 19 17-8-8 17 18 5-18 7 8 17-18-8-6 18-8-18-16 8 7-17-17-7 17-6-8-17 17 9z" fill="#f2c230"/></svg>`;

const errorScreen = (head, body, actions, size = 62) => `${back(70, 'r')}
  <div style="left:40px;bottom:48px">${cut('meatball', TINTS[0], 'width:300px;height:330px;transform:rotate(-96deg)')}</div>
  <div class="slam" style="left:250px;top:36px;width:1010px;height:400px;isolation:isolate;display:grid;place-items:center;text-align:center" role="alert">
    ${ink('burst', 'inset:-30px -60px')}<h1 class="shout" style="color:#fff;font-size:${size}px;max-width:680px">${head}</h1></div>
  <div style="left:480px;top:448px;width:720px"><p style="font-size:21px;max-width:36em">${body}</p>
  <div class="items" style="flex-direction:row;gap:26px;margin:14px 0 0 -26px">${actions}</div></div>`;

/* Screens. go(id) renders by id; the note explains the state under the frame. */
const lobby = (host, n) => {
  const me = host ? 0 : 1, list = P.slice(0, n).map((p, i) => i === me ? { ...p, f: S.fighter, c: TINTS[S.tint], ready: host || S.ready } : p);
  while (list.some((p, i) => i !== me && p.f === S.fighter && p.c === TINTS[S.tint])) S.tint = (S.tint + 1) % 8;
  list[me].c = TINTS[S.tint];
  const waiting = list.filter(p => !p.ready).map(p => p.n), taken = list.filter((p, i) => i !== me && p.f === S.fighter).map(p => p.c);
  const k8 = n > 4 ? '8' : '', lives = S['lives' + k8], big = S['stage' + k8];
  return `${back(300)}
  <div class="tilt" style="left:44px;top:28px;width:560px;height:150px;isolation:isolate;color:#fff">${ink('stroke', 'inset:-34px -90px -30px -76px')}
    <div style="position:absolute;left:34px;top:24px;font-size:17px">Join code</div>
    <div class="shout" style="position:absolute;left:32px;top:50px;font-size:78px;letter-spacing:.05em">K7QMX</div>
    <button class="plainbtn" data-copy style="position:absolute;left:414px;top:66px;width:112px;text-align:center">${S.copied ? 'Copied' : 'Copy'}</button></div>
  <div style="left:724px;top:52px;width:220px"><svg viewBox="0 0 1280 720" style="width:208px;height:117px;display:block;border:5px solid var(--paper);transform:rotate(2deg)">${stageArt(big)}</svg></div>
  <div style="left:962px;top:48px;width:290px"><div class="row" style="justify-content:flex-start;gap:8px;margin-bottom:10px">${host
      ? `<button class="pick" data-set="stage${k8},standard" aria-pressed="${big === 'standard'}">Standard</button><button class="pick" data-set="stage${k8},big" aria-pressed="${big === 'big'}">Big</button>`
      : `<b style="font-size:21px">${STAGES[big].name}</b>`}</div>
    <div class="row" style="height:40px"><span>Lives each</span>${host ? stepper('lives' + k8, lives, 1, 9, 'Lives each') : `<b class="shout" style="font-size:28px">${lives}</b>`}</div>
    <div class="row" style="height:40px"><span>Minutes</span>${host ? stepper('mins', S.mins, 1, 20, 'Minutes') : `<b class="shout" style="font-size:28px">${S.mins}</b>`}</div></div>
  ${Array.from({ length: 8 }, (_, i) => { const p = list[i], x = 40 + i * 151, y = 280 - i * 4.9; return p
    ? `<div class="spot" style="left:${x}px;top:${y}px">${cut(p.f, p.c)}${p.ready ? '<div class="stamp">Ready</div>' : ''}
       <div class="who">${p.n}${i === me ? ' (you)' : ''}<div class="net">${i === me ? (host ? 'Hosting' : bars(34)) : bars(p.ping || 34)}</div></div></div>`
    : `<div class="spot open" style="left:${x}px;top:${y}px"><svg viewBox="0 0 200 220" style="width:128px;height:141px"><use href="#blank"/></svg><div class="who">Open spot</div></div>`; }).join('')}
  <div class="dark" style="left:44px;top:524px;color:var(--cream)"><div style="margin-bottom:8px">Your fighter: <b style="color:var(--paper)">${CAST[S.fighter]}</b></div>
    <div style="display:flex;gap:10px">${Object.keys(CAST).map(f => `<button class="tile" data-set="fighter,${f}" aria-pressed="${S.fighter === f}" aria-label="${CAST[f]}">${cut(f, TINTS[S.tint])}</button>`).join('')}
    ${'<div class="tile no" title="Not cut out yet"><svg viewBox="0 0 200 220" style="width:96px;height:106px;margin:3px 8px"><use href="#blank"/></svg></div>'.repeat(3)}</div></div>
  <div class="dark" style="left:690px;top:524px;color:var(--cream)"><div style="margin-bottom:12px">Colour</div>
    <div style="display:grid;grid-template-columns:repeat(4,36px);gap:16px">${TINTS.map((c, i) => `<button class="tint" style="--c:${c}" data-set="tint,${i}" aria-pressed="${S.tint === i}" ${taken.includes(c) ? 'disabled title="Taken"' : ''} aria-label="Colour ${i + 1}"></button>`).join('')}</div></div>
  <div class="dark" style="left:924px;top:528px;width:330px;color:var(--cream)"><div class="items" style="margin-left:0">${host
      ? item('Start match', n > 4 ? 'match8' : 'match', `m! data-first ${waiting.length ? 'disabled' : ''}`)
      : `<button class="item on" data-tog="ready" data-first>${S.ready ? 'Not ready' : 'Ready'}</button>`}</div>
    <p style="margin:12px 0 0 26px;font-size:16px;height:44px">${!host && !S.ready ? 'Pick a fighter, then ready up.' : waiting.length ? `Waiting for ${waiting.join(', ')}` : host ? 'Everyone is ready.' : 'Waiting for the host to start.'}</p></div>
  ${keys([['Esc', 'Leave lobby']], 'r')}`;
};
const bars = ms => { const q = ms < 60 ? 3 : ms < 120 ? 2 : 1, c = ['', '#ff6a5a', '#f2c230', '#7cc4da'][q];
  return `<span class="bars" role="img" aria-label="${['', 'Poor', 'Okay', 'Good'][q]} connection">${[1, 2, 3].map(i => `<i ${i <= q ? `style="background:${c}"` : ''}></i>`).join('')}</span>${ms} ms`; };

const scene4 = () => stageArt('standard') + poof(612, 432, 1.1) +
  fighter(P[0], 540, 486, { r: 14 }) + fighter(P[1], 690, 470, { r: 22, flip: 1 }) + fighter(P[2], 865, 370, { flip: 1 }) + offscreen(P[3], 'L', 300);
const boxes = () => { const at = [[210, 520], [308, 520], [430, 440], [560, 520], [640, 400], [790, 520], [930, 450], [1080, 520]];
  return `<div style="inset:0;background:#1c2225"></div><div style="left:80px;top:520px;width:1120px;height:16px;background:var(--cream)"></div>` +
  P.map((p, i) => { const [x, y] = at[i]; return `<div style="left:${x - 26}px;top:${y - 58}px;width:52px;height:58px;background:${p.c}"></div><div class="tag" style="--c:${p.c};left:${x - 70}px;top:${y - 108}px;width:140px">${i ? 'Bot ' + i : 'You'}<br>${p.pct}%</div>`; }).join('') +
  `<div class="hit" style="left:236px;top:472px;width:56px;height:36px;border-radius:0"></div>`; };
const netRows = [['Tick', '7,412'], ['Confirmed tick', '7,408'], ['Rollback ticks', '3'], ['Waiting', '0'], ['Checksums', 'OK'], ['Frame time', '4.1 ms']];
const joinScreen = (msg, val = '') => `${back(64)}${title('Join a game')}
  <div style="left:330px;top:246px;width:640px"><p style="margin-bottom:16px;font-size:21px" id="lbl">Type the 5-character code your host gave you.</p>
  <div class="cells ${msg ? 'bad' : ''}">${[0, 1, 2, 3, 4].map(i => `<input maxlength="1" aria-label="Character ${i + 1}" value="${val[i] || ''}" autocomplete="off" spellcheck="false" ${i === (val ? 4 : 0) ? 'data-first' : ''}>`).join('')}</div>
  <p role="alert" style="margin:20px 0 0;height:32px;font-weight:bold;font-size:22px">${msg || ''}</p>
  <div class="items" style="margin:16px 0 0 -34px"><button class="item on" data-join>Join</button></div></div>
  <div style="right:40px;bottom:88px">${cut('driver', TINTS[1], 'width:210px;height:231px;transform:rotate(5deg)')}</div>${keys([['Esc', 'Back']])}`;

const menu = (steam, one) => `${back(48)}
  <h1 class="title"><img src="art/blanket-time-smash-logo.png" alt="Blanket Time Smash"></h1>
  <div class="items big" style="left:800px;top:${one ? 190 : 150}px;transform:rotate(-3deg)">
   ${one ? `${item('Host', 's1lobby', `${steam ? 'data-first' : 'disabled'}`)}
     <div style="display:flex;align-items:center;gap:4px">${item('Join', 's1lobby', `${steam ? '' : 'disabled'}`)}<input aria-label="Join code" placeholder="Code" maxlength="8" style="width:190px;height:58px;border:0;background:var(--paper);padding:0 16px;font:400 32px var(--shout);text-transform:uppercase"></div>
     ${item('Offline test', 's1match')}${item('Quit', 'splash')}`
   : `${item('Host', 'lobby', steam ? 'data-first' : 'disabled')}${item('Join', 'join', steam ? '' : 'disabled')}${item('Practice', 'practice', steam ? '' : 'data-first')}${item('Settings', 'settings')}${item('Quit', 'splash')}`}</div>
  ${steam ? '' : `<p role="alert" style="left:1024px;top:158px;width:232px;background:var(--red);color:#fff;font-weight:bold;padding:12px 16px;transform:rotate(-3deg);font-size:16px">Steam isn't running. Open Steam, then try again.</p>`}
  <div style="right:24px;bottom:12px;color:var(--cream);font-size:14px">Version 0.1.0</div>`;

const results = draw => { const order = draw ? [P[1], P[2], P[0], P[3]] : [P[1], P[2], P[0], P[3]], w = order[0];
  const place = draw ? ['1st', '1st', '3rd', '4th'] : ['1st', '2nd', '3rd', '4th'], how = draw ? ['1 life, 64%', '1 life, 64%', 'Out at 6:41', 'Out at 3:12'] : ['2 lives, 112%', 'Out at 7:05', 'Out at 6:41', 'Out at 3:12'];
  return `${back(118, 'r')}
  ${draw ? `<div style="left:20px;top:250px">${cut('driver', w.c, 'width:330px;height:363px;transform:rotate(-4deg)')}</div><div style="left:290px;top:270px">${cut('driver', P[2].c, 'width:310px;height:341px;transform:rotate(5deg) scaleX(-1)')}</div>`
    : `<div style="left:30px;top:372px">${cut('ev', w.c, 'width:560px;height:280px')}</div><div style="left:70px;top:38px">${cut('driver', w.c, 'width:460px;height:506px;transform:rotate(-4deg)')}</div>`}
  <div class="slam" style="left:${draw ? 60 : 500}px;top:${draw ? 10 : 6}px;width:760px;height:260px;isolation:isolate;color:#fff;display:grid;place-content:center;text-align:center">${ink('burst', 'inset:-46px -70px')}
    <h1 class="shout" style="font-size:${draw ? 92 : 70}px">${draw ? "It's a draw" : w.n + ' wins!'}</h1>${draw ? '' : `<div style="font-size:20px;margin-top:10px">${CAST[w.f]}</div>`}</div>
  <ol style="left:${draw ? 690 : 660}px;top:${draw ? 262 : 268}px;width:560px;list-style:none;padding:0">${order.map((p, i) => draw || i ? `<li style="display:flex;align-items:center;gap:18px;height:${draw ? 70 : 84}px;margin-left:${(i - (draw ? 0 : 1)) * 14}px">
    <b class="shout" style="font-size:${i < 2 ? 42 : 34}px;width:92px">${place[i]}</b><span style="width:62px;height:62px;overflow:hidden;background:var(--soot);flex:none">${cut(p.f, p.c, 'width:76px;height:84px;margin:4px -7px;filter:none')}</span>
    <span><b style="font-size:21px">${p.n}</b><br>${how[i]}</span></li>` : '').join('')}</ol>
  <div class="dark" style="left:640px;bottom:26px;color:var(--cream)"><div class="items" style="flex-direction:row;gap:20px">${item('Rematch', 'match', 'm! data-first')}${item('Return to lobby', 'lobbyready', 'm!')}</div></div>
  <p style="left:44px;bottom:40px;color:var(--cream)">2 of 4 want a rematch</p>`; };

const practice = () => { const pl = STAGES[S.pstage].plats, at = [[600], [745], [890], [345], ...pl.slice(0, 3).map(q => [q[0] + q[2] / 2, q[1] - 4])], me = { n: 'You', f: S.pf, c: TINTS[0], pct: 0, lives: 1 }, hx = S.frame > 5 && S.frame < 12;
  const d = Array.from({ length: S.dummies }, (_, i) => ({ n: 'Dummy ' + (i + 1), f: i % 2 ? 'meatball' : 'driver', c: TINTS[i + 1], pct: S.dmg, lives: 1 }));
  const nudge = S.pstage === 'big' ? 10 : 0, sx = x => x - 90, gy = i => at[i][1] || 486 + nudge;
  return `<div style="inset:0 0 0 -90px;width:1280px">${stageArt(S.pstage)}</div>
  ${d.map((p, i) => fighter(p, sx(at[i][0]), gy(i), { flip: 1 })).join('')}
  ${fighter(me, sx(505), 486 + nudge, { r: S.frame > 3 && S.frame < 16 ? 16 : 0 })}
  ${S.hits ? d.map((p, i) => `<div class="hurt" style="left:${sx(at[i][0]) - 32}px;top:${gy(i) - 104}px;width:64px;height:102px"></div>`).join('') + `<div class="hurt" style="left:${sx(505) - 40}px;top:${386 + nudge}px;width:80px;height:96px"></div>` + (hx ? `<div class="hit" style="left:${sx(505) + 26}px;top:${402 + nudge}px;width:64px;height:64px"></div>` : '') : ''}
  <div class="hud" style="width:930px"><div class="hud ${S.dummies > 2 ? 'eight' : ''}" style="position:static;width:auto;${S.dummies > 5 ? 'zoom:.7;margin-right:40px' : ''}">${hud([me, ...d]).replace(/^<div class="hud ">|<\/div>$/g, '').replace(/<div class="lv">.*?<\/div>/gs, '')}</div></div>
  <div style="left:28px;top:22px;color:#fff;font-weight:bold;-webkit-text-stroke:5px var(--ink);paint-order:stroke;font-size:19px">${S.paused ? `Paused on frame ${S.frame} of 24` : 'Playing'}</div>
  <div class="panel dark"><h1 class="shout" style="font-size:38px;color:var(--paper);margin-bottom:14px">Practice</h1>
    <div style="margin-bottom:6px">You</div><div style="display:flex;gap:10px;margin-bottom:12px">${Object.keys(CAST).map(f => `<button class="tile" style="width:84px;height:84px" data-set="pf,${f}" aria-pressed="${S.pf === f}" aria-label="${CAST[f]}">${cut(f, TINTS[0], 'width:72px;height:79px;margin:6px')}</button>`).join('')}</div>
    <div style="margin-bottom:6px">Stage</div><div style="display:flex;gap:8px;margin-bottom:12px">${['standard', 'big'].map(s => `<button class="slab" data-set="pstage,${s}" aria-pressed="${S.pstage === s}" style="${S.pstage === s ? 'background:var(--ground)' : ''}">${s === 'big' ? 'Big' : 'Standard'}</button>`).join('')}</div>
    <div class="row" style="height:46px"><span>Dummies</span>${stepper('dummies', S.dummies, 1, 7, 'Dummies')}</div>
    <label style="display:block;margin-top:6px"><span class="row"><span>Dummy damage</span><b class="shout" style="font-size:22px" id="dmg">${S.dmg}%</b></span><input type="range" min="0" max="300" value="${S.dmg}" data-range="dmg"></label>
    <div class="row" style="height:52px"><span>Show hit areas</span>${toggle('hits', 'Show hit areas')}</div>
    <div style="display:grid;grid-template-columns:1fr 1fr;gap:10px;margin-top:8px"><button class="slab" data-tog="paused" data-first>${S.paused ? 'Play' : 'Pause'}</button><button class="slab" data-frame ${S.paused ? '' : 'disabled'}>Next frame</button>
    <button class="slab" data-reset style="grid-column:1/3;background:var(--orange)">Reset positions</button></div>
    <div style="margin-top:20px"><kbd>Esc</kbd>Main menu</div></div>`; };

const settings = () => { const T = { controls: 'Controls', sound: 'Sound', screen: 'Screen' };
  const body = { controls: `<table class="binds"><tr><th></th><th>Keyboard</th><th>Controller</th></tr>${BINDS.map((b, i) => `<tr><td>${b[0]}</td>${[1, 2].map(k => `<td><button data-bind="${i},${k}" class="${S.listen === i + ',' + k ? 'wait' : ''}">${S.listen === i + ',' + k ? (k === 1 ? 'Press a key' : 'Press a button') : b[k]}</button></td>`).join('')}</tr>`).join('')}</table>
      <div class="row" style="width:594px;margin-top:16px"><span><b>Push up to jump</b></span>${toggle('upJump', 'Push up to jump')}</div>`,
    sound: Object.entries(S.vol).map(([k, v]) => `<label style="display:block;width:560px;margin-bottom:26px"><span class="row"><b>${k}</b><b class="shout" style="font-size:26px">${v}</b></span><input type="range" min="0" max="100" value="${v}" data-vol="${k}"></label>`).join(''),
    screen: `<div style="width:560px"><div class="row" style="height:60px"><b>Full screen</b>${toggle('full', 'Full screen')}</div></div>` }[S.tab];
  return `${back(64)}${title('Settings')}<div class="items" style="left:70px;top:232px;gap:8px" role="tablist">${Object.keys(T).map(k => `<button class="item m ${S.tab === k ? 'on' : ''}" role="tab" aria-selected="${S.tab === k}" data-set="tab,${k}" ${S.tab === k ? 'data-first' : ''}>${T[k]}</button>`).join('')}</div>
  <div style="left:400px;top:${S.tab === 'controls' ? 176 : 238}px;width:800px">${body}</div>${keys([['Esc', 'Back']])}`; };

const quitTo = (t, id) => item(t, id, 'm! data-first');
const SCREENS = {
  splash: ['Start', 'Splash', () => `<div style="inset:0;background:var(--soot)"></div><button data-go="menu" data-first aria-label="Continue" style="left:254px;top:42px;width:772px;height:636px"><img src="art/blanket-time-smash-logo-dark.png" alt="Blanket Time Smash" width="772" height="636"></button>`, 'Startup splash: the dark version of the combined logo on soot. Click to continue.', 'menu'],
  menu: ['Start', 'Main menu', () => menu(true), 'Arrow keys move the ink, Enter selects. Logo and Smash together make the title.'],
  join: ['Start', 'Join', () => joinScreen(), 'Lowercase, spaces and pasted codes all work. Try ABCDE, FULLX or VERSN to see each error; any other valid code joins.', 'menu'],
  settings: ['Start', 'Settings', settings, 'Click a binding, then press a key. The spec sets rebinding and "push up to jump" (off by default); sound and screen options are my additions.', 'menu'],
  lobby: ['Lobby', 'Host, waiting', () => lobby(true, 4), 'The host edits stage and rules. Start stays off until everyone is ready.', 'menu'],
  lobbyready: ['Lobby', 'Host, full lobby', () => lobby(true, 8), 'Eight players defaults to 2 lives and the big stage; the host can change both. Here everyone but naptime is ready.', 'menu'],
  guest: ['Lobby', 'Guest', () => lobby(false, 4), 'Guests see the rules but cannot change them. Taken colours are switched off when two people pick the same fighter.', 'menu'],
  match: ['Match', '4 players', () => scene4() + `<div class="time">5:37</div>` + hud(P.slice(0, 4)), 'Clocks are lives. Damage heats from white to red. naptime is off-screen, so a marker points to them. Esc jumps to results.', 'results'],
  match8: ['Match', '8 players', () => stageArt('big') + poof(505, 440) + fighter(P[0], 430, 494, { r: 14 }) + fighter(P[1], 580, 484, { r: 20, flip: 1 }) + fighter(P[2], 278, 388) + fighter(P[3], 1000, 388, { flip: 1 }) + fighter(P[4], 780, 294, { flip: 1 }) + fighter(P[6], 850, 494) + offscreen(P[7], 'R', 220) + `<div class="time">3:20</div>` + hud(P, true), 'The same HUD, compact. mothman is out and still watching.', 'results'],
  watching: ['Match', "You're out", () => stageArt('standard') + poof(700, 432) + fighter(P[1], 630, 486, { r: 14 }) + fighter(P[2], 775, 478, { flip: 1, r: 14 }) + `<div class="time">2:04</div><div class="tilt" style="left:36px;top:36px;isolation:isolate;color:#fff;padding:16px 34px">${ink('stroke', 'inset:-22px -44px')}<b class="shout" style="font-size:32px">You're out</b><div>Watching the rest of the match</div></div>` + hud(P.slice(0, 4).map((p, i) => i === 0 || i === 3 ? { ...p, lives: 0 } : p)), 'Knocked-out players keep watching.', 'results'],
  waiting: ['Match', 'Waiting for a player', () => scene4() + `<div style="inset:0;background:#080a0b80"></div><div class="slam" style="left:240px;top:210px;width:800px;height:240px;isolation:isolate;display:grid;place-items:center">${ink('stroke', 'inset:-10px -40px')}<b class="shout" style="color:#fff;font-size:46px">Waiting for naptime...</b></div>` + hud(P.slice(0, 4)), 'Shows when play has been paused for over half a second.', 'match'],
  overlay: ['Match', 'F3 connection overlay', () => scene4() + `<div class="time">5:37</div>` + hud(P.slice(0, 4)) + debug([...netRows, ['GravyDad', '34 ms, direct'], ['kegstand_kev', '58 ms, direct'], ['naptime', '141 ms, relayed']]), 'F3 toggles this in any match.', 'match'],
  results: ['Results', 'Winner', () => results(false), 'Placement, then rematch or return to lobby.', 'lobby'],
  draw: ['Results', 'Draw', () => results(true), 'Time ran out with equal lives and damage.', 'lobby'],
  practice: ['Practice', 'Practice', practice, 'The panel is live: dummies, damage, hit areas, stage and frame step. The attack lands on frames 6 to 11. Play does not animate yet.', 'menu'],
  steam: ['Errors', 'Steam not running', () => menu(false), 'Host and Join switch off. Practice still works.', 'menu'],
  badcode: ['Errors', 'Wrong code', () => joinScreen('No game found with that code.', 'ABCDE'), 'Code errors stay on the join screen so the code can be fixed in place.', 'menu'],
  full: ['Errors', 'Full lobby', () => errorScreen('That game is full.', 'It already has 8 players. Ask the host to tell you when a spot opens.', item('Back to join', 'join', 'm! data-first') + item('Main menu', 'menu', 'm!')), '', 'join'],
  version: ['Errors', 'Version mismatch', () => errorScreen('You need the latest version.', 'You have 0.1.0 and the host has 0.2.0. Ask the host for the new zip, then join again.', quitTo('Main menu', 'menu'), 56), '', 'menu'],
  lost: ['Errors', 'Lost connection', () => errorScreen('You lost connection.', 'The match is carrying on without you. You can join the next one from the lobby with the same code.', item('Join again', 'join', 'm! data-first') + item('Main menu', 'menu', 'm!')), 'Rejoining a match in progress is out of scope, so this points to the next one.', 'menu'],
  desync: ['Errors', 'Games out of step', () => errorScreen('The match had to stop.', "Your game and naptime's stopped matching, so nobody gets the win. Logs were saved for debugging.", item('Return to lobby', 'lobby', 'm! data-first') + item('Open logs', '', 'm!'), 56), 'Shown when checksums disagree.', 'lobby'],
  s1menu: ['Stage 1 build', 'Menu', () => menu(true, true), 'Task 8 of the current plan: Host, Join with a code box, Offline test, Quit.', 'splash'],
  s1lobby: ['Stage 1 build', 'Lobby', () => `${back(64)}<div class="tilt" style="left:60px;top:60px;width:560px;height:170px;isolation:isolate;color:#fff">${ink('stroke', 'inset:-34px -110px -30px -76px')}<div style="position:absolute;left:34px;top:30px">Join code</div><div class="shout" style="position:absolute;left:32px;top:58px;font-size:84px;letter-spacing:.05em">K7QMX</div><button class="plainbtn" data-copy style="position:absolute;left:432px;top:78px;width:112px;text-align:center">${S.copied ? 'Copied' : 'Copy'}</button></div>
    <ol style="left:760px;top:120px;width:420px;list-style:none;padding:0;font-size:24px;font-weight:bold">${Array.from({ length: 8 }, (_, i) => `<li style="height:56px;display:flex;align-items:center;gap:18px;${i > 3 ? 'font-weight:normal;color:#101416b3' : ''}"><span style="width:34px;height:38px;${i > 3 ? 'border:3px dashed #101416b3' : `background:${TINTS[i]};border:3px solid var(--soot)`}"></span>${i < 4 ? P[i].n + (i ? '' : ' (host)') : 'Open spot'}</li>`).join('')}</ol>
    <div class="items" style="left:70px;top:440px">${item('Start match', 's1match', 'data-first')}</div><p style="left:104px;top:520px">4 of 8 players. You need at least 2.</p>${keys([['Esc', 'Leave lobby']])}`, 'Task 9: code with copy, player names, and Start for the host.', 's1menu'],
  s1match: ['Stage 1 build', 'Box match with F3', () => boxes() + debug(netRows) + keys([['A D', 'Move'], ['Space', 'Jump'], ['J', 'Attack'], ['F3', 'Overlay'], ['Esc', 'Leave']]), 'Eight boxes with name and damage above each, the attack area while active, and the overlay.', 's1menu'],
  s1end: ['Stage 1 build', 'Match ended', () => boxes() + `<div style="inset:0;background:#080a0b99"></div><div class="dark" style="left:240px;top:210px;width:800px;color:var(--cream);text-align:center"><h1 class="shout" style="color:#fff;font-size:50px">You lost connection.</h1><div class="items" style="align-items:center;margin-top:34px">${quitTo('Back to menu', 's1menu')}</div></div>`, 'When a session ends: the reason, and a button back to the menu.', 's1menu'],
};

/* Shell */
const rail = $('#rail'), bare = location.search.includes('bare');
document.body.classList.toggle('bare', bare);
{ let g = '', opts = '', html = ''; for (const [id, [grp, name]] of Object.entries(SCREENS)) { if (grp !== g) { html += `<h2>${grp}</h2>`; opts += `${g ? '</optgroup>' : ''}<optgroup label="${grp}">`; g = grp; } html += `<button data-nav="${id}">${name}</button>`; opts += `<option value="${id}">${name}</option>`; }
  rail.innerHTML = html + `<select aria-label="Screen">${opts}</optgroup></select>`; }
let cur;
const fit = () => { const v = $('#view'), k = bare ? 1 : Math.min((v.clientWidth - 28) / 1280, (v.clientHeight - 90) / 720); $('#fit').style.cssText = `width:${1280 * k}px;height:${720 * k}px`; stage.style.transform = `scale(${k})`; };
const sig = e => e && stage.contains(e) ? [...e.attributes].filter(a => a.name.startsWith('data-') && a.name !== 'data-first').map(a => `[${a.name}="${CSS.escape(a.value)}"]`).join('') : '';
function draw(keep) { const s = keep && sig(document.activeElement); stage.innerHTML = SCREENS[cur][2](); $('#note').textContent = SCREENS[cur][3];
  const f = (s && $(s, stage)) || $('[data-first]:not(:disabled)', stage); if (f) f.focus({ preventScroll: true });
  if (keep) $$('.slam', stage).forEach(e => e.classList.remove('slam')); }
function go(id) { if (!SCREENS[id]) id = 'menu'; cur = id; S.copied = false; S.listen = null; draw(); if (location.hash !== '#' + id) history.replaceState(null, '', '#' + id);
  $$('[data-nav]').forEach(b => b.setAttribute('aria-current', b.dataset.nav === id)); $('select', rail).value = id; }
rail.onclick = e => e.target.dataset.nav && go(e.target.dataset.nav);
$('select', rail).onchange = e => go(e.target.value);

const tryJoin = () => { const v = $$('.cells input').map(i => i.value).join('').toUpperCase(); if (v.length < 5) return $$('.cells input').find(i => !i.value).focus(); go({ ABCDE: 'badcode', FULLX: 'full', VERSN: 'version' }[v] || 'guest'); };
stage.onclick = e => { const b = e.target.closest('button'); if (!b) return; const d = b.dataset;
  if (d.go) return go(d.go);
  if ('join' in d) return tryJoin();
  if ('copy' in d) { navigator.clipboard?.writeText('K7QMX').catch(() => {}); S.copied = true; }
  else if (d.step) { const [k, n] = d.step.split(','); S[k] = clamp(S[k] + +n, 1, { lives: 9, lives8: 9, mins: 20, dummies: 7 }[k]); }
  else if (d.set) { const [k, v] = d.set.split(','); S[k] = k === 'tint' ? +v : v; }
  else if (d.tog) S[d.tog] = !S[d.tog];
  else if ('frame' in d) S.frame = S.frame % 24 + 1;
  else if ('reset' in d) S.frame = 1;
  else if (d.bind) S.listen = d.bind;
  else return;
  draw(true); };
stage.oninput = e => { const t = e.target, d = t.dataset;
  if (d.range) { S.dmg = +t.value; $('#dmg').textContent = S.dmg + '%'; $$('.hud .pct').slice(1).forEach(n => { n.innerHTML = `${S.dmg}<small>%</small>`; n.style.color = heat(S.dmg); }); } else if (d.vol) { S.vol[d.vol] = +t.value; t.previousElementSibling.lastElementChild.textContent = t.value; }
  else if (t.closest('.cells')) { t.value = t.value.replace(/[^a-z0-9]/gi, '').toUpperCase(); $('.cells').classList.remove('bad'); $('[role=alert]', stage).textContent = ''; if (t.value) t.nextElementSibling?.focus(); } };
stage.addEventListener('focusin', e => e.target.closest('.cells') && e.target.select());
stage.addEventListener('paste', e => { const c = $$('.cells input'); if (!c.length) return; e.preventDefault(); const v = e.clipboardData.getData('text').replace(/[^a-z0-9]/gi, '').toUpperCase(); c.forEach((i, n) => i.value = v[n] || ''); c[4].focus(); });
addEventListener('keydown', e => {
  if (S.listen) { const [i, k] = S.listen.split(','); e.preventDefault(); if (e.key !== 'Escape' && k === '1') BINDS[i][1] = e.key === ' ' ? 'Space' : e.key.length === 1 ? e.key.toUpperCase() : e.key; S.listen = null; return draw(true); }
  const a = document.activeElement, inp = a.closest?.('.cells');
  if (e.key === 'Escape') return go(SCREENS[cur][4] || 'menu');
  if (e.key === 'F3') { e.preventDefault(); return cur === 'match' ? go('overlay') : cur === 'overlay' ? go('match') : 0; }
  if (inp && e.key === 'Enter') return tryJoin();
  if (inp && e.key === 'Backspace' && !a.value) return a.previousElementSibling?.focus();
  const dir = { ArrowUp: [0, -1], ArrowDown: [0, 1], ArrowLeft: [-1, 0], ArrowRight: [1, 0] }[e.key];
  if (!dir || !stage.contains(a) || (a.type === 'range' && dir[0])) return;
  e.preventDefault(); const c = r => [r.x + r.width / 2, r.y + r.height / 2], [x, y] = c(a.getBoundingClientRect()); let best, bd = 1e9;
  for (const b of $$('button:not(:disabled),input', stage)) { if (b === a) continue; const [u, v] = c(b.getBoundingClientRect()), along = (u - x) * dir[0] + (v - y) * dir[1], across = Math.abs((u - x) * dir[1]) + Math.abs((v - y) * dir[0]); if (along > 4 && along + across * 2.2 < bd) { bd = along + across * 2.2; best = b; } }
  best?.focus(); });
addEventListener('resize', fit); addEventListener('hashchange', () => go(location.hash.slice(1)));
fit(); go(location.hash.slice(1) || 'menu');
