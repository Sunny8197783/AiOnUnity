// Shared board store for the demo-video studio.
// One JSON file (data/board.json) is the single source of truth. The web server and the experts'
// CLI (board.mjs) both read-modify-write it under a directory lock, and writes are atomic
// (temp file + rename), so concurrent experts never clobber each other.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

export const ROOT = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
export const REPO = path.resolve(ROOT, '..', '..');
export const DATA = path.join(ROOT, 'data');
export const MEDIA = path.join(ROOT, 'media');
export const WORK = path.join(ROOT, 'work');
export const BOARD = path.join(DATA, 'board.json');
const LOCK = `${BOARD}.lock`;

export const TEAM = JSON.parse(fs.readFileSync(path.join(ROOT, 'team.json'), 'utf8'));
export const EXPERT_IDS = TEAM.experts.map((e) => e.id);
export const expert = (id) => TEAM.experts.find((e) => e.id === id);
export const who = (id) => (id === 'user' ? '감독님' : id === 'system' ? '스튜디오' : expert(id) ? `${expert(id).name}(${expert(id).role})` : id);

export const PHASES = [
  { id: 'plan', label: '기획' },
  { id: 'script', label: '대본·스토리보드' },
  { id: 'capture', label: '촬영' },
  { id: 'edit', label: '가편집' },
  { id: 'polish', label: '그래픽·사운드' },
  { id: 'review', label: '심사 리뷰' },
  { id: 'master', label: '마스터·제출' },
];
export const TASK_STATUS = ['todo', 'doing', 'review', 'done'];
export const SHOT_STATUS = ['idea', 'planned', 'captured', 'edited', 'final'];
export const KINDS = ['question', 'proposal', 'discussion', 'update', 'instruction', 'review'];
export const KIND_LABEL = { question: '질문', proposal: '제안', discussion: '토론', update: '보고', instruction: '지시', review: '리뷰' };

for (const d of [DATA, MEDIA, WORK, ...EXPERT_IDS.map((x) => path.join(WORK, x)), ...['clips', 'audio', 'stills', 'gfx', 'renders', 'uploads'].map((x) => path.join(MEDIA, x))]) fs.mkdirSync(d, { recursive: true });

const sleep = (ms) => Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms);
const now = () => new Date().toISOString();

function lock() {
  for (let i = 0; i < 600; i++) {
    try { fs.mkdirSync(LOCK); return; } catch (e) {
      if (e.code !== 'EEXIST') throw e;
      try { if (Date.now() - fs.statSync(LOCK).mtimeMs > 8000) fs.rmdirSync(LOCK); } catch { /* raced */ }
      sleep(10 + Math.random() * 15);
    }
  }
  throw new Error('보드 잠금을 얻지 못했습니다. 잠시 뒤 다시 시도하세요.');
}
const unlock = () => { try { fs.rmdirSync(LOCK); } catch { /* already gone */ } };

export function seed() {
  const experts = {};
  for (const id of EXPERT_IDS) experts[id] = { status: 'idle', note: '', updatedAt: now(), sessionId: null, runs: 0, cost: 0 };
  return {
    version: 1, rev: 0, updatedAt: now(),
    project: {
      title: '〈경보 이전〉 시연영상',
      subtitle: 'AI:ON 2026 사전 평가 제출용',
      target: { min: 30, max: 60 },
      deadline: '2026-12-11T23:59:00+09:00',
      phase: 'plan',
    },
    settings: { autoDispatch: true, concurrency: 1, maxHops: 3, maxTurns: 40 },
    seq: {},
    experts,
    threads: [], tasks: [], docs: {}, shots: [], media: [], requests: [],
    activity: [{ id: 'A0', at: now(), who: 'system', text: '스튜디오를 열었습니다. 「킥오프」로 총괄 연출에게 기획을 맡기세요.' }],
  };
}

function readRaw() {
  for (let i = 0; i < 20; i++) {
    try { return JSON.parse(fs.readFileSync(BOARD, 'utf8')); } catch (e) {
      if (e.code === 'ENOENT') return null;
      sleep(15); // mid-rename on Windows, or a torn read: retry
    }
  }
  throw new Error('보드 파일을 읽지 못했습니다(data/board.json).');
}

export function read() {
  const b = readRaw();
  if (b) return b;
  const s = seed();
  writeRaw(s);
  return s;
}

function writeRaw(b) {
  const tmp = `${BOARD}.${process.pid}.${Date.now()}.tmp`;
  fs.writeFileSync(tmp, JSON.stringify(b, null, 1));
  for (let i = 0; i < 40; i++) {
    try { fs.renameSync(tmp, BOARD); return; } catch (e) {
      if (!['EPERM', 'EBUSY', 'EACCES'].includes(e.code)) throw e;
      sleep(20);
    }
  }
  fs.copyFileSync(tmp, BOARD); fs.rmSync(tmp, { force: true });
}

// Read-modify-write under the lock. `fn` mutates the board and may return a value.
export function mutate(fn) {
  lock();
  try {
    const b = read();
    const r = fn(b);
    b.rev = (b.rev || 0) + 1;
    b.updatedAt = now();
    writeRaw(b);
    return r;
  } finally { unlock(); }
}

// ---------- helpers that run inside mutate() ----------
export function nid(b, prefix) {
  b.seq ||= {};
  b.seq[prefix] = (b.seq[prefix] || 0) + 1;
  return `${prefix}${b.seq[prefix]}`;
}

export function act(b, actor, text, ref) {
  b.activity.push({ id: nid(b, 'A'), at: now(), who: actor, text, ref: ref || null });
  if (b.activity.length > 600) b.activity.splice(0, b.activity.length - 600);
}

export function assertActor(id, { allowUser = false } = {}) {
  if (EXPERT_IDS.includes(id) || (allowUser && id === 'user')) return id;
  throw new Error(`알 수 없는 전문가 id입니다: ${id}. 가능한 값: ${EXPERT_IDS.join(', ')}`);
}

export function getThread(b, id) {
  const t = b.threads.find((x) => x.id === id);
  if (!t) throw new Error(`스레드 ${id}를 찾지 못했습니다.`);
  return t;
}

function normTargets(to) {
  const list = (Array.isArray(to) ? to : String(to || 'all').split(',')).map((s) => s.trim()).filter(Boolean);
  for (const x of list) if (x !== 'all' && x !== 'user' && !EXPERT_IDS.includes(x)) throw new Error(`받는 사람 id가 잘못되었습니다: ${x}`);
  return list.length ? [...new Set(list)] : ['all'];
}

export function parseOptions(spec) {
  if (!spec) return [];
  const parts = Array.isArray(spec) ? spec : String(spec).split('||');
  return parts.map((p, i) => {
    const s = typeof p === 'string' ? p : `${p.label}::${p.detail || ''}`;
    const [label, ...rest] = s.split('::');
    return { n: i + 1, label: label.trim(), detail: rest.join('::').trim() };
  }).filter((o) => o.label);
}

export function addThread(b, { author, kind = 'discussion', title, body, to, options, refs }) {
  if (!title || !String(title).trim()) throw new Error('제목이 필요합니다.');
  if (!KINDS.includes(kind)) throw new Error(`종류는 ${KINDS.join(', ')} 중 하나입니다.`);
  const t = {
    id: nid(b, 'T'), kind, title: String(title).trim(), author, to: normTargets(to),
    status: 'open', createdAt: now(), updatedAt: now(),
    options: parseOptions(options), votes: {}, messages: [], decision: null, hops: 0, refs: refs || null,
  };
  if (body && String(body).trim()) t.messages.push({ id: nid(b, 'M'), author, body: String(body).trim(), at: now() });
  b.threads.push(t);
  act(b, author, `${KIND_LABEL[kind]} 「${t.title}」를 올렸습니다${t.to.includes('user') ? ' · 감독님 답변 요청' : ''}`, t.id);
  return t;
}

export function addMessage(b, threadId, { author, body, vote }) {
  const t = getThread(b, threadId);
  const text = String(body || '').trim();
  const v = vote != null && vote !== '' ? Number(vote) : null;
  if (v != null) {
    if (!t.options.some((o) => o.n === v)) throw new Error(`스레드 ${threadId}에 ${v}번 선택지가 없습니다.`);
    t.votes[author] = { n: v, at: now() };
  }
  if (!text && v == null) throw new Error('본문이나 투표가 필요합니다.');
  const m = { id: nid(b, 'M'), author, body: text, at: now(), vote: v };
  t.messages.push(m);
  t.updatedAt = now();
  if (t.status === 'closed') t.status = 'open';
  act(b, author, `「${t.title}」에 ${v != null ? `${v}번에 투표하고 ` : ''}의견을 남겼습니다`, t.id);
  return m;
}

// Queue a run for an expert. Expert-to-expert invites count hops on the thread so two experts
// can't ping-pong forever; anything the user does resets the count.
export function request(b, { expert: id, reason, threadId, by }) {
  if (!EXPERT_IDS.includes(id) || id === by) return false;
  const maxHops = b.settings?.maxHops ?? 3;
  if (threadId) {
    const t = b.threads.find((x) => x.id === threadId);
    if (t) {
      if (by === 'user') t.hops = 0;
      else if ((t.hops || 0) >= maxHops) { act(b, 'system', `「${t.title}」 자동 호출이 ${maxHops}회를 넘어 ${who(id)} 호출을 멈췄습니다. 필요하면 툴에서 직접 부르세요.`, t.id); return false; }
      else t.hops = (t.hops || 0) + 1;
    }
  }
  b.requests.push({ id: nid(b, 'R'), expert: id, reason: String(reason || '').trim(), threadId: threadId || null, by, at: now() });
  return true;
}

export function setStatus(b, id, status, note) {
  const e = b.experts[id] ||= { status: 'idle', note: '', runs: 0, cost: 0 };
  if (!['idle', 'working', 'waiting', 'queued', 'error'].includes(status)) throw new Error('상태는 working, idle, waiting 중 하나입니다.');
  e.status = status;
  if (note != null) e.note = String(note);
  e.updatedAt = now();
}

const DOC_NAME = /^[a-z0-9][a-z0-9_-]{0,40}$/;
export function docPut(b, name, { body, title, by, note }) {
  if (!DOC_NAME.test(name)) throw new Error('문서 이름은 영문 소문자·숫자·-·_ 만 씁니다(예: script, shot-plan).');
  const d = b.docs[name] ||= { title: title || name, body: '', rev: 0, updatedBy: by, updatedAt: now(), history: [] };
  if (d.rev > 0) d.history.push({ rev: d.rev, body: d.body, by: d.updatedBy, at: d.updatedAt, note: d.note || '' });
  if (d.history.length > 25) d.history.splice(0, d.history.length - 25);
  d.body = String(body ?? '');
  if (title) d.title = title;
  d.rev += 1; d.updatedBy = by; d.updatedAt = now(); d.note = note || '';
  act(b, by, `문서 「${d.title}」 r${d.rev}${note ? ` — ${note}` : ''}`, `doc:${name}`);
  return d;
}

const SHOT_FIELDS = ['start', 'end', 'title', 'visual', 'caption', 'audio', 'source', 'owner', 'status', 'notes', 'clip'];
export function cleanShot(s, b) {
  const o = { id: s.id || nid(b, 'S') };
  for (const k of SHOT_FIELDS) if (s[k] !== undefined) o[k] = s[k];
  o.start = Math.max(0, Number(o.start) || 0);
  o.end = Math.max(o.start, Number(o.end) || o.start);
  o.status = SHOT_STATUS.includes(o.status) ? o.status : 'idea';
  for (const k of ['title', 'visual', 'caption', 'audio', 'source', 'owner', 'notes', 'clip']) o[k] = o[k] == null ? '' : String(o[k]);
  return o;
}
export function sortShots(b) { b.shots.sort((x, y) => x.start - y.start || x.end - y.end); }

const KIND_BY_EXT = { mp4: 'video', mov: 'video', webm: 'video', mkv: 'video', png: 'image', jpg: 'image', jpeg: 'image', webp: 'image', gif: 'image', wav: 'audio', mp3: 'audio', ogg: 'audio', m4a: 'audio', flac: 'audio', json: 'file', md: 'file', txt: 'file', srt: 'file', ass: 'file' };
export const mediaKind = (f) => KIND_BY_EXT[path.extname(f).slice(1).toLowerCase()] || 'file';
const DIR_BY_KIND = { video: 'clips', image: 'stills', audio: 'audio', file: 'uploads' };

// Copies a file into media/ when it lives elsewhere; returns the path relative to media/.
export function importMedia(src, { subdir } = {}) {
  const abs = path.resolve(REPO, src);
  if (!fs.existsSync(abs)) throw new Error(`파일이 없습니다: ${src}`);
  const rel = path.relative(MEDIA, abs);
  if (!rel.startsWith('..') && !path.isAbsolute(rel)) return rel.split(path.sep).join('/');
  const dir = path.join(MEDIA, subdir || DIR_BY_KIND[mediaKind(abs)]);
  fs.mkdirSync(dir, { recursive: true });
  const ext = path.extname(abs); const base = path.basename(abs, ext);
  let dest = path.join(dir, base + ext); let i = 2;
  while (fs.existsSync(dest)) dest = path.join(dir, `${base}_${i++}${ext}`);
  fs.copyFileSync(abs, dest);
  return path.relative(MEDIA, dest).split(path.sep).join('/');
}

export function mediaAdd(b, { file, by, note }) {
  const existing = b.media.find((m) => m.file === file);
  let size = 0; try { size = fs.statSync(path.join(MEDIA, file)).size; } catch { /* listed anyway */ }
  if (existing) { existing.note = note || existing.note; existing.at = now(); existing.by = by; existing.size = size; act(b, by, `미디어 갱신: ${file}`, `media:${existing.id}`); return existing; }
  const m = { id: nid(b, 'F'), file, kind: mediaKind(file), by, note: note || '', at: now(), size };
  b.media.push(m);
  act(b, by, `미디어 등록: ${file}${note ? ` — ${note}` : ''}`, `media:${m.id}`);
  return m;
}

// ---------- read-only views ----------
const clip = (s, n) => { const t = String(s || '').replace(/\s+/g, ' ').trim(); return t.length > n ? `${t.slice(0, n)}…` : t; };
const hhmm = (iso) => { const d = new Date(iso); return `${d.getMonth() + 1}/${d.getDate()} ${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`; };
const toLabel = (to) => to.map((x) => (x === 'all' ? '전체' : x === 'user' ? '감독님' : expert(x)?.name || x)).join('·');

export function dday(b) {
  const ms = new Date(b.project.deadline) - Date.now();
  return ms <= 0 ? '마감 지남' : `D-${Math.ceil(ms / 86400000)} (${Math.floor(ms / 3600000)}시간 남음)`;
}

export function threadText(t) {
  const lines = [`[${t.id}] ${KIND_LABEL[t.kind]} 「${t.title}」 · ${who(t.author)} → ${toLabel(t.to)} · ${t.status === 'decided' ? '결정됨' : t.status === 'closed' ? '닫힘' : '열림'}`];
  if (t.options.length) {
    lines.push('선택지:');
    for (const o of t.options) {
      const voters = Object.entries(t.votes).filter(([, v]) => v.n === o.n).map(([k]) => (k === 'user' ? '감독님' : expert(k)?.name || k));
      lines.push(`  ${o.n}. ${o.label}${o.detail ? ` — ${o.detail}` : ''}${voters.length ? `  [투표: ${voters.join(', ')}]` : ''}`);
    }
  }
  for (const m of t.messages) lines.push(`--- ${who(m.author)} · ${hhmm(m.at)}${m.vote ? ` · ${m.vote}번 투표` : ''}\n${m.body}`);
  if (t.decision) lines.push(`=== 결정 (${who(t.decision.by)} · ${hhmm(t.decision.at)}): ${t.decision.text}`);
  return lines.join('\n');
}

export function summary(b, me) {
  const P = b.project; const out = [];
  const phase = PHASES.find((p) => p.id === P.phase)?.label || P.phase;
  out.push(`# 보드 요약 (rev ${b.rev}) — 단계: ${phase} · 목표 ${P.target.min}~${P.target.max}초 · 마감 ${dday(b)}`);
  const decided = b.threads.filter((t) => t.decision);
  out.push('\n## 결정 사항 (뒤집지 말 것)');
  out.push(decided.length ? decided.map((t) => `- [${t.id}] ${t.title}: ${t.decision.text} (${who(t.decision.by)})`).join('\n') : '- 아직 없음');
  const open = b.threads.filter((t) => t.status === 'open');
  out.push(`\n## 열린 스레드 (${open.length})`);
  for (const t of open.slice(-25)) {
    const last = t.messages[t.messages.length - 1];
    const mine = me && (t.to.includes(me) || t.author === me) ? ' ★' : '';
    out.push(`- [${t.id}]${mine} ${KIND_LABEL[t.kind]} · ${who(t.author)}→${toLabel(t.to)} · 「${t.title}」 · 답글 ${Math.max(0, t.messages.length - 1)}${t.options.length ? ` · 선택지 ${t.options.length}` : ''}${last ? ` · 최근 ${expert(last.author)?.name || (last.author === 'user' ? '감독님' : last.author)}: "${clip(last.body, 90)}"` : ''}`);
  }
  const tasks = b.tasks.filter((t) => t.status !== 'done');
  out.push(`\n## 작업 (${b.tasks.filter((t) => t.status === 'done').length}/${b.tasks.length} 완료)`);
  for (const t of tasks) out.push(`- [${t.id}] ${t.status} · ${expert(t.owner)?.name || t.owner || '미정'}${t.owner === me ? ' ★' : ''} · ${t.title}${t.notes ? ` — ${clip(t.notes, 70)}` : ''}`);
  const total = b.shots.length ? Math.max(...b.shots.map((s) => s.end)) : 0;
  out.push(`\n## 샷 목록 (${b.shots.length}개, 끝 ${total.toFixed(1)}초)`);
  for (const s of b.shots) out.push(`- ${s.id} ${s.start.toFixed(1)}–${s.end.toFixed(1)}s [${s.status}] ${s.title}${s.caption ? ` · 자막 "${clip(s.caption, 40)}"` : ''}${s.clip ? ` · ${s.clip}` : ''}`);
  const docs = Object.entries(b.docs);
  out.push('\n## 문서');
  out.push(docs.length ? docs.map(([k, d]) => `- ${k} 「${d.title}」 r${d.rev} · ${who(d.updatedBy)} · ${d.body.length}자`).join('\n') : '- 아직 없음');
  out.push(`\n## 미디어 (${b.media.length})`);
  for (const m of b.media.slice(-8)) out.push(`- ${m.id} ${m.file} · ${who(m.by)}${m.note ? ` — ${clip(m.note, 60)}` : ''}`);
  out.push('\n## 팀 상태');
  for (const id of EXPERT_IDS) { const e = b.experts[id] || {}; out.push(`- ${who(id)}: ${e.status || 'idle'}${e.note ? ` — ${clip(e.note, 60)}` : ''}`); }
  out.push('\n## 최근 활동');
  for (const a of b.activity.slice(-14)) out.push(`- ${hhmm(a.at)} ${who(a.who)}: ${clip(a.text, 110)}`);
  return out.join('\n');
}
