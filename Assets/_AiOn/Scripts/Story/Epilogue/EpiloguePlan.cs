// The epilogue's script, decided from the run alone (competition upgrade, the judges' "wow" moment): which of the six
// last-day paths it plays (bus | missed | stay | seoyeon | volunteer | walk), the world ending a town path reached
// (commons | reopen | relief | board | report | care | shut), who the player helped and comes back in it (the callbacks),
// the score it plays to and the quiet title card it closes on.
//
// Pure: no UnityEngine, no StoryContext, no randomness. The epilogue is presentation only: it never records an event or
// changes the run, so the ending document, the gallery and the golden tests read exactly what they read before.
// The lines here are the epilogue's own narration (what is seen), never a safety fact: those stay in facts.json.
using System;
using System.Collections.Generic;
using System.Linq;
using AiOn.Game;

namespace AiOn.Story.Epilogue
{
    /// <summary>Someone the player helped, back in the epilogue: in person (a town path) or as a message (a path that left).</summary>
    public sealed class EpilogueCallback
    {
        /// <summary>Stable key of the callback (cpr, elder, rumor, child...): at most one per key.</summary>
        public string Key;
        /// <summary>The deed that earned it (Deeds table id).</summary>
        public string Deed;
        /// <summary>People preset of whoever comes back (a crowd face of their own, elder, manager, guide, clerk, coworker, seoyeon).</summary>
        public string Preset;
        /// <summary>wave | nod | talk | text (a message read on the phone).</summary>
        public string Gesture;
        /// <summary>Caption speaker (null = narration).</summary>
        public string Speaker;
        public string Line;
        /// <summary>True: they walk up to 정민. False: a message (letter, text) he reads.</summary>
        public bool InPerson;
    }

    public sealed class EpiloguePlan
    {
        /// <summary>The last-day path (Fates.PathOf).</summary>
        public string Path;
        /// <summary>The ending the run reached (Endings.PickEnding id).</summary>
        public string Ending;
        /// <summary>A world ending (or shut) reached on a town path: the reel adds its own beat.</summary>
        public bool World;
        /// <summary>The score (Resources EpilogueMusic/&lt;Music&gt;).</summary>
        public string Music;
        /// <summary>Up to two people the player helped, in the order they appear.</summary>
        public List<EpilogueCallback> Callbacks = new();
        /// <summary>The bus path's mailbox: (neighbour name, letter) for each letter that came (Fates.LetterOf).</summary>
        public List<(string who, string text)> Letters = new();
        /// <summary>The quiet title card: two lines in the game's voice, then the footer (ending number and title).</summary>
        public string[] Card;
        public string Footer;
        /// <summary>The missed path: who waited with 정민 for the second bus (manager | guide | card), or null (<see cref="WaitedBy"/>).</summary>
        public string Waited;
        /// <summary>Deeds the reels read for their own variations (bus_helped, card_family, driver_text...).</summary>
        public HashSet<string> Has = new();

        public bool Did(string deed) => deed != null && Has.Contains(deed);

        // ------------------------------------------------------------------ the six paths and their scores

        public static readonly string[] Paths = Fates.Paths;

        /// <summary>One score per path (rendered by Tools/music/epilogue_score.py), named after the path.</summary>
        public static string MusicOf(string path) => "epi_" + (Array.IndexOf(Paths, path) >= 0 ? path : "bus");

        /// <summary>Epilogue length budget (seconds of shots, before the title card): what the reels are built to.</summary>
        public const double MinSeconds = 45, MaxSeconds = 90;

        /// <summary>How many people come back at most (the epilogue stays under its length budget).</summary>
        public const int MaxCallbacks = 2;

        // ------------------------------------------------------------------ title cards

        static readonly Dictionary<string, string[]> PathCards = new()
        {
            ["bus"] = new[] { "멀리 떠나 와서도,", "미리 남겨 둔 한 줄이 이웃과 나를 이어 주었다." },
            ["walk"] = new[] { "걸어서 떠난 길 위에서도,", "나눠 마신 물 한 모금이 다음 걸음이 되었다." },
            ["seoyeon"] = new[] { "같은 속도로 걷는 건 늦어지는 일이 아니었다.", "함께 도착하는 일이었다." },
            ["stay"] = new[] { "남는 것도 하나의 준비였다.", "문을 두드려 줄 이웃이 있는 한." },
            ["volunteer"] = new[] { "내 몫을 미리 챙겨 둔 손이라서,", "남의 물통을 들어 줄 수 있었다." },
            ["missed"] = new[] { "버스는 떠났지만, 길이 끊긴 건 아니었다.", "곁에서 기다려 준 사람이 있었다." },
        };

        /// <summary>The bus card when no letter came (nobody had a way to reach 정민).</summary>
        static readonly string[] BusNoLetters = { "멀리 떠나 와서야 알았다.", "연락처 한 줄이 얼마나 먼 거리를 잇는지." };

        /// <summary>The missed card when nobody came for him (no manager bond, no note, no meeting place).</summary>
        static readonly string[] MissedAlone = { "버스는 떠났지만, 길이 끊긴 건 아니었다.", "다음에는 먼저 이름을 남겨 두기로 했다." };

        static readonly Dictionary<string, string[]> WorldCards = new()
        {
            ["commons"] = new[] { "불 꺼진 단지에서,", "누가 아직 못 왔는지를 먼저 세었다." },
            ["reopen"] = new[] { "셔터가 다시 올라간 날,", "지켜 둔 약속이 가게를 지켜 주었다." },
            ["relief"] = new[] { "확인된 수량만 적는 손이", "끊긴 물길을 다시 이었다." },
            ["board"] = new[] { "확인된 것만 적었다.", "그 세 칸이 소문보다 오래 남았다." },
            ["report"] = new[] { "짧고 정확한 한 줄이", "다음 사람의 판단이 되었다." },
            ["care"] = new[] { "혼자 남는 집이 없도록,", "칸이 비면 누구든 먼저 이름을 적었다." },
            ["shut"] = new[] { "닫힌 문 앞에서도,", "먼저 건넨 인사 하나로 다시 시작할 수 있었다." },
        };

        /// <summary>The run's theme, under every card (the game's own line).</summary>
        public const string Theme = "전쟁 직전의 준비가 전쟁 이후의 선택지를 바꾼다.";

        // ------------------------------------------------------------------ callbacks

        sealed class Rule
        {
            public string Key, Preset, Gesture, Speaker;
            public string[] Deeds;
            /// <summary>The deed's in-person line and its message line (a path that left town).</summary>
            public Func<HashSet<string>, string> InPerson, Message;
            /// <summary>Paths that already show this person in their own reel (no second appearance).</summary>
            public string[] Featured = Array.Empty<string>();
        }

        static string First(HashSet<string> has, params (string deed, string line)[] options) =>
            options.FirstOrDefault(o => has.Contains(o.deed)).line ?? options[^1].line;

        // In the order they are offered; the first two that apply come back. Narration only (what is seen and said).
        // Each has a face of their own from wave 2 of the casting table (crowd7..20), none of them a reel's extras
        // (crowd1..6 stand in the queues and residents): two callbacks never share a face, and never an extra's.
        static readonly Rule[] Rules =
        {
            new Rule
            {
                Key = "cpr", Preset = "crowd8", Gesture = "nod", Deeds = new[] { "cpr_relay", "cpr_helped" },
                InPerson = h => "대피소에서 쓰러졌던 할아버지의 가족이 찾아와 고개를 숙였다. \"그날 곁을 지켜 줘서 고마웠어요.\"",
                Message = h => "대피소에서 쓰러졌던 할아버지의 가족이 관리사무소에 쪽지를 맡겼다고, 박 소장이 사진으로 보내 왔다.",
            },
            new Rule
            {
                Key = "elder", Preset = "elder", Gesture = "wave", Speaker = "304호 어르신",
                Deeds = new[] { "elder_alert_knock", "elder_alert_told", "fire_warned", "queue_carry_elder", "elder_candle_tip", "elder_pov_walked" },
                Featured = new[] { "stay", "volunteer" },
                InPerson = h => First(h, ("elder_alert_knock", "\"그날 계단에서 정말 고마웠어요.\""), ("elder_alert_told", "\"그날 소장님한테 알려 줘서 고마웠어요.\""),
                    ("fire_warned", "\"그 밤 '불이야' 소리에 바로 나왔지. 고마워요.\""), ("queue_carry_elder", "\"물통 들어 준 거, 잊지 않았어요.\""),
                    ("elder_candle_tip", "\"손전등은 이제 머리맡에 두고 자요.\""), ("elder_pov_walked", "\"천천히 가도 된다고 해 줘서 고마웠어요.\"")),
                Message = h => "304호 어르신이 박 소장 편에 안부를 전해 왔다. \"그날 정말 고마웠어요. 끼니 거르지 말아요.\"",
            },
            new Rule
            {
                Key = "rumor", Preset = "crowd11", Gesture = "talk", Speaker = "102동 주민", Deeds = new[] { "rumor_corrected", "rumor_checked" },
                InPerson = h => h.Contains("rumor_corrected") ? "\"그때 다시 알려 줘서 고마웠어요. 요즘은 들은 말을 옮기기 전에 출처부터 물어요.\""
                    : "\"대피소 닫혔다던 말, 확인해 줘서 다행이었어요.\"",
                Message = h => "102동 주민에게서 문자가 왔다. \"요즘은 들은 말을 옮기기 전에 출처부터 물어요.\"",
            },
            new Rule
            {
                Key = "child", Preset = "crowd10", Gesture = "wave", Speaker = "지우 엄마", Deeds = new[] { "shelter_child_care", "shelter_child_referred" },
                InPerson = h => "\"지우가 그날 얘기를 자주 해요. 고마웠어요.\"",
                Message = h => "지우 엄마에게서 사진 한 장이 왔다. 돌봄 자리에서 지우가 친구들과 웃고 있었다.",
            },
            new Rule
            {
                Key = "water", Preset = "crowd9", Gesture = "wave", Deeds = new[] { "shelter_water_given", "shelter_water_carried" },
                InPerson = h => "대피소 옆자리 아이의 가족이 먼저 알아보고 손을 흔들었다.",
                Message = h => "대피소 옆자리 아이의 가족에게서 문자가 왔다. \"그날 물 고마웠어요. 다들 잘 지내요.\"",
            },
            new Rule
            {
                Key = "outlet", Preset = "crowd20", Gesture = "talk", Deeds = new[] { "shelter_outlet_shared" },
                InPerson = h => "충전 차례를 양보했던 분이 다가와 손을 꼭 잡았다. \"아들하고 연락이 닿았어요.\"",
                Message = h => "충전 차례를 양보했던 분에게서 문자가 왔다. \"아들하고 연락이 닿았어요. 고마워요.\"",
            },
            new Rule
            {
                Key = "knock", Preset = "guide", Gesture = "wave", Deeds = new[] { "knock_helped" },
                InPerson = h => "그날 밤 문 너머로 물을 청하던 사람이, 조끼를 입고 먼저 손을 흔들었다.",
                Message = h => "그날 밤 문 너머로 물을 청하던 사람이 자원봉사 조끼를 입었다는 소식을 들었다.",
            },
            new Rule
            {
                Key = "stranger", Preset = "crowd7", Gesture = "nod", Deeds = new[] { "looter_gave", "looter_neighbors", "looter_reported" },
                InPerson = h => First(h, ("looter_gave", "먹을 것을 나눠 준 그 사람이 배급 줄에서 고개 숙여 인사했다."),
                    ("looter_neighbors", "골목에서 곁에 서 주었던 주민이 오가며 먼저 인사를 건넸다."), ("looter_reported", "골목에서 112에 차분히 알렸던 날을 떠올렸다. 말하길 잘했다.")),
                Message = h => "골목에서 있었던 일을 가끔 떠올린다. 물러서서, 함께, 차분하게 했던 날.",
            },
            new Rule
            {
                Key = "courier", Preset = "crowd17", Gesture = "wave", Deeds = new[] { "intercom_checked", "intercom_police" },
                InPerson = h => "그날 인터폰으로 길을 물었던 택배 기사가 104동 앞에서 먼저 손을 흔들었다.",
                Message = h => "그날 인터폰으로 길을 물었던 택배 기사가 다시 연무동을 돈다는 소식을 들었다.",
            },
            new Rule
            {
                Key = "mart", Preset = "crowd16", Gesture = "nod", Deeds = new[] { "mart_share" },
                InPerson = h => "마트에서 생수를 나눠 드린 분이 급수 줄에서 먼저 인사를 건넸다.",
                Message = h => "마트에서 생수를 나눠 드린 분의 안부를 박 소장의 문자로 들었다.",
            },
            new Rule
            {
                Key = "manager", Preset = "manager", Gesture = "talk", Speaker = "박 소장", Deeds = new[] { "stock_to_manager", "candle_left" },
                Featured = new[] { "stay", "missed" },
                InPerson = h => h.Contains("stock_to_manager") ? "\"맡기고 간 물, 어느 집에 몇 개 나눴는지 다 적어 뒀어요.\"" : "\"그 밤 302호 촛불은 내가 꺼 뒀어요. 별일 아니에요.\"",
                Message = h => h.Contains("stock_to_manager") ? "박 소장에게서 문자가 왔다. \"맡기고 간 물, 어느 집에 몇 개 나눴는지 다 적어 뒀어요.\""
                    : "박 소장에게서 문자가 왔다. \"302호는 내가 잘 보고 있어요.\"",
            },
            new Rule
            {
                Key = "seoyeon", Preset = "seoyeon", Gesture = "text", Speaker = "서연", Deeds = new[] { "stairs_asked", "water_for_seoyeon", "handover_precise" },
                Featured = new[] { "seoyeon" },
                InPerson = h => h.Contains("stairs_asked") && h.Contains("water_for_seoyeon") ? "\"그날 계단에서 먼저 물어봐 줘서, 물도 날라 줘서 고마웠어요.\""
                    : h.Contains("handover_precise") ? "\"그날 밤 문자, 아직 안 지웠어요. 시각이랑 자리가 정확했거든요.\"" : "\"계단에서 먼저 물어봐 줘서 고마웠어요.\"",
                Message = h => h.Contains("handover_precise") ? "서연에게서 문자가 왔다. \"그날 밤 문자, 아직 안 지웠어요. 시각이랑 자리가 정확했거든요.\""
                    : "서연에게서 문자가 왔다. \"그날 먼저 물어봐 줘서 고마웠어요.\"",
            },
            new Rule
            {
                Key = "clerk", Preset = "clerk", Gesture = "talk", Speaker = "수아", Deeds = new[] { "store_shuttered", "store_iou" },
                InPerson = h => h.Contains("store_shuttered") ? "\"셔터 내려 주신 거, 쪽지 보고 알았어요. 덕분에 가게가 그대로였어요.\"" : "\"적어 두신 쪽지 봤어요. 천천히 주셔도 돼요.\"",
                Message = h => h.Contains("store_shuttered") ? "수아에게서 문자가 왔다. \"셔터 내려 주신 거, 쪽지 보고 알았어요.\"" : "수아에게서 문자가 왔다. \"쪽지 봤어요. 천천히 주셔도 돼요.\"",
                Featured = new[] { "reopen" },
            },
        };

        /// <summary>Callback keys in the order they are offered (for tests and the preview list).</summary>
        public static IReadOnlyList<string> CallbackKeys => Rules.Select(r => r.Key).ToArray();

        /// <summary>The deeds that bring a callback back (for the preview saves).</summary>
        public static IReadOnlyList<string> DeedsOf(string key) => Rules.FirstOrDefault(r => r.Key == key)?.Deeds ?? Array.Empty<string>();

        /// <summary>Who comes back on this path: up to <see cref="MaxCallbacks"/>, never someone the path's own reel already shows.</summary>
        public static List<EpilogueCallback> CallbacksFor(string path, string ending, HashSet<string> has)
        {
            bool inPerson = Fates.Town.Contains(path) || path == "seoyeon"; // 서연's path is back in town by D+14 (Fates.TownLines)
            var list = new List<EpilogueCallback>();
            foreach (var r in Rules)
            {
                if (list.Count >= MaxCallbacks) break;
                if (Array.IndexOf(r.Featured, path) >= 0 || Array.IndexOf(r.Featured, ending) >= 0) continue;
                var deed = r.Deeds.FirstOrDefault(has.Contains);
                if (deed == null) continue;
                // 서연 in person makes sense only where she is (her own path shows her); elsewhere she texts
                bool here = inPerson && r.Gesture != "text";
                list.Add(new EpilogueCallback
                {
                    Key = r.Key, Deed = deed, Preset = r.Preset, Gesture = here ? r.Gesture : "text", InPerson = here,
                    Speaker = here ? r.Speaker : null, Line = here ? r.InPerson(has) : r.Message(has),
                });
            }
            return list;
        }

        // ------------------------------------------------------------------ the plan

        /// <summary>The epilogue of this run. ending: the ending id when the caller already has it (else picked here).</summary>
        public static EpiloguePlan For(GameState g, string ending = null)
        {
            var path = Fates.PathOf(g);
            ending ??= Endings.PickEnding(g, null).Id;
            var has = new HashSet<string>(Deeds.Of(g).Select(d => d.Id));
            return Make(path, ending, has, Deeds.AllAxes(g, final: true));
        }

        /// <summary>The plan from its parts (the preview and the tests build one without a run).</summary>
        public static EpiloguePlan Make(string path, string ending, HashSet<string> has, IReadOnlyDictionary<string, int> axes = null)
        {
            if (Array.IndexOf(Paths, path) < 0) path = "bus";
            ending ??= path;
            has ??= new HashSet<string>();
            var def = Endings.ById(ending) ?? Endings.ById(path);
            var p = new EpiloguePlan
            {
                Path = path, Ending = def?.Id ?? path, Has = has, Music = MusicOf(path),
                World = def != null && (def.Kind == "world" || def.Kind == "shadow") && Fates.Town.Contains(path),
            };
            if (path == "bus" && axes != null)
                foreach (var who in Deeds.NeighbourIds)
                {
                    var letter = Fates.LetterOf(who, axes, has.Contains);
                    if (letter != null) p.Letters.Add((Deeds.Neighbours[who].Name, letter));
                }
            p.Callbacks = CallbacksFor(path, p.Ending, has);
            if (path == "missed") p.Waited = WaitedBy(has, axes);
            // a scenario pack's ending has no built-in card: its own epilogue.card (Game/Packs); its world beat falls back to none
            p.Card = def?.PackId != null && def.Card != null && def.Card.Length == 2 ? def.Card
                : p.World && WorldCards.TryGetValue(p.Ending, out var wc) ? wc
                : path == "bus" && p.Letters.Count == 0 && axes != null ? BusNoLetters
                : path == "missed" && !WaitedWith(has, axes) ? MissedAlone
                : PathCards[path];
            p.Footer = def != null ? $"엔딩 {def.No} · {def.Title}" : "";
            return p;
        }

        /// <summary>
        /// Who waited with 정민 for the second bus (the missed ending's own order, Endings "missed"): 박 소장 (a bond of 4+),
        /// the official who read his door note, or the meeting place on his card. null: nobody came.
        /// </summary>
        public static string WaitedBy(HashSet<string> has, IReadOnlyDictionary<string, int> axes)
        {
            if (axes != null && axes.TryGetValue("manager", out var m) && m >= 4) return "manager";
            if (has != null && has.Contains("door_note")) return "guide";
            if (has != null && has.Contains("card_meet")) return "card";
            return null;
        }

        static bool WaitedWith(HashSet<string> has, IReadOnlyDictionary<string, int> axes) => axes == null || WaitedBy(has, axes) != null;
    }
}
