// Staging of the town chapters' read-and-choose stretches (scenes-town), so they play as held shots with bodies in them
// instead of talk boxes over a still room:
//   4장 crossroads (Evac.Crossroads): the ledger at 정민's desk, the rumour on his phone, 서연's memo in the door gap, the
//       memo board at 303, then 박 소장 at his window and 서연 at her door as the two voices, and the stay/move pick made in
//       the corridor between the home door and the stairs, answered by 정민 with his backpack walking that way.
//   3장 dark store (Endure.StoreEvening, Neighbors): a slow look across the counter at the note, the shelf, 102동 주민 as a
//       body (her phone for the post, talking, pointing for the barter), the battery test as a pick-up and a warm light
//       that yellows; the knock at night on 302's door.
//   Fires (Evac.StayAndSmoke, Evac.MoveAndFire): the front door held in frame while the smoke-night picks are made, 박 소장
//       at the door afterwards; the burning corner held behind 정민's shoulder for fight/retreat, the shelter guide with
//       the burnt corner behind him for the report.
// Every member goes through Stage: under FakeStoryHost nothing here is called, waited or recorded, so the chapters' host
// calls (talks, cards, captions, toasts, events) are the same staged or plain. No line here carries safety content: the
// two staged lines are the card's own quotes of 박 소장 and 서연. Story frame: x east, y up, z south; yaw 0 north, +left.
using System;
using System.Threading.Tasks;

namespace AiOn.Story
{
    public static class TownStaging
    {
        const double North = 0, South = Math.PI, East = -Math.PI / 2, West = Math.PI / 2;

        // ================================================================== places (point ids of the level data)

        // apartment: 3F corridor floor y 5.6 (z -1.78 .. -0.12 between its walls), 302호 floor y 5.75 (entry 5.6), lobby y 0
        static StageRef HomeDesk => StageRef.Of("homeDesk");
        static StageRef HomeSpawn => StageRef.Of("spawn:home");
        static StageRef HomeExit => StageRef.Of("homeExitDoor");
        static StageRef HomeDoor => StageRef.Of("homeDoor");
        static StageRef HomeWindow => StageRef.Of("homeWindow");
        static StageRef Door303 => StageRef.Of("seoyeonDoor");
        static StageRef Window => StageRef.Of("managerWindow");
        static StageRef Stairs => StageRef.Of("stairs3F");
        // store: floor y 0, ceiling 2.9; the counter runs north-south at x 2.6 .. 3.3, the customer stands at storeCounter
        static StageRef Counter => StageRef.Of("storeCounter");
        static StageRef Rack => StageRef.Of("storeRack");
        static StageRef StoreDoor => StageRef.Of("storeExit");
        // shelter: floor y 0; the burning corner is Cutscenes.ShelterFire
        static StageRef Spot => StageRef.Of("spawn:spot");
        static StageRef Fire => StageRef.At(Cutscenes.ShelterFire.x, 1.3, Cutscenes.ShelterFire.z);

        /// <summary>Where 정민 stands with his backpack in the corridor for the stay/move pick (between 302 and the stairs).</summary>
        public static StageRef CrossingAt => HomeDoor.World(2.875, 0, -0.45);
        /// <summary>The way home (in front of 302's door) and the way out (in front of the stairs door), on the corridor floor.</summary>
        public static StageRef HomeWay => HomeDoor.World(0.3, 0, -0.35);
        public static StageRef OutWay => Stairs.World(0, 0, -0.35);
        /// <summary>서연 in 303's open doorway, on the corridor side (the block behind the door frame stays behind her).</summary>
        public static StageRef SeoyeonAt => Door303.World(0, 0, 0.25);
        /// <summary>102동 주민 in the store: between the counter and the door, facing 정민 at the counter.</summary>
        public static StageRef NeighbourAt => Counter.World(-0.55, 0, 1.75);
        /// <summary>
        /// Where the guide stands for the report, and where 정민 answers from: the burnt corner straight behind the guide from
        /// the camera. Taken from the fire's place (Cutscenes.ShelterFire), so they move with it.
        /// </summary>
        public static StageRef GuideAt => StageRef.At(FireX + GuideDx, 0, FireZ + GuideDz);
        public static StageRef ReportFrom => StageRef.At(FireX + FromDx, 0, FireZ + FromDz);
        static double FireX => Cutscenes.ShelterFire.x;
        static double FireZ => Cutscenes.ShelterFire.z;
        const double GuideDx = 8.2, GuideDz = 4.8, FromDx = 9.6, FromDz = 6.2;
        /// <summary>Between the way home and the way out, at chest height over the corridor: where the stay/move chips hang.</summary>
        public static StageRef CrossingChips => HomeDoor.World(3.1, 1.45, -0.4);

        // ================================================================== shots (static fields: StageShots.Discover and StageQa find them)

        // ---- 4장 crossroads, apartment
        public static readonly StageShot Ledger = new StageShot("evac.cross.ledger", "apartment")
            .From(HomeDesk.World(-0.25, 1.3, 0.4)).Look(HomeDesk.World(-0.45, 0.77, -0.57)).Lens(44).Pushed(dolly: 0.15, seconds: 9)
            .Shows("정민's desk from his chair: the day ledger's picks as paper notes on the desk");
        public static readonly StageShot Phone = new StageShot("evac.cross.phone", "apartment")
            .From(HomeSpawn.World(-0.55, 1.7, -1.05)).Look(HomeSpawn.World(0.05, 1.15, 0.35)).Lens(44).Pushed(dolly: 0.12, seconds: 8)
            .Shows("over 정민's right shoulder in the living room: the phone in his hands, the chat post beside it");
        public static readonly StageShot Memo = new StageShot("evac.cross.memo", "apartment")
            .From(HomeExit.World(-0.5, 1.5, 1.6)).Look(HomeExit.World(0.075, 0.95, -0.42)).Lens(36).Pushed(dolly: 0.2, seconds: 7)
            .Shows("302's front door from the entry: 서연's note in the gap by the handle");
        public static readonly StageShot Board = new StageShot("evac.cross.board", "apartment")
            .From(Door303.World(-1.875, 1.55, -0.7)).Look(Door303.World(0, 1.35, 0.57)).Lens(36).Pushed(dolly: 0.3, seconds: 8)
            .Shows("the 3F corridor: 303's door and the memo board on it, lit from the corridor");
        public static readonly StageShot Manager = new StageShot("evac.cross.manager", "apartment")
            .From(Window.World(-1.8, 1.6, 1.1)).Look(Window.World(0.2, 1.5, -0.5)).Lens(34).Pushed(dolly: 0.2, seconds: 6)
            .Shows("the lobby: 박 소장 by his office window, saying he stays");
        public static readonly StageShot Seoyeon = new StageShot("evac.cross.seoyeon", "apartment")
            .From(Door303.World(-1.175, 1.55, -0.65)).Look(SeoyeonAt.Up(1.5)).Lens(36).Pushed(dolly: 0.2, seconds: 6)
            .Need("seoyeonDoor", "open").Shows("303's open door, 서연 in it, saying she asked for a ride");
        public static readonly StageShot Crossing = new StageShot("evac.cross.choice", "apartment")
            .From(HomeDoor.World(-2.125, 1.55, -0.4)).Look(HomeDoor.World(5.775, 1.15, -0.15)).Lens(46).Tripod()
            .Need("seoyeonDoor", "open")
            .Shows("down the 3F corridor from behind 302's door: home near on the right, the stairs further on, 정민 with his backpack between");

        // ---- 4장 the smoke night (stay), apartment
        public static readonly StageShot SmokeDoor = new StageShot("evac.smoke.door", "apartment")
            .From(HomeExit.World(-0.475, 1.6, 2.4)).Look(HomeExit.World(0, 1.05, -0.45)).Lens(40).Pushed(dolly: 0.4, seconds: 12, ease: "inout")
            .Shows("302's front door from the dark hall, the corridor's smoke behind it");
        public static readonly StageShot SmokeHandle = new StageShot("evac.smoke.handle", "apartment")
            .From(HomeExit.World(0.575, 1.3, 0.25)).Look(HomeExit.World(0.025, 0.95, -0.44)).Lens(42).Tripod()
            .Shows("the front door's handle, close");
        public static readonly StageShot SmokeWindow = new StageShot("evac.smoke.window", "apartment")
            .From(HomeWindow.World(1.2, 1.45, -2.15)).Look(HomeWindow.World(0, 1.15, 0)).Lens(40)
            .Shows("the living-room window over the blacked-out town");
        public static readonly StageShot Rounds = new StageShot("evac.smoke.rounds", "apartment")
            .From(HomeDoor.World(0.275, 1.55, -0.05)).Look(HomeDoor.World(1.9, 1.5, -0.45)).Lens(40)
            .Shows("the corridor outside 302: 박 소장 with a flashlight, asking to walk the rounds");

        // ---- 4장 the shelter fire (move), shelter
        public static readonly StageShot FireChoice = new StageShot("evac.shelter.fire", "shelter")
            .From(Spot.World(0.98, 1.7, 0.21)).Look(Fire).Lens(30).Pushed(dolly: 0.6, seconds: 10)
            .Shows("over 정민's shoulder from his mat: the burning boxes in the corner, the extinguisher on the pillar beside them");
        public static readonly StageShot Report = new StageShot("evac.shelter.report", "shelter")
            .From(StageRef.At(FireX + 9.5, 1.62, FireZ + 6.13)).Look(GuideAt.Up(1.5)).Lens(40).Pushed(dolly: 0.15, seconds: 10)
            .Shows("the shelter guide asking what happened, the burnt corner behind him");

        // ---- 3장 the dark store, store
        public static readonly StageShot StoreNote = new StageShot("endure.store.counter", "store")
            .From(Counter.World(-0.75, 1.62, 1.4)).Look(Counter.World(0.85, 0.98, 0.05)).Lens(40).Pushed(dolly: 0.45, truck: 0.25, seconds: 10, ease: "inout")
            .Shows("a slow look across the empty counter to the hand-written note under the emergency light");
        public static readonly StageShot StoreShelf = new StageShot("endure.store.shelf", "store")
            .From(Rack.World(-0.95, 1.55, 1.2)).Look(Rack.World(0.15, 1.0, 0)).Lens(40).Pushed(dolly: 0.15, seconds: 8)
            .Shows("the battery rack by the counter and the cash box");
        public static readonly StageShot StoreNeighbour = new StageShot("endure.store.neighbour", "store")
            .From(Counter.World(0.15, 1.6, 0.3)).Look(NeighbourAt.Up(1.5)).Lens(38).Pushed(dolly: 0.1, seconds: 10)
            .Shows("102동 주민 from 정민's place at the counter, the dark shop front behind her");
        public static readonly StageShot StoreClose = new StageShot("endure.store.close", "store")
            .From(Counter.World(0.05, 1.58, 0.7)).Look(NeighbourAt.Up(1.45)).Lens(32)
            .Shows("102동 주민, closer, offering the battery pack");
        public static readonly StageShot StoreTest = new StageShot("endure.store.test", "store")
            .From(Counter.World(-2.05, 1.6, 1.55)).Look(Counter.World(-0.25, 1.2, 0.85)).Lens(44)
            .Shows("both of them from the aisle: 정민 tries the pack in his flashlight");
        public static readonly StageShot StoreLeave = new StageShot("endure.store.exit", "store")
            .From(StoreDoor.World(1.7, 1.6, -2.25)).Look(StoreDoor.World(0, 1.5, 0.45)).Lens(40)
            .Shows("the shop front from the counter: the half-open shutter");

        static string Level(StoryContext ctx)
        {
            try { return ctx?.Engine?.LevelId; } catch (Exception) { return null; }
        }

        /// <summary>The player plays 정민 seated (휠체어 profile): no standing, walking stand-in of him, and no walk to the stairs.</summary>
        public static bool Seated(StoryContext ctx) => ctx?.Settings != null && ctx.Settings.Profile == "wheelchair";

        /// <summary>정민's stand-in, or the dummy when he is played seated (a standing body would contradict the player's own).</summary>
        static StageActor Self(StoryContext ctx, StageRef at, double yaw, string anim = "idle") =>
            Seated(ctx) ? StageActor.None : Stage.Actor(ctx, "jeongmin", at, yaw, anim, "self");

        static StageActor SelfFacing(StoryContext ctx, StageRef at, StageRef toward, string anim = "idle") =>
            Seated(ctx) ? StageActor.None : Stage.ActorFacing(ctx, "jeongmin", at, toward, anim, "self");

        /// <summary>The mouth moves for about as long as the line takes to say (a staged line, or a talk the host does not lip-sync).</summary>
        public static void Lip(StageActor who, string line) => who?.Speak(StageMath.SpokenSeconds(null, line));

        // ================================================================== 4장 crossroads

        /// <summary>The day ledger at 정민's desk (apartment) or on his mat (shelter): the picks drawn as paper notes. Dispose after the ledger.</summary>
        public static IDisposable LedgerDesk(StoryContext ctx)
        {
            string level = Level(ctx);
            if (level != "apartment" && level != "shelter") return Stage.Moment(ctx, null); // out in town: the plain ledger
            if (level == "shelter")
            {
                var mat = Stage.Moment(ctx, LedgerMat, new StagePresent("paper", StageRef.Of("spot").Up(0.4), "right"));
                Stage.Light(ctx, StageRef.Of("spot").World(0.4, 1.4, 0.6), 1.6, "#ffe2b8", 3);
                return mat;
            }
            var m = Stage.Moment(ctx, Ledger, new StagePresent("paper", HomeDesk.World(-0.45, 0.8, -0.57), "right"));
            Stage.StandAt(ctx, HomeDesk.World(-0.4, 0, 0.25), North);
            Stage.Light(ctx, HomeDesk.World(-0.1, 1.45, -0.3), 2.2, "#ffd9a8", 3); // the desk lamp's battery light
            return m;
        }

        public static readonly StageShot LedgerMat = new StageShot("evac.ledger.mat", "shelter")
            .From(StageRef.Of("spot").World(0.7, 1.2, 1.0)).Look(StageRef.Of("spot").World(-0.1, 0.15, -0.3)).Lens(46).Pushed(dolly: 0.12, seconds: 8)
            .Shows("정민's mat in the shelter, seen as he sits on it: the ledger beside his bag");

        /// <summary>
        /// 정민 on his phone in the living room (a chat post, a text), his backpack on when packed. phoneOn false: the word
        /// comes by mouth from the corridor, so the front door from the entry, on the plain plate. Dispose after the talks.
        /// </summary>
        public static IDisposable PhoneMoment(StoryContext ctx, bool phoneOn, bool packed = false)
        {
            if (!phoneOn)
            {
                var door = Stage.Moment(ctx, Memo, new StagePresent(null, HomeExit.World(0.075, 1.1, -0.42), "left"));
                Stage.StandAt(ctx, HomeExit.World(-0.425, 0, 1.3), North);
                Stage.Light(ctx, HomeExit.World(-0.2, 1.8, 0.3), 1.2, "#e6ecf5", 3);
                return door;
            }
            var m = Stage.Moment(ctx, Phone, new StagePresent("phone", HomeSpawn.World(0.05, 1.2, 0.4), "right"));
            Stage.StandAt(ctx, HomeSpawn, South);
            var me = Self(ctx, HomeSpawn, South, "phone");
            if (packed) me.Prop("backpack");
            Stage.Light(ctx, HomeSpawn.World(0.05, 1.3, 0.55), 1.2, "#bcd4ff", 2); // the screen's glow
            return m;
        }

        /// <summary>서연's memo in the front-door gap, from the entry. Dispose after the talk.</summary>
        public static IDisposable DoorMemo(StoryContext ctx)
        {
            var m = Stage.Moment(ctx, Memo, new StagePresent("paper", HomeExit.World(0.075, 0.95, -0.42), "left"));
            Stage.Light(ctx, HomeExit.World(-0.2, 1.8, 0.3), 2.6, "#fff1d6", 3.5);
            return m;
        }

        /// <summary>The memo board on 303's door, 정민 in front of it. Dispose after the reaction.</summary>
        public static IDisposable MemoBoard(StoryContext ctx)
        {
            var m = Stage.Moment(ctx, Board, new StagePresent("paper", Door303.World(0, 1.35, 0.57), "left"));
            Stage.StandAt(ctx, Door303.World(-0.35, 0, -0.45), South);
            Stage.Light(ctx, Door303.World(-0.4, 2.1, -0.6), 2.4, "#ffe6bf", 3.5);
            return m;
        }

        /// <summary>The memo board's pick: writing on it draws the eye in, reading only lets it go.</summary>
        public static Task MemoBoardPick(StoryContext ctx, string reply) => Stage.React(ctx, reply, new StageReactions
        {
            ["add"] = b => b.Push(0.25, 1.2).For(1.1),
            ["*"] = b => b.For(0.6),
        });

        /// <summary>
        /// Before the stay/move card: 박 소장 at his window and 서연 at her door say where they stand (the card's own quotes),
        /// then the corridor between home and the stairs with 정민 and his backpack in it. Returns the moment (dispose after
        /// CrossroadsPick) and 정민's body.
        /// </summary>
        public static async Task<(IDisposable moment, StageActor walker)> CrossroadsVoices(StoryContext ctx)
        {
            const string managerLine = "저는 남아서 건물 봐야죠.", seoyeonLine = "저는 주민센터에 이동 지원을 신청해 뒀어요.";
            var m = Stage.Moment(ctx, Manager);
            // he says it past the lens, to someone just beside the camera (정민 is not in this shot)
            var manager = Stage.Npc(ctx, "manager").MoveTo(Window.World(0.2, 0, -0.5), West).Show().Anim("talk").LookAt(Window.World(-1.5, 1.6, 0.5));
            Stage.Light(ctx, Window.World(-0.4, 2.0, 0.3), 2.2, "#f2e6d2", 4);
            Lip(manager, managerLine);
            await Stage.Line(ctx, "박영수 소장", managerLine);
            manager.Anim("idle");
            Stage.Cut(ctx, Seoyeon);
            var seoyeon = Stage.Npc(ctx, "seoyeon").MoveTo(SeoyeonAt, North).Show().Anim("talk").LookAt(Door303.World(-0.85, 1.55, -0.95));
            Stage.Light(ctx, Door303.World(-0.3, 2.1, -0.5), 2.4, "#ffe2b0", 4);
            Lip(seoyeon, seoyeonLine);
            await Stage.Line(ctx, "오서연", seoyeonLine);
            Stage.Cut(ctx, Crossing);
            var me = Self(ctx, CrossingAt, South).Prop("backpack");
            seoyeon.Anim("idle").LookAt(me.Real ? me.Head : CrossingAt.Up(1.3));
            Stage.Light(ctx, HomeDoor.World(2.9, 2.2, -0.5), 2.2, "#dfe8f2", 6);
            // the chips hang over the corridor between the two ways (home near on the right, the stairs further on), on
            // whichever side has more room; one anchor per card is all the presentation takes
            Stage.Present(ctx, null, CrossingChips, null);
            await Stage.Beat(ctx, 0.5);
            return (m, me);
        }

        /// <summary>
        /// The stay/move pick answered: 정민 turns and walks toward the home door, or away toward the stairs. Played seated
        /// there is no body: the home door warms up for stay, the shot leans down the corridor for move.
        /// </summary>
        public static async Task CrossroadsPick(StoryContext ctx, StageActor me, string stayMove)
        {
            bool stay = stayMove != "move";
            if (me == null || !me.Real)
            {
                await Stage.React(ctx, b => (stay ? b.Light(HomeWay.Up(1.9), 1.6, "#ffe2b8", 3, 1) : b.Push(0.45, 1.3)).For(1.2));
                return;
            }
            await Stage.React(ctx, b => b.Do(() =>
            {
                me.Face(stay ? HomeWay : OutWay, 0.3);
                _ = stay ? me.WalkTo(1.15, HomeWay) : me.WalkTo(1.15, OutWay, Stairs);
            }).For(1.5));
            await Stage.Beat(ctx, 1.3);
        }

        // ================================================================== 4장 the smoke night

        /// <summary>The front door held in frame from the dark hall, 정민 standing before it. Dispose when the smoke is over.</summary>
        public static IDisposable SmokeNight(StoryContext ctx, out StageActor me)
        {
            var m = Stage.Moment(ctx, SmokeDoor, new StagePresent("night", HomeExit.World(0, 1.1, -0.45), "right"));
            Stage.StandAt(ctx, HomeExit.World(-0.475, 0, 1.3), North);
            me = Self(ctx, HomeExit.World(-0.475, 0, 0.35), North);
            Stage.Light(ctx, HomeExit.World(-0.2, 1.9, 1.6), 1.1, "#9fb4d8", 4);   // what little night comes in
            Stage.Focus(ctx, HomeExit.World(0, 1.05, -0.45), 2.4);
            return m;
        }

        /// <summary>
        /// After a pick at the door: 정민 reaches out to the handle as the shot closes on it, the window for staying in, the
        /// door pushed on for the rest.
        /// </summary>
        public static Task SmokePick(StoryContext ctx, StageActor me, string pick) => Stage.React(ctx, pick, new StageReactions
        {
            ["handle"] = b => b.Face(me, HomeExit).Clip(me, "pickup").Cut(SmokeHandle, 0.5).Focus(HomeExit.World(0.025, 0.95, -0.44), 2.0).For(0.9),
            ["stay"] = b => b.Face(me, HomeWindow).Cut(SmokeWindow, 0.6).Focus(null).For(1.2),
            ["*"] = b => b.Push(0.3, 1.0).For(0.8),
        });

        /// <summary>Back on the door after the handle's close-up (the next pick at the door), 정민 standing again.</summary>
        public static void SmokeBack(StoryContext ctx, StageActor me = null)
        {
            me?.Anim("idle");
            Stage.Cut(ctx, SmokeDoor, 0.6);
            Stage.Focus(ctx, HomeExit.World(0, 1.05, -0.45), 2.4);
        }

        /// <summary>박 소장 at 302's door after the fire, a flashlight in his hand. Dispose after his talks.</summary>
        public static IDisposable RoundsAtDoor(StoryContext ctx, out StageActor manager)
        {
            var m = Stage.Moment(ctx, Rounds, new StagePresent("night", HomeDoor.World(1.9, 1.6, -0.45), "left"));
            Stage.StandAt(ctx, HomeDoor.World(0, 0, -0.1), East);
            manager = Stage.Npc(ctx, "manager").MoveTo(HomeDoor.World(1.9, 0, -0.45), West).Show().Anim("talk").Prop("flashlight").LookAt("player");
            Stage.Light(ctx, HomeDoor.World(1.7, 1.2, -0.6), 1.8, "#ffd89a", 3);
            return m;
        }

        // ================================================================== 4장 the shelter fire

        /// <summary>
        /// The burning corner held behind 정민's shoulder while he chooses. Dispose before the extinguisher starts. The player
        /// is not moved: Evac.MoveAndFire has just turned him to the fire where he stands.
        /// </summary>
        public static IDisposable ShelterFire(StoryContext ctx, out StageActor me)
        {
            var m = Stage.Moment(ctx, FireChoice, new StagePresent(null, Fire, "right"));
            me = SelfFacing(ctx, Spot, Fire);
            Stage.Focus(ctx, Fire, 4);
            return m;
        }

        /// <summary>fight: the shot closes in on the fire; retreat: 정민 turns away toward the stairs (entrance A).</summary>
        public static Task ShelterFirePick(StoryContext ctx, StageActor me, string pick) => Stage.React(ctx, pick, new StageReactions
        {
            ["fight"] = b => b.Push(0.8, 1.4).For(1.2),
            ["*"] = b => b.Face(me, StageRef.Of("fromStairs")).Focus(me.Ref).For(1.2),
        });

        /// <summary>The guide asks what happened, the burnt corner behind him. Dispose after the talks.</summary>
        public static IDisposable ShelterReport(StoryContext ctx, out StageActor guide)
        {
            var m = Stage.Moment(ctx, Report, new StagePresent(null, GuideAt.Up(1.6), "right"));
            Stage.StandAt(ctx, ReportFrom, StageMath.YawToward(FireX + FromDx, FireZ + FromDz, FireX + GuideDx, FireZ + GuideDz));
            // the level's shelterManager is not the body TalkFacing lip-syncs for '대피소 관리자': Evac moves his mouth (Lip)
            guide = Stage.Npc(ctx, "shelterManager").MoveTo(GuideAt, StageMath.YawToward(FireX + GuideDx, FireZ + GuideDz, FireX + FromDx, FireZ + FromDz))
                .Show().Anim("talk").LookAt("player");
            Stage.Focus(ctx, GuideAt.Up(1.5), 2.8);
            return m;
        }

        /// <summary>A plain answer is taken with a nod; a vague one has him look over at the corner himself.</summary>
        public static Task ShelterReportPick(StoryContext ctx, StageActor guide, string report) => Stage.React(ctx, report, new StageReactions
        {
            ["precise"] = b => b.Nod(guide).For(0.9),
            ["*"] = b => b.LookAt(guide, Fire).For(1.1),
        });

        // ================================================================== 3장 the dark store

        /// <summary>
        /// The store visit, as held shots with breaks: the note and the shelf, 102동 주민 walking up for the rumour, out of the
        /// held shot for a screen of its own (the radio, the rumour anatomy, the fact card: the player's view and the HUD come
        /// back), then back on her standing at the counter for the barter and the way out. Under FakeStoryHost every member
        /// does nothing and Neighbour is the dummy. Dispose when 정민 leaves the store.
        /// </summary>
        public sealed class StoreVisit : IDisposable
        {
            readonly StoryContext _ctx;
            IDisposable _moment;
            bool _met, _away;

            internal StoreVisit(StoryContext ctx, IDisposable moment) { _ctx = ctx; _moment = moment; }

            /// <summary>102동 주민's body while a store shot is held; the dummy before she comes in, while out of the shot, or unstaged.</summary>
            public StageActor Neighbour { get; private set; } = StageActor.None;

            /// <summary>
            /// She comes in from the door and up to the counter: waited for (at most 1.8 s), so the pose the talk gives her
            /// is not overwritten when her walk ends. Complete at once when nothing is staged.
            /// </summary>
            public async Task<StageActor> Meet()
            {
                if (_away) return Back();
                var who = Stage.ActorFacing(_ctx, "crowd2", StoreDoor.World(0, 0, -0.25), Counter, "idle", "neighbour");
                Stage.Cut(_ctx, StoreNeighbour, 0.7);
                Stage.Focus(_ctx, NeighbourAt.Up(1.5), 2.8);
                Stage.EndPresent(_ctx);
                Stage.Present(_ctx, null, NeighbourAt.Up(1.6), "right");
                await Task.WhenAny(who.WalkTo(1.0, NeighbourAt), Stage.Beat(_ctx, 1.8));
                who.LookAt("player");
                Neighbour = who; _met = true;
                return who;
            }

            /// <summary>Out of the held shot before a screen of its own; Back (or the next Barter / StoreExit) returns to her.</summary>
            public void StepOut()
            {
                if (_away) return;
                _away = true;
                Neighbour = StageActor.None;
                var m = _moment; _moment = null;
                m?.Dispose();
            }

            /// <summary>
            /// Back on 102동 주민 at the counter after StepOut, on shot (the neighbour shot when null): she is standing there
            /// already, no walk. Her body as it is when the visit never stepped out.
            /// </summary>
            public StageActor Back(StageShot shot = null)
            {
                if (!_away) return Neighbour;
                _away = false;
                _moment = Stage.Moment(_ctx, shot ?? StoreNeighbour, new StagePresent(null, NeighbourAt.Up(1.6), "right"));
                Stage.StandAt(_ctx, Counter, South);
                Stage.Light(_ctx, Counter.World(0.6, 2.2, 0.6), 1.8, "#d8e6ff", 5);   // the emergency light
                Stage.Focus(_ctx, NeighbourAt.Up(1.5), 2.8);
                Neighbour = _met ? Stage.ActorFacing(_ctx, "crowd2", NeighbourAt, Counter, "idle", "neighbour").LookAt("player") : StageActor.None;
                return Neighbour;
            }

            public void Dispose()
            {
                Neighbour = StageActor.None;
                var m = _moment; _moment = null;
                m?.Dispose();
            }
        }

        /// <summary>The note on the counter, under the emergency light: the start of the visit. Dispose when 정민 leaves the store.</summary>
        public static StoreVisit Store(StoryContext ctx)
        {
            var m = Stage.Moment(ctx, StoreNote, new StagePresent("paper", Counter.World(0.85, 1.0, 0.05), "left"));
            Stage.StandAt(ctx, Counter, South);
            Stage.Light(ctx, Counter.World(0.6, 2.2, 0.6), 1.8, "#d8e6ff", 5);   // the emergency light
            Stage.Focus(ctx, Counter.World(0.85, 0.98, 0.05), 2.4);
            return new StoreVisit(ctx, m);
        }

        /// <summary>The shelf with the batteries and the cash box beside the counter.</summary>
        public static void StoreGoods(StoryContext ctx)
        {
            Stage.Cut(ctx, StoreShelf, 0.8);
            Stage.Focus(ctx, Rack.World(0.15, 1.0, 0), 2.8);
            Stage.EndPresent(ctx);
            Stage.Present(ctx, null, Rack.World(0.15, 1.1, 0), "left");
        }

        /// <summary>The barter offer, closer on her (back in the held shot first when the visit stepped out).</summary>
        public static StageActor StoreOffer(StoryContext ctx, StoreVisit visit)
        {
            var nb = visit?.Back(StoreClose) ?? StageActor.None;
            Stage.Cut(ctx, StoreClose, 0.6);
            nb.Anim("point").LookAt("player");
            return nb;
        }

        /// <summary>
        /// The battery test: 정민 takes the pack into his flashlight, the beam comes on warm, then yellows and fades (what the
        /// talk after it says). Then back on her. Played seated there is no body of 정민: the beam alone.
        /// </summary>
        public static async Task BatteryTest(StoryContext ctx, StageActor neighbour)
        {
            if (!Stage.Staged(ctx) || !Stage.Active(ctx)) return; // only inside the store's held shot (never a body in the player's own view)
            Stage.Cut(ctx, StoreTest);
            var me = SelfFacing(ctx, Counter, NeighbourAt).Prop("flashlight");
            neighbour?.Anim("idle").LookAt(me.Real ? me.Head : Counter.Up(1.2));
            me.Clip("pickup");
            await Stage.Beat(ctx, 0.8);
            var beam = me.At(0, 1.15, 0.45) ?? Counter.World(-0.2, 1.15, 0.4);
            Stage.Light(ctx, beam, 3.2, "#ffe7b0", 3, 1, 0.25);
            await Stage.Beat(ctx, 0.9);
            Stage.Light(ctx, beam, 0.7, "#d9a650", 2.2, 1, 1.6);
            await Stage.Beat(ctx, 1.4);
        }

        /// <summary>On the way out: the shop front and its half-open shutter, 102동 주민 by the door.</summary>
        public static void StoreExit(StoryContext ctx, StoreVisit visit)
        {
            var nb = visit?.Back(StoreLeave) ?? StageActor.None;
            nb.Anim("idle").Face(StoreDoor);
            Stage.Cut(ctx, StoreLeave, 0.8);
            Stage.Focus(ctx, null);
            Stage.EndPresent(ctx);
            Stage.Present(ctx, null, StoreDoor.World(0, 1.6, 0.45), "right");
        }

        // ================================================================== 3장 the knock at night

        /// <summary>A voice behind 302's door at night, the door held from the dark hall, 정민 before it. Dispose after the answer.</summary>
        public static IDisposable Knock(StoryContext ctx, out StageActor me)
        {
            var m = Stage.Moment(ctx, SmokeDoor, new StagePresent("night", HomeExit.World(0, 1.1, -0.45), "right"));
            Stage.StandAt(ctx, HomeExit.World(-0.475, 0, 1.3), North);
            me = Self(ctx, HomeExit.World(-0.475, 0, 0.35), North);
            Stage.Light(ctx, HomeExit.World(-0.2, 1.9, 1.6), 1.0, "#9fb4d8", 4);
            Stage.Focus(ctx, HomeExit.World(0, 1.05, -0.45), 2.4);
            return m;
        }

        /// <summary>give: 정민 reaches to the door as it opens a little and the corridor's light comes through; info: the door pushed on.</summary>
        public static Task KnockPick(StoryContext ctx, StageActor me, string pick) => Stage.React(ctx, pick, new StageReactions
        {
            ["give"] = b => b.Face(me, HomeExit).Clip(me, "pickup").Cut(SmokeHandle, 0.5).Light(HomeExit.World(0.1, 1.2, -0.2), 1.2, "#ffd9a0", 2, 1).For(1.0),
            ["info"] = b => b.Push(0.3, 1.2).For(0.9),
            ["*"] = b => b.For(0.8),
        });
    }
}
