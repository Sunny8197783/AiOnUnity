#!/usr/bin/env node
// Records the Scenario Studio (already running on http://127.0.0.1:5178) for the 4-minute pitch.
// Opens a separate kiosk Chrome profile (device scale 1.5 → 1280x720 CSS on a 1920x1080 screen, bigger text),
// drives it over the DevTools protocol (no clicks on the real mouse) and records that window with
// ffmpeg gfxcapture → h264_amf. Only replays and read-only pages are shown: nothing is generated or saved.
//
//   node Tools/DemoStudio/capture/studio-rec.mjs [--take N] [--project pmxcxohau] [--port 5178]
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const STUDIO = path.resolve(HERE, '..');
const CLIPS = path.join(STUDIO, 'media', 'clips');
const arg = (k, d) => { const i = process.argv.indexOf(`--${k}`); return i > 0 ? process.argv[i + 1] : d; };
const TAKE = arg('take', '1');
const PID = arg('project', 'pmxcxohau');
const PORT = arg('port', '5178');
const SPEED = arg('speed', 'x4');          // replay speed: x1 | x4 | x10
const ONLY_REPLAY = process.argv.includes('--only-replay');
const BASE = `http://127.0.0.1:${PORT}/`;
const CDP_PORT = 9333;
const CHROME = 'C:/Program Files/Google/Chrome/Application/chrome.exe';
const PROFILE = path.join(os.tmpdir(), 'aion-studio-rec-profile');
const OUT = path.join(CLIPS, `P2_studio_take${TAKE}.mp4`);
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const log = (...a) => console.error('[studio-rec]', ...a);

// ---------- tiny CDP client ----------
async function cdp() {
  let list;
  for (let i = 0; i < 60; i++) {
    try { list = await (await fetch(`http://127.0.0.1:${CDP_PORT}/json`)).json(); if (list.some((t) => t.type === 'page')) break; } catch { /* not up yet */ }
    await sleep(250);
  }
  const page = list.find((t) => t.type === 'page');
  const ws = new WebSocket(page.webSocketDebuggerUrl);
  await new Promise((res, rej) => { ws.onopen = res; ws.onerror = rej; });
  let id = 0; const wait = new Map();
  ws.onmessage = (m) => { const j = JSON.parse(m.data); if (j.id && wait.has(j.id)) { wait.get(j.id)(j); wait.delete(j.id); } };
  const send = (method, params = {}) => new Promise((res) => { const n = ++id; wait.set(n, res); ws.send(JSON.stringify({ id: n, method, params })); });
  const evaluate = async (expr) => {
    const r = await send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true });
    if (r.result?.exceptionDetails) throw new Error(`eval: ${r.result.exceptionDetails.text} ${expr.slice(0, 80)}`);
    return r.result?.result?.value;
  };
  return { send, evaluate, close: () => ws.close() };
}

// ---------- page helpers (run inside the studio page) ----------
const J = JSON.stringify;
const go = (c, hash) => c.evaluate(`location.hash = ${J(hash)}; true`);
const smooth = (c, y) => c.evaluate(`window.scrollTo({ top: ${y}, behavior: 'smooth' }); true`);
const toText = (c, re) => c.evaluate(`(() => { const re = new RegExp(${J(re)});
  const el = [...document.querySelectorAll('main *')].filter((e) => e.children.length === 0 && re.test(e.textContent)).shift();
  if (!el) return false; const r = el.getBoundingClientRect();
  window.scrollTo({ top: Math.max(0, window.scrollY + r.top - innerHeight * 0.35), behavior: 'smooth' }); return el.textContent.trim().slice(0, 60); })()`);
const replaying = (c) => c.evaluate(`/녹화된 실행 재생 중/.test(document.body.innerText)`);
const replayDone = (c) => c.evaluate(`/기록 재생을 마쳤습니다/.test(document.body.innerText)`);
// The band stays up after the replay ends; the status line says when it is done.
async function waitReplay(c, maxMs) {
  const t = Date.now();
  while (Date.now() - t < 4000 && !(await replaying(c))) await sleep(200);
  if (!(await replaying(c))) { log('재생 띠가 보이지 않습니다'); return; }
  while (Date.now() - t < maxMs && !(await replayDone(c))) await sleep(250);
  log(`재생 ${((Date.now() - t) / 1000).toFixed(1)}초`);
}

// ---------- main ----------
fs.mkdirSync(CLIPS, { recursive: true });
const status = await fetch(`${BASE}api/status`).then((r) => r.ok, () => false);
if (!status) throw new Error(`스튜디오 서버가 ${BASE}에서 응답하지 않습니다`);

log('녹화용 Chrome을 띄웁니다');
const chrome = spawn(CHROME, [`--user-data-dir=${PROFILE}`, `--remote-debugging-port=${CDP_PORT}`, '--kiosk', '--force-device-scale-factor=2',
  '--no-first-run', '--no-default-browser-check', '--disable-features=Translate', '--hide-crash-restore-bubble', `${BASE}#/`],
  { detached: true, stdio: 'ignore' });
chrome.unref();
const c = await cdp();
await c.evaluate(`localStorage.setItem('studio.present', '1'); localStorage.setItem('studio.replaySpeed', ${J(SPEED)}); location.reload(); true`).catch(() => {});
await sleep(2500);
const c2 = await cdp(); c.close();
await go(c2, `#/p/${PID}/1`);
await sleep(2500);
await c2.evaluate(`document.title = 'AIONSTUDIOREC'; true`);
await sleep(500);

log('화면 녹화 시작');
const video = spawn('ffmpeg', ['-hide_banner', '-loglevel', 'error', '-f', 'lavfi', '-i',
  'gfxcapture=window_title=AIONSTUDIOREC:capture_cursor=0:max_framerate=60',
  '-vf', 'hwdownload,format=bgra,fps=60,format=nv12', '-c:v', 'h264_amf', '-quality', 'quality', '-rc', 'cqp', '-qp_i', '14', '-qp_p', '16', '-g', '60',
  '-y', OUT], { stdio: ['pipe', 'ignore', 'pipe'], windowsHide: true });
let verr = ''; video.stderr.on('data', (d) => { verr += d; });
const t0 = Date.now(); const marks = [];
const mark = (label) => { marks.push({ label, s: +((Date.now() - t0) / 1000).toFixed(2) }); log(`mark ${marks.at(-1).s}s ${label}`); };
await sleep(1500);
if (video.exitCode != null) throw new Error(`화면 녹화가 시작되지 않았습니다: ${verr}`);

try {
  // 1. 기획: 키워드 하나에서 시나리오 두 안을 쓰는 과정(녹화된 실행 재생)
  mark('1 기획 · 녹화된 생성 재생');
  await go(c2, `#/p/${PID}/1?replay=1`);
  await waitReplay(c2, 45000);
  mark('1 기획 · 재생 끝, 시나리오 카드');
  await sleep(1500);
  await smooth(c2, 420); await sleep(4000);
  if (!ONLY_REPLAY) {

  // 2. 편집·확정: 안전 문장 끝의 출처 id
  mark('2 편집 · 출처 id');
  await go(c2, `#/p/${PID}/2`); await sleep(2500);
  log('출처 id →', await toText(c2, '\\b[A-Z]{2,8}-\\d{2}\\b'));
  await sleep(4500);

  // 3. 팩 사양
  mark('3 팩 사양');
  await go(c2, `#/p/${PID}/3`); await sleep(4000);
  await smooth(c2, 400); await sleep(3000);

  // 4. 팩 빌드·적용: 검증 통과, 오류 0·경고 0, 게임 테스트 35/35
  mark('4 빌드 · 검증 통과');
  await go(c2, `#/p/${PID}/4`); await sleep(4000);
  mark('4 빌드 · 테스트 35/35');
  log('테스트 줄 →', await toText(c2, '전체 35'));
  await sleep(4500);

  // 5. 엔딩 지도
  mark('5 엔딩 지도');
  await go(c2, `#/p/${PID}/5`); await sleep(5000);
  await smooth(c2, 350); await sleep(4000);

  // 6. 피드백·리비전: 버전 4, 바뀐 점, 검증 결과
  mark('6 리비전 v4');
  await go(c2, `#/p/${PID}/6`); await sleep(3500);
  log('리비전 →', await toText(c2, '최신 버전 4'));
  await sleep(4000);
  }
  mark('끝');
} finally {
  video.stdin.write('q');
  await new Promise((r) => video.on('exit', r));
  c2.close();
  spawn('taskkill', ['/PID', String(chrome.pid), '/T', '/F'], { stdio: 'ignore' });
}
fs.writeFileSync(OUT.replace(/\.mp4$/, '.json'), JSON.stringify({ shot: 'P2', name: 'studio', take: Number(TAKE), project: PID, at: new Date().toISOString(), marks }, null, 1));
console.log(JSON.stringify({ ok: true, file: path.relative(STUDIO, OUT), marks }));
