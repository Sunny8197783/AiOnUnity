# 손으로 익히기 (hands-on benches)

A bench is one object the player handles for real before the story goes on: it stands on a turntable in a
modelling-viewport studio, the player turns it, and does each step with the hand (drag the pin, hold the lever).
One screen (`HandsOnScreen`) plays every bench. A bench is two classes and never builds UI.

| Layer | Where | What it owns |
|---|---|---|
| Rules (pure, tested) | `Scripts/Game/HandsOn/` | `BenchLogic` (steps, order, notes, slips, result), `OrbitState` (the camera rules) |
| View | `Scripts/UI/HandsOn/` | `Bench` (your object and its input), `HandsOnStudio` (set, camera, parts), `HandsOnScreen` (window, rail, lines), `HandsOnCatalog` |
| Story | `Scripts/Story/HandsOn.cs` | `HandsOn.Run(ctx, id, extra)`: shows a bench the first time a save meets the object |

The extinguisher is the worked example: `ExtinguisherBenchLogic.cs` (rules), `ExtinguisherBench.cs` + `.Frame.cs`
(input, per-frame view, scripted solve), `ExtinguisherBenchModel.cs` (the object), `HandsOnExtinguisherTests.cs`.

## 1. The rules: `class RadioBenchLogic : BenchLogic`

```csharp
public sealed class RadioBenchLogic : BenchLogic
{
    public override string Id => "radio";
    public RadioBenchLogic(string mode) : base(mode)          // Mode: Learn | Recall | FreeMode
    {
        if (Mode != Recall) StepList.Add(new BenchStep("look", "둘러보기", "돌려 보며 전원과 다이얼을 찾는다."));
        StepList.Add(new BenchStep("power", "전원 켜기", "전원 스위치를 민다.", FactsHandsOn.RadioListen, icon: "power"));
    }
    public bool Power() { if (!Complete("power")) return false; Say("전원이 켜졌다.", FactsHandsOn.RadioListen); return true; }
}
```

- A step: `Id`, `Title` (at most 12 characters), `Hint` (one short line: the "지금" line), optional `FactId`, `Icon`
  (a key of `HandsOnIcons.Keys`: look gauge seal pin nozzle squeeze power dial valve switch listen pad light; any
  other key shows the step number).
- `Complete(id)` only completes the current step (steps are done in order). `Reached(id)`, `IsCurrent(id)`,
  `Past(id)`, `Has(id)` tell the view what can be handled.
- `Say(text, factId)` queues one feedback line; `Mistake(id, text, factId)` records a slip (once per id) and says it
  in amber. Never a modal. A try that is not a documented mistake is a plain `Say`.
- Safety sentences are facts: the text of a note only says what happened on the bench; the sentence with a source
  comes from `factId` (ids in `Game/FactsHandsOn.cs`, text in `Data/Source/facts-ext.json`). Do not present anything
  the sources do not say as a rule (`Docs/HANDSON_FACTS.md`).
- `Result()` gives `{ id, mode, done, skipped, seconds, mistakes[], steps[{id, done}] }`; override to add details.
- No `UnityEngine` here. Test every rule in `Tests/EditMode/HandsOn<Name>Tests.cs`.

## 2. The view: `class RadioBench : Bench`

```csharp
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
static void Register() => HandsOnCatalog.Register("radio", "휴대용 라디오", "전원, 주파수, 안테나를 직접 다뤄 본다.", () => new RadioBench(), 20);

public override BenchLogic Logic => _l;
public override void Build(HandsOnStudio s, BenchOptions o)
{
    _l = new RadioBenchLogic(o.Mode);
    var prefab = Resources.Load<GameObject>("HandsOn/Radio");
    var go = Object.Instantiate(prefab, s.Table, false);
    s.Studio.Take(go);                                          // the studio layer, lights and shadows
    s.Frame(new Vector3(0, 0.1f, 0), distance: 0.7f, minDistance: 0.2f, maxDistance: 1.6f, yaw: 30f, pitch: 18f);
    var power = PropKit.Find(go.transform, "Power");
    s.AddPart("power", "전원", power, HandsOnStudio.LocalBounds(power, power), Vector3.forward, priority: 2);
}
```

- Build under `s.Table` (metres, floor at y = 0). The front of the object faces +z; seen from the front view +x is
  on the LEFT of the picture (the camera stands at +z and looks back). Materials: `s.Studio.Lit/Glow/Clear` or
  `SafeMaterials`; never `Shader.Find`. `s.Studio.Take(go)` puts anything you make on the studio layer and lights.
- Parts (`s.AddPart(id, label, anchor, localBox, localNormal, priority, pad)`): what can be pointed at. The label is
  the callout; a part with a normal loses its callout when it faces away. Per frame set `part.Labelled`, `part.Lit`
  (done: teal tick), `part.Attention` (the part of the step: pulsing ring), `part.Enabled`.
- Pointer: `Operable(id)` (glows, takes the press) / `Grabs(id)` (a press drags the part itself; otherwise a drag on
  it turns the view and a still press is `OnClick`) / `HoverHint(id)` ("끌어서 뽑기") / `DragAxis(id, out from, out
  to)` (the travel of the part in the world: the screen shows it as a guide and gives `OnDrag` the share of it the
  pointer covered, `alongAxis`) / `OnGrab`, `OnDrag(id, screenDelta, alongAxis)`, `OnRelease`, `OnClick`,
  `OnPress(id, held)`, `OnPointer(viewport, inside)`. Picking takes the highest `Priority` under the pointer, then
  the nearest; mark a big opaque part (a tank body) `part.Solid = true` so nothing behind it is picked through it.
- Keys and the no-drag path: `Actions()` returns the `BenchAction`s of the current step (keys E, R, F, Space; `Hold`
  for a held key; `BenchAction.Axis` for A/D and the stick, sent to `OnAxis`); the screen shows them as key caps that
  are also buttons and calls `OnAction(id, down)`. Every step needs one. When `Options.Toggle` (mobility, wheelchair,
  guardian) nothing may need a drag or a held button: return `false` from `Grabs` and make holds on/off.
- `Tick(dt)` (unscaled): tick the logic, react once to what changed (sound, flash, camera), move the model to what
  the logic says. Camera: `s.GoHome(centre, distance, yaw, pitch)` when a step happens elsewhere, `s.FocusOn(part,
  distance)`, `s.Flash(part, HandsOnStudio.GlowAmber)`, `s.Kick(dir, metres)`. Keep the part of the step above the
  middle: the "지금" plate and the key row cover the bottom of the picture.
- Sound: `s.Sound.Play(TactileAudio.Detent)` / `Play(clip)` / `Loop(key, clip, level)`; skip them when
  `Options.Deaf`, and never cue anything by sound alone. `Options.ReduceMotion`: no shakes (the orbit already cuts).
  Low vision: the screen speaks every "지금" line, note, status and the action keys ("F, 몸통 잡기") for you.
- `AutoSolve()`: the scripted solve; drive `OnGrab/OnDrag/OnRelease/OnClick/OnPress` as the pointer would (helpers
  `Wait`, `Until`). The player smoke test and the reviewer run it.
- `HandOver()`: the short move when the bench is finished (default: the view settles on the front). `Status`,
  `FinishLabel`, `DoneLine`, `QuickLabel` (the prominent way out in recall) are the words of the bench on the screen;
  `StatusWarn` draws the status amber (only for a slip in the making: amber is for slips).
- `HandOver` and `AutoSolve` run guarded: a throw ends them, and the screen closes anyway after `CloseWatchdog`
  (4 s) or gives up a solve after `AutoDeadline` (120 s). Keep a hand-over under a second.
- Statics need a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` reset (domain reload is off). The catalog
  resets itself; `Register` runs again at `BeforeSceneLoad`.

## 3. The story

```csharp
var r = await HandsOn.Run(ctx, "radio", new JObject { ["mode"] = HandsOn.Learn });   // null: nothing was shown
```

`Run` returns null at once under the tests (`HandsOn.Stage` is null), when the save has met the object (know flag
`handsOn_<id>`), or when no such bench is registered; otherwise the controls are off while the bench is open, the
know flag and a `handson` event `{ object, mode, seconds, mistakes, skipped, done }` are written, and the result of
the bench comes back. `force: true` shows it again. Modes: `learn` (first meeting, every step), `recall` (an
emergency is running: the essential steps, a prominent skip, closes by itself when done), `free` (the gallery:
`HandsOnCatalog.Open(id, new JObject { ["mode"] = "free" })`, no story). Extra keys in the options reach the bench
as `Options.Raw` / `Options.Flag("low")`. Because `Run` does nothing under `FakeStoryHost`, golden story tests stay
as they are; put the call before the scene of the object starts and make sure nothing dangerous advances meanwhile.

Automation: `HandsOnScreen.Current` is the open screen (or null); `Current.RunAuto()` plays `AutoSolve` and finishes,
`Current.Skip()` leaves, `HandsOn.Enabled = false` shows no benches at all.

## Checklist for a new bench

1. Rules in `Game/HandsOn/<Name>BenchLogic.cs` with tests; titles at most 12 characters, hints one line.
2. Every fact id exists in `FactsHandsOn`; no rule on screen that the sources do not give.
3. View in `UI/HandsOn/<Name>Bench.cs`, self-registered; parts labelled; a key action for every step; a no-drag path
   for `Options.Toggle`; nothing by sound alone; no shake with reduce motion.
4. `AutoSolve` finishes the bench in both `learn` and `recall`.
5. One `await HandsOn.Run(...)` in the story, in front of the scene of the object.
