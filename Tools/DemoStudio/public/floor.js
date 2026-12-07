// 작업실 — every expert gets a "computer screen" that replays what they are doing right now:
// terminal commands as they are typed, files open in an editor, web searches in a browser,
// board posts in a messenger, their to-do sticky note and a thought bubble.
// Screens are rebuilt from the run's event stream (same events the server stores), so a
// finished run can be replayed step by step in the enlarged view.

const LOGIN = { director: 'seojin', judge: 'doyun', writer: 'harin', capture: 'taeo', editor: 'minjae', motion: 'yuna', sound: 'jiho' };
const KIND = { question: '질문', proposal: '제안', discussion: '토론', update: '보고', instruction: '지시', review: '리뷰' };
const ICON = {
  terminal: '<svg viewBox="0 0 24 24"><rect x="3" y="4" width="18" height="16" rx="2"/><path d="M7 9l3 3-3 3M13 15h4"/></svg>',
  editor: '<svg viewBox="0 0 24 24"><path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><path d="M14 3v5h5M9 13h6M9 17h4"/></svg>',
  browser: '<svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18"/></svg>',
  board: '<svg viewBox="0 0 24 24"><path d="M21 12a8 8 0 0 1-11.6 7.1L4 20l1-4.6A8 8 0 1 1 21 12z"/></svg>',
  files: '<svg viewBox="0 0 24 24"><path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/></svg>',
  think: '<svg viewBox="0 0 24 24"><path d="M9 18h6M10 21h4M12 3a6 6 0 0 0-4 10.5c.7.7 1 1.5 1 2.5h6c0-1 .3-1.8 1-2.5A6 6 0 0 0 12 3z"/></svg>',
  todo: '<svg viewBox="0 0 24 24"><path d="M9 11l2 2 4-4"/><rect x="4" y="4" width="16" height="16" rx="2"/></svg>',
};
const APP_LABEL = { terminal: '터미널', editor: '편집기', browser: '브라우저', board: '보드 메신저', files: '파일 탐색기' };
const APPS = ['terminal', 'editor', 'browser', 'board', 'files'];

// ---------- shell parsing (just enough to read board.mjs calls) ----------
function splitCommands(cmd) {
  const out = []; let cur = ''; let q = null;
  for (let i = 0; i < cmd.length; i++) {
    const c = cmd[i];
    if (q) { cur += c; if (c === '\\' && q === '"' && i + 1 < cmd.length) cur += cmd[++i]; else if (c === q) q = null; continue; }
    if (c === '"' || c === "'") { q = c; cur += c; continue; }
    if ((c === '&' && cmd[i + 1] === '&') || (c === '|' && cmd[i + 1] === '|')) { out.push(cur.trim()); cur = ''; i++; continue; }
    if (c === ';' || c === '\n') { out.push(cur.trim()); cur = ''; continue; }
    cur += c;
  }
  if (cur.trim()) out.push(cur.trim());
  return out.filter(Boolean);
}
function tokens(s) {
  const out = []; let cur = ''; let q = null; let had = false;
  for (let i = 0; i < s.length; i++) {
    const c = s[i];
    if (q) {
      if (c === q) q = null;
      else if (c === '\\' && q === '"' && i + 1 < s.length && '"\\$`'.includes(s[i + 1])) cur += s[++i];
      else cur += c;
    } else if (c === '"' || c === "'") { q = c; had = true; } else if (/\s/.test(c)) { if (cur || had) { out.push(cur); cur = ''; had = false; } } else cur += c;
  }
  if (cur || had) out.push(cur);
  return out;
}
function parseBoard(seg) {
  const t = tokens(seg); const i = t.findIndex((x) => /board\.mjs$/.test(x));
  if (i < 0) return null;
  const rest = t.slice(i + 1); const pos = []; const opt = {};
  for (let k = 0; k < rest.length; k++) {
    if (rest[k].startsWith('--')) { const key = rest[k].slice(2); const v = rest[k + 1]; if (v === undefined || v.startsWith('--')) opt[key] = true; else { opt[key] = v; k++; } } else pos.push(rest[k]);
  }
  const sub = pos.shift() || 'help';
  return { sub, pos, opt };
}
const isCd = (seg) => /^cd\s/.test(seg);
const cleanCmd = (cmd) => String(cmd || '').replace(/^cd\s+("[^"]*"|\S+)\s*&&\s*/, '').replace(/node Tools\/DemoStudio\/board\.mjs/g, 'board');
const shortPath = (p) => String(p || '').replace(/\\/g, '/').replace(/^.*?AiOnUnityProject\//, '').replace(/^C:\/Users\/[^/]+\/\.claude\/skills\//, '~skills/');
const base = (p) => shortPath(p).split('/').pop();
const ext = (p) => (String(p || '').split('.').pop() || '').toLowerCase();
const firstLine = (s, n = 90) => { const t = String(s || '').replace(/[#*`>|]/g, '').split('\n').map((x) => x.trim()).find(Boolean) || ''; return t.length > n ? `${t.slice(0, n)}…` : t; };

function detailOf(ev) {
  if (ev.detail) return ev.detail;
  try { const o = JSON.parse(ev.input || '{}'); return { command: o.command, file: o.file_path, content: o.content, old: o.old_string, new: o.new_string, pattern: o.pattern, query: o.query, url: o.url, todos: o.todos }; } catch { return {}; }
}

// ---------- reduce events into a desktop ----------
function appFor(ev, d) {
  switch (ev.name) {
    case 'Bash': {
      const segs = splitCommands(d.command || '').filter((s) => !isCd(s));
      return segs.length && segs.every((s) => /board\.mjs/.test(s)) ? 'board' : 'terminal';
    }
    case 'Read': case 'Write': case 'Edit': return 'editor';
    case 'WebSearch': case 'WebFetch': return 'browser';
    case 'Glob': case 'Grep': return 'files';
    default: return null;
  }
}

function boardLabel(b) {
  const o = b.opt;
  const v = (x) => (x && x !== true ? x : '');
  switch (b.sub) {
    case 'reply': return { icon: '↩', text: `${b.pos[0] || ''}에 답글${v(o.vote) ? ` · ${o.vote}번 선택` : ''}`, body: b.pos.slice(1).join(' ') || v(o.body) || (v(o['body-file']) ? `(파일 ${base(o['body-file'])})` : '') };
    case 'ask': return { icon: '＋', text: `새 ${KIND[o.kind] || '질문'} → ${v(o.to) ? o.to.replace('user', '감독님') : '전체'}`, title: v(o.title), body: v(o.body) || (v(o['body-file']) ? `(파일 ${base(o['body-file'])})` : ''), options: v(o.options) ? String(o.options).split('||').map((x) => x.split('::')[0]) : [] };
    case 'status': return { icon: '●', text: `상태 → ${b.pos[0] || ''}`, body: b.pos.slice(1).join(' '), sys: true };
    case 'task': return { icon: '☐', text: b.pos[0] === 'add' ? `작업 추가 → ${v(o.owner) || '나'}` : `작업 ${b.pos[1] || ''} 수정${v(o.status) ? ` → ${o.status}` : ''}`, body: v(o.title) || v(o.notes) };
    case 'doc': return { icon: '📄', text: b.pos[0] === 'put' ? `문서 「${b.pos[1] || ''}」 저장` : b.pos[0] === 'get' ? `문서 「${b.pos[1] || ''}」 읽기` : '문서 목록', body: v(o.note), sys: b.pos[0] !== 'put' };
    case 'shots': return { icon: '🎞', text: b.pos[0] === 'put' ? '샷 목록 저장' : '샷 목록 읽기', sys: b.pos[0] !== 'put' };
    case 'shot': return { icon: '🎞', text: `샷 ${b.pos[1] || ''} 수정`, body: Object.entries(o).filter(([k]) => k !== 'as').map(([k, x]) => `${k}=${x}`).join(' ') };
    case 'media': return { icon: '🎬', text: '미디어 등록', body: base(b.pos[1] || '') };
    case 'decide': return { icon: '✓', text: `${b.pos[0] || ''} 결정 확정`, body: b.pos.slice(1).join(' ') };
    case 'brief': return { icon: '👁', text: '보드 전체 훑어보기', sys: true };
    case 'thread': return { icon: '👁', text: `스레드 ${b.pos[0] || ''} 읽기`, sys: true };
    case 'log': return { icon: '✎', text: '활동 기록', body: b.pos.join(' ') };
    default: return { icon: '·', text: `board ${b.sub}`, sys: true };
  }
}

export function actionOf(ev) {
  if (!ev) return null;
  if (ev.kind === 'text') return { icon: 'think', text: `생각 정리 · ${firstLine(ev.text, 60)}` };
  if (ev.kind !== 'tool') return null;
  const d = detailOf(ev);
  switch (ev.name) {
    case 'Bash': {
      const segs = splitCommands(d.command || '').filter((s) => !isCd(s));
      const b = segs.map(parseBoard).filter(Boolean);
      if (b.length && b.length === segs.length) { const last = b.find((x) => x.sub !== 'status') || b[0]; const l = boardLabel(last); return { icon: 'board', text: `보드 · ${l.text}${l.title ? ` 「${l.title}」` : ''}` }; }
      const c = segs[0] || '';
      if (/^ffprobe/.test(c)) return { icon: 'terminal', text: `영상 정보 확인 · ${firstLine(c, 60)}` };
      if (/^ffmpeg/.test(c)) return { icon: 'terminal', text: `ffmpeg 처리 · ${firstLine(c, 60)}` };
      if (/^py(thon)?\b/.test(c)) return { icon: 'terminal', text: `파이썬 실행 · ${firstLine(c, 60)}` };
      return { icon: 'terminal', text: `터미널 · ${firstLine(d.description || c, 70)}` };
    }
    case 'Read': return { icon: 'editor', text: `읽는 중 · ${base(d.file)}` };
    case 'Write': return { icon: 'editor', text: `쓰는 중 · ${base(d.file)}` };
    case 'Edit': return { icon: 'editor', text: `고치는 중 · ${base(d.file)}` };
    case 'Glob': return { icon: 'files', text: `파일 찾기 · ${d.pattern || ''}` };
    case 'Grep': return { icon: 'files', text: `검색 · "${d.pattern || ''}"` };
    case 'WebSearch': return { icon: 'browser', text: `웹 검색 · ${d.query || ''}` };
    case 'WebFetch': { let h = d.url || ''; try { h = new URL(d.url).host; } catch { /* keep */ } return { icon: 'browser', text: `웹 페이지 읽기 · ${h}` }; }
    case 'TodoWrite': return { icon: 'todo', text: '할 일 정리' };
    default: return { icon: 'terminal', text: ev.name };
  }
}

export function reduce(events, upto = events.length) {
  const st = { wins: {}, order: [], todos: null, thought: null, reasons: [], done: null, ended: null, tools: 0, last: null, startT: null, steps: [] };
  const byId = {};
  const win = (app) => (st.wins[app] ||= { app, entries: [] });
  const touch = (app) => { st.order = st.order.filter((a) => a !== app); st.order.push(app); };
  events.forEach((ev, idx) => {
    if (st.startT == null && ev.t) st.startT = ev.t;
    if (ev.kind === 'text' || ev.kind === 'tool') { const a = actionOf(ev); if (a) st.steps.push({ idx, t: ev.t, a }); }
    if (idx >= upto) return;
    switch (ev.kind) {
      case 'prompt': {
        const m = /## 호출 이유\n([\s\S]*?)\n\n?##/.exec(ev.text || '');
        st.reasons = m ? m[1].split('\n').map((l) => l.replace(/^- /, '').trim()).filter(Boolean) : [];
        break;
      }
      case 'text': st.thought = { text: ev.text, t: ev.t }; st.last = actionOf(ev); break;
      case 'tool': {
        const d = detailOf(ev); const app = appFor(ev, d);
        st.tools++;
        st.last = actionOf(ev);
        if (ev.name === 'TodoWrite') { st.todos = d.todos || []; break; }
        if (!app) break;
        const entry = { ev, d, out: null, err: false };
        if (app === 'board' || app === 'terminal') entry.board = splitCommands(d.command || '').filter((s) => !isCd(s)).map(parseBoard).filter(Boolean).map(boardLabel);
        win(app).entries.push(entry); byId[ev.id] = entry;
        // Board posts chained with other shell commands also land in the messenger window.
        if (app === 'terminal' && entry.board?.length) { win('board').entries.push(entry); if (!st.order.includes('board')) st.order.unshift('board'); }
        touch(app);
        break;
      }
      case 'result': { const e = byId[ev.id]; if (e) { e.out = ev.text; e.err = !!ev.error; } break; }
      case 'done': st.done = ev; break;
      case 'end': st.ended = ev.status; break;
      default: break;
    }
  });
  return st;
}

// ---------- tiny syntax colouring ----------
function hl(line, x, esc) {
  let h = esc(line);
  if (x === 'md') {
    if (/^#{1,6}\s/.test(line)) return `<span class="k-h">${h}</span>`;
    return h.replace(/^(\s*(?:[-*]|\d+\.))(\s)/, '<span class="k-p">$1</span>$2').replace(/\|/g, '<span class="k-d">|</span>').replace(/\*\*([^*]+)\*\*/g, '<b>$1</b>').replace(/`([^`]+)`/g, '<span class="k-s">`$1`</span>');
  }
  if (['js', 'mjs', 'cs', 'py', 'json', 'ts', 'sh', 'bat', 'ps1'].includes(x)) {
    h = h.replace(/(&quot;(?:[^&]|&(?!quot;))*?&quot;|&#39;[^&]*?&#39;)/g, '<span class="k-s">$1</span>');
    if (x !== 'json') h = h.replace(/(\/\/.*$|^\s*#.*$)/, '<span class="k-c">$1</span>');
    h = h.replace(/\b(const|let|var|function|return|import|from|export|if|else|for|while|class|public|private|static|void|using|new|def|async|await|true|false|null|None|True|False)\b/g, '<span class="k-k">$1</span>');
  }
  return h;
}

export function createFloor(ctx) {
  const { S, esc, avatar, person, nameOf, rel, md } = ctx;
  S.screens ||= {}; S.typing ||= {}; S.xl ||= null;
  const $ = (s, el = document) => el.querySelector(s);

  const live = (id) => S.live.find((r) => r.expert === id);
  const screen = (id) => S.screens[id];
  const status = (id) => S.board.experts[id]?.status || 'idle';
  const clock = () => { const d = new Date(); return `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`; };
  const dateStr = () => { const d = new Date(); return `${d.getMonth() + 1}월 ${d.getDate()}일 ${'일월화수목금토'[d.getDay()]}요일`; };
  const elapsed = (iso) => { const s = Math.max(0, Math.floor((Date.now() - new Date(iso)) / 1000)); return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`; };
  const caret = '<span class="caret"></span>';

  // ---------- windows ----------
  const promptHtml = (id) => `<span class="p-u">${LOGIN[id] || id}@aion-studio</span><span class="p-c">:</span><span class="p-d">~/AiOn</span><span class="p-c">$</span> `;
  function terminal(id, w, typing, xl) {
    const ents = w ? w.entries.slice(xl ? -60 : -14) : [];
    const lines = [];
    for (const e of ents) {
      lines.push(`<div class="t-cmd">${promptHtml(id)}${esc(cleanCmd(e.d.command))}</div>`);
      if (e.out != null) {
        const outLines = String(e.out).split('\n'); const lim = xl ? 40 : 6;
        const shown = outLines.length > lim ? [...outLines.slice(0, lim - 1), `… (${outLines.length - lim + 1}줄 더)`] : outLines;
        lines.push(`<div class="t-out ${e.err ? 'err' : ''}">${shown.map((l) => esc(l)).join('\n')}</div>`);
      } else lines.push('<div class="t-out run"><span class="spin-txt"></span> 실행 중…</div>');
    }
    if (typing?.mode === 'tool' && typing.name === 'Bash') lines.push(`<div class="t-cmd">${promptHtml(id)}${esc(cleanCmd(typing.text))}${caret}</div>`);
    else if (!ents.length || ents[ents.length - 1].out != null) lines.push(`<div class="t-cmd">${promptHtml(id)}${caret}</div>`);
    const title = typing?.name === 'Bash' ? '명령 입력 중' : ents.length ? firstLine(cleanCmd(ents[ents.length - 1].d.command), 40) : 'bash';
    return frame('terminal', `${LOGIN[id] || id}@aion-studio — ${esc(title)}`, `<div class="term-body">${lines.join('')}</div>`);
  }
  function editor(id, w, typing, xl) {
    const ents = w ? w.entries : [];
    const tw = typing?.mode === 'tool' && ['Write', 'Edit'].includes(typing.name) ? typing : null;
    const cur = ents[ents.length - 1];
    const tabs = [...new Set(ents.map((e) => e.d.file).filter(Boolean))].slice(-4);
    let file = cur?.d.file || ''; let mode = cur?.ev.name || 'Read'; let lines = []; let startNo = 1; let note = '';
    if (tw) { mode = tw.name; note = tw.name === 'Write' ? '작성 중' : '고치는 중'; lines = tw.text.split('\n').map((l) => ({ t: l, cls: 'add' })); }
    else if (cur && mode === 'Read') {
      const raw = String(cur.out || '').split('\n');
      const parsed = raw.map((l) => /^\s*(\d+)[\t→](.*)$/.exec(l)).filter(Boolean);
      if (parsed.length) { startNo = Number(parsed[0][1]); lines = parsed.map((m) => ({ t: m[2] })); } else lines = raw.map((l) => ({ t: l }));
      note = cur.out == null ? '여는 중' : '읽는 중';
    } else if (cur && mode === 'Write') { lines = String(cur.d.content || '').split('\n').map((l) => ({ t: l, cls: 'add' })); note = '저장함'; }
    else if (cur && mode === 'Edit') { lines = [...String(cur.d.old || '').split('\n').map((l) => ({ t: l, cls: 'del' })), ...String(cur.d.new || '').split('\n').map((l) => ({ t: l, cls: 'add' }))]; note = '고침'; }
    const x = ext(file);
    const max = xl ? 400 : 26;
    const tail = !!tw || (cur && mode !== 'Read');
    const view = lines.length > max ? (tail ? lines.slice(-max) : lines.slice(0, max)) : lines;
    const offset = lines.length > max && tail ? lines.length - max : 0;
    const body = view.map((l, i) => `<div class="e-ln ${l.cls || ''}"><span class="e-no">${l.cls === 'del' ? '−' : startNo + offset + i}</span><span class="e-tx">${hl(l.t, x, esc) || ' '}</span></div>`).join('') + (tw ? `<div class="e-ln add"><span class="e-no"></span><span class="e-tx">${caret}</span></div>` : '');
    const tabHtml = (tabs.length ? tabs : [file]).filter(Boolean).map((f) => `<span class="e-tab ${f === file ? 'on' : ''}">${esc(base(f))}</span>`).join('');
    return frame('editor', `${esc(base(file) || '새 파일')} — 편집기${note ? ` · ${note}` : ''}`, `<div class="e-tabs">${tabHtml}<span class="e-path">${esc(shortPath(file))}</span></div><div class="e-body ${tail ? 'tail' : ''}">${body || '<div class="e-empty">파일을 여는 중…</div>'}</div>`);
  }
  function browser(id, w, typing, xl) {
    const cur = w?.entries[w.entries.length - 1];
    const tq = typing?.mode === 'tool' && ['WebSearch', 'WebFetch'].includes(typing.name) ? typing.text : null;
    const isSearch = tq != null ? typing.name === 'WebSearch' : cur?.ev.name === 'WebSearch';
    const q = tq != null ? tq : isSearch ? cur?.d.query : cur?.d.url;
    const url = isSearch ? `search?q=${q || ''}` : q || '';
    const out = cur && tq == null ? String(cur.out || '') : '';
    const links = [...out.matchAll(/"title":"([^"]+)","url":"([^"]+)"/g)].slice(0, xl ? 12 : 4).map((m) => ({ title: m[1], url: m[2] }));
    const body = tq != null ? `<div class="b-loading">${isSearch ? '검색어 입력 중' : '주소 입력 중'}…</div>`
      : cur?.out == null ? '<div class="b-loading"><span class="spin-txt"></span> 불러오는 중…</div>'
        : links.length ? links.map((l) => `<div class="b-res"><div class="b-url">${esc(l.url.replace(/^https?:\/\//, '').slice(0, 60))}</div><div class="b-title">${esc(l.title)}</div></div>`).join('')
          : `<div class="b-text">${esc(out.slice(0, xl ? 3000 : 500))}</div>`;
    return frame('browser', `${isSearch ? '검색' : '웹'} — 브라우저`, `<div class="b-bar"><span class="b-nav">‹ › ↻</span><span class="b-addr"><span class="b-lock">🔒</span>${esc(url)}${tq != null ? caret : ''}</span></div><div class="b-body">${body}</div>`, 'light');
  }
  function board(id, w, typing, xl) {
    const items = [];
    for (const e of (w?.entries || []).slice(xl ? -40 : -8)) for (const b of e.board || []) items.push({ b, out: e.out, err: e.err });
    const tb = typing?.mode === 'tool' && typing.name === 'Bash' && /board/.test(typing.text) ? typing.text : null;
    const bad = (out, err) => err || /^오류/.test(out || '');
    const msgs = items.slice(xl ? -40 : -5).map(({ b, out, err }) => (b.sys
      ? `<div class="m-sys">${esc(b.icon)} ${esc(b.text)}${b.body ? ` · ${esc(firstLine(b.body, 60))}` : ''}</div>`
      : `<div class="m-row">${avatar(id, 'xs')}<div class="m-bub"><div class="m-meta"><b>${esc(nameOf(id))}</b> ${esc(b.icon)} ${esc(b.text)}</div>${b.title ? `<div class="m-title">${esc(b.title)}</div>` : ''}${b.body ? `<div class="m-txt">${esc(String(b.body).slice(0, xl ? 1500 : 220))}</div>` : ''}${b.options?.length ? `<div class="m-opts">${b.options.map((o, i) => `<span>${i + 1}. ${esc(o)}</span>`).join('')}</div>` : ''}${out != null ? `<div class="m-ok ${bad(out, err) ? 'err' : ''}">${bad(out, err) ? '✕' : '✓'} ${esc(firstLine(out, 80))}</div>` : '<div class="m-ok pend">보내는 중…</div>'}</div></div>`)).join('');
    const composing = tb ? `<div class="m-compose">${avatar(id, 'xs')}<span>${esc(cleanCmd(tb).replace(/^board\s+/, '').slice(-300))}${caret}</span></div>` : '';
    return frame('board', '회의실 — 보드 메신저', `<div class="m-side"><span class="on"># 회의실</span><span># 작업</span><span># 문서</span></div><div class="m-main">${msgs || '<div class="m-sys">보드를 여는 중…</div>'}${composing}</div>`);
  }
  function files(id, w, typing, xl) {
    const cur = w?.entries[w.entries.length - 1];
    const rows = String(cur?.out || '').split('\n').filter(Boolean).slice(0, xl ? 80 : 9);
    return frame('files', `${cur?.ev.name === 'Grep' ? `"${esc(cur.d.pattern)}" 검색` : esc(cur?.d.pattern || '')} — 파일 탐색기`, `<div class="f-bar">${esc(shortPath(cur?.d.path) || 'AiOnUnityProject')}${cur?.d.glob ? ` · ${esc(cur.d.glob)}` : ''}</div><div class="f-body">${cur?.out == null ? '<div class="f-row"><span class="spin-txt"></span> 찾는 중…</div>' : rows.map((r) => `<div class="f-row"><span class="f-ic">${/\.\w+(:|$)/.test(r) ? '📄' : '📁'}</span>${esc(shortPath(r))}</div>`).join('') || '<div class="f-row">결과 없음</div>'}</div>`);
  }
  function frame(app, title, body, theme = '') {
    return `<div class="win win-${app} ${theme}"><div class="win-bar"><span class="win-ic">${ICON[app]}</span><span class="win-title">${title}</span><span class="win-btns"><i></i><i></i><i class="x"></i></span></div><div class="win-body">${body}</div></div>`;
  }
  const RENDER = { terminal, editor, browser, board, files };

  // ---------- desktop ----------
  function desktop(id, st, opts = {}) {
    const p = person(id); const xl = !!opts.xl;
    const typing = opts.replay ? null : S.typing[id];
    let active = st.order[st.order.length - 1];
    if (typing?.mode === 'tool') { const tApp = appFor({ name: typing.name }, { command: typing.text }); if (tApp) active = tApp; }
    const prev = st.order.filter((a) => a !== active).slice(-1)[0];
    const used = new Set(st.order);
    let wins = '';
    if (xl) {
      const others = st.order.filter((a) => a !== active).reverse();
      wins = active ? `<div class="xl-grid ${others.length ? '' : 'solo'}"><div class="xl-main">${RENDER[active](id, st.wins[active], typing, true)}</div>${others.length ? `<div class="xl-side">${others.slice(0, 3).map((a) => RENDER[a](id, st.wins[a], null, false)).join('')}</div>` : ''}</div>` : '';
    } else {
      if (prev) wins += `<div class="slot back">${RENDER[prev](id, st.wins[prev], null, false)}</div>`;
      if (active) wins += `<div class="slot front">${RENDER[active](id, st.wins[active], typing, false)}</div>`;
    }
    const todos = st.todos?.length && !xl ? `<div class="sticky">${st.todos.slice(0, 5).map((t) => `<div class="${t.status}">${t.status === 'completed' ? '☑' : t.status === 'in_progress' ? '▶' : '☐'} ${esc(t.content)}</div>`).join('')}</div>` : '';
    let bubble = '';
    if (typing?.mode === 'text' && typing.text) bubble = `<div class="bubble typing">${avatar(id, 'xs')}<span>${esc(typing.text.slice(-260))}${caret}</span></div>`;
    else if (typing?.mode === 'thinking') bubble = `<div class="bubble think">${avatar(id, 'xs')}<span>생각하는 중<span class="dots"><i></i><i></i><i></i></span></span></div>`;
    else if (st.thought && !opts.dim) bubble = `<div class="bubble">${avatar(id, 'xs')}<span>${esc(firstLine(st.thought.text, xl ? 240 : 110))}</span></div>`;
    const empty = !active ? `<div class="desk-empty">${ICON.think}<span>${opts.dim ? '' : '지시를 읽고 계획하는 중…'}</span></div>` : '';
    const task = `<div class="taskbar"><span class="tb-start" style="background:${p.color}">${esc(p.initials)}</span>${APPS.map((a) => `<span class="tb-app ${used.has(a) ? 'used' : ''} ${a === active ? 'on' : ''}" title="${APP_LABEL[a]}">${ICON[a]}</span>`).join('')}<span class="tb-grow"></span>${st.tools ? `<span class="tb-stat">도구 ${st.tools}</span>` : ''}<span class="tb-clock js-clock">${clock()}</span></div>`;
    return `<div class="wall" style="--c:${p.color}"></div>${todos}${wins}${empty}${bubble}${task}`;
  }

  function lockCard(id, scr, opts = {}) {
    const st = S.board.experts[id] || {}; const q = S.board.requests.filter((r) => r.expert === id).length;
    const run = scr?.run;
    const summary = run && scr.events.length ? (reduce(scr.events).done?.text || run.last || '') : '';
    const state = st.status;
    const head = state === 'queued' ? '<span class="spin-txt"></span> 차례를 기다리는 중' : state === 'error' ? '⚠ 작업이 실패했습니다' : state === 'waiting' ? '감독님 답을 기다리는 중' : '대기 중';
    return `<div class="lock ${state}"><div class="lk-time js-clock">${clock()}</div><div class="lk-date">${dateStr()}</div>
      <div class="lk-card">${avatar(id, 'sm')}<div><b>${esc(nameOf(id))}</b> · <span>${head}</span>${q ? ` · 요청 ${q}개` : ''}
      ${run ? `<div class="lk-sum">마지막 작업 ${rel(run.finishedAt || run.startedAt)}${run.cost ? ` · $${run.cost.toFixed(2)}` : ''} — ${esc(firstLine(state === 'error' ? run.error || summary : summary, opts.xl ? 300 : 120))}</div>` : '<div class="lk-sum">아직 작업 기록이 없습니다.</div>'}</div></div></div>`;
  }

  function screenHtml(id, opts = {}) {
    const scr = screen(id); const lr = live(id);
    if (lr && scr && scr.run.id === lr.id) return `<div class="scr live">${desktop(id, reduce(scr.events), opts)}</div>`;
    if (lr) return `<div class="scr live">${desktop(id, reduce([]), opts)}</div>`;
    if (scr && scr.events.length) return `<div class="scr idle"><div class="dimmed">${desktop(id, reduce(scr.events), { ...opts, dim: true })}</div>${lockCard(id, scr, opts)}</div>`;
    return `<div class="scr idle"><div class="wall" style="--c:${person(id).color}"></div>${lockCard(id, scr, opts)}</div>`;
  }

  function monitor(id) {
    const p = person(id); const st = status(id); const lr = live(id);
    const scr = screen(id);
    const red = scr ? reduce(scr.events) : null;
    const ty = S.typing[id];
    const act = lr ? (ty?.mode === 'text' ? { icon: 'think', text: '글 쓰는 중…' } : ty?.mode === 'thinking' ? { icon: 'think', text: '생각하는 중…' } : red?.last || { icon: 'think', text: '지시를 읽는 중…' }) : null;
    const note = S.board.experts[id]?.note;
    return `<div class="mon ${st} ${lr ? 'is-live' : ''}" id="mon-${id}">
      <div class="bezel" data-act="xl-open" data-id="${id}" title="크게 보기"><div class="screen">${screenHtml(id)}</div><span class="led"></span><span class="brand-mark">AiOn</span></div>
      <div class="neck"></div><div class="foot"></div>
      <div class="plate">
        ${avatar(id, 'sm', true)}
        <div class="pl-main"><div class="pl-name"><b>${esc(p.name)}</b><span>${esc(p.role)}</span><span class="pill ${st === 'working' ? 'accent' : st === 'waiting' ? 'amber' : st === 'error' ? 'red' : st === 'queued' ? 'line' : ''}">${({ idle: '대기', working: '작업 중', waiting: '답변 기다림', queued: '차례 대기', error: '오류' })[st] || st}</span></div>
          <div class="pl-act">${act ? `<span class="pl-ic">${ICON[act.icon] || ''}</span>${esc(act.text)}` : esc(note || p.summary)}</div>
          ${lr ? `<div class="pl-stat"><span class="js-elapsed" data-since="${lr.startedAt}">${elapsed(lr.startedAt)}</span> · 도구 ${red?.tools || 0}회${red?.reasons?.[0] ? ` · ${esc(firstLine(red.reasons[0].replace(/^\([^)]*\)\s*/, ''), 46))}` : ''}</div>` : ''}
        </div>
        <div class="pl-btns"><button class="btn sm ghost" data-act="quick-instruct" data-id="${id}">지시</button><button class="btn sm" data-act="xl-open" data-id="${id}">크게</button></div>
      </div></div>`;
  }

  function ticker() {
    const items = [];
    for (const id of Object.keys(S.screens)) {
      const scr = S.screens[id]; if (!scr) continue;
      for (const ev of scr.events.slice(-30)) { const a = actionOf(ev); if (a && ev.t) items.push({ t: ev.t, id, a }); }
    }
    items.sort((a, b) => b.t - a.t);
    return items.slice(0, 14).map((x) => { const d = new Date(x.t); return `<span class="tk">${avatar(x.id, 'xs')}<b>${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}</b> ${esc(nameOf(x.id))} · ${esc(x.a.text)}</span>`; }).join('');
  }

  function render() {
    const el = $('#view-floor'); if (!el) return;
    const ids = S.team.experts.map((e) => e.id);
    const working = ids.filter((id) => live(id)).length;
    const queued = S.board.requests.length;
    const cost = Object.values(S.board.experts).reduce((a, e) => a + (e.cost || 0), 0);
    const runs = Object.values(S.board.experts).reduce((a, e) => a + (e.runs || 0), 0);
    const tk = ticker();
    const htmls = ids.map(monitor);
    const onair = `<span class="onair ${working ? 'on' : ''}">${working ? 'ON AIR' : 'STANDBY'}</span>`;
    const kicked = S.board.threads.some((t) => /^킥오프/.test(t.title));
    const stats = `${kicked ? '' : '<button class="btn primary fh-kick" data-act="kickoff-open">킥오프 — 기획 맡기기</button>'}<div><b>${working}</b><span>작업 중</span></div><div><b>${queued}</b><span>대기 요청</span></div><div><b>${runs}</b><span>누적 실행</span></div><div><b>$${cost.toFixed(2)}</b><span>사용량</span></div>`;
    const tickerHtml = tk ? `<div class="tk-track">${tk}${tk}</div>` : '<span class="muted small">아직 팀 활동이 없습니다. 킥오프나 지시를 보내면 여기에 실시간으로 흘러갑니다.</span>';
    if (el.querySelector('.floor-head')) {
      // Incremental: keep the ticker animation and untouched monitors as they are.
      el.querySelector('.onair').outerHTML = onair;
      el.querySelector('.fh-stats').innerHTML = stats;
      if (el.dataset.tk !== tk) { el.querySelector('.ticker').innerHTML = tickerHtml; el.dataset.tk = tk; }
      ids.forEach((id, i) => { const html = htmls[i]; const m = document.getElementById(`mon-${id}`); if (m && m.dataset.sig !== html) { const tmp = document.createElement('div'); tmp.innerHTML = html; tmp.firstElementChild.dataset.sig = html; m.replaceWith(tmp.firstElementChild); } });
    } else {
      el.dataset.tk = tk;
      el.innerHTML = `
        <div class="floor-head">
          <div class="fh-title">${onair}<div><h2>작업실</h2><span class="muted small">모니터를 누르면 그 전문가의 화면을 크게 보고, 지난 작업을 처음부터 돌려 볼 수 있습니다.</span></div></div>
          <div class="fh-stats">${stats}</div>
        </div>
        <div class="ticker">${tickerHtml}</div>
        <div class="monitors">${htmls.join('')}</div>`;
      ids.forEach((id, i) => { const m = document.getElementById(`mon-${id}`); if (m) m.dataset.sig = htmls[i]; });
    }
    if (S.xl) renderXl();
  }
  function renderOne(id) {
    const m = document.getElementById(`mon-${id}`);
    if (m) { const html = monitor(id); const tmp = document.createElement('div'); tmp.innerHTML = html; tmp.firstElementChild.dataset.sig = html; m.replaceWith(tmp.firstElementChild); }
    if (S.xl?.id === id && S.xl.pos == null) renderXl();
  }

  // ---------- enlarged view with replay ----------
  function openXl(id) { S.xl = { id, pos: null, playing: false }; let o = $('#xl'); if (!o) { o = document.createElement('div'); o.id = 'xl'; o.className = 'xl-overlay'; document.body.append(o); } o.hidden = false; o.classList.add('opening'); setTimeout(() => o.classList.remove('opening'), 260); renderXl(); }
  function closeXl() { if (S.xl?.timer) clearInterval(S.xl.timer); S.xl = null; const o = $('#xl'); if (o) { o.hidden = true; o.innerHTML = ''; } }
  function renderXl() {
    const o = $('#xl'); if (!o || !S.xl) return;
    const a = document.activeElement; const keepKey = a?.dataset?.key; const sel = keepKey ? [a.selectionStart, a.selectionEnd] : null;
    const id = S.xl.id; const p = person(id); const scr = screen(id); const lr = live(id);
    const events = scr?.events || [];
    const n = events.length; const pos = S.xl.pos == null ? n : Math.min(S.xl.pos, n);
    const replay = S.xl.pos != null && pos < n;
    const st = reduce(events, pos);
    const scrHtml = replay || !lr ? `<div class="scr ${lr ? 'live' : 'idle'}">${n ? desktop(id, st, { xl: true, replay: true }) : `<div class="wall" style="--c:${p.color}"></div>${lockCard(id, scr, { xl: true })}`}</div>` : screenHtml(id, { xl: true });
    const steps = st.steps;
    const curStep = steps.filter((s) => s.idx < pos).slice(-1)[0];
    const key = `dinst:${id}`;
    const stepsHtml = steps.map((s) => `<button class="xl-step ${s.idx < pos ? 'past' : ''} ${s === curStep ? 'now' : ''}" data-act="xl-seek-to" data-n="${s.idx + 1}"><span class="xs-t">${s.t && st.startT ? `+${Math.max(0, Math.round((s.t - st.startT) / 1000))}s` : ''}</span><span class="pl-ic">${ICON[s.a.icon] || ''}</span><span class="xs-x">${esc(s.a.text)}</span></button>`).join('');
    o.innerHTML = `<div class="xl-scrim" data-act="xl-close"></div><div class="xl-panel">
      <div class="xl-top">${avatar(id, '', true)}<div class="xl-who"><h2>${esc(p.name)} <span>${esc(p.role)}</span></h2><div class="small muted">${lr ? `<span class="spinner"></span> 작업 중 · <span class="js-elapsed" data-since="${lr.startedAt}">${elapsed(lr.startedAt)}</span>` : scr?.run ? `마지막 작업 ${rel(scr.run.finishedAt || scr.run.startedAt)}` : '작업 기록 없음'}${scr?.run?.cost ? ` · $${scr.run.cost.toFixed(2)}` : ''}</div></div>
        <span class="grow"></span>
        <textarea class="input xl-inst" rows="1" data-key="${key}" placeholder="${esc(p.name)}에게 지시 (Ctrl+Enter)">${esc(S.drafts[key] || '')}</textarea>
        <button class="btn primary" data-act="xl-instruct" data-id="${id}">지시</button>
        ${lr ? `<button class="btn danger" data-act="stop" data-run="${lr.id}">중단</button>` : `<button class="btn" data-act="run-now" data-id="${id}">지금 실행</button>`}
        <button class="btn ghost" data-act="xl-log" data-id="${id}">전체 기록</button>
        <button class="icon-btn" data-act="xl-close" title="닫기 (Esc)">✕</button></div>
      <div class="xl-body">
        <div class="xl-stage"><div class="bezel big"><div class="screen xl">${scrHtml}</div><span class="led"></span><span class="brand-mark">AiOn</span></div>
          ${n ? `<div class="replay"><button class="btn sm" data-act="xl-play">${S.xl.playing ? '❚❚ 멈춤' : '▶ 처음부터 재생'}</button><input type="range" min="1" max="${n}" value="${pos}" data-act-input="xl-seek"><span class="muted tiny">${steps.filter((s) => s.idx < pos).length}/${steps.length}단계</span>${replay ? `<button class="btn sm primary" data-act="xl-live">${lr ? '● 실시간으로' : '마지막 화면'}</button>` : lr ? '<span class="pill accent">● 실시간</span>' : ''}</div>` : ''}
        </div>
        <aside class="xl-side-panel">
          ${st.reasons.length ? `<section><h4>받은 지시</h4>${st.reasons.map((r) => `<div class="xl-reason md">${md(r)}</div>`).join('')}</section>` : ''}
          ${st.todos?.length ? `<section><h4>할 일</h4>${st.todos.map((t) => `<div class="xl-todo ${t.status}">${t.status === 'completed' ? '☑' : t.status === 'in_progress' ? '▶' : '☐'} ${esc(t.content)}</div>`).join('')}</section>` : ''}
          <section><h4>작업 순서 <span class="muted tiny">${steps.length}단계 · 누르면 그 시점 화면으로</span></h4><div class="xl-steps">${stepsHtml || '<div class="muted small">아직 단계가 없습니다.</div>'}</div></section>
          ${st.done ? `<section><h4>${st.done.ok ? '✓ 결과' : '✕ 실패'}</h4><div class="md small">${md(String(st.done.text || '').slice(0, 1500))}</div></section>` : ''}
        </aside>
      </div></div>`;
    const tb = o.querySelector('.xl-main .term-body'); if (tb) tb.scrollTop = tb.scrollHeight;
    const eb = o.querySelector('.xl-main .e-body.tail'); if (eb) eb.scrollTop = eb.scrollHeight;
    const mm = o.querySelector('.xl-main .m-main'); if (mm) mm.scrollTop = mm.scrollHeight;
    const now = o.querySelector('.xl-step.now'); if (now) now.scrollIntoView({ block: 'nearest' });
    if (keepKey) { const el = o.querySelector(`[data-key="${CSS.escape(keepKey)}"]`); if (el) { el.focus(); try { el.setSelectionRange(...sel); } catch { /* ignore */ } } }
  }
  function seek(n) { if (!S.xl) return; const total = screen(S.xl.id)?.events.length || 0; S.xl.pos = n >= total ? null : Math.max(1, n); renderXl(); }
  function togglePlay() {
    if (!S.xl) return;
    if (S.xl.playing) { clearInterval(S.xl.timer); S.xl.playing = false; renderXl(); return; }
    const evs = screen(S.xl.id)?.events || [];
    const steps = reduce(evs).steps.map((s) => s.idx + 1).concat(evs.length);
    let k = 0; S.xl.playing = true; S.xl.pos = steps[0] || 1; renderXl();
    S.xl.timer = setInterval(() => {
      k++;
      if (!S.xl) return;
      if (k >= steps.length) { clearInterval(S.xl.timer); S.xl.playing = false; S.xl.pos = null; renderXl(); return; }
      S.xl.pos = steps[k]; renderXl();
    }, 1100);
  }

  // ---------- live feed ----------
  async function loadScreens() {
    try { const j = await (await fetch('/api/screens')).json(); S.screens = j.screens || {}; } catch { /* keep */ }
  }
  function onEvent(runId, expert, ev) {
    const scr = S.screens[expert];
    if (!scr || scr.run.id !== runId) {
      const run = S.live.find((r) => r.id === runId) || { id: runId, expert, status: 'running', startedAt: new Date().toISOString() };
      S.screens[expert] = { run, events: [ev] };
    } else { scr.events.push(ev); if (scr.events.length > 400) scr.events.splice(0, scr.events.length - 400); }
    if (ev.kind === 'tool' || ev.kind === 'text' || ev.kind === 'end') delete S.typing[expert];
    if (S.tab === 'floor') renderOne(expert); else if (S.xl?.id === expert && S.xl.pos == null) renderXl();
  }
  const typingTimers = {};
  function onTyping(d) {
    if (d.done) delete S.typing[d.expert];
    else S.typing[d.expert] = { mode: d.mode, name: d.name, text: d.text || '', runId: d.runId };
    if (typingTimers[d.expert]) return;
    typingTimers[d.expert] = setTimeout(() => { delete typingTimers[d.expert]; if (S.tab === 'floor') renderOne(d.expert); else if (S.xl?.id === d.expert && S.xl.pos == null) renderXl(); }, 60);
  }
  function syncRuns() {
    for (const r of S.live) { const scr = S.screens[r.expert]; if (!scr || scr.run.id !== r.id) S.screens[r.expert] = { run: r, events: [] }; else scr.run = r; }
    for (const r of S.runs) { const scr = S.screens[r.expert]; if (scr && scr.run.id === r.id) scr.run = r; }
  }
  setInterval(() => {
    for (const el of document.querySelectorAll('.js-clock')) el.textContent = clock();
    for (const el of document.querySelectorAll('.js-elapsed')) el.textContent = elapsed(el.dataset.since);
  }, 1000);

  return { render, renderOne, loadScreens, onEvent, onTyping, syncRuns, openXl, closeXl, renderXl, seek, togglePlay, actionOf, reduce, ICON };
}
