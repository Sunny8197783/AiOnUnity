Copy of the contract kept by the scenario studio tool (AiOnScenarioStudio/docs/audit-v4/pack-contract.md); that file wins.

> **출품 빌드(태그 `finals-entry`)에 실린 팩: 0개.** 12-10 커밋 `097283e`에서 시험 팩 「비상구 앞 자전거」(`pk_gwanrisamuso_sobang_jeomgeom`, 14번째 결말 「비워 둔 비상구」)를 뺐습니다. 출품작은 본편 세 장의 완성도에 집중하기로 했기 때문입니다. 팩을 읽는 장치(`Scripts/Game/Packs`, `Scripts/Story/Packs`)와 테스트는 그대로 있습니다.

# Scenario Pack contract v1 (binding)

This file is the single source of truth shared by the Unity runtime (`Assets/_AiOn/Scripts/Game/Packs`,
`Assets/_AiOn/Scripts/Story/Packs`) and the studio (`server/gamepack*.js`). A copy lives in the game at
`Docs/SCENARIO_PACKS.md`; if they differ, this file wins.

## 1. Where packs live

- One file per pack: `Assets/_AiOn/Resources/ScenarioPacks/<packId>.json`, plus a Unity `.meta`
  (`fileFormatVersion: 2`, a fresh 32-hex `guid`, `TextScriptImporter:` block). The studio writes both.
- Runtime loads every pack with `Resources.LoadAll<TextAsset>("ScenarioPacks")`, sorted by `id` (ordinal).
- A pack that fails validation is skipped with one `Debug.LogWarning("[packs] <id>: <reason>")`. A bad pack
  never stops the game.
- Packs are registered only at runtime (`StoryRunner.Start`). EditMode tests that do not call
  `ScenarioPacks.Register` see the original game unchanged (13 endings, original deed table).

## 2. JSON shape

All strings are Korean UI text unless noted. Unknown fields are ignored. `[]` = array.

```jsonc
{
  "format": "aion-scenario-pack",        // required, exact
  "version": 1,                           // required, exact
  "id": "pk_fire_check",                  // required, ^pk_[a-z0-9_]{2,40}$ (always starts with pk_)
  "title": "관리사무소 소방 점검의 날",     // required, 1..30 chars
  "summary": "…",                         // required, 1..200 chars (shown in tools, not in game)
  "createdAt": "2026-12-07",              // required, ^\d{4}-\d{2}-\d{2}$
  "studio": { "projectId": "…", "scenarioId": "…" },  // optional provenance

  "hook": {                               // required: where the pack plugs in BEFORE the alarm
    "kind": "prep_action",                // "prep_action" | "eve_interlude"
    "label": "소방 점검 함께하기",          // prep_action only, 1..14 chars (planner row title)
    "icon": "🧯",                          // prep_action only, one emoji
    "desc": "…",                          // prep_action only, 1..80 chars
    "cost": 1                             // prep_action only, 1 or 2 (slots)
  },

  "deeds": [                              // 0..8. New deeds this pack can award.
    { "id": "pk_fire_check_good",         // ^pk_[a-z0-9_]{2,50}$, unique across all packs and the game
      "w": { "town": 2, "info": 1 },      // axis -> int -3..4. Axes: seoyeon manager clerk elder town info logistics harm
      "short": "소화전 위치를 함께 확인했다", // 1..40 chars (near-miss tip)
      "line": "…",                        // 1..64 chars (ending trace line)
      "cue": "박 소장은",                  // optional; "<cue> 이 일을 기억할 것이다." is toasted
      "facts": ["fire_extinguisher_use"]  // 0..3 fact ids (must exist in facts.json/facts-ext.json)
    }
  ],

  "beats": [ /* 1..12 beats, played in order when the hook runs (section 3) */ ],

  "endings": [ /* 0..4 new endings (section 4) */ ],

  "endingAddons": [                       // 0..8 extra lines for EXISTING endings (detail upgrades)
    { "ending": "commons",                // any id of the 13 original endings or this pack's endings
      "if": "pk_fire_check_good",         // a deed id (this pack's or the game's) the run must hold
      "text": "…" }                       // max 2 sentences, each 1..64 chars
  ],

  "plain": { "<exact line>": "<쉬운 한국어>" } // optional, like facts-ext.json "plain"
}
```

## 3. Beats

Every beat has `"id"` (^[a-z0-9_]{1,40}$, unique in the pack) and `"kind"`.

| kind | fields | how it plays (UI primitives only, no new screen) |
|---|---|---|
| `card` | `title` (1..30), `meta` (0..30), `body[]` (1..4 lines), `button` (1..10, default "계속") | `ctx.Card` |
| `talk` | `speaker`, `role`, `lines[]` (1..6), `choices[]` (0..4, see below) | `ctx.Ui.Talk`; a choice's `feedback` is shown as a follow-up talk (Tone "miss" when kind is `rethink`) |
| `facts` | `title` (1..30), `ids[]` (1..4 fact ids) | `StoryCommon.FactCard(ctx, title, ids)` |
| `minigame` | `template`, `title` (1..20), `intro` (0..2 lines), template fields, `pass`, `outcomes`, `facts` (0..3 fact ids the whole minigame rests on, cited after it with the per-row facts; the only way classify, judgement and timed can cite a fact) | section 3.1 |

A **choice** (in `talk`, `judgement`): `{ "id", "label" (1..24), "kind": "good"|"ok"|"rethink",
"feedback" (0..2 lines), "deed"?: deedId, "know"?: { key: string|number|bool }, "stat"?: { "tension"|"fatigue": -20..20 } }`.
Applying a choice: show feedback, `Remember(deed)` if set, `g.SetKnow` each key (keys are auto-prefixed
`pk.<packId>.` at runtime), `GameRules.Adjust` each stat.

`talk` with choices records event `pack_choice {pack, beat, choice, kind}`. Other beats record nothing by themselves.

### 3.1 Minigame templates

All templates are deterministic (no randomness; option order is the authored order, except `sequence`,
which shows remaining steps sorted by `label` ordinal so the answer order is not the display order).

| template | fields | score / total |
|---|---|---|
| `classify` | `labels[] {id,label}` (2..4), `items[] {id, from?, text (1..64), answer (label id), why (1..64)}` (2..6) | correct picks / items |
| `quiz` | `items[] {id, prompt (1..64), options[] {id,text (1..24)} (2..4), correct (option id), why (1..64), fact?}` (1..5) | correct / items |
| `sequence` | `prompt` (1..40), `steps[] {id, label (1..24), why (1..64), fact?}` (3..6, authored = correct order) | steps picked right first time / steps |
| `spot` | `scene` (1..64), `hotspots[] {id, label (1..24), hazard (bool), why (1..64), fact?}` (3..8), `need` (1..hazards) | hazards found in `need` picks / need |
| `judgement` | `rounds[] {speaker, role, lines[] (1..3), choices[] (2..4, kind required)}` (1..4) | rounds with a `good` pick / rounds |
| `timed` | `minutes` (budget 3..30), `actions[] {id, label (1..24), minutes (1..15), kind, feedback (0..1 line)}` (3..6) | `good` actions taken before the budget runs out / `good` actions that fit the budget |

Wrong picks show the item's `why` (Tone "miss"). `spot`: a picked non-hazard costs a pick and shows `why`.
`timed`: each pick spends its minutes (`ctx.Pass` is NOT called; the planner slot end moves the clock);
the round ends when no remaining action fits.

`pass`: int, the score needed for grade `good` (1..total). Grade: `good` if score >= pass,
`ok` if score*2 >= total, else `rethink`.

`outcomes`: `{ "good"?: Effect, "ok"?: Effect, "rethink"?: Effect }`, where
Effect = `{ "deed"?: deedId, "know"?: {…}, "stat"?: {…}, "toast"?: string (1..40) }`.

Every minigame records event `pack_minigame {pack, id, template, score, total, grade}` (always), then
applies the grade's Effect. A summary card shows "<title> — <score>/<total>" and the grade word
(good "잘했습니다", ok "절반은 맞았습니다", rethink "다시 생각해 볼 부분이 있습니다").

## 4. New endings

```jsonc
{ "id": "pk_fire_check_end",              // ^pk_[a-z0-9_]{2,50}$
  "title": "소화전 앞의 이웃들",            // 1..20
  "place": "연무동 · D+14",                // 1..20
  "hint": "…",                             // 1..60 (gallery hint while unseen)
  "paths": ["stay","volunteer"],           // non-empty subset of bus walk seoyeon missed stay volunteer
  "requires": ["pk_fire_check_good"],      // 1..4 deed ids, ALL must be held; at least one must be a pk_ deed of THIS pack
  "need": [ { "axis": "town", "min": 4 } ],// 0..3 axis thresholds (original axes or report/care), min 1..20
  "lines": [ { "text": "…" }, { "if": "pk_x", "text": "…" } ],  // 2..6 lines, each 1..2 sentences
  "facts": ["…"],                          // 0..3
  "epilogue": { "card": ["…", "…"] }       // exactly 2 lines, each 1..30 (title card in the film)
}
```

**Choice rule (runtime `Endings.Choose`)**, in this order:
1. Town path and harm >= 4 → `shut` (unchanged).
2. Pack endings that match: `path ∈ paths`, every `requires` held, every `need` met. If any match, the one
   with the highest Fit (min over need of axis/min; no need = 1.0) wins; ties go by pack id, then file order.
3. Otherwise the original rule, unchanged.

Because every pack ending requires a `pk_` deed of its own pack and original runs never hold one, every
original/golden run reaches exactly the same ending as before.

Numbering: pack endings get `No` 14, 15, … in registration order (packs sorted by id, endings in file order).
Kind is `"world"` when every path in `paths` is a town path (missed/stay/volunteer), otherwise `"leave"`.
The gallery shows them after the 13. Epilogue: `EpiloguePlan` uses `epilogue.card` when the id has no built-in
card; world beat shots fall back to the existing null handling (caption-only).

`endingAddons`: in `PickEnding`, after the ending's own lines, add each addon whose `ending` equals the chosen
id and whose `if` deed is held (pack order, then file order), at most 3 addon lines per ending.

## 5. Validation (both sides apply the same rules; the studio before writing, the game on load + in tests)

Errors (pack is rejected):
- shape, required fields, length limits, id patterns, duplicate ids (beats in pack; deeds/endings across all packs and the game)
- unknown fact id (facts.json + facts-ext.json of the target project)
- deed/axis references that do not exist; ending `requires` without a pk_ deed of this pack
- choice/outcome `deed` that is not a `pk_` deed of this pack
- text rules on every player-visible string (labels, lines, body, feedback, why, prompts, titles, ending lines):
  - no sentence over 64 chars (split after `. ! ?`)
  - EasyKorean HardWords unless immediately followed by `(`: 즉시 신속 지체 없이 숙지 유의 요망 구비 지참 소지 의거 상기 가급적 인근 부근 개시 소등 명부 자제 미상 착용 탑승 하차 당해 해당 시행 실시 대기하 우회 통제 중
  - banned: 활성탄, 입을 벌, 무조건 높은, 지하철로, 마트로 대피, 터널, 생김새, 수상해 보이는, 날고기, 죽었, 사망
  - Latin letters only as `D+n`/`D-n` or `A`/`B`/`C` before 경사로/계단/진출입로/출입구
  - numbers 1337, 111, 113 not allowed as standalone numbers; "2분" not allowed
Warnings (pack is accepted; the studio shows them): a minigame with no `fact`/`facts` at all; an ending no
choice path can reach (studio simulation); more than 2 sentences over 50 chars.

## 6. Runtime surface (game)

- `AiOn.Game.Packs.ScenarioPack` (POCO) and `ScenarioPackParser.Parse(string json) -> ScenarioPack` (throws
  `PackException` with an English reason), `PackValidator.Problems(pack, facts, existingDeedIds,
  existingEndingIds) -> List<string>`.
- `AiOn.Game.Packs.ScenarioPacks.Register(IEnumerable<ScenarioPack>)` / `Reset()`: registers deeds into
  `Deeds` (custom table; `Deeds.Table` stays the original rows), endings into `Endings`, addons, hooks.
  `Registered` lists the active packs.
- `AiOn.Story.Packs.PackRunner.Run(StoryContext ctx, ScenarioPack pack)` plays the beats.
- Hooks: the `Prep` planner shows each `prep_action` pack after the built-in rows (action id = pack id); picking
  it runs `PackRunner` and marks it done like any action. `eve_interlude` packs run at the start of
  `Prep.EveningBeforeAlert`, in pack order.
- `StoryRunner.Start` loads + registers packs before `Director.Boot()`.

## 7. Studio surface

The packs are written by the external scenario studio tool (mode C "게임 확장"), never by hand in the entry
build: it validates with the same rules (section 5), writes only `Assets/_AiOn/Resources/ScenarioPacks/<id>.json`
and its `.meta`, and runs the `ScenarioPack` EditMode tests in the project it targets.

