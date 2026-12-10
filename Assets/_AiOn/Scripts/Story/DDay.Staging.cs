// 2장 staging (Stage, Story/Staging: every call a no-op under FakeStoryHost, so no recorded call changes). The other half
// of DDay (DDay.cs holds the story).
//
// The blackout menu in the dark flat: the choice over the living room, the pick answered by a cut to its place (the
// radio, the phone, the window, the front door, the candle on the table) and a light change. The shelter's two texts:
// over 서연 and 정민 by their mats, a reaction to each. Places are the apartment's and shelter's points.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AiOn.Game;
using Newtonsoft.Json.Linq;

namespace AiOn.Story
{
    public static partial class DDay
    {
        /// <summary>Where 정민 stands in the dark living room for the blackout menu (facing south, the window ahead).</summary>
        public static readonly StageRef BlackoutSpot = StageRef.Of("homeRadio").World(-1.09, 0, -0.92);
        static readonly StageRef DarkHands = BlackoutSpot.Faced(Math.PI).Local(0, 1.15, 0.35);
        static readonly StageRef Moon = StageRef.Of("homeWindow").World(0, 1.6, -0.5);
        static readonly StageRef UnderDoor = StageRef.Of("homeExitDoor").World(0, 0.3, 0.25); // the exit sign's green under the door
        static readonly StageRef CandleFlame = StageRef.Of("homeRadio").World(0.04, 0.6, 0);
        /// <summary>The shelter's way out for 서연: 출입구 C, the ramp (she came in by it; the stairs do not suit her walker).</summary>
        public static readonly StageRef SeoyeonWayOut = StageRef.Of("fromAccess");

        public static readonly StageShot BlackoutRoom = StageShots.Register(new StageShot("dday.blackout.room", "apartment")
            .From(StageRef.Of("homeRadio").World(-0.1, 1.45, -2.2)).Look(StageRef.Of("homeWindow").Up(1.0)).Lens(50)
            .Pushed(dolly: 0.35, seconds: 10).Shows("the dark living room from the hall: 정민's back, the table with the radio, the moonlit window"));
        public static readonly StageShot BlackoutPhone = StageShots.Register(new StageShot("dday.blackout.phone", "apartment")
            .From(BlackoutSpot.Faced(Math.PI).Local(0.5, 1.6, -1.0)).Look(DarkHands).Lens(28)
            .Shows("over 정민's shoulder in the dark: the phone's screen lighting his hands"));
        public static readonly StageShot BlackoutRadio = StageShots.Register(new StageShot("dday.blackout.radio", "apartment")
            .From(StageRef.Of("homeRadio").World(-1.05, 1.5, 1.15)).Look(StageRef.Of("homeRadio").Up(0.45)).Lens(36)
            .Shows("the radio on the living-room table, its dial glowing"));
        public static readonly StageShot BlackoutWindow = StageShots.Register(new StageShot("dday.blackout.window", "apartment")
            .From(StageRef.Of("homeWindow").World(1.2, 1.5, -2.6)).Look(StageRef.Of("homeWindow").Up(1.2)).Lens(40)
            .Pushed(dolly: 0.3, seconds: 7).Shows("the window onto a dark 연무동, a few phone lights across the way"));
        public static readonly StageShot BlackoutDoor = StageShots.Register(new StageShot("dday.blackout.door", "apartment")
            .From(StageRef.Of("homeExitDoor").World(-0.475, 1.6, 2.5)).Look(StageRef.Of("homeExitDoor").Up(1.1)).Lens(42)
            .Shows("the front door in the dark, a green line of the corridor's exit sign under it"));
        // the candle is drawn lit at the cut (the story records candles=lit right after, so it stays when the hold ends)
        public static readonly StageShot BlackoutCandle = StageShots.Register(new StageShot("dday.blackout.candle", "apartment")
            .From(StageRef.Of("homeRadio").World(0.9, 1.4, -1.0)).Look(CandleFlame.Up(-0.05)).Lens(34).Need("candles", "lit")
            .Shows("the candle on the living-room table catching, warm light on the radio beside it"));
        public static readonly StageShot ShelterMat = StageShots.Register(new StageShot("dday.shelter.mat", "shelter")
            .From(StageRef.Of("npc:seoyeon").World(1.7, 1.5, 1.8)).Look(StageRef.Of("npc:seoyeon").World(-0.75, 1.1, -0.25)).Lens(38)
            .Pushed(dolly: 0.3, seconds: 9).Shows("서연 and 정민 by their mats in the shelter, phones in hand"));
        public static readonly StageShot ShelterSeoyeon = StageShots.Register(new StageShot("dday.shelter.seoyeon", "shelter")
            .From(StageRef.Of("npc:seoyeon").World(-2.46, 1.55, -0.45)).Look(StageRef.Of("npc:seoyeon").Up(1.35)).Lens(32)
            .Shows("over 정민's shoulder: 서연 looks up from the text"));

        /// <summary>Every staged shot of this chapter (the catalogue has them too).</summary>
        public static readonly StageShot[] StagedShots = { BlackoutRoom, BlackoutPhone, BlackoutRadio, BlackoutWindow, BlackoutDoor, BlackoutCandle, ShelterMat, ShelterSeoyeon };

        /// <summary>The shot a blackout pick cuts to (its place), or null for an id the menu does not offer.</summary>
        public static StageShot BlackoutShotFor(string pick) => pick switch
        {
            "radio" => BlackoutRadio,
            "phone" => BlackoutPhone,
            "window" => BlackoutWindow,
            "hall" => BlackoutDoor,
            "candle" => BlackoutCandle,
            _ => null,
        };

        /// <summary>
        /// What the pick does next plays inside the held shot (the phone screen, the window, the candle). Not the radio
        /// (its own screen or hands-on view) or the hall (the corridor's own camera).
        /// </summary>
        public static bool BlackoutStaysStaged(string pick) => pick is "phone" or "window" or "candle";

        /// <summary>The dark flat for the menu: 정민 at the table, his light source in hand, the moon at the window, a lit candle.</summary>
        static StageActor DarkFlat(StoryContext ctx, string src, bool candleLit)
        {
            Stage.StandAt(ctx, BlackoutSpot, Math.PI);
            var jm = Stage.Actor(ctx, "jeongmin", BlackoutSpot, Math.PI, src == "phone" ? "phone" : "idle", "jmDark");
            if (src == "flashlight") { jm.Prop("flashlight"); Stage.Light(ctx, DarkHands, 2.2, "#fff1d6", 4, 0); }
            else if (src == "phone") Stage.Light(ctx, DarkHands, 1.4, "#bcd4ff", 2.2, 0);
            Stage.Light(ctx, Moon, 1.2, "#8fa6cc", 5, 1);
            if (candleLit) Stage.Light(ctx, CandleFlame, 1.8, "#ffb866", 3, 2);
            return jm;
        }

        static StageReactions BlackoutReactions(StageActor jm) => new StageReactions
        {
            ["radio"] = b => b.Cut(BlackoutRadio).Face(jm, StageRef.Of("homeRadio")).Light(StageRef.Of("homeRadio").Up(0.5), 1.4, "#ffcf8a", 2, 2).For(1.1),
            ["phone"] = b => b.Cut(BlackoutPhone).Anim(jm, "phone").Light(DarkHands, 2.4, "#cfe0ff", 2.2, 0).For(1.0),
            ["window"] = b => b.Cut(BlackoutWindow).Face(jm, StageRef.Of("homeWindow")).Light(Moon, 2.0, "#8fa6cc", 6, 1).For(1.2),
            ["hall"] = b => b.Cut(BlackoutDoor).Light(UnderDoor, 1.2, "#b8f0c4", 2.5, 2).For(1.2),
            ["candle"] = b => b.Cut(BlackoutCandle).Face(jm, StageRef.Of("homeRadio")).Light(CandleFlame, 2.4, "#ffb866", 3.5, 2).For(1.4),
        };

        /// <summary>
        /// 박 소장 during the air-raid alert (final playtest: "관리사무소 아저씨 대피 x" - he stayed behind his office window while
        /// the building emptied). The story has him in the 1F lobby with a torch sending people to the 생활문화센터; told about
        /// 304호 (elderTold) he goes up the stairs for her; when 정민 brought her down himself he takes over at the stair foot
        /// ("여기서부터는 소장님이랑 천천히 갈게요"); after the all-clear he lights the stairs home. Only the level's own npc is
        /// moved (silent under FakeStoryHost: no recorded call changes). Every apartment entry rebuilds him at his window, so
        /// Tick re-poses whenever the level hands back another instance.
        /// </summary>
        public sealed class AlertManager
        {
            /// <summary>On the lobby side of his window (NeighbourStaging.ManagerAt: managerWindow + (0.2, 0, -0.5)).</summary>
            public const double GuideX = 8.6, GuideZ = -4.6;
            /// <summary>The 1F stair foot, just off the stair door, facing the lobby.</summary>
            public const double FootX = 5.6, FootZ = -0.6;
            /// <summary>Up the stairs: across the lobby to the 1F stair door and through it.</summary>
            public static readonly IReadOnlyList<(double x, double z)> UpPath = new List<(double x, double z)> { (6.2, -2.0), (5.0, -0.5), (5.0, 0.8) };
            static readonly IReadOnlyList<(double x, double z)> ToFoot = new List<(double x, double z)> { (6.8, -2.4), (FootX, FootZ) };

            /// <summary>Pure: yaw (0 faces -z) for someone at (x, z) to face (tx, tz).</summary>
            public static double Facing(double x, double z, double tx, double tz) => Math.Atan2(-(tx - x), -(tz - z));

            /// <summary>Pure: (x, z) is in front of a viewer at (px, pz) looking along yaw (a wide cone), or right beside them.</summary>
            public static bool InView(double px, double pz, double yaw, double x, double z)
            {
                double dx = x - px, dz = z - pz, d = Math.Sqrt(dx * dx + dz * dz);
                if (d < 0.6) return true;
                return (-Math.Sin(yaw) * dx - Math.Cos(yaw) * dz) / d > 0.3;
            }

            /// <summary>Pure: where he should be for the story so far: "up" (gone up for 304호), "foot" (with her at the stairs), "guide".</summary>
            public static string Pose(GameState g, IDictionary<string, Dictionary<string, JToken>> states)
            {
                if (g.Knows("elderTold")) return "up";
                var pick = g.Know.TryGetValue("elderPick", out var pk) && pk?.Type == JTokenType.String ? (string)pk : null;
                bool arrived = states != null && states.TryGetValue("apartment", out var apt) && apt.TryGetValue("elder304", out var e) && e?.Type == JTokenType.String && (string)e == "shelter";
                // "go": she set off down on her own ("나는 소장님 올라오면 같이 갈게요"); once she is on the stairs he goes up to meet her
                if (pick == "go" && arrived) return "up";
                return pick == "help" && arrived ? "foot" : "guide";
            }

            /// <summary>
            /// Pure: his window point stays live only while he is at his post, or while he still has his detour to tell
            /// (the window is where the story asks for it). Away (up the stairs, at the stair foot) with nothing left to say,
            /// the window would talk with his voice from an empty office.
            /// </summary>
            public static bool WindowOpen(GameState g, string pose)
            {
                if (pose != "up" && pose != "foot") return true;
                bool contact = g.Rel.TryGetValue("manager", out var mg) && Truthy(mg.Contact);
                return contact && !g.Knows("closureHeard");
            }

            readonly StoryContext _ctx;
            IStoryPerson _p;
            string _pose, _anim;
            bool _goingUp, _upDone;
            Task _walk;
            double _look;

            public AlertManager(StoryContext ctx) { _ctx = ctx; }

            IStoryEngine E => _ctx.Engine;

            /// <summary>The pose he was last given ("guide", "foot", "up"), or null before the first apartment frame.</summary>
            public string Current => _pose;

            /// <summary>Every frame of the alert roam (cheap: the level npc is looked up twice a second).</summary>
            public void Tick(double dt)
            {
                if (E.LevelId != "apartment") { _p = null; _pose = null; return; }
                var p = _p;
                if (p == null || (_look -= dt) <= 0)
                {
                    _look = 0.5;
                    p = E.Npc("manager");
                    if (p == null) { _p = null; return; }
                    if (!ReferenceEquals(p, _p)) { _p = p; _pose = null; _anim = null; _walk = null; _goingUp = false; } // a fresh level: pose him again
                }
                var want = Pose(_ctx.G, _ctx.LevelStates);
                World.SetPointEnabled(E, "managerWindow", WindowOpen(_ctx.G, want == "up" || want == "foot" ? want : _pose));
                if (want == "up")
                {
                    if (_goingUp) { UpTick(p); return; }
                    // "go": he was guiding in the lobby when she set off; he crosses to the stair door to meet her (as GoUp
                    // after 정민 told him). Told at the window, the story's own GoUp call does this after his lines.
                    if (_pose == "guide" && !_ctx.G.Knows("elderTold")) { GoUp(); return; }
                    if (_pose != "up") { _pose = "up"; p.Visible = false; } // already up on 3F with her (a re-entry)
                    return;
                }
                if (want == "foot")
                {
                    if (_pose == "guide" && _walk == null) { p.LookAt(null, null); _anim = null; _walk = p.WalkTo(ToFoot, 1.6); return; } // he comes over to her
                    if (_walk != null && !_walk.IsCompleted) return;
                    if (_pose != "foot") { _pose = "foot"; _walk = null; AtFoot(p, Facing(FootX, FootZ, 5.0, 0.9)); }
                    return;
                }
                if (_pose != "guide")
                {
                    _pose = "guide"; _anim = null;
                    p.Visible = true;
                    p.SetPosition(GuideX, 0, GuideZ, Facing(GuideX, GuideZ, 4, -6)); // toward the lobby exit
                    p.SetProp("flashlight", true);
                }
                // pointing the way out while 정민 is in the lobby; turned to him when he comes close
                double px = E.PlayerX, pz = E.PlayerZ;
                bool lobby = Math.Abs(E.PlayerY) < 1 && pz < 0;
                bool near = lobby && Math.Sqrt((px - GuideX) * (px - GuideX) + (pz - GuideZ) * (pz - GuideZ)) < 4;
                var anim = near || !lobby ? "idle" : "point";
                if (anim != _anim)
                {
                    _anim = anim; p.SetAnim(anim);
                    if (!near) p.LookAt(null, null);
                }
                if (near) p.LookAt(px, pz);
            }

            /// <summary>Told about 304호: after his lines he crosses the lobby and goes up the stairs for her.</summary>
            public void GoUp()
            {
                var p = _p ?? (E.LevelId == "apartment" ? E.Npc("manager") : null);
                if (p == null) return;
                _p = p; _goingUp = true; _upDone = false; _pose = "up"; _look = 0.5;
                p.Visible = true;
                p.LookAt(null, null);
                p.SetProp("flashlight", true);
                // to the stair door; he goes through it (out of sight) in UpTick
                _walk = p.WalkTo(new List<(double x, double z)> { UpPath[0], UpPath[1] }, 1.8);
            }

            void UpTick(IStoryPerson p)
            {
                if (_upDone || _walk != null && !_walk.IsCompleted) return;
                // at the stair door: through it once 정민 is not looking (the 1F door opens only for the player)
                if (!InView(E.PlayerX, E.PlayerZ, E.PlayerYaw, p.X, p.Z) || Math.Abs(E.PlayerY) > 1)
                {
                    _upDone = true; _walk = null;
                    p.SetPosition(UpPath[2].x, 0, UpPath[2].z, Math.PI);
                    p.Visible = false;
                }
                else if (_anim != "idle") { _anim = "idle"; p.SetAnim("idle"); }
            }

            static void AtFoot(IStoryPerson p, double yaw)
            {
                p.Visible = true;
                p.SetPosition(FootX, 0, FootZ, yaw);
                p.SetProp("flashlight", true);
                p.SetAnim("idle");
            }

            /// <summary>After the all-clear, back in the lobby: he stands at the stair foot with his torch to light the way up.</summary>
            public static void AtStairsAfterAllClear(StoryContext ctx)
            {
                var e = ctx.Engine;
                if (e.LevelId != "apartment") return;
                var p = e.Npc("manager");
                if (p == null) return;
                AtFoot(p, Facing(FootX, FootZ, e.PlayerX, e.PlayerZ));
                p.LookAt(e.PlayerX, e.PlayerZ);
            }
        }

        /// <summary>서연 at the first text (the 경계경보 downgrade): she looks up at 정민 and nods.</summary>
        static void ShelterFirstReaction(StageBeat b, StageActor seo) =>
            b.Cut(ShelterSeoyeon).LookAt(seo, StageRef.Of("player")).Nod(seo).For(1.2);

        /// <summary>At the all-clear the hall seems lighter and 서연 turns toward her way out (C, the ramp).</summary>
        static void ShelterAllClearReaction(StageBeat b, StageActor seo, StageActor me) =>
            b.Cut(ShelterMat).Anim(me, "idle").LookAt(seo, null)
                .Light(StageRef.Of("npc:seoyeon").World(-0.75, 2.4, -0.25), 2.4, "#ffe7c2", 7, 0).Face(seo, SeoyeonWayOut).For(1.3);
    }
}
