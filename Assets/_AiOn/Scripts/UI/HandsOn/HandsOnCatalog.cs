// 손으로 익히기 (hands-on benches): the list of benches. Each bench registers itself from its own file in a
// [RuntimeInitializeOnLoadMethod(BeforeSceneLoad)] method, so adding one never edits a shared file; the story opens one
// by id (Story/HandsOn.Run), the gallery lists All. The list is emptied at SubsystemRegistration (domain reload is off),
// which runs before the benches register again.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AiOn.Game;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace AiOn.UI.HandsOn
{
    public static class HandsOnCatalog
    {
        public sealed class Entry
        {
            public string Id, Title, Blurb;
            public int Order;
            public Func<Bench> Factory;
        }

        static readonly List<Entry> Entries = new();

        /// <summary>
        /// Looks a verified fact up for the screens (set once in StoryScreens.Register from the session's facts). Null in
        /// a scene without the story: the fact line is then left out.
        /// </summary>
        public static Func<string, FactCitation> Cite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Entries.Clear(); Cite = null; }

        /// <summary>
        /// Adds a bench (or replaces the one with the same id). title: the object's name on the screen's header. blurb:
        /// one line for the gallery. order: its place in the gallery, low first.
        /// </summary>
        public static void Register(string id, string title, string blurb, Func<Bench> factory, int order = 100)
        {
            if (string.IsNullOrEmpty(id) || factory == null) return;
            Entries.RemoveAll(e => e.Id == id);
            Entries.Add(new Entry { Id = id, Title = title ?? id, Blurb = blurb ?? "", Order = order, Factory = factory });
            Entries.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Id, b.Id));
        }

        /// <summary>Takes a bench off the list (true when it was there).</summary>
        public static bool Remove(string id) => Entries.RemoveAll(e => e.Id == id) > 0;

        /// <summary>Every bench, in gallery order.</summary>
        public static IReadOnlyList<Entry> All => Entries;

        public static Entry Find(string id)
        {
            foreach (var e in Entries) if (e.Id == id) return e;
            return null;
        }

        public static bool Has(string id) => Find(id) != null;

        /// <summary>
        /// Opens the bench's screen and returns its result ({ id, mode, done, skipped, seconds, mistakes[], steps[] } plus
        /// the bench's own details) when the player finishes or leaves. Options: { mode: learn | recall | free, profile,
        /// reduceMotion, ...the bench's own keys }. Null when there is no such bench (nothing is shown).
        /// </summary>
        public static async Task<JObject> Open(string id, JObject options = null)
        {
            var entry = Find(id);
            if (entry == null)
            {
                Debug.LogWarning($"[HandsOn] no bench '{id}' is registered");
                return null;
            }
            return await HandsOnScreen.Open(entry, options ?? new JObject());
        }
    }
}
