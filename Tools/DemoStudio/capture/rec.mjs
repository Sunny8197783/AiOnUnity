#!/usr/bin/env node
// Game capture for the demo video: drives AiOn.exe with bin/aionctl.exe (SendInput, scancodes,
// foreground guard), records the game window with ffmpeg gfxcapture → AMD AMF H.264, records the
// PC's sound with bin/loopback.exe (WASAPI loopback), muxes them in sync and runs QC.
//
//   node Tools/DemoStudio/capture/rec.mjs launch
//   node Tools/DemoStudio/capture/rec.mjs snap title
//   node Tools/DemoStudio/capture/rec.mjs ctl '{"cmd":"click","x":960,"y":540}' '{"cmd":"key","key":"SPACE"}'
//   node Tools/DemoStudio/capture/rec.mjs do steps.json            (or inline JSON array)
//   node Tools/DemoStudio/capture/rec.mjs rec --shot S1 --name airraid --take 1 --seconds 25 [--steps f.json] [--cursor] [--register] [--note ..]
//
// Steps are aionctl commands ({"cmd":"click",...}) plus: {"cmd":"mark","label":".."},
// {"cmd":"snap","name":".."}, {"cmd":"waitpix","x":..,"y":..,"rgb":[r,g,b],"tol":40,"timeout":15000,"not":false}.
import { spawn, spawnSync } from 'node:child_process';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const HERE = path.dirname(fileURLToPath(import.meta.url));
const STUDIO = path.resolve(HERE, '..');
const REPO = path.resolve(STUDIO, '..', '..');
const BIN = path.join(HERE, 'bin');
const WORK = path.join(STUDIO, 'work', 'capture');
const TMP = path.join(WORK, 'tmp');
const SNAPS = path.join(WORK, 'snaps');
const CLIPS = path.join(STUDIO, 'media', 'clips');
const STILLS = path.join(STUDIO, 'media', 'stills');
const GAME = path.join(REPO, 'Builds', 'Windows', 'AiOn.exe');
for (const d of [TMP, SNAPS, CLIPS, STILLS]) fs.mkdirSync(d, { recursive: true });

const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const log = (...a) => console.error('[rec]', ...a);

// ---------- aionctl client ----------
class Ctl {
  constructor(exe = 'AiOn') {
    const bin = path.join(BIN, 'aionctl.exe');
    if (!fs.existsSync(bin)) throw new Error(`없음: ${bin}`);
    this.p = spawn(bin, ['--exe', exe], { stdio: ['pipe', 'pipe', 'inherit'], windowsHide: true });
    this.q = []; this.buf = '';
    this.p.stdout.setEncoding('utf8');
    this.p.stdout.on('data', (d) => {
      this.buf += d; let i;
      while ((i = this.buf.indexOf('\n')) >= 0) {
        const line = this.buf.slice(0, i).trim(); this.buf = this.buf.slice(i + 1);
        if (!line) continue;
        const w = this.q.shift(); let r; try { r = JSON.parse(line); } catch { r = { ok: false, error: `bad reply: ${line}` }; }
        w?.(r);
      }
    });
    this.p.on('exit', () => { for (const w of this.q.splice(0)) w({ ok: false, error: 'aionctl exited' }); });
  }
  send(cmd) { return new Promise((res) => { this.q.push(res); this.p.stdin.write(`${JSON.stringify(cmd)}\n`); }); }
  async must(cmd) { const r = await this.send(cmd); if (!r.ok) throw new Error(`${cmd.cmd} 실패: ${r.error}${r.detail ? ` (${r.detail})` : ''}`); return r; }
  async close() { try { await this.send({ cmd: 'quit' }); } catch { /* gone */ } this.p.stdin.end(); }
}

async function runSteps(ctl, steps, t0 = null, marks = []) {
  for (const [i, s] of steps.entries()) {
    const cmd = typeof s === 'string' ? JSON.parse(s) : s;
    const tag = `${i + 1}/${steps.length} ${cmd.cmd}${cmd.label ? ` «${cmd.label}»` : ''}`;
    if (cmd.cmd === 'mark') { marks.push({ label: cmd.label, ms: t0 ? Date.now() - t0() : null }); log(`mark ${cmd.label}`); continue; }
    if (cmd.cmd === 'snap') { const p = path.join(SNAPS, `${cmd.name || `step${i + 1}`}.png`); const r = await ctl.must({ cmd: 'snap', path: p }); log(`snap → ${r.path} (${r.method})`); continue; }
    if (cmd.cmd === 'waitpix') {
      const until = Date.now() + (cmd.timeout || 15000); let hit = false; let last;
      while (Date.now() < until) {
        last = await ctl.must({ cmd: 'pixel', x: cmd.x, y: cmd.y });
        const d = Math.max(Math.abs(last.r - cmd.rgb[0]), Math.abs(last.g - cmd.rgb[1]), Math.abs(last.b - cmd.rgb[2]));
        hit = cmd.not ? d > (cmd.tol ?? 40) : d <= (cmd.tol ?? 40);
        if (hit) break; await sleep(cmd.every || 150);
      }
      if (!hit) throw new Error(`waitpix 시간 초과 (${tag}) 마지막 색 ${last?.r},${last?.g},${last?.b}`);
      log(`${tag} ok`); continue;
    }
    const r = await ctl.send(cmd);
    if (!r.ok) throw new Error(`${tag} 실패: ${r.error}${r.detail ? ` (${r.detail})` : ''}`);
    if (cmd.cmd === 'rhythm') log(`${tag} presses=${r.presses} jitter=${r.maxJitterMs}ms`);
  }
}

function parseArgs(argv) {
  const o = { _: [] };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a.startsWith('--')) { const k = a.slice(2); const v = argv[i + 1]; if (v === undefined || v.startsWith('--')) o[k] = true; else { o[k] = v; i++; } } else o._.push(a);
  }
  return o;
}
function loadSteps(spec) {
  if (!spec) return [];
  const txt = fs.existsSync(spec) ? fs.readFileSync(spec, 'utf8') : spec;
  const j = JSON.parse(txt);
  return Array.isArray(j) ? j : j.steps;
}
const run = (cmd, args) => { const r = spawnSync(cmd, args, { encoding: 'utf8', maxBuffer: 64 << 20, windowsHide: true }); return { code: r.status, out: r.stdout || '', err: r.stderr || '' }; };

// ---------- launch ----------
async function launch() {
  const ctl = new Ctl();
  let r = await ctl.send({ cmd: 'find' });
  if (!r.ok) {
    log('게임을 실행합니다…');
    spawn(GAME, ['-screen-fullscreen', '0', '-screen-width', '1920', '-screen-height', '1080', '-popupwindow'], { detached: true, stdio: 'ignore', cwd: path.dirname(GAME) }).unref();
    for (let i = 0; i < 120 && !r.ok; i++) { await sleep(500); r = await ctl.send({ cmd: 'find' }); }
    if (!r.ok) throw new Error('게임 창이 60초 안에 뜨지 않았습니다.');
    await sleep(1500);
  }
  r = await ctl.must({ cmd: 'place', x: 0, y: 0 });
  console.log(JSON.stringify(r));
  await ctl.close();
}

// ---------- QC ----------
function probe(file) {
  const r = run('ffprobe', ['-v', 'error', '-count_frames', '-show_entries', 'stream=codec_type,width,height,avg_frame_rate,nb_read_frames,sample_rate', '-show_entries', 'format=duration,size', '-of', 'json', file]);
  return JSON.parse(r.out || '{}');
}
function qc(file, base) {
  const p = probe(file);
  const v = (p.streams || []).find((s) => s.codec_type === 'video') || {};
  const a = (p.streams || []).find((s) => s.codec_type === 'audio');
  const dur = Number(p.format?.duration || 0);
  const frames = Number(v.nb_read_frames || 0);
  // real (non-duplicated) frame rate: mpdecimate drops exact repeats inserted by the fps filter
  const md = run('ffmpeg', ['-hide_banner', '-i', file, '-an', '-vf', 'mpdecimate=hi=64*4:lo=64*2:frac=0.33,metadata=print:file=-', '-f', 'null', '-']);
  const unique = (md.out.match(/frame:\d+/g) || []).length;
  const luma = run('ffmpeg', ['-hide_banner', '-t', '3', '-i', file, '-an', '-vf', 'signalstats,metadata=print:key=lavfi.signalstats.YAVG:file=-', '-f', 'null', '-']);
  const ys = [...luma.out.matchAll(/YAVG=([\d.]+)/g)].map((m) => Number(m[1]));
  const black = run('ffmpeg', ['-hide_banner', '-i', file, '-an', '-vf', 'blackdetect=d=0.3:pix_th=0.06', '-f', 'null', '-']).err.match(/black_start:[\d.]+ black_end:[\d.]+/g) || [];
  let loud = null;
  if (a) {
    const e = run('ffmpeg', ['-hide_banner', '-i', file, '-vn', '-af', 'ebur128=peak=true', '-f', 'null', '-']).err;
    const tail = e.slice(e.lastIndexOf('Summary'));
    const I = /I:\s+(-?[\d.]+) LUFS/.exec(tail); const P = /Peak:\s+(-?[\d.]+) dBFS/.exec(tail);
    loud = { lufs: I ? Number(I[1]) : null, peak: P ? Number(P[1]) : null };
  }
  for (const [k, t] of [['a', 0.5], ['b', dur / 2], ['c', Math.max(0, dur - 0.5)]]) run('ffmpeg', ['-hide_banner', '-loglevel', 'error', '-y', '-ss', String(t), '-i', file, '-frames:v', '1', path.join(STILLS, `${base}_${k}.png`)]);
  return {
    width: v.width, height: v.height, seconds: Math.round(dur * 100) / 100, frames, realFps: dur ? Math.round((unique / dur) * 10) / 10 : 0,
    lumaFirst3s: ys.length ? Math.round((ys.reduce((x, y) => x + y, 0) / ys.length) * 10) / 10 : null, lumaMinFirst3s: ys.length ? Math.min(...ys) : null,
    blackSegments: black, audio: a ? { rate: a.sample_rate, ...loud, silent: loud?.lufs == null || loud.lufs < -60 } : null,
    stills: ['a', 'b', 'c'].map((k) => `media/stills/${base}_${k}.png`),
  };
}

// ---------- record ----------
async function rec(o) {
  const shot = o.shot; const name = o.name || 'take'; const take = Number(o.take || 1);
  if (!shot) throw new Error('--shot 이 필요합니다.');
  const base = `${shot}_${name}_take${take}`;
  const out = path.join(CLIPS, `${base}.mp4`);
  if (fs.existsSync(out) && !o.force) throw new Error(`${out} 이미 있습니다. --take 를 올리세요.`);
  const steps = loadSteps(o.steps);
  const minSec = Number(o.seconds || 0);
  const ctl = new Ctl();
  const win = await ctl.must({ cmd: 'find' });
  if (!win.foreground) await ctl.send({ cmd: 'focus' });
  log(`게임 창 ${win.w}x${win.h} @${win.x},${win.y}`);

  const vtmp = path.join(TMP, `${base}.mkv`); const atmp = path.join(TMP, `${base}.wav`);
  for (const f of [vtmp, atmp]) fs.rmSync(f, { force: true });

  // audio first (its clock anchor is independent of video)
  let audio = null; let audioStart = null;
  if (!o['no-audio']) {
    audio = spawn(path.join(BIN, 'loopback.exe'), [atmp], { stdio: ['pipe', 'pipe', 'inherit'], windowsHide: true });
    audio.stdout.setEncoding('utf8');
    let abuf = '';
    audio.stopped = new Promise((res) => { audio.on('exit', () => { const m = /\{"event":"stopped".*\}/.exec(abuf); res(m ? JSON.parse(m[0]) : null); }); });
    audioStart = await new Promise((res, rej) => {
      const to = setTimeout(() => rej(new Error('loopback 시작 시간 초과')), 8000);
      audio.stdout.on('data', (d) => {
        abuf += d;
        const s = /\{"event":"started"[^\n]*\}/.exec(abuf); if (s) { clearTimeout(to); res(JSON.parse(s[0]).epochMs); }
        const e = /\{"event":"error"[^\n]*\}/.exec(abuf); if (e) { clearTimeout(to); rej(new Error(JSON.parse(e[0]).error)); }
      });
    });
  }

  const cursor = o.cursor ? 1 : 0;
  const vargs = ['-hide_banner', '-loglevel', 'error', '-f', 'lavfi', '-i', `gfxcapture=window_exe=AiOn\\.exe:capture_cursor=${cursor}:max_framerate=60`,
    '-vf', 'hwdownload,format=bgra,fps=60,format=nv12', '-c:v', 'h264_amf', '-quality', 'quality', '-rc', 'cqp', '-qp_i', '14', '-qp_p', '16', '-g', '60',
    '-progress', 'pipe:1', '-nostats', '-y', vtmp];
  const video = spawn('ffmpeg', vargs, { stdio: ['pipe', 'pipe', 'pipe'], windowsHide: true });
  let verr = ''; video.stderr.on('data', (d) => { verr += d; });
  const samples = [];
  video.stdout.setEncoding('utf8');
  video.stdout.on('data', (d) => { for (const m of String(d).matchAll(/out_time_us=(\d+)/g)) { const us = Number(m[1]); if (us > 0) samples.push(Date.now() - us / 1000); } });
  const vdone = new Promise((res) => video.on('exit', (c) => res(c)));
  for (let i = 0; i < 80 && samples.length < 1; i++) { await sleep(100); if (video.exitCode != null) break; }
  if (!samples.length) { audio?.stdin.write('stop\n'); await ctl.close(); throw new Error(`화면 녹화가 시작되지 않았습니다: ${verr.slice(-600)}`); }
  const t0 = () => Math.min(...samples);
  log(`녹화 시작 (${base})`);
  const marks = []; let failed = null;
  try {
    await sleep(Number(o.lead || 600));
    await runSteps(ctl, steps, t0, marks);
    const left = minSec * 1000 - (Date.now() - t0());
    if (left > 0) await sleep(left);
    await sleep(Number(o.tail || 400));
  } catch (e) { failed = e; log(`단계 실패: ${e.message}`); }
  video.stdin.write('q'); const vcode = await vdone;
  let astat = null;
  if (audio) { audio.stdin.write('stop\n'); astat = await audio.stopped; }
  await ctl.close();
  if (!fs.existsSync(vtmp)) throw new Error(`영상 파일이 없습니다 (ffmpeg ${vcode}): ${verr.slice(-600)}`);

  const videoStart = t0();
  const offsetMs = audioStart != null ? audioStart - videoStart : 0;
  const vdur = Number(probe(vtmp).format?.duration || 0);
  const margs = ['-hide_banner', '-loglevel', 'error', '-y', '-i', vtmp];
  if (audio && astat) {
    if (offsetMs >= 0) margs.push('-itsoffset', (offsetMs / 1000).toFixed(3), '-i', atmp); else margs.push('-ss', (-offsetMs / 1000).toFixed(3), '-i', atmp);
    margs.push('-map', '0:v', '-map', '1:a', '-c:v', 'copy', '-c:a', 'aac', '-b:a', '320k', '-ar', '48000', '-af', 'apad', '-t', vdur.toFixed(3));
  } else margs.push('-map', '0:v', '-c:v', 'copy');
  margs.push('-movflags', '+faststart', out);
  const m = run('ffmpeg', margs);
  if (m.code !== 0) throw new Error(`합치기 실패: ${m.err.slice(-600)}`);
  const q = qc(out, base);
  const side = { shot, name, take, file: path.relative(STUDIO, out).split(path.sep).join('/'), at: new Date().toISOString(), note: o.note || '', failedStep: failed ? failed.message : null, syncOffsetMs: Math.round(offsetMs), marks, audio: astat, qc: q, steps };
  fs.writeFileSync(path.join(CLIPS, `${base}.json`), JSON.stringify(side, null, 1));
  if (o.register && !failed) {
    const summary = `${q.width}x${q.height} ${q.seconds}s 실제 ${q.realFps}fps · 첫3초 밝기 ${q.lumaFirst3s} · 소리 ${q.audio ? (q.audio.silent ? '무음' : `${q.audio.lufs} LUFS`) : '없음'}`;
    const b = path.join(STUDIO, 'board.mjs');
    console.error(run('node', [b, 'media', 'add', '--as', 'capture', out, '--note', `${shot} take${take} ${name}: ${summary}${o.note ? ` — ${o.note}` : ''}`]).out.trim());
    console.error(run('node', [b, 'shot', 'set', '--as', 'capture', shot, '--status', 'captured', '--clip', `media/clips/${base}.mp4`]).out.trim());
  }
  console.log(JSON.stringify({ ok: !failed, ...side, steps: undefined }));
  return { ok: !failed, failed: failed ? failed.message : null, out, base };
}

// Wait until nobody has touched the keyboard/mouse for `sec` seconds (the PC's owner may be using it).
async function waitIdle(sec, maxMin = 120) {
  const ctl = new Ctl(); let said = false;
  const until = Date.now() + maxMin * 60000;
  try {
    while (Date.now() < until) {
      const r = await ctl.must({ cmd: 'idle' });
      if (r.idleMs >= sec * 1000) { if (said) log('입력이 멈췄습니다. 촬영을 시작합니다.'); return; }
      if (!said) { log(`PC를 쓰는 중이라 ${sec}초 동안 입력이 없을 때까지 기다립니다…`); said = true; }
      await sleep(Math.min(5000, sec * 1000 - r.idleMs + 200));
    }
    throw new Error(`${maxMin}분 동안 PC가 비지 않았습니다.`);
  } finally { await ctl.close(); }
}

async function recWithRetries(o) {
  const tries = 1 + Number(o.retries || 0);
  for (let i = 1; i <= tries; i++) {
    if (o['wait-idle']) await waitIdle(Number(o['wait-idle']));
    if (o.pre) { const c = new Ctl(); try { const f = await c.send({ cmd: 'focus' }); if (!f.ok || !f.foreground) throw new Error('게임 창을 앞으로 가져오지 못했습니다'); await runSteps(c, loadSteps(o.pre)); } catch (e) { await c.close(); if (i < tries) { log(`준비 단계 실패, 다시 기다립니다: ${e.message}`); continue; } throw e; } await c.close(); }
    const r = await rec({ ...o, force: o.force || i > 1 });
    if (r.ok) return;
    const focusy = /focus|foreground/.test(r.failed || '');
    if (!focusy || i === tries) { process.exitCode = 2; return; }
    log(`포커스를 잃어 다시 시도합니다 (${i}/${tries - 1})`);
    for (const f of [r.out, r.out.replace(/\.mp4$/, '.json')]) fs.rmSync(f, { force: true });
    for (const k of ['a', 'b', 'c']) fs.rmSync(path.join(STILLS, `${r.base}_${k}.png`), { force: true });
    if (o.recover) { const c = new Ctl(); try { await c.send({ cmd: 'focus' }); await runSteps(c, loadSteps(o.recover)); } catch (e) { log(`복구 단계 실패: ${e.message}`); } finally { await c.close(); } }
  }
}

// ---------- main ----------
const o = parseArgs(process.argv.slice(2));
const cmd = o._.shift();
try {
  if (cmd === 'launch') await launch();
  else if (cmd === 'snap') { const c = new Ctl(); const r = await c.must({ cmd: 'snap', path: path.join(SNAPS, `${o._[0] || 'snap'}.png`) }); console.log(r.path); await c.close(); }
  else if (cmd === 'ctl') { const c = new Ctl(); for (const j of o._) console.log(JSON.stringify(await c.send(JSON.parse(j)))); await c.close(); }
  else if (cmd === 'do') { const c = new Ctl(); try { await runSteps(c, loadSteps(o._[0])); console.log('ok'); } finally { await c.close(); } }
  else if (cmd === 'rec') await recWithRetries(o);
  else if (cmd === 'idle') { await waitIdle(Number(o._[0] || 30)); console.log('idle'); }
  else if (cmd === 'qc') console.log(JSON.stringify(qc(o._[0], path.basename(o._[0], '.mp4')), null, 1));
  else console.log('launch | snap <name> | ctl <json..> | do <steps> | rec --shot .. --name .. --take N [--seconds] [--steps] [--cursor] [--register] | qc <clip>');
} catch (e) { console.error(`[rec] 오류: ${e.message}`); process.exitCode = 1; }
