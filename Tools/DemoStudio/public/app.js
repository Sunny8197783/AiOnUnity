// AiOn Demo Studio — front end (vanilla JS, no build step)
import { createFloor } from './floor.js';

const $ =(s, el = document) => el.querySelector(s);
const $$ = (s, el = document) => [...el.querySelectorAll(s)];
const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

const S = {
  board: null, team: null, phases: [], taskStatus: [], shotStatus: [], live: [], runs: [],
  tab: 'floor', filter: 'all', q: '', who: null,
  compMode: 'instruct', compTo: ['director'],
  invite: {}, older: {}, deciding: {}, drafts: {},
  selShot: null, doc: null, docMode: 'view', docHist: null,
  drawer: null, drawerTab: 'live', drawerRun: null,
  scan: null, seenNeed: null,
};
const runEvents = {}; // runId -> events

const KIND = { question: '질문', proposal: '제안', discussion: '토론', update: '보고', instruction: '지시', review: '리뷰' };
const STATUS = { idle: '대기', working: '작업 중', waiting: '답변 기다림', queued: '차례 대기', error: '오류' };
const TASK = { todo: '할 일', doing: '진행 중', review: '검토', done: '완료' };
const TASK_COLOR = { todo: 'var(--muted)', doing: 'var(--accent)', review: 'var(--amber)', done: 'var(--green)' };
const SHOT = { idea: '아이디어', planned: '계획됨', captured: '촬영됨', edited: '편집됨', final: '확정' };

// ---------- people ----------
const person = (id) => {
  if (id === 'user') return S.team.user;
  if (id === 'system') return { id: 'system', name: '스튜디오', role: '', color: '#64748b', initials: '◎' };
  return S.team.experts.find((e) => e.id === id) || { id, name: id, role: '', color: '#64748b', initials: '?' };
};
const ex = () => S.team.experts;
const status = (id) => (id === 'user' ? '' : S.board.experts[id]?.status || 'idle');
function avatar(id, size = '', withStatus = false) {
  const p = person(id);
  const st = withStatus ? status(id) : '';
  return `<span class="avatar ${size} ${st === 'working' ? 'working' : ''}" style="background:${p.color}" title="${esc(p.name)}${p.role ? ` · ${esc(p.role)}` : ''}">${esc(p.initials)}${withStatus ? `<span class="st ${st}"></span>` : ''}</span>`;
}
const nameOf = (id) => person(id).name;

// ---------- time ----------
function rel(iso) {
  const d = new Date(iso); const s = (Date.now() - d) / 1000;
  if (s < 45) return '방금';
  if (s < 3600) return `${Math.floor(s / 60)}분 전`;
  const today = new Date(); const hm = `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
  if (d.toDateString() === today.toDateString()) return hm;
  return `${d.getMonth() + 1}/${d.getDate()} ${hm}`;
}
const secs = (n) => `${Number(n).toFixed(1)}s`;
const elapsed = (iso) => { const s = Math.max(0, Math.floor((Date.now() - new Date(iso)) / 1000)); return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`; };
const size = (b) => (b > 1e9 ? `${(b / 1e9).toFixed(2)} GB` : b > 1e6 ? `${(b / 1e6).toFixed(1)} MB` : b > 1e3 ? `${Math.round(b / 1e3)} KB` : `${b || 0} B`);

// ---------- markdown (small, safe: escapes first) ----------
function inline(s) {
  return s
    .replace(/`([^`]+)`/g, '<code>$1</code>')
    .replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>')
    .replace(/(^|[\s(])\*([^*\s][^*]*)\*/g, '$1<em>$2</em>')
    .replace(/\[([^\]]+)\]\((https?:[^)\s]+)\)/g, '<a href="$2" target="_blank" rel="noopener">$1</a>')
    .replace(/(^|[\s(（])(media\/[\w\-./가-힣]+\.(?:mp4|mov|webm|png|jpe?g|webp|gif|wav|mp3|ogg|m4a))/g, '$1<a href="/$2" target="_blank">$2</a>')
    .replace(/(^|\s)@([\w가-힣]+)/g, '$1<span class="mention">@$2</span>');
}
function md(src) {
  const lines = esc(src || '').replace(/\r/g, '').split('\n');
  const out = []; let i = 0;
  const isTable = (l) => /^\s*\|.*\|\s*$/.test(l);
  while (i < lines.length) {
    const l = lines[i];
    if (/^```/.test(l)) { const buf = []; i++; while (i < lines.length && !/^```/.test(lines[i])) buf.push(lines[i++]); i++; out.push(`<pre><code>${buf.join('\n')}</code></pre>`); continue; }
    if (isTable(l) && i + 1 < lines.length && /^\s*\|?\s*:?-{2,}/.test(lines[i + 1])) {
      const cells = (r) => r.trim().replace(/^\||\|$/g, '').split('|').map((c) => inline(c.trim()));
      const head = cells(l); i += 2; const rows = [];
      while (i < lines.length && isTable(lines[i])) rows.push(cells(lines[i++]));
      out.push(`<table><thead><tr>${head.map((h) => `<th>${h}</th>`).join('')}</tr></thead><tbody>${rows.map((r) => `<tr>${r.map((c) => `<td>${c}</td>`).join('')}</tr>`).join('')}</tbody></table>`);
      continue;
    }
    let m;
    if ((m = /^(#{1,4})\s+(.*)/.exec(l))) { out.push(`<h${m[1].length}>${inline(m[2])}</h${m[1].length}>`); i++; continue; }
    if (/^\s*(-{3,}|\*{3,})\s*$/.test(l)) { out.push('<hr>'); i++; continue; }
    if (/^\s*&gt;\s?/.test(l)) { const buf = []; while (i < lines.length && /^\s*&gt;\s?/.test(lines[i])) buf.push(lines[i++].replace(/^\s*&gt;\s?/, '')); out.push(`<blockquote>${inline(buf.join('<br>'))}</blockquote>`); continue; }
    if (/^\s*([-*•]|\d+[.)])\s+/.test(l)) {
      const ordered = /^\s*\d+[.)]/.test(l); const buf = [];
      while (i < lines.length && /^\s*([-*•]|\d+[.)])\s+/.test(lines[i])) buf.push(lines[i++].replace(/^\s*([-*•]|\d+[.)])\s+/, ''));
      out.push(`<${ordered ? 'ol' : 'ul'}>${buf.map((x) => `<li>${inline(x)}</li>`).join('')}</${ordered ? 'ol' : 'ul'}>`);
      continue;
    }
    if (!l.trim()) { i++; continue; }
    const buf = [];
    while (i < lines.length && lines[i].trim() && !/^(#{1,4}\s|```|\s*([-*•]|\d+[.)])\s+|\s*&gt;)/.test(lines[i]) && !isTable(lines[i])) buf.push(lines[i++]);
    out.push(`<p>${inline(buf.join('<br>'))}</p>`);
  }
  return out.join('');
}

// ---------- API ----------
async function api(type, payload = {}) {
  try {
    const r = await fetch('/api/action', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ type, ...payload }) });
    const j = await r.json();
    if (!j.ok) throw new Error(j.error || '실패했습니다');
    return j;
  } catch (e) { toast(e.message, true); throw e; }
}
function toast(msg, err = false) {
  const el = document.createElement('div');
  el.className = `toast ${err ? 'err' : ''}`;
  el.innerHTML = msg;
  $('#toasts').append(el);
  setTimeout(() => { el.style.opacity = '0'; el.style.transition = 'opacity .3s'; setTimeout(() => el.remove(), 300); }, err ? 6000 : 3800);
}

const floor = createFloor({ S, esc, avatar: (...a) => avatar(...a), person: (id) => person(id), nameOf: (id) => nameOf(id), rel: (t) => rel(t), md: (s) => md(s) });

let loading = null; let screensLoaded = false;
async function load() {
  if (loading) { loading.again = true; return; }
  loading = { again: false };
  try {
    const r = await fetch('/api/state'); const j = await r.json();
    Object.assign(S, { board: j.board, team: j.team, phases: j.phases, taskStatus: j.taskStatus, shotStatus: j.shotStatus, live: j.live, runs: j.runs });
    if (!screensLoaded) { await floor.loadScreens(); screensLoaded = true; }
    floor.syncRuns();
    render();
  } catch { /* server restarting */ }
  const again = loading.again; loading = null;
  if (again) load();
}

// ---------- derived ----------
function needsUser(t) {
  if (t.status !== 'open') return false;
  const askedUser = t.to.includes('user') || (t.author !== 'user' && t.to.includes('all') && ['question', 'proposal', 'review'].includes(t.kind));
  if (!askedUser) return false;
  const userTimes = t.messages.filter((m) => m.author === 'user').map((m) => +new Date(m.at));
  if (t.votes?.user) userTimes.push(+new Date(t.votes.user.at));
  const otherTimes = t.messages.filter((m) => m.author !== 'user').map((m) => +new Date(m.at));
  if (t.author !== 'user') otherTimes.push(+new Date(t.createdAt));
  const u = userTimes.length ? Math.max(...userTimes) : 0;
  return Math.max(0, ...otherTimes) > u;
}
const lastAt = (t) => t.messages.length ? t.messages[t.messages.length - 1].at : t.createdAt;
const involves = (t, id) => t.author === id || t.to.includes(id) || t.messages.some((m) => m.author === id) || (t.votes && t.votes[id]);

// ---------- render orchestration (keeps focus & drafts) ----------
document.addEventListener('input', (e) => { const k = e.target.dataset?.key; if (k) S.drafts[k] = e.target.value; });
function preserve(fn) {
  const a = document.activeElement; const key = a?.dataset?.key; const sel = key && 'selectionStart' in a ? [a.selectionStart, a.selectionEnd] : null;
  const scrolls = $$('.view, .dr-body, .desk').map((el) => [el, el.scrollTop]);
  fn();
  for (const [el, top] of scrolls) if (document.body.contains(el)) el.scrollTop = top;
  if (key) { const el = document.querySelector(`[data-key="${CSS.escape(key)}"]`); if (el) { el.focus(); if (sel) try { el.setSelectionRange(...sel); } catch { /* not text */ } } }
}
const draft = (k, fallback = '') => esc(S.drafts[k] ?? fallback);

function render() {
  if (!S.board) return;
  preserve(() => {
    renderHeader(); renderTeam(); renderDesk(); renderCounts();
    document.querySelector('.app').classList.toggle('floor-mode', S.tab === 'floor');
    ({ floor: floor.render, room: renderRoom, board: renderBoard, tasks: renderTasks, docs: renderDocs, media: renderMedia, log: renderLog })[S.tab]();
    if (S.drawer) renderDrawer();
  });
  notifyNeeds();
}

function notifyNeeds() {
  const need = S.board.threads.filter(needsUser);
  document.title = need.length ? `(${need.length}) 시연영상 스튜디오` : '시연영상 스튜디오';
  const ids = new Set(need.map((t) => t.id));
  if (S.seenNeed) for (const t of need) if (!S.seenNeed.has(t.id)) toast(`${avatar(t.author, 'xs')} <span><b>${esc(nameOf(t.author))}</b>님이 의견을 기다립니다 — ${esc(t.title)}</span>`);
  S.seenNeed = ids;
}

// ---------- header ----------
function renderHeader() {
  const P = S.board.project;
  $('#projTitle').textContent = P.title;
  $('#projSub').textContent = `${P.subtitle || ''} · 목표 ${P.target.min}~${P.target.max}초`;
  const idx = S.phases.findIndex((p) => p.id === P.phase);
  $('#phases').innerHTML = S.phases.map((p, i) => `${i ? '<span class="phase-sep"></span>' : ''}<button class="phase ${i < idx ? 'done' : i === idx ? 'now' : ''}" data-act="phase" data-id="${p.id}" title="${esc(p.label)} 단계로"><span class="dot">${i < idx ? '✓' : i + 1}</span><span class="lbl">${esc(p.label)}</span></button>`).join('');
  const ms = new Date(P.deadline) - Date.now();
  const h = Math.floor(ms / 3600000);
  $('#dday').textContent = ms <= 0 ? '마감 지남' : `마감 D-${Math.ceil(ms / 86400000)} · ${h}시간`;
  const auto = !!S.board.settings.autoDispatch;
  $('#autoToggle').classList.toggle('on', auto);
  $('#autoLabel').textContent = auto ? '자동 실행 켜짐' : '자동 실행 꺼짐';
}

// ---------- team ----------
function liveAction(id) {
  const lr = S.live.find((r) => r.expert === id); const scr = S.screens?.[id];
  if (S.typing?.[id]?.mode === 'text') return { icon: 'think', text: '글 쓰는 중…' };
  if (S.typing?.[id]?.mode === 'thinking') return { icon: 'think', text: '생각하는 중…' };
  if (!lr || !scr || scr.run.id !== lr.id) return null;
  for (let i = scr.events.length - 1; i >= 0; i--) { const a = floor.actionOf(scr.events[i]); if (a) return a; }
  return null;
}
function renderTeam() {
  const live = Object.fromEntries(S.live.map((r) => [r.expert, r]));
  const working = ex().filter((e) => status(e.id) === 'working').length;
  $('#teamCount').textContent = working ? `${working}명 작업 중` : `${ex().length}명`;
  const queued = S.board.requests.reduce((m, q) => ((m[q.expert] = (m[q.expert] || 0) + 1), m), {});
  const u = S.team.user;
  const need = S.board.threads.filter(needsUser).length;
  $('#teamList').innerHTML = `
    <div class="user-card">${avatar('user')}<div><div class="m-name">${esc(u.name)}</div><div class="m-role">${esc(u.role)}</div>${need ? `<div class="m-note waiting">답변을 기다리는 질문 ${need}개</div>` : ''}</div></div>
    ${ex().map((e) => {
      const st = status(e.id); const info = S.board.experts[e.id] || {};
      const lr = live[e.id];
      const act = lr ? liveAction(e.id) : null;
      const note = lr ? (act ? act.text : info.note || '지시를 읽는 중…') : info.note || e.summary;
      return `<div class="member ${S.drawer === e.id ? 'sel' : ''}" data-act="open-expert" data-id="${e.id}" role="button" tabindex="0">
        ${avatar(e.id, '', true)}
        <div style="min-width:0">
          <div class="m-name">${esc(e.name)} <span class="m-role">${esc(e.role)}</span></div>
          <div class="m-note ${st}">${lr ? `<span class="m-ic">${act ? floor.ICON[act.icon] || '' : '<span class="spinner"></span>'}</span>` : ''}${esc(note)}</div>
          <div class="m-meta">
            <span class="pill ${st === 'working' ? 'accent' : st === 'waiting' ? 'amber' : st === 'error' ? 'red' : ''}">${STATUS[st] || st}${lr ? ` · ${elapsed(lr.startedAt)}` : ''}</span>
            ${queued[e.id] ? `<span class="pill line">요청 ${queued[e.id]}</span>` : ''}
          </div>
        </div>
        <div class="m-actions"><button data-act="quick-instruct" data-id="${e.id}">지시</button></div>
      </div>`;
    }).join('')}`;
  const cost = Object.values(S.board.experts).reduce((a, e) => a + (e.cost || 0), 0);
  const runs = Object.values(S.board.experts).reduce((a, e) => a + (e.runs || 0), 0);
  $('#costLine').textContent = runs ? `지금까지 전문가 실행 ${runs}회 · 약 $${cost.toFixed(2)}` : '킥오프를 누르면 총괄 연출이 저장소 문서를 읽고 기획을 시작합니다.';
  $('#kickoffBtn').hidden = S.board.threads.some((t) => /^킥오프/.test(t.title));
}

// ---------- desk ----------
function renderDesk() {
  const mode = S.compMode;
  $$('#compMode button').forEach((b) => b.classList.toggle('on', b.dataset.mode === mode));
  const targets = [{ id: 'all', label: mode === 'instruct' ? '전체(총괄 연출이 분배)' : '전체 의견' }, ...ex().map((e) => ({ id: e.id, label: e.name }))];
  $('#compTargets').innerHTML = targets.map((t) => `<button class="inv ${S.compTo.includes(t.id) ? 'on' : ''}" data-act="comp-to" data-id="${t.id}">${t.id === 'all' ? '<span class="avatar" style="background:var(--accent)">✦</span>' : avatar(t.id)}${esc(t.label)}</button>`).join('');
  $('#compOptsWrap').hidden = mode !== 'ask';
  const n = S.compTo.includes('all') ? (mode === 'instruct' ? 1 : ex().length) : S.compTo.length;
  $('#compHint').textContent = n ? `${n}명이 바로 ${mode === 'instruct' ? '작업을 시작' : '의견을 냅니다'}${S.board.settings.autoDispatch ? '' : ' (자동 실행 꺼짐: 대기열에 쌓임)'}` : '받을 사람을 고르세요';
  for (const id of ['compTitle', 'compText', 'compOpts']) { const el = $(`#${id}`); el.dataset.key = `comp:${id}`; if (document.activeElement !== el) el.value = S.drafts[`comp:${id}`] || ''; }

  const need = S.board.threads.filter(needsUser).sort((a, b) => new Date(lastAt(b)) - new Date(lastAt(a)));
  $('#needCount').textContent = need.length;
  $('#needList').innerHTML = need.length ? need.map((t) => `<button class="mini amber" data-act="goto" data-id="${t.id}">${avatar(t.author, 'sm')}<div><b>${esc(t.title)}</b><span>${esc(nameOf(t.author))} · ${KIND[t.kind]}${t.options.length ? ` · 선택지 ${t.options.length}` : ''} · ${rel(lastAt(t))}</span></div></button>`).join('') : '<div class="empty-mini">지금은 답할 질문이 없습니다.</div>';

  const dec = S.board.threads.filter((t) => t.decision).sort((a, b) => new Date(b.decision.at) - new Date(a.decision.at));
  $('#decCount').textContent = dec.length ? `${dec.length}개` : '';
  $('#decList').innerHTML = dec.length ? dec.slice(0, 8).map((t) => `<div class="dec" data-act="goto" data-id="${t.id}"><b>${esc(t.title)} · ${esc(nameOf(t.decision.by))}</b>${esc(t.decision.text)}</div>`).join('') : '<div class="empty-mini">확정된 결정이 아직 없습니다.</div>';

  const live = S.live.map((r) => `<div class="run live">${avatar(r.expert, 'sm', true)}<div style="min-width:0"><b>${esc(nameOf(r.expert))}</b> <span class="muted tiny">${elapsed(r.startedAt)}</span><div class="rl">${esc(r.last || r.reasons?.[0] || '')}</div></div><button class="btn sm ghost danger" data-act="stop" data-run="${r.id}">중단</button></div>`);
  const queued = S.board.requests.map((q) => `<div class="run">${avatar(q.expert, 'sm')}<div style="min-width:0"><b>${esc(nameOf(q.expert))}</b> <span class="muted tiny">대기 · ${esc(nameOf(q.by))} 요청</span><div class="rl">${esc(q.reason)}</div></div><div class="row"><button class="btn sm ghost" data-act="run-now" data-id="${q.expert}" title="지금 실행">▶</button><button class="btn sm ghost" data-act="dequeue" data-id="${q.id}" title="빼기">✕</button></div></div>`);
  const recent = S.runs.filter((r) => r.status !== 'running').slice(-3).reverse().map((r) => `<div class="run" data-act="open-run" data-id="${r.expert}" data-run="${r.id}" style="cursor:pointer">${avatar(r.expert, 'sm')}<div style="min-width:0"><b>${esc(nameOf(r.expert))}</b> <span class="muted tiny">${r.status === 'done' ? '완료' : r.status === 'stopped' ? '중단' : '실패'} · ${rel(r.finishedAt || r.startedAt)}${r.cost ? ` · $${r.cost.toFixed(2)}` : ''}</span><div class="rl">${esc(r.error || r.last || '')}</div></div><span></span></div>`);
  $('#runList').innerHTML = [...live, ...queued].join('') + (recent.length ? `<div class="muted tiny" style="margin-top:4px">최근 실행</div>${recent.join('')}` : '') || '<div class="empty-mini">쉬는 중입니다.</div>';
  if (!live.length && !queued.length && !recent.length) $('#runList').innerHTML = '<div class="empty-mini">쉬는 중입니다.</div>';
  $('#queueClear').hidden = !S.board.requests.length;
}

function renderCounts() {
  const open = S.board.threads.filter((t) => t.status === 'open').length;
  const need = S.board.threads.filter(needsUser).length;
  $('#cRoom').textContent = need ? `● ${need}` : open || '';
  $('#cRoom').classList.toggle('hot', !!need);
  const end = S.board.shots.length ? Math.max(...S.board.shots.map((s) => s.end)) : 0;
  $('#cBoard').textContent = S.board.shots.length ? `${S.board.shots.length} · ${end.toFixed(0)}s` : '';
  const doing = S.board.tasks.filter((t) => t.status !== 'done').length;
  $('#cTasks').textContent = S.board.tasks.length ? `${doing}/${S.board.tasks.length}` : '';
  $('#cDocs').textContent = Object.keys(S.board.docs).length || '';
  $('#cMedia').textContent = S.board.media.length || '';
  $$('#tabs button').forEach((b) => b.classList.toggle('on', b.dataset.tab === S.tab));
  for (const v of ['floor', 'room', 'board', 'tasks', 'docs', 'media', 'log']) $(`#view-${v}`).hidden = v !== S.tab;
  $('#cFloor').textContent = S.live.length ? `● ${S.live.length}` : '';
  $('#cFloor').classList.toggle('live', !!S.live.length);
}

// ---------- room ----------
function renderRoom() {
  const all = S.board.threads.slice();
  const counts = { all: all.length, need: all.filter(needsUser).length, open: all.filter((t) => t.status === 'open').length, decided: all.filter((t) => t.status === 'decided').length };
  let list = all;
  if (S.filter === 'need') list = list.filter(needsUser);
  else if (S.filter === 'open') list = list.filter((t) => t.status === 'open');
  else if (S.filter === 'decided') list = list.filter((t) => t.status === 'decided');
  if (S.who) list = list.filter((t) => involves(t, S.who));
  if (S.q) { const q = S.q.toLowerCase(); list = list.filter((t) => (t.title + t.messages.map((m) => m.body).join(' ')).toLowerCase().includes(q)); }
  list.sort((a, b) => (needsUser(b) - needsUser(a)) || new Date(lastAt(b)) - new Date(lastAt(a)));
  const chip = (k, label) => `<button class="chip ${S.filter === k ? 'on' : ''}" data-act="filter" data-id="${k}">${label} <span class="n">${counts[k]}</span></button>`;
  $('#view-room').innerHTML = `
    <div class="toolbar">
      <div class="chips">${chip('all', '전체')}${chip('need', '내 답변 필요')}${chip('open', '진행 중')}${chip('decided', '결정됨')}</div>
      ${S.who ? `<button class="chip on" data-act="who" data-id="">${avatar(S.who, 'xs')} ${esc(nameOf(S.who))} 관련 ✕</button>` : ''}
      <span class="grow"></span>
      <input class="input search" placeholder="스레드 검색" data-act-input="search" value="${esc(S.q)}" data-key="room-search">
    </div>
    <div class="feed">${list.length ? list.map(threadCard).join('') : emptyRoom()}</div>`;
}
function emptyRoom() {
  if (S.board.threads.length) return '<div class="empty">조건에 맞는 스레드가 없습니다.</div>';
  return `<div class="empty"><div class="big">🎬</div><h3>제작 회의실이 비어 있습니다</h3><p>왼쪽 아래 <b>킥오프</b>를 누르면 총괄 연출 서진이 저장소 문서를 읽고 기획안을 쓰고,<br>감독님께 결정할 것들을 질문으로 올립니다. 오른쪽 <b>지시하기</b>로 바로 일을 시킬 수도 있습니다.</p></div>`;
}
function threadCard(t) {
  const p = person(t.author); const need = needsUser(t);
  const to = t.to.map((x) => (x === 'all' ? '전체' : x === 'user' ? '감독님' : nameOf(x))).join(', ');
  const [first, ...rest] = t.messages.filter((m, i) => i > 0 || m.author === t.author);
  const firstIsBody = first && first.author === t.author && t.messages[0] === first;
  const replies = firstIsBody ? rest : t.messages;
  const showAll = S.older[t.id] || replies.length <= 4;
  const shown = showAll ? replies : replies.slice(-3);
  const votes = t.votes || {};
  const voteCount = Object.keys(votes).length;
  const opts = t.options.length ? `<div class="opts">${t.options.map((o) => {
    const voters = Object.entries(votes).filter(([, v]) => v.n === o.n).map(([k]) => k);
    const pct = voteCount ? Math.round((voters.length / voteCount) * 100) : 0;
    const decided = t.decision && t.decision.text.startsWith(`${o.n}.`);
    return `<div class="opt ${votes.user?.n === o.n ? 'mine' : ''} ${decided ? 'decided' : ''}"><div class="bar" style="width:${pct}%"></div><span class="num">${o.n}</span><div><div class="label">${esc(o.label)}</div>${o.detail ? `<div class="detail">${esc(o.detail)}</div>` : ''}</div>
      <div class="row"><div class="voters">${voters.map((v) => avatar(v, 'xs')).join('')}</div>${t.status === 'open' ? `<button class="btn sm ${votes.user?.n === o.n ? 'primary' : ''}" data-act="vote" data-t="${t.id}" data-n="${o.n}">${votes.user?.n === o.n ? '내 선택' : '선택'}</button>` : ''}</div></div>`;
  }).join('')}</div>` : '';
  const inv = S.invite[t.id] || [];
  const deciding = S.deciding[t.id];
  const top = t.options.length && voteCount ? t.options.map((o) => [o, Object.values(votes).filter((v) => v.n === o.n).length]).sort((a, b) => b[1] - a[1])[0][0] : null;
  return `<article class="thread ${need ? 'need' : ''}" id="th-${t.id}">
    <div class="th-head">${avatar(t.author, 'sm')}<span class="th-who">${esc(p.name)}<span class="role">${esc(p.role || '')}</span></span><span class="kind ${t.kind}">${KIND[t.kind]}</span><span class="th-to">→ ${esc(to)}</span>
      ${need ? '<span class="pill amber">내 답변 필요</span>' : ''}${t.status === 'decided' ? '<span class="pill" style="color:var(--green)">결정됨</span>' : t.status === 'closed' ? '<span class="pill">닫힘</span>' : ''}
      <span class="th-time">${t.id} · ${rel(lastAt(t))}</span></div>
    <h3 class="th-title">${esc(t.title)}</h3>
    ${firstIsBody ? `<div class="th-body md">${md(first.body)}</div>` : ''}
    ${opts}
    ${!showAll ? `<button class="link small older" data-act="older" data-id="${t.id}">이전 답글 ${replies.length - 3}개 보기</button>` : ''}
    ${shown.map((m) => `<div class="msg ${m.author === 'user' ? 'user' : ''}">${avatar(m.author, 'sm')}<div style="min-width:0"><div class="msg-head"><b>${esc(nameOf(m.author))}</b><span class="t">${esc(person(m.author).role || '')} · ${rel(m.at)}</span>${m.vote ? `<span class="pill accent">${m.vote}번 선택</span>` : ''}</div>${m.body ? `<div class="md">${md(m.body)}</div>` : ''}</div></div>`).join('')}
    ${t.decision ? `<div class="decision"><b>✓ 결정</b> · ${esc(nameOf(t.decision.by))} · ${rel(t.decision.at)}<div class="md">${md(t.decision.text)}</div></div>` : ''}
    <div class="th-actions">
      ${t.status !== 'closed' ? `
      <div class="reply-row"><textarea class="input" rows="1" placeholder="의견이나 제안을 남기세요 · @이름으로 부르기 · Ctrl+Enter" data-key="reply:${t.id}" data-reply="${t.id}">${draft(`reply:${t.id}`)}</textarea><button class="btn primary" data-act="reply" data-t="${t.id}">보내기</button></div>
      <div class="invite"><span class="lbl">함께 의견 낼 사람</span>${ex().map((e) => `<button class="inv ${inv.includes(e.id) ? 'on' : ''}" data-act="inv" data-t="${t.id}" data-id="${e.id}">${avatar(e.id)}${esc(e.name)}</button>`).join('')}
        <span class="grow"></span>
        <button class="btn sm" data-act="gather" data-t="${t.id}" title="고른 사람(없으면 전원)에게 이 스레드 의견을 요청">의견 모으기</button>
        ${t.status === 'open' ? `<button class="btn sm" data-act="decide-open" data-t="${t.id}">결정 확정</button>` : ''}
        <button class="btn sm ghost" data-act="close" data-t="${t.id}">${t.status === 'open' ? '닫기' : '다시 열기'}</button>
      </div>
      ${deciding ? `<div class="reply-row"><textarea class="input" rows="2" data-key="decide:${t.id}" placeholder="결정 내용">${draft(`decide:${t.id}`, top ? `${top.n}. ${top.label}${top.detail ? ` — ${top.detail}` : ''}` : '')}</textarea><button class="btn primary" data-act="decide" data-t="${t.id}">확정</button><button class="btn ghost" data-act="decide-cancel" data-t="${t.id}">취소</button></div>` : ''}`
      : `<div class="row"><button class="btn sm ghost" data-act="close" data-t="${t.id}">다시 열기</button></div>`}
    </div>
  </article>`;
}

// ---------- storyboard ----------
function renderBoard() {
  const shots = S.board.shots; const P = S.board.project;
  const end = shots.length ? Math.max(...shots.map((s) => s.end)) : 0;
  const okLen = end >= P.target.min && end <= P.target.max;
  const counts = S.shotStatus.map((k) => [k, shots.filter((s) => s.status === k).length]);
  const done = shots.filter((s) => ['captured', 'edited', 'final'].includes(s.status)).length;
  const captions = shots.filter((s) => s.caption).length;
  const maxT = Math.max(P.target.max + 4, Math.ceil(end) + 3);
  const lanes = []; const laneOf = {};
  for (const s of shots) { let l = lanes.findIndex((e) => e <= s.start + 0.001); if (l < 0) { l = lanes.length; lanes.push(0); } lanes[l] = s.end; laneOf[s.id] = l; }
  const ticks = []; for (let t = 0; t <= maxT; t += maxT > 70 ? 10 : 5) ticks.push(t);
  $('#view-board').innerHTML = `
    <div class="sb-summary">
      <div class="stat ${shots.length ? (okLen ? 'ok' : 'warn') : ''}"><div class="k">총 길이</div><div class="v">${end.toFixed(1)}<small>초 / 목표 ${P.target.min}~${P.target.max}</small></div></div>
      <div class="stat"><div class="k">샷</div><div class="v">${shots.length}<small>개 · 평균 ${shots.length ? (end / shots.length).toFixed(1) : 0}초</small></div></div>
      <div class="stat"><div class="k">소스 확보</div><div class="v">${done}<small>/ ${shots.length}</small></div></div>
      <div class="stat"><div class="k">자막 있는 샷</div><div class="v">${captions}<small>/ ${shots.length}</small></div></div>
    </div>
    <div class="timeline">
      <div class="row" style="margin-bottom:10px"><b>타임라인</b><span class="muted small">블록을 누르면 편집합니다 · 왼쪽 띠 색은 담당자</span><span class="grow"></span>
        <button class="btn sm" data-act="ripple" title="샷 사이 빈틈 없애기">빈틈 없애기</button><button class="btn sm primary" data-act="shot-new">＋ 샷 추가</button></div>
      <div class="tl-ruler">${ticks.map((t) => `<span class="tl-tick" style="left:${(t / maxT) * 100}%">${t}s</span>`).join('')}</div>
      <div class="tl-track" style="height:${Math.max(1, lanes.length) * 70 + 4}px">
        <div class="tl-zone" style="left:${(P.target.min / maxT) * 100}%;width:${((P.target.max - P.target.min) / maxT) * 100}%"><span>목표 끝 구간</span></div>
        ${shots.map((s) => `<div class="tl-shot ${s.status} ${S.selShot === s.id ? 'sel' : ''}" data-act="shot-edit" data-id="${s.id}" style="left:${(s.start / maxT) * 100}%;width:calc(${((s.end - s.start) / maxT) * 100}% - 3px);top:${laneOf[s.id] * 70 + 4}px" title="${esc(s.title)}"><span class="stripe" style="background:${s.owner ? person(s.owner).color : 'var(--line-2)'}"></span><b>${esc(s.title || s.id)}</b><span class="tm">${s.start.toFixed(1)}–${s.end.toFixed(1)}</span></div>`).join('')}
        ${shots.length ? '' : '<div class="muted small" style="padding:24px 4px">아직 샷이 없습니다. 작가·편집 감독이 대본을 쓰면 여기에 채워집니다.</div>'}
      </div>
      <div class="tl-legend">${counts.map(([k, n]) => `<span><i class="tl-shot ${k}" style="position:static;display:inline-block;height:10px;width:10px;padding:0"></i>${SHOT[k]} ${n}</span>`).join('')}</div>
    </div>
    <div class="shots">${shots.map(shotRow).join('')}</div>`;
}
function mediaUrl(f) { return `/media/${String(f).replace(/^media\//, '').split('/').map(encodeURIComponent).join('/')}`; }
function thumb(file) {
  if (!file) return '<div class="thumb">소스 없음</div>';
  const u = mediaUrl(file);
  if (/\.(mp4|mov|webm|mkv)$/i.test(file)) return `<div class="thumb"><video src="${u}#t=0.5" preload="metadata" muted></video></div>`;
  if (/\.(png|jpe?g|webp|gif)$/i.test(file)) return `<div class="thumb"><img src="${u}" alt=""></div>`;
  return `<div class="thumb">${esc(file.split('/').pop())}</div>`;
}
function shotRow(s) {
  return `<div class="shot ${S.selShot === s.id ? 'sel' : ''}" id="shot-${s.id}">
    <div class="tc">${s.start.toFixed(1)} → ${s.end.toFixed(1)}<span class="d">${(s.end - s.start).toFixed(1)}초 · ${s.id}</span><span class="pill" style="margin-top:6px">${SHOT[s.status]}</span></div>
    ${thumb(s.clip)}
    <div style="min-width:0"><h4>${esc(s.title || '(제목 없음)')}</h4>
      ${s.visual ? `<div class="f"><b>화면</b>${esc(s.visual)}</div>` : ''}
      ${s.caption ? `<div class="f"><b>자막</b><span class="cap">${esc(s.caption)}</span></div>` : ''}
      ${s.audio ? `<div class="f"><b>소리</b>${esc(s.audio)}</div>` : ''}
      ${s.source ? `<div class="f"><b>소스</b>${esc(s.source)}</div>` : ''}
      ${s.notes ? `<div class="f"><b>메모</b>${esc(s.notes)}</div>` : ''}
    </div>
    <div class="row" style="flex-direction:column;align-items:flex-end">${s.owner ? `<span class="row small">${avatar(s.owner, 'xs')} ${esc(nameOf(s.owner))}</span>` : ''}<button class="btn sm" data-act="shot-edit" data-id="${s.id}">편집</button><button class="btn sm ghost" data-act="shot-ask" data-id="${s.id}">의견 묻기</button></div>
  </div>`;
}
function shotModal(id) {
  const s = S.board.shots.find((x) => x.id === id) || { id: '', start: S.board.shots.length ? Math.max(...S.board.shots.map((x) => x.end)) : 0, end: 0, title: '', visual: '', caption: '', audio: '', source: '', owner: '', status: 'idea', notes: '', clip: '' };
  if (!s.id) s.end = +(s.start + 3).toFixed(1);
  S.selShot = s.id || null;
  const media = S.board.media.filter((m) => m.kind === 'video' || m.kind === 'image');
  openModal(`<h2>${s.id ? `샷 ${esc(s.id)} 편집` : '새 샷'}</h2>
    <div class="form" id="shotForm">
      <div class="three"><label class="field">시작(초)<input class="input" name="start" type="number" step="0.1" value="${s.start}"></label><label class="field">끝(초)<input class="input" name="end" type="number" step="0.1" value="${s.end}"></label>
        <label class="field">상태<select class="input" name="status">${S.shotStatus.map((k) => `<option value="${k}" ${s.status === k ? 'selected' : ''}>${SHOT[k]}</option>`).join('')}</select></label></div>
      <div class="two"><label class="field">제목<input class="input" name="title" value="${esc(s.title)}"></label><label class="field">담당<select class="input" name="owner"><option value="">미정</option>${ex().map((e) => `<option value="${e.id}" ${s.owner === e.id ? 'selected' : ''}>${esc(e.name)} · ${esc(e.role)}</option>`).join('')}</select></label></div>
      <label class="field">화면(무엇이 보이나)<textarea class="input" name="visual" rows="2">${esc(s.visual)}</textarea></label>
      <label class="field">자막<input class="input" name="caption" value="${esc(s.caption)}"></label>
      <div class="two"><label class="field">소리<input class="input" name="audio" value="${esc(s.audio)}"></label><label class="field">소스(어느 장면·조작)<input class="input" name="source" value="${esc(s.source)}"></label></div>
      <label class="field">클립<input class="input" name="clip" list="clipList" value="${esc(s.clip)}" placeholder="media/clips/…"><datalist id="clipList">${media.map((m) => `<option value="${esc(m.file)}">`).join('')}</datalist></label>
      <label class="field">메모<textarea class="input" name="notes" rows="2">${esc(s.notes)}</textarea></label>
      <div class="invite"><span class="lbl">저장하고 알릴 사람</span>${ex().map((e) => `<button class="inv" data-act="toggle-on" data-id="${e.id}">${avatar(e.id)}${esc(e.name)}</button>`).join('')}</div>
    </div>
    <div class="modal-foot">${s.id ? `<button class="btn ghost danger" data-act="shot-delete" data-id="${s.id}">삭제</button><span class="grow"></span>` : ''}<button class="btn ghost" data-close>취소</button><button class="btn primary" data-act="shot-save" data-id="${s.id}">저장</button></div>`);
}

// ---------- tasks ----------
function renderTasks() {
  const cols = S.taskStatus;
  $('#view-tasks').innerHTML = `
    <div class="addtask"><input class="input" placeholder="새 작업 (예: 첫 3초 훅 컷 후보 3개 촬영)" data-key="task:new" id="taskNew" value="${draft('task:new')}">
      <select class="input" id="taskOwner">${ex().map((e) => `<option value="${e.id}">${esc(e.name)} · ${esc(e.role)}</option>`).join('')}<option value="user">감독님</option></select>
      <label class="row small" title="담당 전문가를 바로 깨워 일을 시킵니다"><input type="checkbox" id="taskStart" checked> 바로 시키기</label>
      <button class="btn primary" data-act="task-add">추가</button></div>
    <div class="kanban">${cols.map((c) => {
      const list = S.board.tasks.filter((t) => t.status === c);
      return `<div class="col" data-drop="${c}"><div class="col-head"><span><span class="dot" style="background:${TASK_COLOR[c]}"></span>${TASK[c]}</span><span class="muted small">${list.length}</span></div>
        ${list.map((t) => `<div class="tcard" draggable="true" data-drag="${t.id}" data-act="task-edit" data-id="${t.id}"><div class="tt">${esc(t.title)}</div>${t.notes ? `<div class="tn">${esc(t.notes)}</div>` : ''}<div class="tf">${avatar(t.owner, 'xs')} ${esc(nameOf(t.owner))}<span class="grow"></span>${t.id} · ${rel(t.updatedAt)}</div></div>`).join('')}
      </div>`;
    }).join('')}</div>`;
}
function taskModal(id) {
  const t = S.board.tasks.find((x) => x.id === id); if (!t) return;
  openModal(`<h2>작업 ${esc(t.id)}</h2><div class="form" id="taskForm">
    <label class="field">제목<input class="input" name="title" value="${esc(t.title)}"></label>
    <div class="two"><label class="field">담당<select class="input" name="owner">${ex().map((e) => `<option value="${e.id}" ${t.owner === e.id ? 'selected' : ''}>${esc(e.name)} · ${esc(e.role)}</option>`).join('')}<option value="user" ${t.owner === 'user' ? 'selected' : ''}>감독님</option></select></label>
      <label class="field">상태<select class="input" name="status">${S.taskStatus.map((k) => `<option value="${k}" ${t.status === k ? 'selected' : ''}>${TASK[k]}</option>`).join('')}</select></label></div>
    <label class="field">메모<textarea class="input" name="notes" rows="4">${esc(t.notes)}</textarea></label>
    <div class="muted tiny">만든 사람 ${esc(nameOf(t.createdBy))} · ${rel(t.createdAt)} · 마지막 변경 ${rel(t.updatedAt)}</div></div>
    <div class="modal-foot"><button class="btn ghost danger" data-act="task-delete" data-id="${t.id}">삭제</button><span class="grow"></span>${t.owner !== 'user' ? `<button class="btn" data-act="task-poke" data-id="${t.id}">지금 시키기</button>` : ''}<button class="btn ghost" data-close>취소</button><button class="btn primary" data-act="task-save" data-id="${t.id}">저장</button></div>`);
}

// ---------- docs ----------
function renderDocs() {
  const docs = Object.entries(S.board.docs).sort((a, b) => new Date(b[1].updatedAt) - new Date(a[1].updatedAt));
  if (!S.doc || !S.board.docs[S.doc]) S.doc = docs[0]?.[0] || null;
  const d = S.doc ? S.board.docs[S.doc] : null;
  let main = '<div class="empty" style="margin:auto">문서가 없습니다. 전문가들이 기획안·대본·촬영 계획을 여기에 씁니다.</div>';
  if (d) {
    const key = `doc:${S.doc}:${d.rev}`;
    const tabs = `<div class="seg" style="width:240px"><button data-act="doc-mode" data-id="view" class="${S.docMode === 'view' ? 'on' : ''}">보기</button><button data-act="doc-mode" data-id="edit" class="${S.docMode === 'edit' ? 'on' : ''}">고치기</button><button data-act="doc-mode" data-id="hist" class="${S.docMode === 'hist' ? 'on' : ''}">기록 ${d.history.length}</button></div>`;
    let bodyHtml = '';
    if (S.docMode === 'view') bodyHtml = `<div class="md">${md(d.body)}</div>`;
    else if (S.docMode === 'edit') bodyHtml = `<textarea class="input doc-edit" data-key="${key}">${draft(key, d.body)}</textarea>
      <div class="row wrap" style="margin-top:10px"><input class="input grow" placeholder="무엇을 바꿨는지 (전문가들에게 보입니다)" data-key="${key}:note" value="${draft(`${key}:note`)}">
      <div class="invite"><span class="lbl">알릴 사람</span>${ex().map((e) => `<button class="inv ${(S.invite[key] || []).includes(e.id) ? 'on' : ''}" data-act="inv" data-t="${key}" data-id="${e.id}">${avatar(e.id)}${esc(e.name)}</button>`).join('')}</div>
      <button class="btn primary" data-act="doc-save">저장 (r${d.rev + 1})</button></div>`;
    else {
      const hist = d.history.slice().reverse();
      const sel = S.docHist != null ? d.history.find((h) => h.rev === S.docHist) : null;
      bodyHtml = `<div class="hist">${hist.length ? hist.map((h) => `<div class="hist-item"><b>r${h.rev}</b><span class="small">${esc(nameOf(h.by))} · ${rel(h.at)}</span><span class="muted small grow">${esc(h.note || '')}</span><button class="btn sm" data-act="doc-diff" data-id="${h.rev}">현재와 비교</button><button class="btn sm ghost" data-act="doc-restore" data-id="${h.rev}">되돌리기</button></div>`).join('') : '<div class="muted">이전 버전이 없습니다.</div>'}</div>
        ${sel ? `<h4 style="margin:14px 0 6px">r${sel.rev} → 현재 r${d.rev}</h4>${diffHtml(sel.body, d.body)}` : ''}`;
    }
    main = `<div class="doc-head"><h2>${esc(d.title)}</h2><span class="pill">${esc(S.doc)}</span><span class="muted small">r${d.rev} · ${esc(nameOf(d.updatedBy))} · ${rel(d.updatedAt)}${d.note ? ` · ${esc(d.note)}` : ''}</span><span class="grow"></span>${tabs}</div>${bodyHtml}`;
  }
  $('#view-docs').innerHTML = `<div class="docs"><div class="doc-list">
      ${docs.map(([k, x]) => `<button class="doc-item ${k === S.doc ? 'on' : ''}" data-act="doc-open" data-id="${k}"><b>${esc(x.title)}</b><span>${esc(k)} · r${x.rev} · ${esc(nameOf(x.updatedBy))} · ${rel(x.updatedAt)}</span></button>`).join('')}
      <button class="btn sm ghost" data-act="doc-new" style="justify-self:start;margin-top:6px">＋ 새 문서</button></div>
    <div class="doc-main">${main}</div></div>`;
}
function diffHtml(a, b) {
  const A = a.split('\n'); const B = b.split('\n');
  if (A.length * B.length > 400000) return '<div class="muted">문서가 너무 커서 비교를 생략합니다.</div>';
  const dp = Array.from({ length: A.length + 1 }, () => new Uint16Array(B.length + 1));
  for (let i = A.length - 1; i >= 0; i--) for (let j = B.length - 1; j >= 0; j--) dp[i][j] = A[i] === B[j] ? dp[i + 1][j + 1] + 1 : Math.max(dp[i + 1][j], dp[i][j + 1]);
  const out = []; let i = 0; let j = 0;
  while (i < A.length && j < B.length) {
    if (A[i] === B[j]) { out.push(`<div>${esc(A[i]) || ' '}</div>`); i++; j++; } else if (dp[i + 1][j] >= dp[i][j + 1]) out.push(`<div class="del">- ${esc(A[i++])}</div>`); else out.push(`<div class="add">+ ${esc(B[j++])}</div>`);
  }
  while (i < A.length) out.push(`<div class="del">- ${esc(A[i++])}</div>`);
  while (j < B.length) out.push(`<div class="add">+ ${esc(B[j++])}</div>`);
  return `<div class="diff">${out.join('')}</div>`;
}

// ---------- media ----------
function renderMedia() {
  const list = S.board.media.slice().reverse();
  const unreg = (S.scan || []).filter((f) => !f.registered);
  $('#view-media').innerHTML = `
    <div class="drop" id="drop">파일을 여기로 끌어 놓거나 <button class="link" data-act="pick-file">골라서 올리기</button> — 참고 영상, 스틸, 음악 등 (media/uploads에 저장)<input type="file" id="fileIn" multiple hidden></div>
    <div class="mgrid">${list.map((m) => {
      const u = mediaUrl(m.file);
      const view = m.kind === 'video' ? `<video src="${u}" controls preload="metadata" data-media="${m.id}"></video>` : m.kind === 'image' ? `<a href="${u}" target="_blank"><img src="${u}" alt=""></a>` : m.kind === 'audio' ? `<audio src="${u}" controls preload="none"></audio>` : `<a class="link" href="${u}" target="_blank">열기</a>`;
      return `<div class="mcard"><div class="mv">${view}</div><div class="mb"><div class="mn">${esc(m.file)}</div><div class="mm">${avatar(m.by, 'xs')} ${esc(nameOf(m.by))} · ${rel(m.at)} · ${size(m.size)}</div>${m.note ? `<div class="note">${esc(m.note)}</div>` : ''}</div>
        <div class="ma"><button class="btn sm" data-act="media-review" data-id="${m.id}">의견 남기기</button><button class="btn sm ghost" data-act="media-note" data-id="${m.id}">메모</button></div></div>`;
    }).join('') || '<div class="muted">아직 등록된 미디어가 없습니다. 촬영·편집이 시작되면 클립과 편집본이 여기에 쌓입니다.</div>'}</div>
    ${unreg.length ? `<h4 style="margin:22px 0 8px">media 폴더에 있지만 등록 안 된 파일 ${unreg.length}개</h4><div class="mini-list">${unreg.map((f) => `<div class="run"><span class="avatar sm" style="background:var(--raise);color:var(--text-2)">${f.kind[0].toUpperCase()}</span><div style="min-width:0"><b>${esc(f.file)}</b><div class="rl">${size(f.size)} · ${rel(f.mtime)}</div></div><button class="btn sm" data-act="media-register" data-id="${esc(f.file)}">등록</button></div>`).join('')}</div>` : ''}`;
  bindDrop();
  if (!S.scan) refreshScan();
}
async function refreshScan() { try { const j = await (await fetch('/api/media/scan')).json(); S.scan = j.files; if (S.tab === 'media') preserve(renderMedia); } catch { /* ignore */ } }
function bindDrop() {
  const drop = $('#drop'); if (!drop) return;
  drop.ondragover = (e) => { e.preventDefault(); drop.classList.add('over'); };
  drop.ondragleave = () => drop.classList.remove('over');
  drop.ondrop = (e) => { e.preventDefault(); drop.classList.remove('over'); upload([...e.dataTransfer.files]); };
  $('#fileIn').onchange = (e) => upload([...e.target.files]);
}
async function upload(files) {
  for (const f of files) {
    toast(`올리는 중: ${esc(f.name)} (${size(f.size)})`);
    try { const r = await fetch(`/api/upload?name=${encodeURIComponent(f.name)}`, { method: 'POST', body: f }); const j = await r.json(); if (!j.ok) throw new Error(j.error); toast(`올렸습니다: media/${esc(j.file)}`); } catch (e) { toast(`올리기 실패: ${esc(e.message)}`, true); }
  }
  S.scan = null;
}

// ---------- activity ----------
function renderLog() {
  const items = S.board.activity.slice().reverse().filter((a) => !S.who || a.who === S.who);
  let day = ''; const out = [];
  for (const a of items.slice(0, 400)) {
    const d = new Date(a.at); const k = `${d.getMonth() + 1}월 ${d.getDate()}일`;
    if (k !== day) { day = k; out.push(`<div class="log-day">${k}</div>`); }
    const ref = a.ref && /^T\d+$/.test(a.ref) ? `<button class="link small ref" data-act="goto" data-id="${a.ref}">${a.ref}</button>` : '';
    out.push(`<div class="log-item"><span class="t">${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}</span>${avatar(a.who, 'xs')}<span><b>${esc(nameOf(a.who))}</b> ${esc(a.text)}${ref}</span></div>`);
  }
  $('#view-log').innerHTML = `<div class="toolbar"><div class="chips"><button class="chip ${!S.who ? 'on' : ''}" data-act="who" data-id="">모두</button>${['user', ...ex().map((e) => e.id)].map((id) => `<button class="chip ${S.who === id ? 'on' : ''}" data-act="who" data-id="${id}">${avatar(id, 'xs')} ${esc(nameOf(id))}</button>`).join('')}</div></div><div class="log">${out.join('')}</div>`;
}

// ---------- expert drawer ----------
async function openExpert(id, runId) {
  S.drawer = id; S.drawerTab = 'live'; S.drawerRun = runId || null;
  $('#drawer').hidden = false;
  const run = runId || S.live.find((r) => r.expert === id)?.id || S.runs.filter((r) => r.expert === id).slice(-1)[0]?.id;
  S.drawerRun = run || null;
  if (run && !runEvents[run]) { try { runEvents[run] = (await (await fetch(`/api/runs/${run}`)).json()).events; } catch { runEvents[run] = []; } }
  render();
}
function renderDrawer() {
  const e = person(S.drawer); const info = S.board.experts[S.drawer] || {}; const st = status(S.drawer);
  const live = S.live.find((r) => r.expert === S.drawer);
  const runs = S.runs.filter((r) => r.expert === S.drawer).slice().reverse();
  const threads = S.board.threads.filter((t) => involves(t, S.drawer)).sort((a, b) => new Date(lastAt(b)) - new Date(lastAt(a)));
  const tasks = S.board.tasks.filter((t) => t.owner === S.drawer);
  const tab = S.drawerTab;
  let body = '';
  if (tab === 'live') {
    const evs = S.drawerRun ? runEvents[S.drawerRun] || [] : [];
    const r = S.runs.find((x) => x.id === S.drawerRun) || live;
    body = S.drawerRun ? `<div class="row small muted">${r ? `${r.status === 'running' ? '<span class="spinner"></span> 실행 중' : r.status === 'done' ? '완료' : r.status === 'stopped' ? '중단됨' : '실패'} · 시작 ${rel(r.startedAt)}${r.cost ? ` · $${r.cost.toFixed(2)}` : ''}${r.turns ? ` · ${r.turns}턴` : ''}` : ''}</div><div class="events" id="evList">${evs.map(evHtml).join('')}</div>` : '<div class="muted">아직 실행 기록이 없습니다. 지시를 내리거나 「지금 실행」을 누르세요.</div>';
  } else if (tab === 'runs') {
    body = runs.length ? `<div class="mini-list">${runs.map((r) => `<div class="run" data-act="open-run" data-id="${S.drawer}" data-run="${r.id}" style="cursor:pointer">${avatar(S.drawer, 'sm')}<div style="min-width:0"><b>${r.status === 'running' ? '실행 중' : r.status === 'done' ? '완료' : r.status === 'stopped' ? '중단' : '실패'}</b> <span class="muted tiny">${rel(r.startedAt)}${r.cost ? ` · $${r.cost.toFixed(2)}` : ''}</span><div class="rl">${esc((r.reasons || []).join(' / '))}</div></div><span></span></div>`).join('')}</div>` : '<div class="muted">실행 기록이 없습니다.</div>';
  } else if (tab === 'threads') {
    body = threads.length ? `<div class="mini-list">${threads.map((t) => `<button class="mini ${needsUser(t) ? 'amber' : ''}" data-act="goto" data-id="${t.id}">${avatar(t.author, 'sm')}<div><b>${esc(t.title)}</b><span>${KIND[t.kind]} · ${t.status === 'decided' ? '결정됨' : t.status === 'closed' ? '닫힘' : '열림'} · ${rel(lastAt(t))}</span></div></button>`).join('')}</div>` : '<div class="muted">관련 스레드가 없습니다.</div>';
  } else {
    body = tasks.length ? `<div class="mini-list">${tasks.map((t) => `<button class="mini" data-act="task-edit" data-id="${t.id}"><span class="avatar sm" style="background:${TASK_COLOR[t.status]}">${TASK[t.status][0]}</span><div><b>${esc(t.title)}</b><span>${TASK[t.status]} · ${rel(t.updatedAt)}</span></div></button>`).join('')}</div>` : '<div class="muted">맡은 작업이 없습니다.</div>';
  }
  const key = `dinst:${S.drawer}`;
  $('#drawerPanel').innerHTML = `
    <div class="dr-head">${avatar(S.drawer, '', true)}<div><h2>${esc(e.name)} <span class="muted" style="font-size:13px;font-weight:500">${esc(e.role)}</span></h2><div class="small muted">${esc(e.summary)}</div>
      <div class="row small" style="margin-top:6px"><span class="pill ${st === 'working' ? 'accent' : st === 'waiting' ? 'amber' : st === 'error' ? 'red' : ''}">${STATUS[st]}</span><span class="muted">${info.note ? esc(info.note) : ''}</span></div></div>
      <button class="icon-btn" data-close title="닫기">✕</button></div>
    <div class="dr-body">
      <div class="card" style="display:grid;gap:8px"><textarea class="input" rows="3" data-key="${key}" placeholder="${esc(e.name)}에게 바로 지시하기 (Ctrl+Enter)">${draft(key)}</textarea>
        <div class="row"><button class="btn primary" data-act="drawer-instruct">지시 보내기</button>${live ? `<button class="btn danger" data-act="stop" data-run="${live.id}">작업 중단</button>` : `<button class="btn" data-act="run-now" data-id="${S.drawer}" title="보드를 보고 스스로 할 일을 하게 합니다">지금 실행</button>`}<span class="grow"></span><button class="btn ghost sm" data-act="reset" data-id="${S.drawer}" title="이전 대화 기억 없이 새로 시작">대화 새로 시작</button></div>
        <div class="muted tiny">실행 ${info.runs || 0}회 · 약 $${(info.cost || 0).toFixed(2)} · ${info.sessionId ? `대화 이어가는 중(${info.sessionId.slice(0, 8)})` : '새 대화'}</div></div>
      <div class="chips"><button class="chip ${tab === 'live' ? 'on' : ''}" data-act="dtab" data-id="live">작업 화면</button><button class="chip ${tab === 'runs' ? 'on' : ''}" data-act="dtab" data-id="runs">실행 기록 <span class="n">${runs.length}</span></button><button class="chip ${tab === 'threads' ? 'on' : ''}" data-act="dtab" data-id="threads">관련 스레드 <span class="n">${threads.length}</span></button><button class="chip ${tab === 'tasks' ? 'on' : ''}" data-act="dtab" data-id="tasks">작업 <span class="n">${tasks.length}</span></button></div>
      ${body}
    </div>`;
  const list = $('#evList'); if (list && live && S.drawerRun === live.id) list.lastElementChild?.scrollIntoView({ block: 'nearest' });
}
const TOOL_LABEL = { Read: '읽기', Write: '쓰기', Edit: '고치기', Bash: '실행', Glob: '찾기', Grep: '검색', WebSearch: '웹 검색', WebFetch: '웹 읽기', TodoWrite: '할 일' };
function evHtml(ev) {
  if (ev.kind === 'text') return `<div class="ev text md">${md(ev.text)}</div>`;
  if (ev.kind === 'tool') {
    let detail = ev.input || '';
    try { const o = JSON.parse(ev.input); detail = o.command || o.file_path || o.pattern || o.query || o.url || o.description || ev.input; } catch { /* keep */ }
    const board = /board\.mjs/.test(detail);
    return `<div class="ev tool"><span class="tn">${board ? '보드' : TOOL_LABEL[ev.name] || esc(ev.name)}</span><span class="ti" title="${esc(detail)}">${esc(String(detail).replace(/^node Tools\/DemoStudio\/board\.mjs\s*/, ''))}</span></div>`;
  }
  if (ev.kind === 'result') return ev.error || /^오류/.test(ev.text) ? `<div class="ev result err">${esc(ev.text)}</div>` : '';
  if (ev.kind === 'done') return `<div class="ev done ${ev.ok ? '' : 'fail'}"><b>${ev.ok ? '✓ 끝' : '✕ 실패'}</b>${ev.turns ? ` · ${ev.turns}턴` : ''}${ev.cost ? ` · $${ev.cost.toFixed(2)}` : ''}${ev.ms ? ` · ${Math.round(ev.ms / 1000)}초` : ''}${!ev.ok && ev.text ? `<div class="md" style="margin-top:4px">${md(ev.text)}</div>` : ''}</div>`;
  if (ev.kind === 'prompt') return `<details class="ev prompt"><summary>받은 지시와 보드 요약 보기</summary><pre>${esc(ev.text)}</pre></details>`;
  if (ev.kind === 'status') return `<div class="ev status">${esc(ev.text)}</div>`;
  return '';
}

// ---------- modal ----------
function openModal(html) { $('#modalPanel').innerHTML = html; $('#modal').hidden = false; setTimeout(() => $('#modalPanel input, #modalPanel textarea')?.focus(), 30); }
function closeModal() { $('#modal').hidden = true; $('#modalPanel').innerHTML = ''; }
function formData(sel) { const o = {}; for (const el of $$(`${sel} [name]`)) o[el.name] = el.type === 'checkbox' ? el.checked : el.value; return o; }
const onIds = (root) => $$('.inv.on', root).map((b) => b.dataset.id);

function settingsModal() {
  const s = S.board.settings; const P = S.board.project;
  const dl = new Date(P.deadline); const local = new Date(dl.getTime() - dl.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
  openModal(`<h2>스튜디오 설정</h2><div class="form" id="setForm">
    <div class="two"><label class="field">영상 제목<input class="input" name="title" value="${esc(P.title)}"></label><label class="field">부제<input class="input" name="subtitle" value="${esc(P.subtitle || '')}"></label></div>
    <div class="three"><label class="field">최소 길이(초)<input class="input" name="min" type="number" value="${P.target.min}"></label><label class="field">최대 길이(초)<input class="input" name="max" type="number" value="${P.target.max}"></label><label class="field">마감<input class="input" name="deadline" type="datetime-local" value="${local}"></label></div>
    <hr style="border:0;border-top:1px solid var(--line);width:100%">
    <label class="row"><input type="checkbox" name="autoDispatch" ${s.autoDispatch ? 'checked' : ''}> 요청이 오면 전문가를 자동으로 깨우기</label>
    <div class="three"><label class="field">동시에 일하는 전문가 수<select class="input" name="concurrency">${[1, 2, 3].map((n) => `<option ${Number(s.concurrency) === n ? 'selected' : ''}>${n}</option>`).join('')}</select></label>
      <label class="field">전문가끼리 자동 호출 한도(스레드당)<input class="input" name="maxHops" type="number" min="0" max="10" value="${s.maxHops ?? 3}"></label>
      <label class="field">한 번 실행 최대 턴<input class="input" name="maxTurns" type="number" min="5" max="120" value="${s.maxTurns ?? 40}"></label></div>
    <div class="three"><label class="field">실행 제한 시간(분)<input class="input" name="timeoutMin" type="number" min="3" max="90" value="${s.timeoutMin ?? 25}"></label>
      <label class="field">모델<select class="input" name="model"><option value="" ${!s.model ? 'selected' : ''}>전문가 기본값(opus)</option><option value="opus" ${s.model === 'opus' ? 'selected' : ''}>opus</option><option value="sonnet" ${s.model === 'sonnet' ? 'selected' : ''}>sonnet (빠르고 저렴)</option><option value="haiku" ${s.model === 'haiku' ? 'selected' : ''}>haiku</option></select></label>
      <label class="field">촬영 감독 Unity MCP<label class="row" style="color:var(--text);font-weight:500;height:38px"><input type="checkbox" name="unityMcp" ${s.unityMcp ? 'checked' : ''}> 열린 Unity에 연결</label></label></div>
    <div class="muted tiny">이 PC는 메모리가 빠듯해서 동시 실행 1을 권장합니다. 전문가 실행은 Claude Code 사용량을 씁니다.</div>
  </div><div class="modal-foot"><button class="btn ghost" data-close>취소</button><button class="btn primary" data-act="settings-save">저장</button></div>`);
}

// ---------- actions ----------
async function sendComposer() {
  const text = $('#compText').value.trim(); const title = $('#compTitle').value.trim();
  if (!text) return toast('내용을 적어 주세요.', true);
  if (!S.compTo.length) return toast('받을 사람을 고르세요.', true);
  const options = S.compMode === 'ask' ? $('#compOpts').value.split('\n').map((l) => l.trim()).filter(Boolean).map((l) => { const [a, ...b] = l.split(/[:：]/); return `${a.trim()}::${b.join(':').trim()}`; }).join('||') : undefined;
  const j = await api(S.compMode, { to: S.compTo, text, title: title || undefined, options, kind: options ? 'question' : 'discussion' });
  for (const k of ['comp:compTitle', 'comp:compText', 'comp:compOpts']) delete S.drafts[k];
  $('#compText').value = ''; $('#compTitle').value = ''; $('#compOpts').value = '';
  toast(S.compMode === 'instruct' ? '지시를 보냈습니다.' : '팀에게 의견을 물었습니다.');
  goto(j.thread);
}
function goto(tid) {
  if (!tid) return;
  S.tab = 'room'; S.filter = 'all'; S.who = null; S.q = '';
  closeDrawer();
  render();
  setTimeout(() => { const el = $(`#th-${tid}`); if (el) { el.scrollIntoView({ behavior: 'smooth', block: 'start' }); el.classList.add('flash'); setTimeout(() => el.classList.remove('flash'), 1500); } }, 60);
}
function closeDrawer() { S.drawer = null; $('#drawer').hidden = true; }

document.addEventListener('click', async (e) => {
  const closer = e.target.closest('[data-close]');
  if (closer) { if (closer.closest('#modal')) closeModal(); else closeDrawer(); render(); return; }
  const el = e.target.closest('[data-act]'); if (!el) return;
  const a = el.dataset.act; const id = el.dataset.id; const t = el.dataset.t;
  switch (a) {
    case 'kickoff-open': $('#kickoffBtn').click(); break;
    case 'xl-open': floor.openXl(id); break;
    case 'xl-close': floor.closeXl(); break;
    case 'xl-play': floor.togglePlay(); break;
    case 'xl-live': floor.seek(Infinity); break;
    case 'xl-seek-to': floor.seek(Number(el.dataset.n)); break;
    case 'xl-log': floor.closeXl(); openExpert(id); break;
    case 'xl-instruct': {
      const key = `dinst:${id}`; const text = (S.drafts[key] || '').trim();
      if (!text) return toast('지시 내용을 적어 주세요.', true);
      await api('instruct', { to: [id], text }); delete S.drafts[key]; floor.renderXl(); toast(`${esc(nameOf(id))}에게 지시를 보냈습니다.`); break;
    }
    case 'phase': await api('phase', { phase: id }); break;
    case 'open-expert': if (e.target.closest('.m-actions')) return; openExpert(id); break;
    case 'open-run': S.drawerTab = 'live'; openExpert(id, el.dataset.run); break;
    case 'quick-instruct': S.compMode = 'instruct'; S.compTo = [id]; render(); $('#compText').focus(); break;
    case 'comp-to': {
      if (id === 'all') S.compTo = S.compTo.includes('all') ? [] : ['all'];
      else { S.compTo = S.compTo.filter((x) => x !== 'all'); S.compTo = S.compTo.includes(id) ? S.compTo.filter((x) => x !== id) : [...S.compTo, id]; }
      renderDesk(); break;
    }
    case 'goto': goto(id); break;
    case 'filter': S.filter = id; renderRoom(); break;
    case 'who': S.who = id || null; render(); break;
    case 'older': S.older[id] = true; preserve(renderRoom); break;
    case 'vote': await api('vote', { threadId: t, n: Number(el.dataset.n) }); break;
    case 'inv': { const cur = S.invite[t] || []; S.invite[t] = cur.includes(id) ? cur.filter((x) => x !== id) : [...cur, id]; el.classList.toggle('on'); break; }
    case 'reply': await doReply(t); break;
    case 'gather': {
      const list = S.invite[t] || [];
      const j = await api('gather', { threadId: t, experts: list, text: (S.drafts[`reply:${t}`] || '').trim() || undefined });
      toast(`의견 요청: ${j.invited.map(nameOf).join(', ') || '없음(이미 한도에 닿았거나 대상 없음)'}`); S.invite[t] = []; break;
    }
    case 'decide-open': S.deciding[t] = true; preserve(renderRoom); break;
    case 'decide-cancel': delete S.deciding[t]; preserve(renderRoom); break;
    case 'decide': {
      const text = (S.drafts[`decide:${t}`] ?? $(`[data-key="decide:${t}"]`)?.value ?? '').trim();
      await api('decide', { threadId: t, text }); delete S.deciding[t]; delete S.drafts[`decide:${t}`]; toast('결정을 확정했습니다. 담당 전문가에게 알렸습니다.'); break;
    }
    case 'close': { const th = S.board.threads.find((x) => x.id === t); await api('thread.status', { threadId: t, status: th.status === 'closed' ? 'open' : 'closed' }); break; }
    case 'stop': await api('run.stop', { runId: el.dataset.run }); toast('중단을 요청했습니다.'); break;
    case 'run-now': await api('run.now', { expert: id }); toast(`${esc(nameOf(id))} 실행을 시작합니다.`); break;
    case 'dequeue': await api('queue.remove', { id }); break;
    case 'reset': if (confirm(`${nameOf(id)}의 이전 대화 기억을 지우고 새로 시작할까요? (보드 내용은 그대로입니다)`)) await api('expert.reset', { expert: id }); break;
    case 'dtab': S.drawerTab = id; renderDrawer(); break;
    case 'drawer-instruct': {
      const key = `dinst:${S.drawer}`; const text = (S.drafts[key] || '').trim();
      if (!text) return toast('지시 내용을 적어 주세요.', true);
      await api('instruct', { to: [S.drawer], text }); delete S.drafts[key]; S.drawerTab = 'live'; toast('지시를 보냈습니다.'); break;
    }
    case 'shot-new': shotModal(null); break;
    case 'shot-edit': shotModal(id); preserve(renderBoard); break;
    case 'toggle-on': el.classList.toggle('on'); break;
    case 'shot-save': {
      const f = formData('#shotForm');
      await api('shot.save', { shot: { ...f, id: id || undefined, start: Number(f.start), end: Number(f.end) }, notify: onIds($('#shotForm')) });
      closeModal(); toast('샷을 저장했습니다.'); break;
    }
    case 'shot-delete': if (confirm('이 샷을 지울까요?')) { await api('shot.delete', { id }); closeModal(); } break;
    case 'shot-ask': {
      const s = S.board.shots.find((x) => x.id === id);
      S.compMode = 'ask'; S.compTo = ['all'];
      S.drafts['comp:compTitle'] = `샷 ${s.id} 「${s.title}」 의견`;
      S.drafts['comp:compText'] = `${s.start}–${s.end}초 「${s.title}」 샷에 대해 의견을 주세요.\n- `;
      render(); $('#compText').focus(); break;
    }
    case 'ripple': await api('shots.ripple'); break;
    case 'task-add': {
      const title = $('#taskNew').value.trim(); if (!title) return toast('작업 제목을 적어 주세요.', true);
      await api('task.add', { title, owner: $('#taskOwner').value, start: $('#taskStart').checked }); delete S.drafts['task:new']; $('#taskNew').value = ''; break;
    }
    case 'task-edit': taskModal(id); break;
    case 'task-save': await api('task.update', { id, ...formData('#taskForm') }); closeModal(); break;
    case 'task-delete': if (confirm('이 작업을 지울까요?')) { await api('task.delete', { id }); closeModal(); } break;
    case 'task-poke': {
      const task = S.board.tasks.find((x) => x.id === id);
      await api('instruct', { to: [task.owner], text: `작업 ${task.id} 「${task.title}」을 진행해 주세요.${task.notes ? ` 메모: ${task.notes}` : ''} 시작하면 task set ${task.id} --status doing, 끝나면 review로 옮기고 결과를 보고하세요.` });
      closeModal(); toast(`${esc(nameOf(task.owner))}에게 작업을 시켰습니다.`); break;
    }
    case 'doc-open': S.doc = id; S.docMode = 'view'; S.docHist = null; renderDocs(); break;
    case 'doc-mode': S.docMode = id; S.docHist = null; preserve(renderDocs); break;
    case 'doc-diff': S.docHist = Number(id); preserve(renderDocs); break;
    case 'doc-restore': if (confirm(`r${id}로 되돌릴까요? (현재 버전은 기록에 남습니다)`)) await api('doc.restore', { name: S.doc, rev: Number(id) }); break;
    case 'doc-save': {
      const d = S.board.docs[S.doc]; const key = `doc:${S.doc}:${d.rev}`;
      const body = S.drafts[key] ?? d.body;
      await api('doc.save', { name: S.doc, body, note: S.drafts[`${key}:note`] || '', notify: S.invite[key] || [] });
      delete S.drafts[key]; delete S.drafts[`${key}:note`]; S.invite[key] = []; S.docMode = 'view'; toast('문서를 저장했습니다.'); break;
    }
    case 'doc-new': openModal(`<h2>새 문서</h2><div class="form" id="docForm"><div class="two"><label class="field">이름(영문, 예: notes)<input class="input" name="name" placeholder="notes"></label><label class="field">제목<input class="input" name="title" placeholder="감독님 메모"></label></div><label class="field">내용<textarea class="input" name="body" rows="8"></textarea></label></div><div class="modal-foot"><button class="btn ghost" data-close>취소</button><button class="btn primary" data-act="doc-create">만들기</button></div>`); break;
    case 'doc-create': { const f = formData('#docForm'); await api('doc.save', { name: f.name.trim(), title: f.title.trim() || f.name.trim(), body: f.body, note: '새 문서' }); S.doc = f.name.trim(); closeModal(); break; }
    case 'pick-file': $('#fileIn').click(); break;
    case 'media-register': await api('media.register', { file: id }); S.scan = null; break;
    case 'media-note': { const m = S.board.media.find((x) => x.id === id); const note = prompt('메모', m.note || ''); if (note != null) await api('media.note', { id, note }); break; }
    case 'media-review': {
      const m = S.board.media.find((x) => x.id === id); const v = $(`video[data-media="${id}"]`); const time = v && v.currentTime > 0 ? v.currentTime : null;
      openModal(`<h2>의견 남기기 · ${esc(m.file.split('/').pop())}</h2><div class="form" id="revForm">${time != null ? `<div class="pill accent">재생 위치 ${time.toFixed(1)}초 기준</div>` : ''}<label class="field">의견<textarea class="input" name="text" rows="5" placeholder="예) 2.4초 컷이 너무 빨라 자막을 못 읽습니다. 0.8초 늘려 주세요."></textarea></label>
        <div class="invite"><span class="lbl">받을 사람</span>${ex().map((x) => `<button class="inv ${x.id === m.by ? 'on' : ''}" data-act="toggle-on" data-id="${x.id}">${avatar(x.id)}${esc(x.name)}</button>`).join('')}</div></div>
        <div class="modal-foot"><button class="btn ghost" data-close>취소</button><button class="btn primary" data-act="media-review-send" data-id="${id}" data-time="${time ?? ''}">보내기</button></div>`);
      break;
    }
    case 'media-review-send': {
      const f = formData('#revForm'); if (!f.text.trim()) return toast('의견을 적어 주세요.', true);
      const j = await api('media.review', { id, text: f.text, to: onIds($('#revForm')), time: el.dataset.time ? Number(el.dataset.time) : null }); closeModal(); goto(j.thread); break;
    }
    case 'settings-save': {
      const f = formData('#setForm');
      await api('settings', { autoDispatch: f.autoDispatch, concurrency: f.concurrency, maxHops: f.maxHops, maxTurns: f.maxTurns, timeoutMin: f.timeoutMin, model: f.model, unityMcp: f.unityMcp, project: { title: f.title, subtitle: f.subtitle, min: f.min, max: f.max, deadline: f.deadline ? `${f.deadline}:00+09:00` : undefined } });
      closeModal(); toast('설정을 저장했습니다.'); break;
    }
    default: break;
  }
});
async function doReply(t) {
  const text = (S.drafts[`reply:${t}`] || '').trim();
  if (!text) return toast('의견을 적어 주세요.', true);
  const j = await api('reply', { threadId: t, text, invite: S.invite[t] || [] });
  delete S.drafts[`reply:${t}`]; S.invite[t] = [];
  toast(j.notified?.length ? `${j.notified.map(nameOf).join(', ')}에게 전달했습니다.` : '답글을 남겼습니다.');
}

document.addEventListener('keydown', (e) => {
  if (e.key === 'Escape') { if (!$('#modal').hidden) closeModal(); else if (S.xl) floor.closeXl(); else if (S.drawer) closeDrawer(); render(); }
  if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) {
    const el = e.target;
    if (el.classList?.contains('xl-inst')) { e.preventDefault(); $('[data-act="xl-instruct"]')?.click(); return; }
    if (el.dataset?.reply) { e.preventDefault(); doReply(el.dataset.reply); }
    else if (el.closest?.('#composer')) { e.preventDefault(); sendComposer(); }
    else if (el.dataset?.key?.startsWith('dinst:')) { e.preventDefault(); $('[data-act="drawer-instruct"]')?.click(); }
  }
  if (e.target.classList?.contains('member') && e.key === 'Enter') e.target.click();
});
document.addEventListener('input', (e) => {
  if (e.target.dataset?.actInput === 'search') { S.q = e.target.value; preserve(renderRoom); }
  if (e.target.dataset?.actInput === 'xl-seek') floor.seek(Number(e.target.value));
  if (e.target.matches?.('.reply-row textarea')) { e.target.style.height = 'auto'; e.target.style.height = `${Math.min(220, e.target.scrollHeight + 2)}px`; }
});

// kanban drag & drop
document.addEventListener('dragstart', (e) => { const c = e.target.closest?.('[data-drag]'); if (c) { e.dataTransfer.setData('text/plain', c.dataset.drag); c.classList.add('dragging'); } });
document.addEventListener('dragend', (e) => { e.target.classList?.remove('dragging'); $$('.col.over').forEach((c) => c.classList.remove('over')); });
document.addEventListener('dragover', (e) => { const col = e.target.closest?.('[data-drop]'); if (col) { e.preventDefault(); $$('.col.over').forEach((c) => c !== col && c.classList.remove('over')); col.classList.add('over'); } });
document.addEventListener('drop', async (e) => { const col = e.target.closest?.('[data-drop]'); if (!col) return; e.preventDefault(); col.classList.remove('over'); const id = e.dataTransfer.getData('text/plain'); if (id) await api('task.update', { id, status: col.dataset.drop }); });

// static controls
$('#tabs').addEventListener('click', (e) => { const b = e.target.closest('[data-tab]'); if (!b) return; S.tab = b.dataset.tab; if (S.tab === 'media') S.scan = null; render(); });
$('#compMode').addEventListener('click', (e) => { const b = e.target.closest('[data-mode]'); if (!b) return; S.compMode = b.dataset.mode; if (S.compMode === 'ask' && S.compTo.length === 1 && S.compTo[0] === 'director') S.compTo = ['all']; renderDesk(); });
$('#compSend').addEventListener('click', sendComposer);
$('#autoToggle').addEventListener('click', () => api('settings', { autoDispatch: !S.board.settings.autoDispatch }));
$('#settingsBtn').addEventListener('click', settingsModal);
$('#queueClear').addEventListener('click', () => api('queue.clear'));
$('#kickoffBtn').addEventListener('click', () => openModal(`<h2>킥오프</h2><p class="muted">총괄 연출 서진이 README·시연 경로·심사 피드백을 읽고 기획안(brief, plan)을 쓴 뒤, 감독님께 결정할 것들을 질문으로 올리고 팀에 첫 작업을 나눕니다.</p><div class="form" id="koForm"><label class="field">미리 전할 말(선택)<textarea class="input" name="text" rows="4" placeholder="예) 60초를 꽉 채우고 싶어요. 첫 장면은 공습경보였으면 좋겠습니다."></textarea></label></div><div class="modal-foot"><button class="btn ghost" data-close>취소</button><button class="btn primary" data-act="kickoff-go">시작</button></div>`));
document.addEventListener('click', async (e) => { if (e.target.closest('[data-act="kickoff-go"]')) { const f = formData('#koForm'); const j = await api('kickoff', { text: f.text.trim() || undefined }); closeModal(); toast('서진이 기획을 시작합니다.'); goto(j.thread); } });
const theme = (() => { try { return localStorage.getItem('studio-theme'); } catch { return null; } })();
if (theme) document.documentElement.dataset.theme = theme;
$('#themeBtn').addEventListener('click', () => { const next = document.documentElement.dataset.theme === 'light' ? 'dark' : 'light'; document.documentElement.dataset.theme = next; try { localStorage.setItem('studio-theme', next); } catch { /* private mode */ } });

// ---------- live connection ----------
let boardTimer = null;
function connect() {
  const es = new EventSource('/api/events');
  es.addEventListener('hello', () => { $('#conn').hidden = true; load(); });
  es.addEventListener('board', () => { clearTimeout(boardTimer); boardTimer = setTimeout(load, 120); });
  es.addEventListener('runs', (m) => { const d = JSON.parse(m.data); S.live = d.live; S.runs = d.list; floor.syncRuns(); if (S.board) preserve(() => { renderTeam(); renderDesk(); renderCounts(); if (S.tab === 'floor') floor.render(); if (S.drawer) renderDrawer(); }); });
  es.addEventListener('typing', (m) => floor.onTyping(JSON.parse(m.data)));
  es.addEventListener('run', (m) => {
    const { runId, expert, ev } = JSON.parse(m.data);
    (runEvents[runId] ||= []).push(ev);
    floor.onEvent(runId, expert, ev);
    const lr = S.live.find((r) => r.id === runId);
    if (lr) { if (ev.kind === 'text') lr.last = ev.text.slice(0, 200); else if (ev.kind === 'tool') lr.last = `${ev.name} ${String(ev.input).slice(0, 100)}`; }
    if (S.drawer === expert && S.drawerTab === 'live') {
      if (S.drawerRun !== runId) { S.drawerRun = runId; preserve(renderDrawer); }
      else { const list = $('#evList'); const html = evHtml(ev); if (list && html) { list.insertAdjacentHTML('beforeend', html); list.lastElementChild.scrollIntoView({ block: 'nearest' }); } }
    }
    if (ev.kind === 'tool' || ev.kind === 'text') { const card = $(`.member[data-id="${expert}"] .m-note`); const act = floor.actionOf(ev); if (card && act) card.innerHTML = `<span class="m-ic">${floor.ICON[act.icon] || ''}</span>${esc(act.text)}`; }
  });
  es.onerror = () => { $('#conn').hidden = false; };
}
setInterval(() => { if (S.board && S.live.length) preserve(() => { renderTeam(); renderDesk(); }); }, 5000);
setInterval(() => { if (S.board) renderHeader(); }, 60000);
connect();
