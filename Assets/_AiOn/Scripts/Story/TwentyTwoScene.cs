// 1장 「22분」 (competition upgrade): a short interlude on the D-1 morning, before the planner's next slot. An adaptation of
// the 2023.5.31 Seoul 경계경보 오발령, told in the fictional 연무동: at 06:41 a 위급재난문자 asks to get ready to evacuate
// but gives no reason and no place, the shelter app does not load, the neighbours' chat fills with guesses. 정민 does
// one thing at a time (Game/TwentyTwoLogic.cs: each takes game minutes); 22 minutes after the text, at 07:03, the
// correction "오발령" arrives whatever 정민 was doing. The review card judges the ORDER of the response, never whether
// the alert was real, and blames no one. After the 2장 chapter card, "그날 22분이 남긴 것" sets that morning beside the
// real air-raid alert (AfterCard).
//
// A sub-scene of 1장, not a chapter (Prep.TwentyTwoPart; the chapter list and checkpoint keys are unchanged). Talk
// choices only, no roam: no timer, keyboard/pad/number keys, captions for sounds. The low-vision profile hears the
// texts, every talk with its numbered choices and the cards (Read -> StoryContext.Speak -> the host's voice).
// Choices under the speaker "판단" slow the world (DecisionMoment, StoryOverlay).
//
// The in-game 경계경보 follows today's rule (alert_levels: no siren, voice broadcast); the review card says so, and
// that in 2023 people woke to sirens (misfire_siren). The 2장 card puts the siren difference on the alert TYPE.
//
// Events: twentytwo { played, picks[], elapsed, verdict, next }, twentytwo_after. Know: ttNext (check | doubt).
//
// Staged (Stage, Story/Staging; every call a no-op under FakeStoryHost, so no recorded call changes): the alert over a
// held shot of 정민 by the bed with the phone lit in his hands; the loudspeaker line over the living-room window; the chat
// on the phone. Each 판단 is made over the living room as the minutes pass: before each one after the first the clock
// line holds a moment (the talk's own meta) while the shot leans in; the frame tightens, the hand gets nervier and the
// morning light grows with the time since the text (AskStage, Daylight). Each pick answers with a short cut to its thing
// (the TV and radio, the bag by the door, the front door, the bed, the phone) and a light change, and the act plays over
// that shot. 304호 (AtHall) keeps its own camera; the walk down is held from the half-landing, up the flight to 정민
// (and 어르신) at the head of the stairs. The review card stays a card.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AiOn.Game;
using Newtonsoft.Json.Linq;

namespace AiOn.Story
{
    public static class TwentyTwoScene
    {
        /// <summary>The story mark at the start of the interlude (the scene-select state is taken here).</summary>
        public const string StartMark = "twentytwo";

        static bool Deaf(StoryContext ctx) => ctx.Settings.Profile == "deaf";
        static string Clock(int minute) => GameRules.Hhmm(minute);

        // ---------------------------------------------------------------- staging: places and shots (302호, 3F: floor 5.75, corridor 5.6)

        /// <summary>Where 정민 stands in the living room while he decides: facing north, the hall and the front door ahead.</summary>
        public static readonly StageRef LivingSpot = StageRef.Of("homeRadio").World(-0.6, 0, -1.4);
        /// <summary>Beside the bed, by its foot, where 정민 reads the alert.</summary>
        public static readonly StageRef BedSide = StageRef.Of("homeBed").World(0.85, 0, -0.15);
        /// <summary>정민's facing by the bed (toward the bedroom door and the camera, so the phone lights his face).</summary>
        public const double BedYaw = -0.33;
        /// <summary>By the window, looking out (the decision after the correction).</summary>
        public static readonly StageRef WindowSpot = StageRef.Of("homeWindow").World(0.35, 0, -0.75);
        static readonly StageRef AskTarget = StageRef.Of("homeBag").World(0.2, 0.95, 1.6); // the hall's mouth, the door beyond
        static readonly StageRef HandGlow = LivingSpot.Faced(0).Local(0, 1.2, 0.35);
        static readonly StageRef BedGlow = BedSide.Faced(BedYaw).Local(0, 1.2, 0.35);
        static readonly StageRef Dawn = StageRef.Of("homeWindow").World(0, 1.5, -0.6);
        static readonly StageRef TvGlow = StageRef.Of("homeRadio").World(1.61, 0.7, -0.12); // low against the wall under the screen: tints the room without a highlight on the glass
        static readonly StageRef EntryLight = StageRef.Of("homeExitDoor").World(-0.2, 2.15, 0.6); // the entry's sensor lamp
        static readonly StageRef BagApproach = StageRef.Of("homeBag").World(0.35, 0, 0.9);
        static readonly StageRef BagSpot = StageRef.Of("homeBag").World(0.45, 0, -0.3);
        static readonly StageRef DoorApproach = StageRef.Of("homeExitDoor").World(-0.4, 0.15, 1.6);
        static readonly StageRef DoorSpot = StageRef.Of("homeExitDoor").World(-0.3, 0.15, 0.85);
        static readonly StageRef StairsAt = StageRef.Of("spawn:stairs3F");
        const string PhoneBlue = "#bcd4ff", Morning = "#ffe3bf", TvBlue = "#cfe0ff", Lamp = "#ffe2b0";

        public static readonly StageShot Bed = StageShots.Register(new StageShot("22.bed", "apartment")
            .From(StageRef.Of("homeBed").World(1.4, 1.45, -1.8)).Look(StageRef.Of("homeBed").World(0.55, 0.95, -0.1)).Lens(38)
            .Pushed(dolly: 0.45, seconds: 9).Shows("302 bedroom before seven: 정민 by the bed, the phone lit in his hands"));
        public static readonly StageShot Window = StageShots.Register(new StageShot("22.window", "apartment")
            .From(StageRef.Of("homeWindow").World(1.2, 1.5, -2.6)).Look(StageRef.Of("homeWindow").Up(1.25)).Lens(44)
            .Pushed(dolly: 0.3, seconds: 7).Shows("the living-room window, the morning outside; 정민 at it after the correction"));
        public static readonly StageShot Chat = StageShots.Register(new StageShot("22.chat", "apartment")
            .From(BedSide.Faced(BedYaw).Local(-0.6, 1.55, 1.6)).Look(BedSide.Faced(BedYaw).Local(0, 1.35, 0.15)).Lens(34)
            .Shows("정민 by the bed from the front, his face lit by the phone: the neighbours' chat"));
        public static readonly StageShot Ask = StageShots.Register(new StageShot("22.ask", "apartment")
            .From(StageRef.Of("homeRadio").World(1.06, 1.55, 0.88)).Look(AskTarget).Lens(46)
            .Shows("the living room from its corner: the table with the radio, the TV, 정민 with his phone, the hall to the front door"));
        public static readonly StageShot AskMid = StageShots.Register(new StageShot("22.ask.mid", "apartment") { Hand = 0.016 }
            .From(StageRef.Of("homeRadio").World(0.71, 1.53, -0.17)).Look(AskTarget).Lens(42)
            .Shows("the same, closer: minutes have gone"));
        // aimed between 정민 and the hall (2.1 m from him, waist up), so the late frame keeps both; a nervier hand
        public static readonly StageShot AskLate = StageShots.Register(new StageShot("22.ask.late", "apartment") { Hand = 0.022 }
            .From(StageRef.Of("homeRadio").World(0.85, 1.5, 0.1)).Look(StageRef.Of("homeRadio").World(-0.42, 1.16, -1.93)).Lens(32)
            .Pushed(dolly: 0.2, seconds: 5)
            .Shows("close on 정민, the hall to the front door behind him: little time left"));
        public static readonly StageShot Phone = StageShots.Register(new StageShot("22.phone", "apartment")
            .From(LivingSpot.Faced(0).Local(0.55, 1.6, -1.0)).Look(LivingSpot.Faced(0).Local(0, 1.15, 0.35)).Lens(28)
            .Shows("over 정민's shoulder in the living room: the phone in his hands"));
        public static readonly StageShot Radio = StageShots.Register(new StageShot("22.radio", "apartment")
            .From(StageRef.Of("homeRadio").World(-1.05, 1.5, 1.15)).Look(StageRef.Of("homeRadio").World(0.75, 0.75, -0.05)).Lens(40)
            .Pushed(dolly: 0.25, seconds: 6).Shows("the radio on the living-room table and the TV on the wall, lit by the broadcast"));
        public static readonly StageShot Bag = StageShots.Register(new StageShot("22.bag", "apartment")
            .From(StageRef.Of("homeBag").World(0.25, 1.45, 2.5)).Look(StageRef.Of("homeBag").Up(0.35)).Lens(40)
            .Shows("down the hall to the bag by the front door; 정민 picks it up"));
        public static readonly StageShot Door = StageShots.Register(new StageShot("22.door", "apartment")
            .From(StageRef.Of("homeExitDoor").World(-0.475, 1.6, 2.5)).Look(StageRef.Of("homeExitDoor").Up(1.25)).Lens(42)
            .Shows("the front door from the hall, the entry lamp on; 정민 steps to it"));
        // from the half-landing below (floor 4.2, eye 1.5 m up) up the flight to the 3F landing: the people stay on the
        // flat landing (a staged walk keeps its height, so it never goes down the steps themselves)
        public static readonly StageShot Stairs = StageShots.Register(new StageShot("22.stairs", "apartment")
            .From(StairsAt.World(-0.85, 0.1, 3.5)).Look(StairsAt.World(-0.85, 1.0, 0.3)).Lens(42)
            .Pushed(dolly: 0.2, seconds: 7)
            .Shows("up the stair flight from the half-landing: 정민 (and 304호 어르신) come to the head of the stairs on the 3F landing"));
        static readonly StageRef JmStairsFrom = StairsAt.World(0.15, 0, -0.45), JmStairsTo = StairsAt.World(-0.6, 0, 0.45);
        static readonly StageRef ElderStairsFrom = StairsAt.World(-0.3, 0, -0.5), ElderStairsTo = StairsAt.World(-1.15, 0, 0.3);

        /// <summary>Every shot of the interlude (the catalogue has them too).</summary>
        public static readonly StageShot[] Shots = { Bed, Window, Chat, Ask, AskMid, AskLate, Phone, Radio, Bag, Door, Stairs };
        static readonly StageShot[] AskShots = { Ask, AskMid, AskLate };

        /// <summary>How tight the decision shot is, from the minutes since the text: 0 wide, 1 closer, 2 close.</summary>
        public static int AskStage(int elapsed) => elapsed < 7 ? 0 : elapsed < 14 ? 1 : 2;

        /// <summary>The shot a 판단 is made over, minutes after the text.</summary>
        public static StageShot AskShot(int elapsed) => AskShots[AskStage(elapsed)];

        /// <summary>The morning light at the window (StoryCine intensity), growing with the minutes since the text.</summary>
        public static double Daylight(int elapsed) => 0.8 + 0.07 * Math.Max(0, Math.Min(TwentyTwoLogic.Span, elapsed));

        /// <summary>
        /// The shot a pick cuts to (its thing), or null for an id the scene does not know. Listening with 304호 어르신 is
        /// at her door (out of the front door); getting ready without a packed bag ends at the front door, not the bag.
        /// </summary>
        public static StageShot ShotFor(string pick, bool withElder = false, bool bagPacked = true) => pick switch
        {
            "app" or "call" or "text" or "redial" or "chat" => Phone,
            "listen" when withElder => Door,
            "official" or "listen" => Radio,
            "ready" when !bagPacked => Door,
            "ready" => Bag,
            "elder" or "down" => Door,
            "sleep" => Bed,
            _ => null,
        };

        /// <summary>정민 bends for the bag in the ready pick only when there is a packed bag to take.</summary>
        public static bool PicksUpBag(string pick, bool bagPacked) => pick == "ready" && bagPacked;

        /// <summary>The clock line before a 판단 (the minutes since the text, as the talk's own meta), none before the first.</summary>
        public static bool ShowsClock(int picksSoFar) => picksSoFar > 0;

        /// <summary>The pick's talk plays on the phone screen (the readable UI's phone skin).</summary>
        public static bool OnPhone(string pick) => pick is "app" or "call" or "text" or "redial" or "chat";

        /// <summary>
        /// The act after the pick plays inside the decision's held shot. Not for 304호 (AtHall holds its own camera) or the
        /// walk down (its own shot, and the level jump to the lobby after it).
        /// </summary>
        public static bool ActStaysStaged(string pick, bool withElder) =>
            ShotFor(pick) != null && pick != "elder" && pick != "down" && !(pick == "listen" && withElder);

        /// <summary>The short answer to a pick: a cut to its thing, a hand reaching, the light changing.</summary>
        static StageReactions Reactions(StageActor jm, bool withElder, bool bagPacked) => new StageReactions
        {
            ["official"] = b => b.Cut(Radio).Light(TvGlow, 2.6, TvBlue, 3.5, 2).For(1.2),
            // with 어르신 the broadcast is heard at her place (AtHall): out of our door, not our own TV
            ["listen"] = b => (withElder ? ToDoorBeat(b, jm) : b.Cut(Radio).Light(TvGlow, 2.6, TvBlue, 3.5, 2)).For(1.2),
            // a packed bag: he bends for it; none: water and a charger go by the front door
            ["ready"] = b => (PicksUpBag("ready", bagPacked) ? b.Cut(Bag).Light(EntryLight, 2.8, Lamp, 4, 2).Do(() => _ = Fetch(jm)) : ToDoorBeat(b, jm)).For(1.4),
            ["elder"] = b => ToDoorBeat(b, jm).For(1.3),
            ["down"] = b => ToDoorBeat(b, jm).For(1.3),
            ["sleep"] = b => ToBed(b, jm).For(1.4),
            ["*"] = b => b.Cut(Phone).Light(HandGlow, 2.8, PhoneBlue, 2.0, 0).Anim(jm, "phone").For(0.9),
        };

        static StageBeat ToDoorBeat(StageBeat b, StageActor jm) => b.Cut(Door).Light(EntryLight, 2.8, Lamp, 4, 2).Do(() => ToDoor(jm));

        /// <summary>Back to the bed: 정민 stands by it with the phone, the room's other lights down, only the phone's glow.</summary>
        static StageBeat ToBed(StageBeat b, StageActor jm) =>
            b.Do(() => jm.MoveTo(BedSide, BedYaw).Anim("phone")).Cut(Bed).LightOff(1).LightOff(0).Light(BedGlow, 1.0, PhoneBlue, 1.6, 2);

        /// <summary>
        /// The time before a 판단 (after the first): the decision shot leans in a little more each stage while the clock
        /// line (the talk's own meta, nothing new) holds a moment. Unrecorded; already complete when nothing is staged.
        /// </summary>
        static Task ClockBeat(StoryContext ctx, TwentyTwoRun run, string meta)
        {
            if (!ShowsClock(run.Picks.Count)) return Task.CompletedTask;
            Stage.Nudge(ctx, 0.12 + 0.08 * AskStage(run.Elapsed), 1.2);
            return Stage.Line(ctx, null, meta, 1400);
        }

        /// <summary>정민 is already in the hall: a few steps to the bag, then he bends for it.</summary>
        static async Task Fetch(StageActor jm)
        {
            try
            {
                jm.MoveTo(BagApproach, 0).Anim("idle");
                await jm.WalkTo(1.0, BagSpot);
                jm.Face(StageRef.Of("homeBag")).Clip("pickup");
            }
            catch (Exception) { /* staging is cosmetic */ }
        }

        static void ToDoor(StageActor jm)
        {
            jm.MoveTo(DoorApproach, 0).Anim("idle");
            _ = jm.WalkTo(0.9, DoorSpot);
        }

        /// <summary>The living room for a 판단: 정민 with his phone, the phone's glow and the morning light of this minute.</summary>
        static StageActor Living(StoryContext ctx, int elapsed)
        {
            Stage.StandAt(ctx, LivingSpot, 0);
            var jm = Stage.Actor(ctx, "jeongmin", LivingSpot, 0, "phone", "jm22");
            Stage.Light(ctx, HandGlow, 1.6, PhoneBlue, 2.0, 0);
            Stage.Light(ctx, Dawn, Daylight(elapsed), Morning, 7, 1);
            return jm;
        }

        // ---------------------------------------------------------------- read aloud (low vision)

        static readonly Regex Tags = new Regex("<[^>]+>");

        /// <summary>Low-vision profile: read this aloud (rich-text tags stripped).</summary>
        static void Read(StoryContext ctx, string text)
        {
            if (ctx.Settings.Profile != "lowvision" || string.IsNullOrEmpty(text)) return;
            try { ctx.Speak?.Invoke(Tags.Replace(text, "")); } catch { /* no voice */ }
        }

        /// <summary>ctx.Say, read aloud first: the speaker, the lines, then the numbered choices.</summary>
        static Task<string> Say(StoryContext ctx, string speaker, IEnumerable<string> lines, List<TalkChoice> choices = null, string role = null)
        {
            var l = lines.ToList();
            var said = speaker + ". " + string.Join(" ", l);
            if (choices != null && choices.Count > 0) said += " 고르세요. " + string.Join(" ", choices.Select((c, i) => $"{i + 1}번, {c.Label}."));
            if (!ctx.UiReadsAloud) Read(ctx, said); // the host's talk box reads itself (StoryOverlay)
            return ctx.Say(speaker, l, choices, role);
        }

        static Task<string> Say(StoryContext ctx, string speaker, string line, List<TalkChoice> choices = null, string role = null) =>
            Say(ctx, speaker, new[] { line }, choices, role);

        static Task<string> Card(StoryContext ctx, CardOptions o)
        {
            if (!ctx.UiReadsAloud) Read(ctx, o.Title + ". " + string.Join(" ", o.Body ?? new List<string>()));
            return ctx.Card(o);
        }

        static Task Text(StoryContext ctx, string text, string time)
        {
            Read(ctx, "위급재난문자. " + text);
            return StoryCommon.EmergencyText(ctx, text, time);
        }

        /// <summary>The interlude: from the night skip to 07:03 and the review, then the skip to the planner's 09:00.</summary>
        public static async Task Run(StoryContext ctx)
        {
            ctx.Reached(StartMark);
            var g = ctx.G;
            bool deaf = Deaf(ctx);
            await ctx.Skip("D-2 수 밤", "D-1 목 06:41", new[]
            {
                "밤새 뉴스 속보 알림이 몇 번 울렸다. 정민은 잠을 설쳤다.",
                deaf ? "새벽, 머리맡의 휴대폰이 번쩍이며 길게 떨었다." : "새벽, 머리맡의 휴대폰이 요란하게 울렸다.",
            });
            g = ctx.G;
            GameRules.Adjust(g, "fatigue", 6); GameRules.Adjust(g, "tension", 6); // the original's restless night
            // forward only: Prep leaves the clock in tonight's slot (D-2 evening), so this never rewinds
            if ((long)g.Day * 1440 + g.Minute < -1440L + TwentyTwoLogic.SentAt) { g.Day = -1; g.Minute = TwentyTwoLogic.SentAt; }
            ctx.OutdoorEnv = "day"; ctx.IndoorEnv = "interior"; ctx.Power = true;
            ctx.SetLevelState("apartment", "windowView", "day");
            if (ctx.Engine.LevelId != "apartment") await ctx.Goto("apartment", "home", "interior");
            else ctx.Engine.SetEnv("interior", 0.5);
            ctx.Hud.SetChapter("1장", "준비 — 「22분」");
            ctx.Refresh();

            // the alert over 정민 by the bed, the phone lit in his hands; the loudspeaker over the window; the chat on the phone
            using (Stage.Moment(ctx, Bed)) // the alert has its own screen; the talks below set their own look
            {
                Stage.StandAt(ctx, BedSide, BedYaw);
                var jm = Stage.Actor(ctx, "jeongmin", BedSide, BedYaw, "phone", "jm22");
                Stage.Light(ctx, BedGlow, 2.4, PhoneBlue, 2.2, 0);
                Stage.Light(ctx, Dawn, Daylight(0), Morning, 7, 1);
                await Text(ctx, TwentyTwoLogic.AlertSms(StoryCommon.Area), "06:41");
                ctx.Stat("tension", 8);
                await Stage.React(ctx, b => b.Push(0.25, 1.0).LookAt(jm, StageRef.Of("homeWindow").Up(1.3)).For(1.0));
                Stage.Cut(ctx, Window);
                using (Stage.Presenting(ctx, "slate", StageRef.Of("homeWindow").Up(1.4), "left"))
                    await Say(ctx, "정민", new[]
                    {
                        "대피할 준비를 하라는데… 왜? 어디로?",
                        deaf ? "창밖 건너편 동에서 사람들이 창문을 열고 밖을 내다본다. 무슨 방송이 나오는 모양이다. 휴대폰 말고는 아무 신호도 없다."
                             : "창밖 멀리서 확성기 방송이 울린다. 말소리가 울려 무슨 말인지 들리지 않는다. 사이렌은 울리지 않는다.",
                    }, null, "302호 · 06:41");
                Stage.Cut(ctx, Chat);
                jm.LookAt(null);
                using (Stage.Presenting(ctx, "phone", BedSide.Up(1.2), "right"))
                    await Say(ctx, "103동 단톡방", new[]
                    {
                        "\"이거 뭐예요? 어디로 대피하라는 거예요?\"",
                        "\"애들 깨워서 옷은 입혔는데 어디로 가요?\"",
                        "\"오발령 아닌가요? 그냥 자요.\"",
                        $"\"{RumorAnatomy.PhotoPostText}\" {RumorAnatomy.PhotoSeen}", // taken apart after the correction (루머 해부)
                    }, null, "06:42 · 알림 37개");
            }

            ctx.Pass(1); // a minute of reading the chat
            var run = new TwentyTwoRun { Deaf = deaf, Minute = TwentyTwoLogic.SentAt + 1 };
            while (!run.Over)
            {
                var offered = run.Available();
                string meta = $"{Clock(run.Minute)} · 문자를 받은 지 {run.Elapsed}분";
                string pick;
                bool acted = false;
                // the decision over the living room: tighter and lighter as the minutes go; the pick cuts to its thing
                using (Stage.Moment(ctx, AskShot(run.Elapsed), new StagePresent("slate", LivingSpot.Up(1.25), "right")))
                {
                    var jm = Living(ctx, run.Elapsed);
                    await ClockBeat(ctx, run, meta);
                    pick = await Say(ctx, "판단", new[] { run.Picks.Count == 0 ? "무엇부터 할까?" : "그다음은?" },
                        offered.Select(a => new TalkChoice(a.Id, a.Label)).ToList(), meta) ?? offered[0].Id;
                    if (offered.All(a => a.Id != pick)) pick = offered[0].Id;
                    await Stage.React(ctx, pick, Reactions(jm, run.WithElder, g.Knows("bagPacked")));
                    int before = run.Minute;
                    run.Pick(pick);
                    int spent = Math.Min(run.Minute, TwentyTwoLogic.CorrectionAt) - before;
                    if (spent > 0) ctx.Pass(spent);
                    if (ActStaysStaged(pick, run.WithElder)) { await Act(ctx, run, pick); acted = true; }
                }
                if (!acted) await Act(ctx, run, pick);
            }
            if (run.Down && run.Minute < TwentyTwoLogic.CorrectionAt)
                await ctx.Modal(() => ctx.Caption(deaf ? "지하주차장 입구 앞에 이웃 몇이 먼저 와 있다. 다들 휴대폰만 들여다본다." : "지하주차장 입구 앞에 이웃 몇이 먼저 와 있다. 다들 휴대폰만 들여다보며 웅성거린다.", null, 3000));
            g = ctx.G;
            g.Minute = Math.Max(g.Minute, TwentyTwoLogic.CorrectionAt);
            ctx.Refresh();
            if (run.CorrectionDuringLast) ctx.Toast(run.Down ? "계단을 내려가는 사이, 휴대폰이 다시 울렸다." : "그사이, 휴대폰이 다시 울렸다.", "self", 3600);
            await Text(ctx, TwentyTwoLogic.CorrectionSms(StoryCommon.Area), "07:03");
            ctx.Stat("tension", -6);
            await After(ctx, run);
        }

        /// <summary>What one pick shows (the clock already moved).</summary>
        static async Task Act(StoryContext ctx, TwentyTwoRun run, string id)
        {
            var g = ctx.G;
            bool deaf = run.Deaf;
            string where = $"302호 · {Clock(Math.Min(run.Minute, TwentyTwoLogic.CorrectionAt))}";
            // the phone's own talks are drawn as the phone (nothing when staging is off)
            using var screen = OnPhone(id) ? Stage.Presenting(ctx, "phone", LivingSpot.Up(1.2), "right") : null;
            switch (id)
            {
                case "app":
                    await Say(ctx, "휴대폰", g.Knows("shelterLocated")
                        ? new[] { "대피소 앱: \"접속자가 많아 연결이 지연되고 있습니다.\" 포털 검색도 넘어가지 않는다.", "어젯밤 지도앱에 저장해 둔 곳은 열린다: 연무 생활문화센터 지하주차장 (도보 약 4분)." }
                        : new[] { "대피소 앱: \"접속자가 많아 연결이 지연되고 있습니다.\" 포털 검색도 넘어가지 않는다.", "가장 가까운 지하라면… 단지 지하주차장이 있다." }, null, where);
                    break;
                case "official":
                    await Say(ctx, "재난방송", new[]
                    {
                        (deaf ? "화면 아래 자막: " : "") + "\"연무동 일대에 경계경보가 발령됐습니다. 발령 이유는 확인하고 있습니다. 대피할 준비를 하시고, 방송을 계속 들어 주십시오.\"",
                        "왜인지, 어디로 가라는지는 아직 없다. 하지만 지금 할 일은 알겠다: 준비하고, 방송을 듣는다.",
                    }, null, "거실 TV · 공식 안내 (가상)");
                    ctx.Note("경계경보: 발령 이유 확인 중 · 대피 준비 · 방송 계속 듣기 (재난방송)", "official");
                    break;
                case "call":
                    await Say(ctx, "휴대폰", deaf ? "영상통화가 연결 중에서 멈췄다가 끊긴다." : "신호가 가다가 뚝 끊긴다. 다시 걸어도 \"연결이 되지 않아…\"", null, where);
                    break;
                case "text":
                    await Say(ctx, "정민", "\"경보 문자 받았어. 확인 중이고, 준비해서 가까운 지하로 갈게. 답은 문자로.\" 한 통을 보냈다.", null, where);
                    break;
                case "redial":
                    await Say(ctx, "정민", "몇 번을 더 걸었다. 연결은 되지 않고, 시간만 갔다.", null, where);
                    ctx.Stat("tension", 4);
                    break;
                case "ready":
                    await Say(ctx, "정민", g.Knows("bagPacked")
                        ? "옷을 갈아입고 신발 끈을 맸다. 현관의 배낭을 멨다."
                        : "옷을 갈아입고 신발 끈을 맸다. 배낭은 아직 꾸리지 못해, 물 한 병과 충전기만 챙겨 현관에 두었다.", null, where);
                    break;
                case "chat":
                    await Say(ctx, "103동 단톡방", new[]
                    {
                        "정민: \"전쟁 난 거 아니에요?\"",
                        "\"진짜요?? 어디서 들었어요?\" \"애들 데리고 어디로 가야 해요?\" 답이 줄줄이 달린다.",
                    }, null, "단톡방 · " + Clock(Math.Min(run.Minute, TwentyTwoLogic.CorrectionAt)));
                    ctx.Stat("tension", 4);
                    break;
                case "elder":
                    await AtHall(ctx, async () =>
                    {
                        await Say(ctx, "304호 어르신", new[]
                        {
                            deaf ? "문이 열리고, 어르신이 휴대폰 화면을 내민다. \"문자가 왔는데 글씨가 작아서… 뭐라는 거예요?\""
                                 : "\"누구세요? …아, 302호. 문자가 왔는데 글씨가 작아서… 뭐라는 거예요?\"",
                        }, null, "304호 앞");
                        await Say(ctx, "정민", "\"대피할 준비를 하래요. 어르신 같은 분들이 먼저 대피하시래요.\"", null, "304호 앞");
                        await Say(ctx, "304호 어르신", "\"아이고, 그럼 신발 신을게요. 혼자는 계단이 무서운데, 같이 가 줄 거죠?\"", null, "304호 앞");
                    });
                    break;
                case "down":
                    // held up the flight while 정민 (and 304호 어르신) come through the stair door to the head of the stairs;
                    // the walks stay on the flat 3F landing. Ends before the jump to the lobby.
                    using (Stage.Hold(ctx, Stairs))
                    {
                        var jm = Stage.Actor(ctx, "jeongmin", JmStairsFrom, Math.PI, "idle", "jm22");
                        var elder = run.WithElder ? Stage.Actor(ctx, "elder", ElderStairsFrom, Math.PI, "idle", "elder22") : StageActor.None;
                        Stage.Light(ctx, StairsAt.World(-0.7, 2.0, 0.1), 2.2, "#e8eef8", 6, 0);
                        _ = jm.WalkTo(run.WithElder ? 0.5 : 0.8, JmStairsTo);
                        _ = elder.WalkTo(0.5, ElderStairsTo);
                        await Say(ctx, "정민", run.WithElder
                            ? new[] { "어르신 손을 잡고 계단으로 천천히 내려간다. 엘리베이터 앞에는 사람들이 줄을 서 있다." }
                            : new[] { "계단으로 단지 지하주차장까지 내려간다. 엘리베이터 앞에는 사람들이 줄을 서 있다." }, null, "103동 계단");
                    }
                    await ctx.Goto("apartment", "lobby", "interior"); // 1층, on the way to the car park's door
                    if (g.Knows("shelterLocated")) ctx.Toast("지정 대피소는 생활문화센터 지하주차장. 안내가 나오면 그리로 옮기자.", "self", 4200);
                    break;
                case "listen":
                    if (run.WithElder)
                        await AtHall(ctx, () => Say(ctx, "정민", deaf ? "어르신 댁 TV를 켜고, 신발을 신은 채 함께 재난방송 자막을 지켜봤다." : "어르신 댁 TV를 켜고, 신발을 신은 채 함께 재난방송을 들었다.", null, "304호 현관"));
                    else
                        await Say(ctx, "정민", deaf ? "신발을 신은 채 TV 앞에서 재난방송 자막을 계속 지켜봤다. 휴대폰도 손에 쥐었다." : "신발을 신은 채 TV 앞에서 재난방송을 계속 들었다. 휴대폰도 손에 쥐었다.", null, "302호 거실");
                    break;
                case "sleep":
                    await Say(ctx, "정민", "이불을 다시 덮었다. 잠은 오지 않았다. 휴대폰 화면만 몇 번이고 켰다 껐다.", null, "302호 침대");
                    break;
            }
        }

        /// <summary>The 3F corridor from 302's door toward 304, 어르신 at her door (as at the 2장 blackout's look out), for the body.</summary>
        static async Task AtHall(StoryContext ctx, Func<Task> body)
        {
            var hall = DDay.HallLook(ctx);
            if (hall != null)
            {
                ctx.SetLevelState("apartment", "elder304", "on");
                ctx.Hud.SetCinematic(true);
                ctx.Engine.SetCameraOverride(hall);
            }
            try { await body(); }
            finally
            {
                if (hall != null) { ctx.Engine.SetCameraOverride(null); ctx.Hud.SetCinematic(false); ctx.SetLevelState("apartment", "elder304", "off"); }
            }
        }

        /// <summary>After the correction: the neighbours, the decision for next time, the review card, the record and the skip to 09:00.</summary>
        static async Task After(StoryContext ctx, TwentyTwoRun run)
        {
            var g = ctx.G;
            bool deaf = run.Deaf;
            ctx.Pass(1); // the HUD clock keeps up with the chat's times
            using (Stage.Presenting(ctx, "phone"))
                await Say(ctx, "103동 단톡방", new[]
                {
                    "\"오발령이래요. 왜 그랬는지는 안 나와 있네요.\"",
                    "\"택시 타고 가던 중이었어요. 허탈하네.\"",
                    "\"다음엔 문자 와도 그냥 잘래요.\"",
                    RumorAnatomy.PhotoCorrection, // the poster checked the photo's original post (not another '~래요')
                }, null, Clock(ctx.G.Minute));
            if (run.WithElder)
            {
                // the thanks fits what 정민 did after knocking: went down with her, waited with her, or did not come back
                string hold = deaf ? "어르신이 정민의 손을 꼭 잡았다 놓는다. " : "";
                if (run.Down) await Say(ctx, "304호 어르신", hold + "\"그래도 같이 나와 줘서 고마워요. 다음에도 이렇게 해 줘요.\"", null, "1층 · 지하주차장 입구");
                else if (run.Listened) await AtHall(ctx, () => Say(ctx, "304호 어르신", hold + "\"그래도 같이 기다려 줘서 고마워요. 다음에도 이렇게 해 줘요.\"", null, "304호 현관"));
                else await AtHall(ctx, () => Say(ctx, "304호 어르신", new[] { "어르신은 신발을 신은 채 문 앞에서 기다리고 계셨다.", "\"그래도 와 줘서 고마워요. 다음엔 같이 내려가요.\"" }, null, "304호 앞"));
            }
            ctx.Pass(1);
            string next;
            // at home (not down at the car park): the decision at the window in the full morning light
            using (run.Down ? null : Stage.Moment(ctx, Window, new StagePresent("slate", StageRef.Of("homeWindow").Up(1.4), "left")))
            {
                var jm = StageActor.None;
                if (!run.Down)
                {
                    Stage.StandAt(ctx, WindowSpot, Math.PI);
                    jm = Stage.Actor(ctx, "jeongmin", WindowSpot, Math.PI, "idle", "jm22");
                    Stage.Light(ctx, Dawn, Daylight(TwentyTwoLogic.Span) + 0.6, Morning, 8, 1);
                }
                next = await Say(ctx, "판단", new[] { "다음에 또 경보 문자가 오면?" }, new List<TalkChoice>
                {
                    new("check", "그래도 먼저 확인하고, 준비하고, 어르신부터 챙긴다"),
                    new("doubt", "또 오발령이겠지. 다음엔 그냥 잔다"),
                }, Clock(ctx.G.Minute)) ?? "check";
                // nothing staged down at the car park (and a reaction outside a hold would only be a pause)
                if (!run.Down)
                    await Stage.React(ctx, next, new StageReactions
                    {
                        ["doubt"] = b => ToBed(b, jm).For(1.2),
                        ["*"] = b => b.Nod(jm).Push(0.3, 1.2).For(1.0),
                    });
            }
            if (next != "doubt") next = "check";
            if (run.Down)
            {
                await ctx.Goto("apartment", "home", "interior");
                ctx.Toast(run.WithElder ? "어르신을 304호까지 모셔다 드리고 집으로 돌아왔다." : "집으로 돌아왔다.", "self", 3600);
            }
            if (next == "doubt")
                await Say(ctx, "정민", "…그런데 다음 문자가 진짜라면? 오발령인지 아닌지는 받는 순간엔 알 수 없다.", null, "302호");
            g.SetKnow(TwentyTwoLogic.NextKnow, next);
            var result = run.Result(next);
            GameRules.RecordEvent(g, TwentyTwoLogic.Event, result);

            await Card(ctx, new CardOptions
            {
                Kind = "record", Title = TwentyTwoLogic.ReviewTitle, Meta = TwentyTwoLogic.ReviewMeta, Body = ReviewLines(ctx, run.Picks),
                Actions = new List<CardAction> { new("ok", "확인", true) },
            });
            // 루머 해부: the photo post, answered by its poster. After the review, so the elder's thanks and the order of
            // response land first; the side lesson comes last, before the day moves on.
            await ctx.Modal(() => PrebunkScene.Show(ctx, RumorAnatomy.PhotoPost));
            await ctx.Skip("D-1 목 아침", "D-1 목 09:00", new[] { "아침 뉴스는 오발령 이야기로 가득했다. 정민은 거실 벽의 달력 앞에 섰다." });
            ctx.Hud.SetChapter("1장", "준비 — 남은 시간 여섯 칸");
        }

        /// <summary>The review card's lines: the frame, the order played, a row per criterion with its sourced fact, the verdict.</summary>
        public static List<string> ReviewLines(StoryContext ctx, IReadOnlyList<string> picks)
        {
            var lines = new List<string>
            {
                "경보가 진짜였는지가 아니라, 22분 동안 무엇을 어떤 순서로 했는지 돌아봅니다.",
                "내 순서: " + (picks.Count == 0 ? "없음" : string.Join(" → ", picks.Select(TwentyTwoLogic.Short))),
                "권하는 순서(이 장면의 제안): " + TwentyTwoLogic.Recommended,
            };
            foreach (var r in TwentyTwoLogic.Rows(picks))
            {
                var f = ctx.Facts.Text(r.Fact);
                var mark = r.Ok ? "<color=#3DC7B5>✓</color> " : "<color=#F2B33D>○</color> ";
                lines.Add(mark + r.Label + (r.Ok || string.IsNullOrEmpty(f) ? "" : $" <size=18><color=#94a3b8>{f}</color></size>"));
            }
            lines.Add(TwentyTwoLogic.VerdictLine(TwentyTwoLogic.Verdict(picks)));
            // the sourced footer: that morning in 2023 (the times, the app, the sirens), and the rule this scene follows
            var real = new[] { "misfire_times", "misfire_app", "misfire_siren" }.Select(id => ctx.Facts.Cite(id)).Where(c => c != null).ToList();
            if (real.Count > 0)
                lines.Add($"<size=18><color=#8fd9cf>그날 실제로는 ▸</color> <color=#94a3b8>{string.Join(" ", real.Select(c => c.Text))} — {string.Join(" · ", real.Select(c => c.Source).Distinct())}</color></size>");
            var rule = ctx.Facts.Cite("alert_levels");
            if (rule != null) lines.Add($"<size=18><color=#8fd9cf>이 장면의 경보는 지금 규정을 따른다 ▸</color> <color=#94a3b8>{rule.Text} — {rule.Source}</color></size>");
            return lines;
        }

        // ---------------------------------------------------------------- 2장: the card after the chapter card

        /// <summary>Played the interlude this run (the 2장 card follows the chapter card only then).</summary>
        public static bool Played(GameState g) => TwentyTwoLogic.PicksOf(g) != null;

        /// <summary>"그날 22분이 남긴 것": that morning beside tonight's alert (once, after the 2장 chapter card).</summary>
        public static async Task AfterCard(StoryContext ctx)
        {
            var g = ctx.G;
            if (!Played(g) || g.Events.Any(e => e.Type == TwentyTwoLogic.AfterEvent)) return;
            var lines = AfterLines(g, id => ctx.Facts.Text(id), id => ctx.Facts.Cite(id)?.Source);
            await Card(ctx, new CardOptions
            {
                Kind = "record", Title = TwentyTwoLogic.AfterTitle, Meta = "D-1 목 아침과 D-day 금 밤", Body = lines,
                Actions = new List<CardAction> { new("ok", "계속", true) },
            });
            GameRules.RecordEvent(g, TwentyTwoLogic.AfterEvent, new JObject());
        }

        /// <summary>The card's lines (pure over the game and the facts, so the tests read them).</summary>
        public static List<string> AfterLines(GameState g, Func<string, string> fact, Func<string, string> source)
        {
            var picks = TwentyTwoLogic.PicksOf(g) ?? new List<string>();
            var lines = new List<string>
            {
                "그날 아침 문자에는 이유도, 어디로 가라는 말도 없었다. 오늘 밤 문자에는 무엇 때문에(미사일 발사), 어디로(지하시설 또는 건물 안)가 들어 있었다.",
                "그날 아침은 경계경보라 사이렌 없이 문자와 방송뿐이었고, 오늘 밤은 공습경보라 사이렌이 1분 동안 울렸다. 사이렌이 다른 것은 경보의 종류가 달라서다.",
            };
            var alert = g.Events.FirstOrDefault(e => e.Type == "alert");
            var arrived = g.Events.FirstOrDefault(e => e.Type == "arrived");
            string tonight = "";
            if (alert != null && arrived != null)
            {
                int a = (int?)alert.Details?["minute"] ?? alert.Minute, b = (int?)arrived.Details?["minute"] ?? arrived.Minute;
                tonight = $" 오늘 밤에는 경보 {Math.Max(0, b - a)}분 만에 대피소에 닿았다.";
            }
            lines.Add(TwentyTwoLogic.FirstLine(picks) + tonight);
            bool morning = picks.Contains("elder"), together = morning && picks.Contains("down");
            string pick = g.Know != null && g.Know.TryGetValue("elderPick", out var p) && p?.Type == JTokenType.String ? (string)p : null;
            string thatMorning = together ? "그날 아침에는 함께 내려갔고" : "그날 아침에는 먼저 문을 두드렸고";
            if (together && pick == "help") lines.Add("304호 어르신: 그날 아침에도, 오늘 밤에도 함께 내려갔다.");
            else if (morning && pick == "help") lines.Add($"304호 어르신: {thatMorning}, 오늘 밤에는 함께 내려갔다.");
            else if (morning && pick == "manager") lines.Add($"304호 어르신: {thatMorning}, 오늘 밤에는 박 소장님께 부탁했다.");
            else if (morning) lines.Add("304호 어르신: 그날 아침에는 먼저 챙겼다. 오늘 밤에는 먼저 내려왔다.");
            else if (pick == "help") lines.Add("304호 어르신: 그날 아침에는 지나쳤지만, 오늘 밤에는 함께 내려갔다.");
            string next = g.Know != null && g.Know.TryGetValue(TwentyTwoLogic.NextKnow, out var n) && n?.Type == JTokenType.String ? (string)n : null;
            if (next == "doubt") lines.Add("\"다음엔 그냥 자야지\" 했던 아침이 있었다. 받는 순간에는 진짜인지 알 수 없었다.");
            else if (next == "check") lines.Add("\"다음에도 먼저 확인하고 준비하자\" — 그 아침의 다짐이 있었다.");
            var fix = fact?.Invoke("alert_text_fix");
            if (!string.IsNullOrEmpty(fix)) lines.Add($"<color=#8fd9cf>그 뒤에 바뀐 것 ▸</color> {fix}");
            var clarify = fact?.Invoke("alert_clarify");
            if (!string.IsNullOrEmpty(clarify)) lines.Add($"<color=#8fd9cf>잘못 발령되면 ▸</color> {clarify}");
            var levels = fact?.Invoke("alert_levels");
            if (!string.IsNullOrEmpty(levels)) lines.Add($"<color=#8fd9cf>경보 소리 ▸</color> {levels}");
            var src = new[] { "alert_text_fix", "alert_clarify", "alert_levels" }.Select(id => source?.Invoke(id)).Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList();
            if (src.Count > 0) lines.Add($"<size=18><color=#94a3b8>출처: {string.Join(" · ", src)}</color></size>");
            return lines;
        }
    }
}
