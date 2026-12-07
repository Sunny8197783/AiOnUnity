// Wakes experts up. Pending requests on the board (board.requests) become headless Claude Code
// runs: `claude -p --agent demo-<id>` with the team rules appended, the board summary and the
// relevant threads in the prompt, streamed as stream-json so the studio can show live work.
// One run per expert at a time; overall concurrency comes from board.settings (default 1,
// because this PC is short on RAM).
import { spawn, execFile } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { read, mutate, summary, threadText, setStatus, act, expert, who, ROOT, REPO, DATA, EXPERT_IDS } from './store.mjs';

const RUNS_DIR = path.join(DATA, 'runs');
const RUNS_INDEX = path.join(DATA, 'runs.json');
const SKILLS_DIR = path.join(os.homedir(), '.claude', 'skills');
const MCP_UNITY = path.join(DATA, 'mcp-unity.json');
fs.mkdirSync(RUNS_DIR, { recursive: true });

const BASE_TOOLS = ['Read', 'Write', 'Edit', 'Glob', 'Grep', 'WebSearch', 'WebFetch', 'TodoWrite',
  'Bash(node:*)', 'Bash(ffmpeg:*)', 'Bash(ffprobe:*)', 'Bash(python:*)', 'Bash(py:*)', 'Bash(ls:*)', 'Bash(mkdir:*)',
  'Bash(cp:*)', 'Bash(mv:*)', 'Bash(cat:*)', 'Bash(head:*)', 'Bash(tail:*)', 'Bash(wc:*)', 'Bash(grep:*)', 'Bash(find:*)',
  'Bash(echo:*)', 'Bash(date:*)', 'Bash(powershell:*)'];

const clip = (s, n) => { const t = String(s ?? ''); return t.length > n ? `${t.slice(0, n)}…` : t; };

export function createDispatcher({ onRunEvent, onRunsChanged, onTyping }) {
  const runs = new Map(); // id -> run (live + recent)
  let index = [];
  try { index = JSON.parse(fs.readFileSync(RUNS_INDEX, 'utf8')); } catch { index = []; }
  // Anything still marked running belongs to a previous server process.
  for (const r of index) if (r.status === 'running') { r.status = 'stopped'; r.finishedAt ||= new Date().toISOString(); }
  const saveIndex = () => { try { fs.writeFileSync(RUNS_INDEX, JSON.stringify(index.slice(-300), null, 1)); } catch { /* best effort */ } };
  saveIndex();

  // Experts left in "working"/"queued" by a crashed server go back to idle.
  try {
    mutate((b) => {
      for (const id of EXPERT_IDS) {
        const e = b.experts[id];
        if (e && ['working', 'queued'].includes(e.status)) setStatus(b, id, 'idle', '');
      }
    });
  } catch { /* first start */ }

  const live = () => [...runs.values()].filter((r) => r.status === 'running');
  const summaryOf = (r) => ({ id: r.id, expert: r.expert, status: r.status, reasons: r.reasons, threadIds: r.threadIds, startedAt: r.startedAt, finishedAt: r.finishedAt || null, cost: r.cost || 0, turns: r.turns || 0, last: r.last || '', resumed: !!r.resumed, error: r.error || '' });

  function upsertIndex(r) {
    const s = summaryOf(r);
    const i = index.findIndex((x) => x.id === r.id);
    if (i >= 0) index[i] = s; else index.push(s);
    saveIndex();
    onRunsChanged?.();
  }

  function push(r, ev) {
    ev.t = Date.now();
    r.events.push(ev);
    if (r.events.length > 1500) r.events.splice(0, r.events.length - 1500);
    try { fs.appendFileSync(path.join(RUNS_DIR, `${r.id}.ndjson`), `${JSON.stringify(ev)}\n`); } catch { /* best effort */ }
    if (ev.kind === 'text') r.last = clip(ev.text, 200);
    else if (ev.kind === 'tool') r.last = `${ev.name} ${clip(ev.input, 120)}`;
    onRunEvent?.(r.id, r.expert, ev);
  }

  function buildPrompt(b, id, reqs) {
    const e = expert(id);
    const reasons = reqs.map((q) => `- (${who(q.by)}${q.threadId ? ` · 스레드 ${q.threadId}` : ''}) ${q.reason}`).join('\n');
    const tids = [...new Set(reqs.map((q) => q.threadId).filter(Boolean))];
    const threads = tids.map((tid) => b.threads.find((t) => t.id === tid)).filter(Boolean).map(threadText).join('\n\n');
    const stamp = new Date().toLocaleString('ko-KR', { timeZone: 'Asia/Seoul' });
    return [
      `너는 ${e.name}(${e.role}, id: ${id})이다. 지금은 ${stamp}(한국 시간)이다. 저장소 루트가 작업 디렉터리다.`,
      `\n## 호출 이유\n${reasons}`,
      threads ? `\n## 관련 스레드 전문\n${threads}` : '',
      `\n## 보드 요약\n${summary(b, id)}`,
      `\n## 이번 호출에서 할 일\n1. 호출 이유에 먼저 답한다. 질문·의견 요청이면 해당 스레드에 reply(선택지가 있으면 --vote), 지시면 일을 하고 결과를 보고한다.\n2. 긴 산출물은 문서(doc put)·샷(shots put / shot set)·미디어(media add)로 남기고 스레드에는 요약만.\n3. 감독님 판단이 필요한 취향·방향 문제는 ask --to user로 선택지 2~4개와 내 추천을 올린다. 다른 전문가 의견이 꼭 필요하면 --invite로 1~2명만.\n4. 끝내기 전에 status idle(감독님 답을 기다리면 waiting).\n모든 보드 명령: node Tools/DemoStudio/board.mjs <명령> --as ${id}`,
    ].filter(Boolean).join('\n');
  }

  function start(id, reqs, { manual } = {}) {
    const b = read();
    const e = expert(id);
    const st = b.experts[id] || {};
    const runId = `run-${Date.now().toString(36)}-${id}`;
    const r = { id: runId, expert: id, status: 'running', reasons: reqs.map((q) => q.reason), threadIds: [...new Set(reqs.map((q) => q.threadId).filter(Boolean))], startedAt: new Date().toISOString(), events: [], cost: 0, resumed: !!st.sessionId };
    runs.set(runId, r);
    const prompt = buildPrompt(b, id, reqs);
    const team = fs.readFileSync(path.join(ROOT, 'TEAM.md'), 'utf8');
    const settings = b.settings || {};
    const args = ['-p', '--agent', e.agent, '--output-format', 'stream-json', '--verbose', '--include-partial-messages',
      '--setting-sources', 'project', '--permission-mode', 'acceptEdits',
      '--max-turns', String(settings.maxTurns || 40), '--add-dir', SKILLS_DIR, '--strict-mcp-config'];
    const tools = [...BASE_TOOLS];
    if (id === 'capture' && settings.unityMcp && fs.existsSync(MCP_UNITY)) { args.push('--mcp-config', MCP_UNITY); tools.push('mcp__unity'); }
    args.push('--allowedTools', ...tools);
    if (settings.model) args.push('--model', settings.model);
    args.push('--append-system-prompt', `\n\n# 팀 공통 규칙 (Tools/DemoStudio/TEAM.md)\n${team}`);
    if (st.sessionId) args.push('--resume', st.sessionId);

    mutate((bb) => {
      setStatus(bb, id, 'working', clip(reqs[0]?.reason || '작업 중', 120));
      act(bb, 'system', `${who(id)} 작업 시작${manual ? '(직접 실행)' : ''} — ${clip(reqs.map((q) => q.reason).join(' / '), 140)}`, r.threadIds[0] || null);
    });
    push(r, { kind: 'status', text: `${e.name} 세션을 ${st.sessionId ? '이어서' : '새로'} 시작합니다` });
    push(r, { kind: 'prompt', text: prompt });
    upsertIndex(r);

    const child = spawn('claude', args, { cwd: REPO, stdio: ['pipe', 'pipe', 'pipe'], windowsHide: true, env: { ...process.env, PYTHONUTF8: '1' } });
    r.child = child;
    child.stdin.on('error', () => {});
    child.stdin.end(Buffer.from(prompt, 'utf8'));
    const timeoutMin = settings.timeoutMin || 25;
    const timer = setTimeout(() => { push(r, { kind: 'status', text: `${timeoutMin}분이 지나 중단합니다` }); kill(r); }, timeoutMin * 60000);

    let buf = ''; let errText = ''; let sawResult = false;
    const toolNames = new Map();
    // Live typing: partial message chunks are accumulated per content block and sent to the
    // studio at most every 120 ms. They are not persisted; the complete message follows anyway.
    const blocks = new Map();
    let typingTimer = null; let typingBlock = null;
    const flushTyping = () => {
      typingTimer = null;
      const b = typingBlock && blocks.get(typingBlock);
      if (!b) return;
      const text = b.type === 'tool_use' ? partialField(b.buf) : b.type === 'thinking' ? '' : b.buf;
      onTyping?.(r.id, id, { mode: b.type === 'tool_use' ? 'tool' : b.type, name: b.name || null, text: text.slice(-4000) });
    };
    child.stdout.setEncoding('utf8');
    child.stdout.on('data', (chunk) => {
      buf += chunk;
      let i;
      while ((i = buf.indexOf('\n')) >= 0) {
        const line = buf.slice(0, i).trim(); buf = buf.slice(i + 1);
        if (!line) continue;
        let m; try { m = JSON.parse(line); } catch { continue; }
        if (m.type === 'stream_event') {
          const ev = m.event || {};
          if (ev.type === 'content_block_start') {
            const cb = ev.content_block || {};
            blocks.set(ev.index, { type: cb.type, name: cb.name, buf: '' });
            typingBlock = ev.index;
            if (cb.type === 'thinking' || cb.type === 'tool_use') flushTyping();
          } else if (ev.type === 'content_block_delta') {
            const b = blocks.get(ev.index); const d = ev.delta || {};
            if (b) b.buf += d.text || d.partial_json || '';
            typingBlock = ev.index;
            if (!typingTimer) typingTimer = setTimeout(flushTyping, 120);
          } else if (ev.type === 'content_block_stop') {
            blocks.delete(ev.index);
            if (typingTimer) { clearTimeout(typingTimer); typingTimer = null; }
            onTyping?.(r.id, id, { done: true });
          }
          continue;
        }
        if (m.type === 'system' && m.subtype === 'init') {
          r.sessionId = m.session_id;
          push(r, { kind: 'status', text: `세션 ${String(m.session_id).slice(0, 8)} · 모델 ${m.model}` });
        } else if (m.type === 'assistant') {
          for (const c of m.message?.content || []) {
            if (c.type === 'text' && c.text.trim()) push(r, { kind: 'text', text: c.text });
            else if (c.type === 'tool_use') { toolNames.set(c.id, c.name); push(r, { kind: 'tool', id: c.id, name: c.name, input: summarize(c.input), detail: detailOf(c.name, c.input || {}) }); }
          }
        } else if (m.type === 'user') {
          for (const c of m.message?.content || []) {
            if (c.type !== 'tool_result') continue;
            const text = Array.isArray(c.content) ? c.content.map((x) => x.text || '').join(' ') : String(c.content || '');
            push(r, { kind: 'result', id: c.tool_use_id, name: toolNames.get(c.tool_use_id), error: !!c.is_error, text: clip(text, 4000) });
          }
        } else if (m.type === 'result') {
          sawResult = true;
          r.cost = m.total_cost_usd || 0; r.turns = m.num_turns || 0;
          push(r, { kind: 'done', ok: !m.is_error, text: m.result || '', cost: r.cost, turns: r.turns, ms: m.duration_ms });
        }
      }
    });
    child.stderr.on('data', (d) => { errText += d; });
    child.on('error', () => { errText += 'claude CLI를 실행하지 못했습니다. 설치와 PATH를 확인하세요.'; });
    child.on('close', (code) => {
      clearTimeout(timer);
      delete r.child;
      const stopped = r.status === 'stopping';
      const staleSession = /No conversation found|session.*not found/i.test(errText);
      r.status = stopped ? 'stopped' : code === 0 ? 'done' : 'failed';
      r.finishedAt = new Date().toISOString();
      if (code !== 0 && !sawResult && !stopped) { r.error = clip(errText.trim() || `exit ${code}`, 600); push(r, { kind: 'done', ok: false, text: `비정상 종료 (exit ${code}). ${r.error}` }); }
      push(r, { kind: 'end', status: r.status });
      mutate((bb) => {
        const ex = bb.experts[id];
        ex.runs = (ex.runs || 0) + 1;
        ex.cost = Math.round(((ex.cost || 0) + (r.cost || 0)) * 1e4) / 1e4;
        if (staleSession) ex.sessionId = null;
        else if (r.sessionId && r.status !== 'failed') ex.sessionId = r.sessionId;
        if (r.status === 'failed') setStatus(bb, id, 'error', staleSession ? '이전 대화를 찾지 못해 새 대화로 다시 시도합니다' : clip(r.error, 120));
        else if (ex.status === 'working') setStatus(bb, id, 'idle', '');
        act(bb, 'system', `${who(id)} ${r.status === 'done' ? '작업을 마쳤습니다' : r.status === 'stopped' ? '작업을 중단했습니다' : '작업이 실패했습니다'}${r.turns ? ` · ${r.turns}턴` : ''}${r.cost ? ` · $${r.cost.toFixed(2)}` : ''}`, r.threadIds[0] || null);
        // A stale --resume id is not the expert's fault: run the same requests again once, fresh.
        if (staleSession && !reqs.retried) for (const q of reqs) bb.requests.unshift({ ...q, retried: true });
      });
      upsertIndex(r);
      setTimeout(() => { if (runs.get(r.id)?.status !== 'running') runs.delete(r.id); }, 30 * 60000).unref();
      setImmediate(tick);
    });
    return r;
  }

  function kill(r) {
    if (!r?.child) return false;
    r.status = 'stopping';
    // Kill the whole tree: the agent may have started ffmpeg or python.
    execFile('taskkill', ['/pid', String(r.child.pid), '/T', '/F'], { windowsHide: true }, () => {});
    return true;
  }

  // Take the oldest pending requests for one idle expert and start a run.
  function tick({ manualFor } = {}) {
    let b;
    try { b = read(); } catch { return; }
    const settings = b.settings || {};
    const busy = new Set(live().map((r) => r.expert));
    const slots = Math.max(1, Math.min(3, Number(settings.concurrency) || 1)) - live().length;
    if (slots <= 0 && !manualFor) return;
    const order = [];
    for (const q of b.requests) if (!order.includes(q.expert) && !busy.has(q.expert)) order.push(q.expert);
    const pick = manualFor ? (busy.has(manualFor) ? [] : [manualFor]) : settings.autoDispatch ? order.slice(0, slots) : [];
    for (const id of pick) {
      const reqs = mutate((bb) => {
        const mine = bb.requests.filter((q) => q.expert === id);
        bb.requests = bb.requests.filter((q) => q.expert !== id);
        return mine;
      });
      if (reqs.length || manualFor === id) start(id, reqs.length ? reqs : [{ expert: id, by: 'user', reason: '감독님이 직접 실행했습니다. 보드를 보고 지금 내가 할 일을 진행하세요.', threadId: null }], { manual: manualFor === id });
    }
    // Show who is waiting in line.
    const after = read();
    const queued = new Set(after.requests.map((q) => q.expert));
    const running = new Set(live().map((r) => r.expert));
    const flips = EXPERT_IDS.filter((id) => {
      if (running.has(id)) return false;
      const s = (after.experts[id] || {}).status;
      return (queued.has(id) && ['idle', 'error'].includes(s)) || (!queued.has(id) && s === 'queued');
    });
    if (flips.length) {
      mutate((bb) => {
        for (const id of flips) {
          if (queued.has(id)) setStatus(bb, id, 'queued', settings.autoDispatch ? '차례를 기다리는 중' : '자동 실행이 꺼져 있어 대기 중');
          else setStatus(bb, id, 'idle', '');
        }
      });
    }
  }

  return {
    tick,
    runNow: (id) => tick({ manualFor: id }),
    stop: (runId) => kill(runs.get(runId)),
    stopExpert: (id) => { const r = live().find((x) => x.expert === id); return kill(r); },
    live: () => live().map(summaryOf),
    list: () => index.slice(-120),
    // Latest run per expert with its event tail: what each "monitor" in the studio shows.
    screens: () => {
      const out = {};
      for (const id of EXPERT_IDS) {
        const lr = live().find((r) => r.expert === id);
        const s = lr ? summaryOf(lr) : [...index].reverse().find((r) => r.expert === id) || null;
        if (!s) { out[id] = null; continue; }
        const r = runs.get(s.id);
        let events = r ? r.events : null;
        if (!events) { try { events = fs.readFileSync(path.join(RUNS_DIR, `${s.id}.ndjson`), 'utf8').trim().split('\n').map((l) => JSON.parse(l)); } catch { events = []; } }
        out[id] = { run: s, events: events.slice(-250) };
      }
      return out;
    },
    events: (runId) => {
      const r = runs.get(runId);
      if (r) return r.events;
      try { return fs.readFileSync(path.join(RUNS_DIR, `${runId}.ndjson`), 'utf8').trim().split('\n').map((l) => JSON.parse(l)); } catch { return []; }
    },
  };
}

// What each tool call shows on the expert's "screen" in the studio.
function detailOf(name, input) {
  const s = (v, n) => (typeof v === 'string' ? clip(v, n) : v);
  switch (name) {
    case 'Bash': return { command: s(input.command, 2000), description: s(input.description, 200) };
    case 'Read': return { file: input.file_path, offset: input.offset ?? null, limit: input.limit ?? null };
    case 'Write': return { file: input.file_path, content: s(input.content, 3000) };
    case 'Edit': return { file: input.file_path, old: s(input.old_string, 1500), new: s(input.new_string, 1500) };
    case 'Glob': return { pattern: input.pattern, path: input.path || '' };
    case 'Grep': return { pattern: input.pattern, path: input.path || '', glob: input.glob || '' };
    case 'WebSearch': return { query: input.query };
    case 'WebFetch': return { url: input.url, prompt: s(input.prompt, 300) };
    case 'TodoWrite': return { todos: (input.todos || []).slice(0, 12).map((t) => ({ content: s(t.content || t.activeForm || '', 140), status: t.status })) };
    default: return { raw: clip(JSON.stringify(input), 800) };
  }
}

// Pull the main string field out of a partial tool-input JSON stream ({"command": "ffm…).
export function partialField(json) {
  for (const k of ['command', 'content', 'new_string', 'query', 'url', 'pattern', 'file_path', 'prompt']) {
    const m = new RegExp(`"${k}"\\s*:\\s*"((?:[^"\\\\]|\\\\.)*)`).exec(json);
    if (!m) continue;
    let v = m[1].replace(/\\$/, '');
    try { v = JSON.parse(`"${v}"`); } catch { v = v.replace(/\\n/g, '\n').replace(/\\t/g, '\t').replace(/\\"/g, '"').replace(/\\\\/g, '\\'); }
    return v;
  }
  return '';
}

function summarize(input = {}) {
  const o = {};
  for (const [k, v] of Object.entries(input)) o[k] = typeof v === 'string' ? clip(v, 200) : v;
  return clip(JSON.stringify(o), 420);
}
