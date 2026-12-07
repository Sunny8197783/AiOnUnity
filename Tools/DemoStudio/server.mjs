#!/usr/bin/env node
// AiOn Demo Studio — local web tool where the user and the expert team plan, discuss and
// produce the demo video together. No npm dependencies.
//   node Tools/DemoStudio/server.mjs [--open]   →  http://localhost:5190
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { spawn } from 'node:child_process';
import {
  read, mutate, addThread, addMessage, request, getThread, docPut, cleanShot, sortShots, mediaAdd, mediaKind, act, nid,
  setStatus, who, expert, TEAM, EXPERT_IDS, PHASES, TASK_STATUS, SHOT_STATUS, ROOT, DATA, MEDIA, BOARD,
} from './lib/store.mjs';
import { createDispatcher } from './lib/dispatch.mjs';

const PORT = Number(process.env.PORT || 5190);
const PUBLIC = path.join(ROOT, 'public');
const now = () => new Date().toISOString();

// Unity MCP config for the capture expert (stdio launcher that survives the app-control policy).
const MCP_FILE = path.join(DATA, 'mcp-unity.json');
if (!fs.existsSync(MCP_FILE)) {
  fs.writeFileSync(MCP_FILE, JSON.stringify({ mcpServers: { unity: { type: 'stdio', command: 'uvx', args: ['--offline', '--from', 'mcpforunityserver==10.3.0', 'python', '-c', "import sys,main; sys.argv=['mcp-for-unity','--transport','stdio']; main.main()"], env: { PYTHONUTF8: '1' } } } }, null, 2));
}

// ---------- live updates (SSE) ----------
const clients = new Set();
function broadcast(event, data) {
  const msg = `event: ${event}\ndata: ${JSON.stringify(data)}\n\n`;
  for (const res of clients) { try { res.write(msg); } catch { clients.delete(res); } }
}
const dispatcher = createDispatcher({
  onRunEvent: (runId, expertId, ev) => broadcast('run', { runId, expert: expertId, ev }),
  onRunsChanged: () => broadcast('runs', { live: dispatcher.live(), list: dispatcher.list() }),
  onTyping: (runId, expertId, t) => broadcast('typing', { runId, expert: expertId, ...t }),
});

let lastMtime = 0;
setInterval(() => {
  let st; try { st = fs.statSync(BOARD); } catch { return; }
  if (st.mtimeMs !== lastMtime) {
    lastMtime = st.mtimeMs;
    let rev = 0; try { rev = read().rev; } catch { /* mid-write */ }
    broadcast('board', { rev });
    dispatcher.tick();
  }
}, 350);
setInterval(() => broadcast('ping', { t: Date.now() }), 20000);

// ---------- helpers ----------
const json = (res, code, data) => { res.writeHead(code, { 'content-type': 'application/json; charset=utf-8', 'cache-control': 'no-store' }); res.end(JSON.stringify(data)); };
function body(req, limit = 5e6) {
  return new Promise((resolve, reject) => {
    let n = 0; const chunks = [];
    req.on('data', (c) => { n += c.length; if (n > limit) { reject(new Error('요청이 너무 큽니다.')); req.destroy(); } else chunks.push(c); });
    req.on('end', () => resolve(Buffer.concat(chunks).toString('utf8')));
    req.on('error', reject);
  });
}
const MIME = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8', '.css': 'text/css; charset=utf-8', '.json': 'application/json; charset=utf-8', '.svg': 'image/svg+xml', '.png': 'image/png', '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg', '.webp': 'image/webp', '.gif': 'image/gif', '.mp4': 'video/mp4', '.mov': 'video/quicktime', '.webm': 'video/webm', '.mkv': 'video/x-matroska', '.wav': 'audio/wav', '.mp3': 'audio/mpeg', '.ogg': 'audio/ogg', '.m4a': 'audio/mp4', '.flac': 'audio/flac', '.md': 'text/plain; charset=utf-8', '.txt': 'text/plain; charset=utf-8', '.srt': 'text/plain; charset=utf-8' };

function sendFile(req, res, file) {
  let st; try { st = fs.statSync(file); } catch { res.writeHead(404); return res.end('not found'); }
  if (!st.isFile()) { res.writeHead(404); return res.end('not found'); }
  const type = MIME[path.extname(file).toLowerCase()] || 'application/octet-stream';
  const range = req.headers.range && /bytes=(\d*)-(\d*)/.exec(req.headers.range);
  if (range) { // video seeking needs byte ranges
    const start = range[1] ? Number(range[1]) : Math.max(0, st.size - Number(range[2]));
    const end = range[1] && range[2] ? Math.min(Number(range[2]), st.size - 1) : st.size - 1;
    if (start >= st.size) { res.writeHead(416, { 'content-range': `bytes */${st.size}` }); return res.end(); }
    res.writeHead(206, { 'content-type': type, 'content-length': end - start + 1, 'content-range': `bytes ${start}-${end}/${st.size}`, 'accept-ranges': 'bytes', 'cache-control': 'no-cache' });
    return fs.createReadStream(file, { start, end }).pipe(res);
  }
  res.writeHead(200, { 'content-type': type, 'content-length': st.size, 'accept-ranges': 'bytes', 'cache-control': 'no-cache' });
  fs.createReadStream(file).pipe(res);
}
const inside = (base, p) => { const rel = path.relative(base, p); return rel && !rel.startsWith('..') && !path.isAbsolute(rel); };

function scanMedia() {
  const out = [];
  const walk = (dir) => {
    for (const ent of fs.readdirSync(dir, { withFileTypes: true })) {
      const p = path.join(dir, ent.name);
      if (ent.isDirectory()) walk(p);
      else { const st = fs.statSync(p); out.push({ file: path.relative(MEDIA, p).split(path.sep).join('/'), size: st.size, mtime: st.mtime.toISOString(), kind: mediaKind(p) }); }
    }
  };
  walk(MEDIA);
  return out;
}

// @서진 / @director style mentions → expert ids
function mentions(text) {
  const out = new Set();
  for (const m of String(text || '').matchAll(/@([^\s,.!?·:;()]+)/g)) {
    const k = m[1];
    const e = TEAM.experts.find((x) => x.id === k || x.name === k || x.role.replace(/\s/g, '') === k.replace(/\s/g, ''));
    if (e) out.add(e.id);
  }
  return [...out];
}
const experts = (list) => (list || []).filter((x) => EXPERT_IDS.includes(x));
const short = (s, n = 60) => { const t = String(s || '').replace(/\s+/g, ' ').trim(); return t.length > n ? `${t.slice(0, n)}…` : t; };

// ---------- user actions ----------
const KICKOFF = '킥오프입니다. 저장소 문서(README.md, Docs/COMPETITION_PLAN.md, Docs/FEEDBACK_2026-11-25.md)를 읽고 영상의 한 줄 메시지·구성안을 brief와 plan 문서로 쓰세요. 감독님께 결정받을 2~3가지를 선택지와 추천을 붙여 질문으로 올리고(필요하면 심사 전략가 등 1~2명 초대), 각 전문가의 첫 작업을 작업 보드에 나눠 주세요.';

function handle(a) {
  const t = a.type;
  switch (t) {
    case 'instruct': { // 감독님 지시
      const to = a.to?.length ? a.to : ['director'];
      const targets = to.includes('all') ? ['director'] : experts(to);
      if (!String(a.text || '').trim()) throw new Error('지시 내용을 적어 주세요.');
      return mutate((b) => {
        const th = addThread(b, { author: 'user', kind: 'instruction', title: a.title || short(a.text, 48), body: a.text, to });
        for (const id of targets) request(b, { expert: id, threadId: th.id, by: 'user', reason: `감독님 지시${to.includes('all') ? '(전체 — 총괄 연출이 받아 팀에 나눠 주세요)' : ''}: ${a.text}` });
        return { thread: th.id };
      });
    }
    case 'ask': { // 감독님이 팀에게 묻기 / 토론 열기
      const to = a.to?.length ? a.to : ['all'];
      const targets = to.includes('all') ? EXPERT_IDS : experts(to);
      return mutate((b) => {
        const th = addThread(b, { author: 'user', kind: a.kind || 'discussion', title: a.title || short(a.text, 48), body: a.text, to, options: a.options });
        for (const id of targets) request(b, { expert: id, threadId: th.id, by: 'user', reason: `감독님이 「${th.title}」에 의견을 물었습니다. 내 전문 분야 관점에서 구체적으로 답하고${th.options.length ? ' 선택지에 투표하세요' : ''}.` });
        return { thread: th.id };
      });
    }
    case 'reply': {
      return mutate((b) => {
        const th = getThread(b, a.threadId);
        addMessage(b, th.id, { author: 'user', body: a.text, vote: a.vote });
        let targets = experts(a.invite);
        targets = [...new Set([...targets, ...mentions(a.text)])];
        if (!targets.length && a.notify !== false) {
          if (EXPERT_IDS.includes(th.author)) targets = [th.author];
          else targets = th.to.includes('all') ? ['director'] : experts(th.to);
        }
        for (const id of targets) request(b, { expert: id, threadId: th.id, by: 'user', reason: `감독님이 「${th.title}」에 답했습니다: "${short(a.text || `${a.vote}번 선택`, 160)}" — 반영해서 이어 가세요.` });
        return { notified: targets };
      });
    }
    case 'vote': {
      return mutate((b) => {
        const th = getThread(b, a.threadId);
        addMessage(b, th.id, { author: 'user', body: a.text || '', vote: a.n });
        return {};
      });
    }
    case 'gather': {
      const list = experts(a.experts?.length ? a.experts : EXPERT_IDS);
      return mutate((b) => {
        const th = getThread(b, a.threadId);
        const got = list.filter((id) => request(b, { expert: id, threadId: th.id, by: 'user', reason: `감독님이 「${th.title}」에 대해 의견을 모읍니다.${a.text ? ` 요청: ${a.text}` : ''} 다른 전문가 의견도 읽고, 내 관점에서 동의·반대·대안을 근거와 함께 남기세요${th.options.length ? '(투표 포함)' : ''}.` }));
        act(b, 'user', `「${th.title}」에 의견 요청 → ${got.map((id) => expert(id).name).join(', ')}`, th.id);
        return { invited: got };
      });
    }
    case 'decide': {
      return mutate((b) => {
        const th = getThread(b, a.threadId);
        const opt = a.n ? th.options.find((o) => o.n === Number(a.n)) : null;
        const text = String(a.text || (opt ? `${opt.n}. ${opt.label}${opt.detail ? ` — ${opt.detail}` : ''}` : '')).trim();
        if (!text) throw new Error('결정 내용을 적거나 선택지를 고르세요.');
        if (opt) th.votes.user = { n: opt.n, at: now() };
        th.decision = { text, by: 'user', at: now() }; th.status = 'decided'; th.updatedAt = now();
        act(b, 'user', `결정 「${th.title}」: ${text}`, th.id);
        const follow = EXPERT_IDS.includes(th.author) ? [th.author] : [];
        if (th.author === 'user' && th.to.includes('all')) follow.push('director');
        for (const id of follow) request(b, { expert: id, threadId: th.id, by: 'user', reason: `감독님이 「${th.title}」을 결정했습니다: "${short(text, 160)}" — 이 결정을 반영해 다음 일을 진행하세요.` });
        return {};
      });
    }
    case 'thread.status': {
      return mutate((b) => { const th = getThread(b, a.threadId); th.status = a.status === 'closed' ? 'closed' : 'open'; if (th.status === 'open') th.decision = null; th.updatedAt = now(); act(b, 'user', `「${th.title}」 ${th.status === 'closed' ? '닫음' : '다시 엶'}`, th.id); return {}; });
    }
    case 'task.add': {
      return mutate((b) => {
        const owner = a.owner || 'director';
        const task = { id: nid(b, 'K'), title: String(a.title || '').trim(), owner, status: TASK_STATUS.includes(a.status) ? a.status : 'todo', notes: a.notes || '', createdBy: 'user', createdAt: now(), updatedAt: now() };
        if (!task.title) throw new Error('작업 제목을 적어 주세요.');
        b.tasks.push(task);
        act(b, 'user', `작업 추가 「${task.title}」 → ${who(owner)}`, task.id);
        if (a.start && EXPERT_IDS.includes(owner)) request(b, { expert: owner, by: 'user', reason: `감독님이 작업 ${task.id} 「${task.title}」을 맡겼습니다.${task.notes ? ` 메모: ${task.notes}` : ''} 시작하면 task set ${task.id} --status doing, 끝나면 review로.` });
        return { id: task.id };
      });
    }
    case 'task.update': {
      return mutate((b) => {
        const task = b.tasks.find((x) => x.id === a.id);
        if (!task) throw new Error('작업을 찾지 못했습니다.');
        for (const k of ['title', 'owner', 'notes']) if (a[k] !== undefined) task[k] = a[k];
        if (a.status && TASK_STATUS.includes(a.status)) task.status = a.status;
        task.updatedAt = now();
        act(b, 'user', `작업 「${task.title}」 → ${task.status}`, task.id);
        return {};
      });
    }
    case 'task.delete': {
      return mutate((b) => { const i = b.tasks.findIndex((x) => x.id === a.id); if (i >= 0) { act(b, 'user', `작업 삭제 「${b.tasks[i].title}」`); b.tasks.splice(i, 1); } return {}; });
    }
    case 'doc.save': {
      return mutate((b) => {
        const d = docPut(b, a.name, { body: a.body, title: a.title, by: 'user', note: a.note || '감독님 수정' });
        for (const id of experts(a.notify)) request(b, { expert: id, by: 'user', reason: `감독님이 문서 「${d.title}」(${a.name})를 r${d.rev}로 고쳤습니다${a.note ? `: ${a.note}` : ''}. doc get ${a.name}로 읽고 내 작업에 반영하세요.` });
        return { rev: d.rev };
      });
    }
    case 'doc.restore': {
      return mutate((b) => {
        const d = b.docs[a.name]; if (!d) throw new Error('문서가 없습니다.');
        const h = d.history.find((x) => x.rev === Number(a.rev)); if (!h) throw new Error('그 버전이 없습니다.');
        docPut(b, a.name, { body: h.body, by: 'user', note: `r${h.rev}로 되돌림` });
        return {};
      });
    }
    case 'doc.delete': {
      return mutate((b) => { if (b.docs[a.name]) { act(b, 'user', `문서 삭제 「${b.docs[a.name].title}」`); delete b.docs[a.name]; } return {}; });
    }
    case 'shot.save': {
      return mutate((b) => {
        const s = cleanShot(a.shot, b);
        const i = b.shots.findIndex((x) => x.id === s.id);
        if (i >= 0) b.shots[i] = s; else b.shots.push(s);
        sortShots(b);
        act(b, 'user', `샷 ${s.id} 「${s.title}」 ${i >= 0 ? '수정' : '추가'}`, `shot:${s.id}`);
        if (a.notify?.length) for (const id of experts(a.notify)) request(b, { expert: id, by: 'user', reason: `감독님이 샷 ${s.id} 「${s.title}」(${s.start}–${s.end}s)을 고쳤습니다. 내 작업에 반영하세요.` });
        return { id: s.id };
      });
    }
    case 'shot.delete': {
      return mutate((b) => { const i = b.shots.findIndex((x) => x.id === a.id); if (i >= 0) { act(b, 'user', `샷 ${a.id} 삭제`); b.shots.splice(i, 1); } return {}; });
    }
    case 'shots.ripple': { // close gaps: each shot starts where the previous ended
      return mutate((b) => {
        sortShots(b); let tcur = 0;
        for (const s of b.shots) { const d = Math.max(0.1, s.end - s.start); s.start = Math.round(tcur * 100) / 100; s.end = Math.round((tcur + d) * 100) / 100; tcur = s.end; }
        act(b, 'user', '샷 사이 빈틈을 없앴습니다', 'shots');
        return {};
      });
    }
    case 'phase': {
      if (!PHASES.some((p) => p.id === a.phase)) throw new Error('알 수 없는 단계입니다.');
      return mutate((b) => { b.project.phase = a.phase; act(b, 'user', `단계를 「${PHASES.find((p) => p.id === a.phase).label}」(으)로 옮겼습니다`); return {}; });
    }
    case 'settings': {
      return mutate((b) => {
        const s = b.settings;
        if (a.autoDispatch !== undefined) s.autoDispatch = !!a.autoDispatch;
        if (a.concurrency !== undefined) s.concurrency = Math.max(1, Math.min(3, Number(a.concurrency) || 1));
        if (a.maxHops !== undefined) s.maxHops = Math.max(0, Math.min(10, Number(a.maxHops) || 0));
        if (a.maxTurns !== undefined) s.maxTurns = Math.max(5, Math.min(120, Number(a.maxTurns) || 40));
        if (a.timeoutMin !== undefined) s.timeoutMin = Math.max(3, Math.min(90, Number(a.timeoutMin) || 25));
        if (a.model !== undefined) s.model = ['', 'opus', 'sonnet', 'haiku'].includes(a.model) ? a.model : '';
        if (a.unityMcp !== undefined) s.unityMcp = !!a.unityMcp;
        if (a.project) {
          const p = b.project;
          if (a.project.title) p.title = String(a.project.title);
          if (a.project.subtitle !== undefined) p.subtitle = String(a.project.subtitle);
          if (a.project.min) p.target.min = Number(a.project.min);
          if (a.project.max) p.target.max = Number(a.project.max);
          if (a.project.deadline) p.deadline = String(a.project.deadline);
        }
        act(b, 'user', '스튜디오 설정을 바꿨습니다');
        return {};
      });
    }
    case 'queue.remove': {
      return mutate((b) => { b.requests = b.requests.filter((q) => q.id !== a.id); return {}; });
    }
    case 'queue.clear': {
      return mutate((b) => { b.requests = a.expert ? b.requests.filter((q) => q.expert !== a.expert) : []; return {}; });
    }
    case 'run.now': { dispatcher.runNow(a.expert); return {}; }
    case 'run.stop': { return { stopped: a.runId ? dispatcher.stop(a.runId) : dispatcher.stopExpert(a.expert) }; }
    case 'expert.reset': {
      return mutate((b) => { const e = b.experts[a.expert]; if (e) { e.sessionId = null; setStatus(b, a.expert, 'idle', ''); } act(b, 'user', `${who(a.expert)}의 대화 기억을 새로 시작합니다`); return {}; });
    }
    case 'kickoff': {
      return mutate((b) => {
        const th = addThread(b, { author: 'user', kind: 'instruction', title: '킥오프: 시연영상 기획 착수', body: a.text ? `${KICKOFF}\n\n감독님 메모: ${a.text}` : KICKOFF, to: ['director'] });
        request(b, { expert: 'director', threadId: th.id, by: 'user', reason: th.messages[0].body });
        return { thread: th.id };
      });
    }
    case 'media.register': {
      return mutate((b) => ({ id: mediaAdd(b, { file: a.file, by: 'user', note: a.note || '' }).id }));
    }
    case 'media.note': {
      return mutate((b) => { const m = b.media.find((x) => x.id === a.id); if (!m) throw new Error('미디어를 찾지 못했습니다.'); m.note = String(a.note || ''); act(b, 'user', `미디어 메모 ${m.file}`); return {}; });
    }
    case 'media.review': {
      return mutate((b) => {
        const m = b.media.find((x) => x.id === a.id); if (!m) throw new Error('미디어를 찾지 못했습니다.');
        const to = a.to?.length ? a.to : [m.by && EXPERT_IDS.includes(m.by) ? m.by : 'director'];
        const th = addThread(b, { author: 'user', kind: 'review', title: a.title || `검토: ${path.basename(m.file)}`, body: `${a.text}\n\n대상 파일: media/${m.file}${a.time != null ? ` @ ${Number(a.time).toFixed(1)}초` : ''}`, to, refs: { media: m.id, time: a.time ?? null } });
        for (const id of experts(to.includes('all') ? EXPERT_IDS : to)) request(b, { expert: id, threadId: th.id, by: 'user', reason: `감독님이 media/${m.file}${a.time != null ? `의 ${Number(a.time).toFixed(1)}초 지점` : ''}에 의견을 남겼습니다: "${short(a.text, 160)}"` });
        return { thread: th.id };
      });
    }
    default: throw new Error(`알 수 없는 동작: ${t}`);
  }
}

// ---------- routes ----------
const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, `http://${req.headers.host}`);
  const p = decodeURIComponent(url.pathname);
  try {
    if (p === '/api/state') {
      return json(res, 200, { board: read(), team: TEAM, phases: PHASES, taskStatus: TASK_STATUS, shotStatus: SHOT_STATUS, live: dispatcher.live(), runs: dispatcher.list() });
    }
    if (p === '/api/events') {
      res.writeHead(200, { 'content-type': 'text/event-stream', 'cache-control': 'no-cache', connection: 'keep-alive' });
      res.write(`event: hello\ndata: {}\n\n`);
      clients.add(res);
      req.on('close', () => clients.delete(res));
      return;
    }
    if (p === '/api/ping') return json(res, 200, { ok: true, app: 'aion-demo-studio' });
    if (p === '/api/screens') return json(res, 200, { screens: dispatcher.screens() });
    if (p.startsWith('/api/runs/')) return json(res, 200, { events: dispatcher.events(p.slice('/api/runs/'.length)) });
    if (p === '/api/media/scan') {
      const reg = new Set(read().media.map((m) => m.file));
      return json(res, 200, { files: scanMedia().map((f) => ({ ...f, registered: reg.has(f.file) })) });
    }
    if (p === '/api/action' && req.method === 'POST') {
      const a = JSON.parse(await body(req));
      const r = handle(a);
      setImmediate(() => dispatcher.tick());
      return json(res, 200, { ok: true, ...r });
    }
    if (p === '/api/upload' && req.method === 'POST') {
      const name = path.basename(String(url.searchParams.get('name') || 'upload.bin')).replace(/[<>:"/\\|?*]/g, '_');
      const dir = path.join(MEDIA, 'uploads');
      const ext = path.extname(name); const base = path.basename(name, ext);
      let dest = path.join(dir, name); let i = 2;
      while (fs.existsSync(dest)) dest = path.join(dir, `${base}_${i++}${ext}`);
      await new Promise((resolve, reject) => { const w = fs.createWriteStream(dest); req.pipe(w); w.on('finish', resolve); w.on('error', reject); req.on('error', reject); });
      const file = path.relative(MEDIA, dest).split(path.sep).join('/');
      const m = mutate((b) => mediaAdd(b, { file, by: 'user', note: url.searchParams.get('note') || '감독님 업로드' }));
      return json(res, 200, { ok: true, id: m.id, file });
    }
    if (p.startsWith('/media/')) {
      const f = path.join(MEDIA, p.slice('/media/'.length));
      if (!inside(MEDIA, f)) { res.writeHead(403); return res.end(); }
      return sendFile(req, res, f);
    }
    const f = path.join(PUBLIC, p === '/' ? 'index.html' : p);
    if (!inside(PUBLIC, f) && f !== path.join(PUBLIC, 'index.html')) { res.writeHead(403); return res.end(); }
    return sendFile(req, res, f);
  } catch (e) {
    return json(res, 400, { ok: false, error: e.message });
  }
});

server.listen(PORT, '127.0.0.1', () => {
  const link = `http://localhost:${PORT}`;
  console.log(`AiOn Demo Studio → ${link}`);
  read(); // create the board on first start
  dispatcher.tick();
  if (process.argv.includes('--open')) spawn('cmd', ['/c', 'start', '', link], { detached: true, stdio: 'ignore' }).unref();
});
