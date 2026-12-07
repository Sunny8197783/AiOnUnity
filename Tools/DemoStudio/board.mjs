#!/usr/bin/env node
// Board CLI: how the experts talk to the studio. Run from the repo root:
//   node Tools/DemoStudio/board.mjs <command> --as <expert-id> ...
// See Tools/DemoStudio/TEAM.md for the command table.
import fs from 'node:fs';
import path from 'node:path';
import {
  read, mutate, summary, threadText, addThread, addMessage, request, setStatus, docPut, cleanShot, sortShots,
  importMedia, mediaAdd, act, nid, getThread, assertActor, who, EXPERT_IDS, TASK_STATUS, SHOT_STATUS, REPO, expert,
} from './lib/store.mjs';

function parse(argv) {
  const pos = []; const opt = {};
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a.startsWith('--')) {
      const k = a.slice(2); const n = argv[i + 1];
      if (n === undefined || n.startsWith('--')) opt[k] = true; else { opt[k] = n; i++; }
    } else pos.push(a);
  }
  return { pos, opt };
}

const { pos, opt } = parse(process.argv.slice(2));
const cmd = pos.shift();
const readFile = (p) => fs.readFileSync(path.resolve(REPO, p), 'utf8');
// Shell-quoted bodies often carry a literal "\n"; turn those into real line breaks.
const bodyOf = (fallback) => (opt['body-file'] ? readFile(opt['body-file']) : String(opt.body ?? fallback ?? '').replace(/\\n/g, '\n'));
const me = () => assertActor(opt.as);
const ids = (s) => (s && s !== true ? String(s).split(',').map((x) => x.trim()).filter(Boolean) : []);
const now = () => new Date().toISOString();

function invite(b, list, threadId, by, why) {
  const done = [];
  for (const id of list) {
    if (!EXPERT_IDS.includes(id)) throw new Error(`초대할 전문가 id가 잘못되었습니다: ${id}`);
    if (request(b, { expert: id, threadId, by, reason: why })) done.push(expert(id).name);
  }
  return done;
}

const HELP = `보드 CLI — node Tools/DemoStudio/board.mjs <명령> --as <id>
  brief | thread <id> | ask | reply <id> "본문" | status <working|idle|waiting> "메모"
  task add|set | doc list|get|put | shots [put] | shot set <id> | media add <파일> | decide <id> "결정" | log "한 줄"
전문가 id: ${EXPERT_IDS.join(', ')}. 자세한 사용법: Tools/DemoStudio/TEAM.md`;

try {
  switch (cmd) {
    case 'brief': {
      console.log(summary(read(), opt.as && opt.as !== true ? opt.as : null));
      break;
    }
    case 'thread': {
      const b = read();
      console.log(threadText(getThread(b, pos[0])));
      break;
    }
    case 'ask': {
      const as = me();
      const t = mutate((b) => {
        const th = addThread(b, { author: as, kind: opt.kind || 'question', title: opt.title, body: bodyOf(pos.join(' ')), to: opt.to || 'all', options: opt.options });
        const inv = invite(b, ids(opt.invite), th.id, as, `${who(as)}가 「${th.title}」 스레드에 의견을 요청했습니다.`);
        return { th, inv };
      });
      console.log(`스레드 ${t.th.id}를 올렸습니다.${t.inv.length ? ` 의견 요청: ${t.inv.join(', ')}` : ''}`);
      break;
    }
    case 'reply': {
      const as = me(); const id = pos.shift();
      const r = mutate((b) => {
        const m = addMessage(b, id, { author: as, body: bodyOf(pos.join(' ')), vote: opt.vote });
        const t = getThread(b, id);
        const inv = invite(b, ids(opt.invite), id, as, `${who(as)}가 「${t.title}」 스레드에서 의견을 요청했습니다.`);
        return { m, inv };
      });
      console.log(`${id}에 답글 ${r.m.id}를 남겼습니다.${r.inv.length ? ` 의견 요청: ${r.inv.join(', ')}` : ''}`);
      break;
    }
    case 'status': {
      const as = me(); const st = pos.shift();
      mutate((b) => setStatus(b, as, st, pos.join(' ') || (st === 'idle' ? '' : undefined)));
      console.log(`상태: ${st}`);
      break;
    }
    case 'task': {
      const as = me(); const sub = pos.shift();
      if (sub === 'add') {
        const t = mutate((b) => {
          const owner = opt.owner && opt.owner !== true ? opt.owner : as;
          if (owner !== 'user') assertActor(owner);
          const status = TASK_STATUS.includes(opt.status) ? opt.status : 'todo';
          const task = { id: nid(b, 'K'), title: String(opt.title || pos.join(' ')).trim(), owner, status, notes: opt.notes && opt.notes !== true ? opt.notes : '', createdBy: as, createdAt: now(), updatedAt: now() };
          if (!task.title) throw new Error('--title 이 필요합니다.');
          b.tasks.push(task);
          act(b, as, `작업 추가 「${task.title}」 → ${who(owner)}`, task.id);
          return task;
        });
        console.log(`작업 ${t.id}를 추가했습니다.`);
      } else if (sub === 'set') {
        const id = pos.shift();
        mutate((b) => {
          const t = b.tasks.find((x) => x.id === id);
          if (!t) throw new Error(`작업 ${id}가 없습니다.`);
          if (opt.status) { if (!TASK_STATUS.includes(opt.status)) throw new Error(`상태는 ${TASK_STATUS.join(', ')}`); t.status = opt.status; }
          if (opt.notes && opt.notes !== true) t.notes = opt.notes;
          if (opt.title && opt.title !== true) t.title = opt.title;
          if (opt.owner && opt.owner !== true) { if (opt.owner !== 'user') assertActor(opt.owner); t.owner = opt.owner; }
          t.updatedAt = now();
          act(b, as, `작업 「${t.title}」 → ${t.status}`, t.id);
        });
        console.log(`작업 ${id}를 고쳤습니다.`);
      } else throw new Error('task add | task set <id>');
      break;
    }
    case 'doc': {
      const sub = pos.shift();
      if (sub === 'list') {
        const b = read();
        const list = Object.entries(b.docs);
        console.log(list.length ? list.map(([k, d]) => `${k}\t「${d.title}」 r${d.rev}\t${who(d.updatedBy)}\t${d.body.length}자`).join('\n') : '문서가 아직 없습니다.');
      } else if (sub === 'get') {
        const b = read(); const d = b.docs[pos[0]];
        if (!d) throw new Error(`문서 ${pos[0]}가 없습니다. doc list로 확인하세요.`);
        console.log(`# 「${d.title}」 r${d.rev} · ${who(d.updatedBy)}\n\n${d.body}`);
      } else if (sub === 'put') {
        const as = me(); const name = pos.shift();
        const body = opt.file ? readFile(opt.file) : bodyOf(pos.join(' '));
        const d = mutate((b) => docPut(b, name, { body, title: opt.title !== true ? opt.title : undefined, by: as, note: opt.note !== true ? opt.note : '' }));
        console.log(`문서 ${name}를 r${d.rev}로 저장했습니다.`);
      } else throw new Error('doc list | doc get <이름> | doc put <이름> --file <경로>');
      break;
    }
    case 'shots': {
      if (pos[0] === 'put') {
        const as = me();
        const list = JSON.parse(readFile(opt.file));
        if (!Array.isArray(list)) throw new Error('샷 파일은 JSON 배열이어야 합니다.');
        const n = mutate((b) => {
          b.shots = list.map((s) => cleanShot(s, b));
          sortShots(b);
          act(b, as, `샷 목록을 ${b.shots.length}개로 갱신했습니다`, 'shots');
          return b.shots.length;
        });
        console.log(`샷 ${n}개를 저장했습니다.`);
      } else {
        const b = read();
        console.log(JSON.stringify(b.shots, null, 1));
      }
      break;
    }
    case 'shot': {
      const as = me(); const sub = pos.shift();
      if (sub !== 'set') throw new Error('shot set <샷id> --필드 값');
      const id = pos.shift();
      mutate((b) => {
        const i = b.shots.findIndex((x) => x.id === id);
        if (i < 0) throw new Error(`샷 ${id}가 없습니다.`);
        const patch = { ...b.shots[i] };
        for (const k of ['start', 'end', 'title', 'visual', 'caption', 'audio', 'source', 'owner', 'status', 'notes', 'clip']) if (opt[k] !== undefined && opt[k] !== true) patch[k] = opt[k];
        if (opt.status && !SHOT_STATUS.includes(opt.status)) throw new Error(`샷 상태는 ${SHOT_STATUS.join(', ')}`);
        b.shots[i] = cleanShot(patch, b);
        sortShots(b);
        act(b, as, `샷 ${id} 「${patch.title}」 수정`, `shot:${id}`);
      });
      console.log(`샷 ${id}를 고쳤습니다.`);
      break;
    }
    case 'media': {
      const as = me(); const sub = pos.shift();
      if (sub !== 'add') throw new Error('media add <파일경로> [--note]');
      const file = importMedia(pos[0]);
      const m = mutate((b) => mediaAdd(b, { file, by: as, note: opt.note !== true ? opt.note : '' }));
      console.log(`미디어 ${m.id}: media/${m.file}`);
      break;
    }
    case 'decide': {
      const as = me(); const id = pos.shift();
      if (as !== 'director') throw new Error('결정 확정은 총괄 연출(director)만 할 수 있습니다. 다른 전문가는 reply로 제안하세요.');
      mutate((b) => {
        const t = getThread(b, id);
        if (t.to.includes('user') && !t.to.includes('all')) throw new Error('감독님께 물은 질문은 감독님이 확정합니다. 요약과 추천을 reply로 남기세요.');
        const text = bodyOf(pos.join(' ')).trim();
        if (!text) throw new Error('결정 내용이 필요합니다.');
        t.decision = { text, by: as, at: now() }; t.status = 'decided'; t.updatedAt = now();
        act(b, as, `결정 「${t.title}」: ${text}`, t.id);
      });
      console.log(`${id}를 결정으로 확정했습니다.`);
      break;
    }
    case 'log': {
      const as = me();
      mutate((b) => act(b, as, bodyOf(pos.join(' '))));
      console.log('기록했습니다.');
      break;
    }
    default:
      console.log(HELP);
      if (cmd && cmd !== 'help') process.exitCode = 1;
  }
} catch (e) {
  console.error(`오류: ${e.message}`);
  process.exitCode = 1;
}
