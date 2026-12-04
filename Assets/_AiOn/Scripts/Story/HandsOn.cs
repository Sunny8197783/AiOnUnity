// 손으로 익히기 (hands-on benches), the story's side. The first time a save meets an object that is handled for real
// (the extinguisher, later the radio, the gas valve, the breaker, the AED), the story shows its bench before going on:
//
//     await HandsOn.Run(ctx, "extinguisher", new JObject { ["mode"] = HandsOn.Learn });
//
// Stage is the seam: the Unity host sets it once (StoryScreens.Register) to open the "handson" screen; under the tests'
// FakeStoryHost it is null and Run returns null at once without touching the host or the game, so every recorded story
// stays as it was. Modes (extra["mode"]): learn (the unhurried first meeting, every step), recall (an emergency is
// running: the essential steps and a prominent way straight to the real thing), free (the gallery, no story).
//
// A bench that was shown leaves two traces in the save: the know flag "handsOn_<id>" ("done" or "skipped": it is not
// shown again unless forced) and a "handson" event { object, mode, seconds, mistakes, skipped, done } for the learning
// report. The result is the bench's own: { id, mode, done, skipped, seconds, mistakes[], steps[{ id, done }], ... }.
using System;
using System.Threading.Tasks;
using AiOn.Game;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AiOn.Story
{
    public static class HandsOn
    {
        /// <summary>The screen's name on the host, the event's type, and the know flag's prefix.</summary>
        public const string Screen = "handson", Event = "handson", KnowPrefix = "handsOn_";
        public const string Learn = "learn", Recall = "recall", Free = "free";
        public const string Done = "done", Skipped = "skipped";

        /// <summary>
        /// Shows a bench: (ctx, id, options) -> its result, or null when there is no such bench. Null (the tests, a scene
        /// without the story's screens): no bench is ever shown.
        /// </summary>
        public static Func<StoryContext, string, JObject, Task<JObject>> Stage;

        /// <summary>Off: Run and Before show nothing (an automated run that wants the story without the benches).</summary>
        public static bool Enabled = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Stage = null; Enabled = true; }

        public static string KnowKey(string id) => KnowPrefix + id;

        /// <summary>This save has met the object's bench (finished or left).</summary>
        public static bool Met(GameState g, string id) => g != null && !string.IsNullOrEmpty(id) && g.Knows(KnowKey(id));

        /// <summary>The bench's options: the caller's extras (mode: learn when none) plus the player's accessibility settings.</summary>
        public static JObject Options(StorySettings settings, JObject extra)
        {
            var o = extra != null ? (JObject)extra.DeepClone() : new JObject();
            if (o["mode"] == null || o["mode"].Type != JTokenType.String) o["mode"] = Learn;
            o["profile"] = settings?.Profile ?? "";
            o["reduceMotion"] = settings?.ReduceMotion ?? false;
            return o;
        }

        /// <summary>
        /// The bench for an object, the first time this save meets it (force: every time). The controls are off while it
        /// is open and come back as they were. Null when nothing was shown: no Stage, met before, or no such bench.
        /// </summary>
        public static Task<JObject> Run(StoryContext ctx, string id, JObject extra = null, bool force = false)
        {
            var stage = Stage;
            if (stage == null || ctx == null || !Enabled || string.IsNullOrEmpty(id)) return Task.FromResult<JObject>(null);
            if (!force && Met(ctx.G, id)) return Task.FromResult<JObject>(null);
            return Show(ctx, id, extra, stage);
        }

        static async Task<JObject> Show(StoryContext ctx, string id, JObject extra, Func<StoryContext, string, JObject, Task<JObject>> stage)
        {
            var en = ctx.Engine;
            bool controls = en.ControlsEnabled;
            en.SetControls(false);
            JObject r = null;
            try { r = await stage(ctx, id, Options(ctx.Settings, extra)); }
            catch (Exception e) { Debug.LogWarning($"[HandsOn] the '{id}' bench failed, going on without it: {e}"); }
            finally
            {
                en.SetControls(controls);
                // as ctx.Modal does: the HUD (clock, stats, battery) is brought up to date after the screen
                try { ctx.Refresh(); } catch (Exception e) { Debug.LogWarning("[HandsOn] HUD refresh after the bench failed: " + e.Message); }
            }
            return Record(ctx.G, id, r);
        }

        /// <summary>
        /// The same for a caller that has no StoryContext (a host screen that puts the bench in front of itself): open
        /// shows the bench (id, options) and returns its result.
        /// </summary>
        public static async Task<JObject> Before(GameState g, StorySettings settings, string id, JObject extra, Func<string, JObject, Task<JObject>> open, bool force = false)
        {
            if (open == null || g == null || !Enabled || string.IsNullOrEmpty(id)) return null;
            if (!force && Met(g, id)) return null;
            JObject r = null;
            try { r = await open(id, Options(settings, extra)); }
            catch (Exception e) { Debug.LogWarning($"[HandsOn] the '{id}' bench failed, going on without it: {e}"); }
            return Record(g, id, r);
        }

        /// <summary>
        /// Writes a shown bench into the save (the know flag and the event) and hands the result on. A null result (no
        /// such bench) or one that says the bench could not be built leaves no trace: nothing was met.
        /// </summary>
        public static JObject Record(GameState g, string id, JObject r)
        {
            if (r == null || g == null) return r;
            if (Flag(r, "error")) return r;
            bool skipped = Flag(r, "skipped"), done = Flag(r, "done");
            g.SetKnow(KnowKey(id), skipped && !done ? Skipped : Done);
            GameRules.RecordEvent(g, Event, new JObject
            {
                ["object"] = id,
                ["mode"] = r["mode"]?.Type == JTokenType.String ? (string)r["mode"] : Learn,
                ["seconds"] = r["seconds"] != null && (r["seconds"].Type == JTokenType.Float || r["seconds"].Type == JTokenType.Integer) ? (double)r["seconds"] : 0.0,
                ["mistakes"] = r["mistakes"] is JArray m ? m.DeepClone() : new JArray(),
                ["skipped"] = skipped && !done,
                ["done"] = done,
            });
            return r;
        }

        static bool Flag(JObject o, string key) => o[key]?.Type == JTokenType.Boolean && (bool)o[key];
    }
}
