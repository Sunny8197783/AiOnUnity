// The six epilogues, shot by shot. Each is staged in a level the player knows, at a time of day of its own:
//   bus        night in the southern temporary housing: a pavilion under one lamp, letters, a call home, lit windows
//   stay       dawn over the complex: water carried from the management office, the elder at the entrance
//   seoyeon    golden hour: the support bus's lift that would not move, the fix, laughter, leaving together; D+14 at C ramp
//   volunteer  the water point, then water carried up to 304 and the elder's hands
//   walk       the long road east with a line of people; someone shares water
//   missed     the empty assembly point at dusk; three days later the next bus, and who waited with him
// A town path that reached a world ending (commons, reopen, relief, board, report, care, shut) adds that ending's own beat;
// whoever the player helped comes back (EpiloguePlan.Callbacks): walks up to 정민 in town, or reaches him as a message.
// Places and sight lines were checked against the levels' solids (the 3F corridor's north wall stands at z -2.02..-1.78) (town-level.json, apartment-level.json): cameras stand
// clear of tree crowns, posts and parked cars, and nobody walks through a wall.
// Coordinates: original frame (x east, y up, z south; yaw 0 faces north, positive turns left).
using System;
using System.Collections.Generic;
using System.Linq;
using static AiOn.Story.Epilogue.EpilogueShots;

namespace AiOn.Story.Epilogue
{
    public static class EpilogueReels
    {
        public const string JM = "jm";

        /// <summary>The reels of a plan, in order.</summary>
        public static List<EpilogueReel> For(EpilogueSet set) => set.Plan.Path switch
        {
            "stay" => Stay(set),
            "seoyeon" => Seoyeon(set),
            "volunteer" => Volunteer(set),
            "walk" => Walk(set),
            "missed" => Missed(set),
            _ => Bus(set),
        };

        static double Facing(double x, double z, double tx, double tz) => EpilogueCast.Facing(x, z, tx, tz);

        static CineShot Title(this CineShot s, StoryContext ctx, params string[] lines) => s.Do(0.35, () => ctx.Cine?.Title(lines));

        static CineShot Fill(this CineShot s, double x, double y, double z, double i, string color, double range)
        {
            s.Fill = new CineFill { At = () => V(x, y, z), I = i, Color = color, Range = range };
            return s;
        }

        static CineShot Lamp(this CineShot s, IEpilogueFx fx, int slot, double x, double y, double z, double i, string color, double range) =>
            fx == null ? s : s.With(() => fx.Practical(slot, x, y, z, i, color, range));

        static CineShot Env(this CineShot s, StoryContext ctx, string preset, double seconds, double at = 0.05) =>
            s.Do(at, () => ctx.Engine.SetEnv(preset, seconds));

        static CineShot Cue(this CineShot s, StoryContext ctx, double at, string cue) => s.Do(at, () => ctx.Audio.Cue(cue));

        // ================================================================== bus: 남부 임시 주거단지, 밤

        /// <summary>The pavilion's north edge (its floor is 0.52 m, over the park's 0.12) where 정민 sits, and the lamp by it.</summary>
        public static readonly (double x, double z) BusSeat = (0.1, 35.75), BusLamp = (3.0, 30.0), BusCall = (2.0, 31.5);
        /// <summary>Hips over the seat root of the chair pose (the ledge's height above the feet).</summary>
        public const double SeatHeight = 0.44, PavilionFloor = 0.52;

        static List<EpilogueReel> Bus(EpilogueSet set)
        {
            var ctx = set.Ctx; var plan = set.Plan;
            return new List<EpilogueReel>
            {
                new EpilogueReel
                {
                    Name = "bus", Level = "town", Spawn = "park", Env = "night", Ambience = "night", Power = true,
                    States = { ("crowd", "none"), ("traffic", "none"), ("buses", "off") },
                    Shots = s =>
                    {
                        var c = s.Cast;
                        double callYaw = Facing(BusCall.x, BusCall.z, 80, 50); // toward the lit blocks across the park
                        c.Spawn(JM, "jeongmin", BusSeat.x, BusSeat.z, 0, "sitChair", PavilionFloor - SeatHeight); // no pack: two weeks in, this is where he lives
                        var shots = new List<CineShot>();
                        // 1. establishing: a slow crane down from the north onto the pavilion and its one lamp
                        shots.Add(Shot(9, Crane(V(-0.6, 9.5, 19.5), V(-1.0, 6.2, 23.8), V(-1.4, 3.4, 27.8), V(0.1, 1.3, 37.0), V(0.1, 1.1, 36.6), V(0.1, 0.95, 36.2), 46, 40), fade: true, exposure: 0.35)
                            .Title(ctx, "남부 임시 주거단지", "D+14 · 밤")
                            .Lamp(s.Fx, 0, BusLamp.x, 3.05, BusLamp.z, 3.2, "#ffc98a", 9)
                            .Focus(s.Lens, () => c.Head(JM), 8)
                            .Line(1.6, "D+14. 남쪽의 임시 주거단지. 밤새 포성이 들리지 않았다.", null, 5600));
                        // 2. the letters: a frontal medium of him on the ledge, the lamp's spill on his face
                        var letters = plan.Letters;
                        var s2 = Shot(8.5, Move(V(0.55, 1.18, 33.0), V(0.35, 1.14, 33.75), V(0.1, 1.15, 35.7), V(0.1, 1.13, 35.72), 36, 33, 0.012), exposure: 0.45)
                            .Fill(1.6, 2.2, 33.2, 1.5, "#ffd7a8", 4.5)
                            .Focus(s.Lens, () => c.Head(JM), 2.0)
                            .Cue(ctx, 0.4, "page");
                        if (letters.Count > 0)
                        {
                            s2.Line(0.6, "단지 게시판의 '연무동 주민 우편함'에 내 앞으로 온 편지가 있었다.", null, 3600);
                            s2.Line(4.2, letters[0].text, letters[0].who, 4300);
                        }
                        else
                        {
                            s2.Line(0.6, "단지 게시판에 '연무동 주민 우편함'이 생겼다. 내 칸은 비어 있었다.", null, 4000);
                            s2.Line(4.8, "연무동에 연락처를 남겨 둔 사람이 없었다.", null, 3600);
                        }
                        shots.Add(s2);
                        // 3. a three-quarter close-up from his left, the lit windows far behind him gone soft. The second
                        // letter, or (with fewer than two) the first message; the letters after the second are named, so
                        // nobody who wrote is left out.
                        var more = letters.Skip(2).Select(l => l.who).Distinct().ToList();
                        var s3 = Shot(more.Count > 0 ? 9.5 : 8, Move(V(-1.5, 1.12, 34.7), V(-1.35, 1.12, 34.85), V(0.1, 1.15, 35.75), V(0.15, 1.15, 35.8), 30, 28, 0.01), exposure: 0.45)
                            .Fill(-0.6, 1.9, 34.6, 1.2, "#ffd7a8", 3.5)
                            .Focus(s.Lens, () => c.Head(JM), 1.8);
                        EpilogueCallback inS3 = null;
                        if (letters.Count > 1) s3.Line(0.8, letters[1].text, letters[1].who, 4600);
                        else if ((inS3 = plan.Callbacks.FirstOrDefault(k => !k.InPerson)) != null) s3.Line(0.8, inS3.Line, inS3.Speaker, 5200);
                        else s3.Line(0.8, "연무동의 이웃들도 어딘가에서 이 밤을 보내고 있을 것이다.", null, 4400);
                        if (more.Count > 0) s3.Cue(ctx, 5.6, "page").Line(5.8, string.Join(", ", more) + "의 편지도 함께 와 있었다.", null, 3400);
                        shots.Add(s3);
                        // 4. he gets up and walks to the lamp, phone out
                        bool family = plan.Did("card_family");
                        shots.Add(Shot(9, Move(V(-4.6, 1.5, 33.6), V(-4.2, 1.5, 33.1), V(0.1, 1.0, 35.6), V(2.0, 1.45, 31.6), 40, 38, 0.02), exposure: 0.45)
                            .Focus(s.Lens, () => c.Head(JM), 2.8)
                            .Do(0.5, () => { c.Place(JM, BusSeat.x, BusSeat.z - 0.3); c.Anim(JM, "idle"); })
                            .Do(1.4, () => c.Move(JM, new[] { (0.3, 34.9), (1.3, 32.9), (BusCall.x, BusCall.z) }, 0.85, "phone", callYaw))
                            .Line(6.3, family ? "…엄마, 나야. 응, 잘 도착했어. 여기는 밤에 조용해." : "…네, 저예요. 잘 도착했어요. 여기는 밤에 조용해요.", "정민", 4200));
                        // 5. the call, over his shoulder toward the neighbours' window light
                        shots.Add(Shot(8.5, Move(V(1.03, 1.72, 30.81), V(1.18, 1.71, 30.86), V(13.7, 2.6, 34.3), V(13.7, 2.5, 34.3), 40, 37, 0.012), exposure: 0.45)
                            .Fill(2.6, 2.4, 31.0, 1.2, "#ffd2a0", 3.0)
                            .Focus(s.Lens, () => c.Head(JM), 2.2)
                            .Line(0.8, family ? "종이 카드에 적어 둔 번호였다. 휴대폰이 꺼져 있던 날에도 번호는 남아 있었다." : "창마다 불이 켜져 있었다. 다들 누군가와 이 밤을 나누고 있었다.", null, 4600));
                        // 6. whoever comes back: the elder from the bus lift lives in the same block; messages from 연무동
                        if (plan.Did("bus_helped"))
                            shots.AddRange(Meet(s, JM, BusCall, callYaw, new EpilogueCallback
                            {
                                Key = "bus_helped", Preset = "elder", Gesture = "wave", InPerson = true,
                                Line = "리프트 앞에서 짐을 들어 드린 어르신과 같은 동에 배정됐다. 아침마다 먼저 인사를 건네 오신다.",
                            }, 0.9, 0.7));
                        // every message the letters did not already carry (at most MaxCallbacks), read under the lamp
                        foreach (var cb in plan.Callbacks.Where(k => !k.InPerson && k != inS3))
                            shots.Add(Message(s, JM, cb, 0.7, 0.9));
                        // 7. the crane lifts away: one lamp in the dark park, the windows of the blocks beyond
                        shots.Add(Shot(10, Crane(V(0.4, 1.7, 29.0), V(-2.5, 6.0, 24.8), V(-5.5, 13.5, 19.8), V(2.0, 1.4, 31.5), V(2.0, 1.1, 32.2), V(3.0, 0.5, 35.0), 40, 50, 0.03), exposure: 0.4)
                            .Focus(s.Lens, () => c.Head(JM), 5.6, 1.5)
                            .Line(2.0, letters.Count > 0 ? "멀리 떠나 와서도, 이어진 사람들이 있었다." : "다음에는 연락처 한 줄부터 남기기로 했다.", null, 5000)
                            .FadeOut(ctx, 1.8));
                        return shots;
                    },
                },
            };
        }

        // ================================================================== stay: 한빛아파트 103동, 새벽

        /// <summary>103동's entrance (the canopy over z 27.4..27.8, the door at z 30) and the management office east of it.</summary>
        public static readonly (double x, double z) Entrance = (78.0, 27.0), OfficeFront = (104.0, 25.2);

        static List<EpilogueReel> Stay(EpilogueSet set)
        {
            var ctx = set.Ctx; var plan = set.Plan;
            return new List<EpilogueReel>
            {
                new EpilogueReel
                {
                    Name = "stay", Level = "town", Spawn = "home", Env = "dusk", Ambience = "night",
                    States = { ("crowd", "none"), ("traffic", "none"), ("buses", "off") },
                    Shots = s =>
                    {
                        var c = s.Cast;
                        c.Spawn(JM, "jeongmin", 93.0, 24.9, Math.PI / 2, "carry");
                        c.Spawn("mgr", "manager", 94.6, 25.9, Math.PI / 2, "carry");
                        c.Prop(JM, "waterJug", true); c.Prop("mgr", "waterJug", true); // held on when they stop, until they set them down
                        c.Spawn("r1", "crowd5", 76.1, 26.6, Facing(76.1, 26.6, 80, 25.6), "idle");
                        c.Spawn("r2", "crowd2", 74.9, 25.6, Facing(74.9, 25.6, 80, 25.6), "idle");
                        c.Spawn("r3", "crowd6", 75.6, 24.4, Facing(75.6, 24.4, 80, 25.6), "talk");
                        var shots = new List<CineShot>();
                        // 1. dawn over the complex: the morning aerial of the time-lapse (clear of the towers), the sky turning
                        shots.Add(Shot(8, Move(V(118, 46, -52), V(115, 46.5, -50.5), V(84, 14, 48), V(83, 14.5, 47.5), 50, 47, 0.08), fade: true, exposure: 0.4)
                            .Env(ctx, "day", 55)
                            .Title(ctx, "한빛아파트 103동", "D+14 · 새벽")
                            .Line(1.4, "D+14 새벽. 빈 단지 위로 해가 올라왔다.", null, 4600));
                        // 2. two men carrying water from the office's tank along the front of 103동, toward the camera
                        shots.Add(Shot(9.5, null, exposure: 0.35)
                            .Do(0.1, () => { c.Move(JM, new[] { (81.0, 25.4) }, 1.15, "idle", -Math.PI / 2, gait: "carry"); c.Move("mgr", new[] { (82.4, 26.3) }, 1.15, "idle", -Math.PI / 2, gait: "carry"); })
                            .Focus(s.Lens, () => c.Head(JM), 3.2)
                            .Line(1.0, "박 소장과 둘이서 관리사무소 물탱크의 물을 날랐다. 남은 집들이 나눠 쓰는 물이었다.", null, 5200)
                            .WithCam(Follow(() => c.Between(JM, "mgr"), k => V(-6.2 + 1.2 * k, 0.05, -3.2 + 0.4 * k), V(0, -0.1, 0), 42, 38)));
                        // 3. at the entrance: the jugs go down, the residents step up, 박 소장 reads out the list
                        shots.Add(Shot(8.5, Move(V(73.4, 1.6, 22.6), V(74.1, 1.6, 23.1), V(78.6, 1.35, 26.0), V(78.6, 1.3, 26.0), 44, 41, 0.015), exposure: 0.3)
                            .Focus(s.Lens, () => c.Head("mgr"), 3.2)
                            .Do(0.3, () => { c.Clip(JM, "pickup"); c.Clip("mgr", "pickup"); })
                            .Do(0.9, () => { c.Prop(JM, "waterJug", false); c.Prop("mgr", "waterJug", false); c.Anim("mgr", "talk"); c.Face("mgr", Facing(82.4, 26.3, 75.6, 25.6)); })
                            .Do(1.4, () => { c.Move("r1", new[] { (79.4, 26.6) }, 0.9, "idle", -Math.PI / 2); c.Anim("r3", "idle"); })
                            .Line(1.2, "\"한 집에 두 통씩이에요. 남은 집 명단은 여기 붙여 둘게요.\"", "박 소장", 4200)
                            .Line(5.6, "빈 집들의 문을 단속하고, 남은 사람들끼리 물탱크를 나눠 썼다.", null, 3000));
                        // 4. the elder comes out to the door; a close over 정민's shoulder onto her face
                        bool elderMet = new[] { "elder_alert_knock", "elder_alert_told", "elder_met", "fire_warned", "queue_carry_elder", "elder_visit" }.Any(plan.Did);
                        c.Spawn("elder", "elder", 78.4, 29.4, Math.PI, "idle");
                        c.Hide("elder"); // inside, until she comes out
                        var stop = (x: 78.9, z: 26.9);
                        shots.Add(Shot(8.5, ShoulderAt(V(81.0, EpilogueCast.Eye, 25.4), V(stop.x, EpilogueCast.Eye - 0.12, stop.z), 0.95, 0.42, 0.06, 36, 32), exposure: 0.35)
                            .With(() => { var e = c["elder"]; if (e?.P != null) { e.P.Visible = true; e.Visible = true; } c.Move("elder", new[] { (78.6, 28.4), stop }, 0.6, "talk", Facing(stop.x, stop.z, 81.0, 25.4)); c.Face(JM, Facing(81.0, 25.4, stop.x, stop.z)); })
                            .Focus(s.Lens, () => c.Head("elder"), 2.0, 1.0)
                            .Line(2.4, elderMet ? "\"302호 몫까지 물 받아 둘게요. 내가 할 수 있는 건 이 정도야.\"" : "\"고마워요. 이름은 몰라도, 얼굴은 알아요.\"", "304호 어르신", 4800));
                        // 5. a world ending's own beat, and whoever comes back
                        var world = plan.World ? WorldBeat(s, plan.Ending) : null;
                        if (world != null) shots.AddRange(world);
                        // whoever comes back walks up from the street side (the entrance side has the residents and 박 소장)
                        shots.AddRange(plan.Callbacks.Where(k => k.InPerson).Select(k => Meet(s, JM, (81.0, 25.4), Facing(81.0, 25.4, 76.0, 19.0), k, 1.0, 0.75)).SelectMany(x => x));
                        // 6. the crane up the face of 103동 into the morning
                        shots.Add(Shot(10, Crane(V(78.0, 1.7, 20.8), V(77.0, 6.5, 16.5), V(75.5, 13.0, 11.5), V(79.0, 1.4, 26.2), V(80.5, 5.0, 28.5), V(82.0, 10.0, 30.0), 44, 52, 0.03), exposure: 0.3)
                            .Line(2.0, "남는 것도 하나의 준비였다. 문을 두드려 줄 이웃이 있는 한.", null, 5200)
                            .FadeOut(ctx, 1.8));
                        return shots;
                    },
                },
            };
        }

        // ================================================================== seoyeon: 임시 집결지, 해 질 무렵 → D+14 C 경사로

        /// <summary>The support bus's lift (lowered at the second bus's door: BusLift) and where they stand by it.</summary>
        public static readonly (double x, double z) Lift = (-63.05, -44.8), LiftWork = (-63.0, -43.7), SeoWatch = (-61.4, -43.3);

        static List<EpilogueReel> Seoyeon(EpilogueSet set)
        {
            var ctx = set.Ctx; var plan = set.Plan;
            return new List<EpilogueReel>
            {
                new EpilogueReel
                {
                    Name = "seoyeon-lift", Level = "town", Spawn = "assembly", Env = "afternoon", Ambience = "city",
                    States = { ("crowd", "none"), ("traffic", "none"), ("buses", "on") },
                    Shots = s =>
                    {
                        var c = s.Cast;
                        c.Spawn(JM, "jeongmin", LiftWork.x, LiftWork.z, Math.PI, "crouch", null, "backpack");
                        c.Spawn("seo", "seoyeon", SeoWatch.x, SeoWatch.z, Facing(SeoWatch.x, SeoWatch.z, LiftWork.x, LiftWork.z), "walker", null, "walker");
                        var shots = new List<CineShot>();
                        // 1. the bay in the low sun, the lift down and not moving
                        shots.Add(Shot(8.5, Move(V(-52.0, 6.0, -25.0), V(-54.0, 4.5, -29.0), V(-63.3, 1.0, -43.6), V(-63.2, 0.9, -43.9), 42, 38, 0.03), fade: true, exposure: 0.25)
                            .Env(ctx, "dusk", 60)
                            .Title(ctx, "임시 집결지 · 서연의 지원 차량", "D+12 · 해 질 무렵")
                            .Focus(s.Lens, () => c.Head(JM), 6)
                            .Line(1.4, "서연의 지원 차량은 해가 기울 때까지 떠나지 못했다. 경사판이 내려온 채 움직이지 않았다.", null, 5600));
                        // 2. close and low on his hands at the lift's hinge
                        shots.Add(Shot(8.5, Move(V(-61.85, 0.78, -43.0), V(-62.1, 0.74, -43.2), V(-63.0, 0.52, -44.3), V(-63.0, 0.5, -44.4), 36, 32, 0.01), exposure: 0.3)
                            .Focus(s.Lens, () => c.HandsOf(JM), 2.0)
                            .Cue(ctx, 1.2, "click")
                            .Line(0.8, "\"여기 걸쇠가 걸려 있었네요. 한 번만 더 해 볼게요.\"", "정민", 3800)
                            .Cue(ctx, 5.6, "click"));
                        // 3. 서연 watching: then the two of them laugh at once
                        shots.Add(Shot(8, Move(V(-63.25, 1.32, -44.95), V(-63.12, 1.3, -44.82), V(-61.4, 1.45, -43.3), V(-61.4, 1.43, -43.3), 34, 31, 0.012), exposure: 0.3)
                            .Focus(s.Lens, () => c.Head("seo"), 2.0)
                            .Do(0.2, () => c.Anim("seo", "talk"))
                            .Line(0.4, "\"아까 다른 분은 발로 차던데요. 이렇게 하나씩 보니까 되네요.\"", "서연", 4200)
                            .Do(4.4, () => { c.Place(JM, LiftWork.x, LiftWork.z); c.Anim(JM, "talk"); c.FaceTo(JM, "seo"); })
                            .Line(4.8, "(둘이 동시에 웃음이 터졌다.)", null, 3000));
                        // 4. the lift takes her: she rolls her walker onto it, he steadies it
                        shots.Add(Shot(8.5, Move(V(-58.8, 1.45, -46.6), V(-59.4, 1.45, -46.2), V(-62.6, 1.1, -44.2), V(-63.0, 1.05, -44.6), 42, 38, 0.015), exposure: 0.25)
                            .Focus(s.Lens, () => c.Head("seo"), 3.5)
                            .Do(0.4, () => { c.Anim(JM, "idle"); c.Move("seo", new[] { (-62.3, -44.0), (Lift.x, Lift.z) }, 0.5, "walker", Math.PI / 2, gait: "walker"); })
                            .Cue(ctx, 1.0, "click")
                            .Line(0.8, "경사판이 덜컹 소리를 내며 움직였다. 서연이 먼저 올랐다.", null, 4400));
                        // 5. the same bus, together: the buses pull out of the bay at sunset
                        shots.Add(new CineShot
                        {
                            Dur = Cutscenes.BusDepartSeconds, Exposure = 0.25,
                            Setup = () => { c.Hide(JM); c.Hide("seo"); ctx.SetLevelState("town", "buses", "departing"); return null; },
                            CamFn = (k, sec) => Cutscenes.BusDepartPose(sec),
                        }.Line(1.2, "해 질 무렵, 둘은 같은 차로 연무동을 떠났다.", null, 4400).FadeOut(ctx, 1.5));
                        return shots;
                    },
                },
                new EpilogueReel
                {
                    Name = "seoyeon-ramp", Level = "town", Env = "afternoon", Ambience = "city",
                    States = { ("buses", "departed") },
                    Shots = s =>
                    {
                        var c = s.Cast;
                        c.Spawn("seo", "seoyeon", -103.0, 14.9, Math.PI / 2, "walker", null, "walker");
                        c.Spawn(JM, "jeongmin", -105.2, 15.2, -Math.PI / 2, "crouch");
                        var shots = new List<CineShot>();
                        // 6. D+14: back at the culture centre's C ramp, measuring it
                        var s6 = Shot(9.5, Move(V(-98.6, 1.8, 10.6), V(-99.3, 1.78, 11.0), V(-104.0, 1.0, 15.0), V(-104.2, 0.95, 15.0), 42, 38, 0.015) /* over C ramp's 1.12 m rail */, fade: true, exposure: 0.2)
                            .Title(ctx, "연무 생활문화센터 · C 경사로", "D+14")
                            .Focus(s.Lens, () => c.Head("seo"), 2.8)
                            .Cue(ctx, 2.4, "tape")
                            .Line(0.8, "D+14, 서연과 함께 생활문화센터로 돌아왔다. 이번에는 대피하러 온 게 아니라 출입구를 점검하러 왔다.", null, 5400);
                        if (plan.Did("stairs_asked")) s6.Do(5.4, () => c.Anim("seo", "talk")).Line(6.0, "\"점검표 첫 줄은 이거예요. 돕기 전에 먼저 물어볼 것.\"", "서연", 3400);
                        else s6.Line(6.0, "경사로의 폭과 손잡이 높이를 하나씩 재어 적었다.", null, 3400);
                        shots.Add(s6);
                        shots.AddRange(plan.Callbacks.Where(k => k.InPerson).Select(k => Meet(s, JM, (-101.2, 12.4), Math.PI / 2, k, 0.85, 0.6)).SelectMany(x => x));
                        // 7. they go down the ramp side by side at her pace; the camera rises behind them
                        shots.Add(Shot(10, Crane(V(-100.2, 1.4, 14.6), V(-99.0, 3.6, 13.4), V(-97.6, 7.5, 11.8), V(-103.5, 1.2, 14.9), V(-106.0, 0.8, 15.0), V(-109.0, 0.2, 15.0), 44, 50, 0.025), exposure: 0.2)
                            .Do(0.2, () =>
                            {
                                c.Place(JM, -103.4, 14.25); c.Anim(JM, "idle");
                                c.Move("seo", new[] { (-108.0, 14.9), (-110.6, 14.9) }, 0.55, "walker", Math.PI / 2, gait: "walker");
                                c.Move(JM, new[] { (-108.0, 14.25), (-110.6, 14.25) }, 0.55, "idle", Math.PI / 2);
                            })
                            .Line(2.0, "같은 속도로 걸으니, 늦어지는 게 아니라 함께 도착했다.", null, 5200)
                            .FadeOut(ctx, 1.8));
                        return shots;
                    },
                },
            };
        }

        // ================================================================== volunteer: 비상급수시설 → 103동 3층 304호

        /// <summary>The water point: the tank (x -82.6..-77.4, z -21.9..-19.45) and the queue lane east of it (z -19.1..-17.7).</summary>
        public static readonly (double x, double z) Tap = (-78.9, -18.4);

        static List<EpilogueReel> Volunteer(EpilogueSet set)
        {
            var ctx = set.Ctx; var plan = set.Plan;
            var reels = new List<EpilogueReel>
            {
                new EpilogueReel
                {
                    Name = "volunteer-water", Level = "town", Spawn = "water", Env = "afternoon", Ambience = "city",
                    States = { ("crowd", "none"), ("traffic", "none"), ("waterPoint", "on"), ("notices", "water"), ("buses", "off") },
                    Shots = s =>
                    {
                        var c = s.Cast;
                        c.Spawn(JM, "jeongmin", Tap.x, Tap.z, -Math.PI / 2, "idle");
                        c.Spawn("q1", "crowd4", -76.9, -18.4, Math.PI / 2, "idle");
                        c.Spawn("q2", "crowd3", -75.5, -18.5, Math.PI / 2, "idle");
                        c.Spawn("q3", "crowd6", -74.1, -18.3, Math.PI / 2, "phone");
                        c.Spawn("q4", "crowd1", -72.6, -18.45, Math.PI / 2, "idle");
                        c.Spawn("q5", "crowd5", -71.2, -18.35, Math.PI / 2, "talk");
                        var shots = new List<CineShot>();
                        shots.Add(Shot(8, Move(V(-66.0, 4.6, -11.8), V(-68.2, 4.0, -13.0), V(-79.0, 1.2, -18.0), V(-78.6, 1.1, -18.2), 44, 40, 0.03) /* the old closing shot stood in the street tree at (-70, -6.9) */, fade: true, exposure: 0.2)
                            .Title(ctx, "행정복지센터 비상급수시설", "D+14")
                            .Focus(s.Lens, () => c.Head(JM), 5.6)
                            .Line(1.2, "행정복지센터 자원봉사 명단에 이름을 적은 지 이틀째. 급수 줄을 정리했다.", null, 5200));
                        shots.Add(Shot(8, Move(V(-75.4, 1.58, -15.5), V(-76.0, 1.56, -15.8), V(-78.6, 1.45, -18.5), V(-78.5, 1.4, -18.5), 38, 34, 0.012), exposure: 0.2)
                            .Focus(s.Lens, () => c.Head(JM), 2.4)
                            .Do(0.4, () => { c.Anim(JM, "talk"); c.Anim("q1", "idle"); c.Move("q1", new[] { (-77.9, -18.3) }, 0.8, "idle", Math.PI / 2); })
                            .Line(0.6, "\"한 분에 두 통씩이에요. 무거우시면 말씀하세요. 같이 들어 드릴게요.\"", "정민", 4600)
                            .Do(3.6, () => { c.Clip(JM, "pickup"); })
                            .Do(4.6, () => { c.Prop("q1", "waterJug", true); c.Move("q1", new[] { (-77.0, -16.6), (-73.0, -14.0) }, 0.9, "idle", null, gait: "carry"); c.Anim(JM, "idle"); }));
                        // he takes two jugs himself, for the homes that cannot come: off toward 103동
                        shots.Add(Shot(7, null, exposure: 0.2)
                            .Do(0.1, () => c.Move(JM, new[] { (-77.4, -16.9), (-72.0, -13.2), (-64.0, -10.0) }, 1.05, "idle", null, gait: "carry"))
                            .Focus(s.Lens, () => c.Head(JM), 3.2)
                            .Line(0.8, "거동이 불편한 집에는 물을 직접 날랐다.", null, 3800)
                            .WithCam(Pan(V(-80.6, 1.65, -14.6), () => c.Head(JM), V(0, -0.15, 0), 40, 46)) // a follow camera ran into the street trees
                            .FadeOut(ctx, 1.2));
                        if (plan.World) { var w = WorldBeat(s, plan.Ending); if (w != null) { w[0].Fade = true; w[^1].FadeOut(ctx, 1.2); shots.AddRange(w); } }
                        return shots;
                    },
                },
                new EpilogueReel
                {
                    Name = "volunteer-304", Level = "apartment", Spawn = "corridor3F", Env = "interior", Ambience = "indoor",
                    First = new CameraShot { X = -3.5, Y = Cutscenes.F3 + 1.45, Z = -1.55, TargetX = 6, TargetY = Cutscenes.F3 + 1.1, TargetZ = -1.0, Fov = 44 },
                    States = { ("elder304", "off") },
                    Shots = s =>
                    {
                        var c = s.Cast;
                        double y = Cutscenes.F3;
                        c.Spawn(JM, "jeongmin", 5.0, 0.0, Math.PI, "idle", y);
                        c.Prop(JM, "waterJug", true);
                        c.Hide(JM);
                        c.Spawn("elder", "elder", 16.45, -0.25, Math.PI / 2, "idle", y);
                        var shots = new List<CineShot>();
                        // 4. down the 3F corridor: out of the stairwell with the water, to 304
                        shots.Add(Shot(8.5, Move(V(-3.5, y + 1.45, -1.55), V(-2.6, y + 1.42, -1.5), V(6.0, y + 1.1, -1.0), V(12.0, y + 1.05, -0.9), 44, 40, 0.015), exposure: 0.4)
                            .Title(ctx, "103동 3층 · 304호 앞", "D+14")
                            .With(() => { var j = c[JM]; if (j?.P != null) { j.P.Visible = true; j.Visible = true; } })
                            .Do(0.4, () => c.Move(JM, new[] { (5.0, -1.0), (15.0, -1.05) }, 1.0, "idle", -Math.PI / 2, gait: "carry", y: y))
                            .Cue(ctx, 0.3, "door")
                            .Focus(s.Lens, () => c.Head(JM), 4)
                            .Line(1.0, "계단 세 층을 올라 304호 앞에 섰다.", null, 3600));
                        // 5. the door: she is there before he knocks; close on the two of them, then on their hands
                        shots.Add(Shot(5.5, Move(V(15.62, y + 1.55, -1.7), V(15.68, y + 1.52, -1.66), V(15.75, y + 1.45, -0.6), V(15.75, y + 1.43, -0.6), 40, 36, 0.01), exposure: 0.45)
                            .Do(0.1, () => { c.Place(JM, 15.0, -1.05, y, -Math.PI / 2); c.Clip(JM, "pickup"); c.Face("elder", Facing(16.45, -0.25, 15.0, -1.05)); c.Anim("elder", "talk"); })
                            .Do(1.0, () => { c.Prop(JM, "waterJug", false); c.Anim(JM, "idle"); c.FaceTo(JM, "elder"); })
                            .Focus(s.Lens, () => c.Head("elder"), 2.0)
                            .Line(0.6, "\"아이고, 매일 이렇게… 손이 차네. 잠깐 앉았다 가요.\"", "304호 어르신", 4600));
                        shots.Add(Shot(6, Move(V(15.45, y + 1.02, -1.68), V(15.5, y + 1.0, -1.64), V(15.72, y + 0.98, -0.66), V(15.72, y + 0.97, -0.66), 28, 26, 0.006), exposure: 0.45)
                            .Focus(s.Lens, () => V(15.72, y + 0.98, -0.66), 1.8)
                            .Line(0.5, "어르신이 두 손으로 내 손을 감싸 쥐셨다. 따뜻했다.", null, 4600));
                        if (plan.Ending == "care")
                            shots.Add(Shot(7, Move(V(13.4, y + 1.6, -1.66), V(13.8, y + 1.58, -1.62), V(16.0, y + 1.4, -0.4), V(16.0, y + 1.38, -0.4), 42, 40, 0.012), exposure: 0.4)
                                .Line(0.6, "304호 칸에는 날마다 두 사람의 이름이 적혔다. 첫 줄은 302호였다.", null, 4800));
                        // 6. he goes back for the next one; she waves from her door
                        shots.Add(Shot(9, Move(V(17.7, y + 1.5, -1.25), V(17.95, y + 1.55, -1.3), V(8.0, y + 1.25, -1.0), V(7.0, y + 1.2, -1.0), 46, 46, 0.012), exposure: 0.4)
                            .Do(0.4, () => { c.Move(JM, new[] { (14.0, -1.1), (5.2, -1.0), (5.0, 0.0) }, 1.1, "idle", Math.PI, y: y); c.Face("elder", Facing(16.45, -0.25, 8, -1)); })
                            .Do(1.6, () => c.Anim("elder", "wave"))
                            .Focus(s.Lens, () => c.Head("elder"), 3.2)
                            .Line(1.4, "내 몫을 미리 챙겨 둔 덕분에, 남의 물통을 들어 줄 손이 남아 있었다.", null, 5200)
                            .FadeOut(ctx, 1.8));
                        return shots;
                    },
                },
            };
            // in-person callbacks at the water point, before the stairs (whoever comes to the tap)
            var cbs = plan.Callbacks.Where(k => k.InPerson).ToList();
            if (cbs.Count > 0)
            {
                var first = reels[0];
                var build = first.Shots;
                first.Shots = s =>
                {
                    var shots = build(s);
                    int at = Math.Min(2, shots.Count - 1); // after the hand-over, before he leaves with the jugs
                    // in the open square south of the queue lane (the belts run at z -19.15 and -17.65)
                    var meet = cbs.SelectMany(k => Meet(s, JM, (-79.2, -16.2), Math.PI, k, 0.7, 0.55)).ToList();
                    shots.InsertRange(at, meet);
                    return shots;
                };
            }
            return reels;
        }

        // ================================================================== walk: 국도 방향, 오후 → 해 질 무렵

        /// <summary>
        /// The walkers on 연무로's westbound lane heading east out of town, 정민 among them: every one a face of their own
        /// (wave 2's crowd7..20 as well as crowd1..6), and none of them the face of the woman who shares water (SharePreset).
        /// </summary>
        public static readonly (string preset, double x, double z, double speed, string[] props)[] Walkers =
        {
            ("crowd3", 92, 1.6, 1.12, new[] { "backpack" }), ("crowd8", 88, 2.6, 1.08, new string[0]), ("crowd1", 84, 1.2, 1.15, new[] { "backpack" }),
            ("crowd6", 79, 2.2, 1.1, new[] { "backpack" }), ("crowd13", 70, 1.5, 1.14, new[] { "backpack" }), ("crowd14", 66, 2.9, 1.05, new string[0]),
            ("crowd9", 60, 1.4, 1.12, new[] { "backpack" }), ("crowd4", 55, 2.4, 1.1, new[] { "backpack" }),
        };

        /// <summary>The woman who falls in beside him and shares her water.</summary>
        public const string SharePreset = "crowd12";

        public static readonly (double x, double z) WalkStart = (75.0, 1.0);
        /// <summary>How far north of the line he steps for a halt (the walkers keep to z 1.2..2.9).</summary>
        const double RoadsideStep = 0.6;

        static List<EpilogueReel> Walk(EpilogueSet set)
        {
            var ctx = set.Ctx; var plan = set.Plan;
            return new List<EpilogueReel>
            {
                new EpilogueReel
                {
                    Name = "walk", Level = "town", Spawn = "office", Env = "afternoon", Ambience = "city",
                    States = { ("crowd", "none"), ("traffic", "none"), ("buses", "off") },
                    Shots = s =>
                    {
                        var c = s.Cast;
                        c.Spawn(JM, "jeongmin", WalkStart.x, WalkStart.z, -Math.PI / 2, "walk", null, "backpack");
                        c.Move(JM, new[] { (129.0, 1.0) }, 1.1, "idle", -Math.PI / 2);
                        for (int i = 0; i < Walkers.Length; i++)
                        {
                            var w = Walkers[i];
                            string n = "w" + i;
                            c.Spawn(n, w.preset, w.x, w.z, -Math.PI / 2, "walk", null, w.props);
                            c.Move(n, new[] { (129.5, w.z) }, w.speed, "idle", -Math.PI / 2);
                        }
                        c.Spawn("share", SharePreset, WalkStart.x - 3.0, 2.5, -Math.PI / 2, "walk", null, "waterJug");
                        c.Move("share", new[] { (129.0, 2.5) }, 1.1, "idle", -Math.PI / 2);
                        var shots = new List<CineShot>();
                        // 1. from high at the east end: the line coming up the road toward us, the town behind them
                        shots.Add(Shot(9, Move(V(127, 7.0, 0.6), V(127.6, 7.3, 0.3), V(86, 1.5, 1.6), V(90, 1.6, 1.8), 44, 40, 0.04), fade: true, exposure: 0.2)
                            .Env(ctx, "dusk", 70)
                            .Title(ctx, "연무동 동쪽 끝 · 국도로", "D+12 · 오후")
                            .Focus(s.Lens, () => c.Head(JM), 8)
                            .Line(1.2, "버스를 기다리지 않고 걸어서 도시를 빠져나왔다. 같은 선택을 한 사람들이 길게 늘어섰다.", null, 5800));
                        // 2. the long take: alongside him at walking pace, people passing behind
                        shots.Add(Shot(16, null, exposure: 0.2)
                            .Focus(s.Lens, () => c.Head(JM), 2.8)
                            .WithCam(Follow(() => c.Head(JM), k => V(1.4 - 0.6 * k, 0.0, -2.6 + 0.7 * k), V(0.35, -0.08, 0), 40, 34))
                            .Line(1.6, "발이 무거워질 즈음이면 누군가 먼저 걸음을 늦췄다.", null, 4200)
                            .Line(8.4, plan.Did("card_family") ? "주머니 속 종이 카드에 대구 부모님 번호가 적혀 있었다." : "도시의 소리가 조금씩 멀어졌다.", null, 4400));
                        // 3. someone shares water: she falls in beside him, holds out the jug
                        shots.Add(Shot(8.5, null, exposure: 0.2)
                            .With(() =>
                            {
                                // a halt at the roadside: she falls in beside him (the cut hides the step), both stop to talk
                                var j = c[JM];
                                if (j == null) return;
                                c.Stop(JM, "idle");
                                c.Stop("share", "talk");
                                c.Place("share", j.X + 0.5, j.Z + 1.15, null, Facing(j.X + 0.5, j.Z + 1.15, j.X, j.Z));
                                c.Face(JM, Facing(j.X, j.Z, j.X + 0.5, j.Z + 1.15));
                                c.Look(JM, "share");
                            })
                            .Do(5.2, () => { c.Clip(JM, "pickup"); c.Anim("share", "idle"); })
                            .Do(7.4, () =>
                            {
                                var j = c[JM]; var sh = c["share"];
                                if (j != null) c.Move(JM, new[] { (129.0, 1.0) }, 1.1, "idle", -Math.PI / 2);
                                if (sh != null) c.Move("share", new[] { (129.0, 2.4) }, 1.05, "idle", -Math.PI / 2);
                                c.Look(JM, null);
                            })
                            .Focus(s.Lens, () => c.Head("share"), 2.2)
                            .WithCam(Follow(() => c.Between(JM, "share"), k => V(1.9 - 0.3 * k, 0.05, -2.3 + 0.2 * k), V(0, -0.05, 0), 38, 35))
                            .Line(0.6, "\"물 좀 드세요. 저는 아직 많이 남았어요.\"", "같이 걷던 사람", 3600)
                            .Line(4.6, "물 한 모금을 나눠 마셨다. 고맙다는 말 대신, 나도 가진 것을 나눴다.", null, 3800));
                        // 4. a message on the road (read at a halt), then the truck that stops (김 기사님) or a call home
                        foreach (var cb in plan.Callbacks.Take(1)) shots.Add(MessageWalking(s, JM, cb));
                        bool truck = plan.Did("driver_text");
                        if (truck)
                            shots.Add(TruckStops(s));
                        else if (plan.Did("card_family"))
                            shots.Add(RoadsideHalt(s, JM, 7.5, "phone")
                                .Focus(s.Lens, () => c.Head(JM), 2.4)
                                .Line(0.6, "종이 카드에 적어 둔 번호로 대구 부모님께 전화를 걸었다. 휴대폰이 꺼져 있어도 번호는 남아 있었다.", null, 5600));
                        // 5. the crane rises at the road's end at dusk; the line walks on out of the frame below
                        var crane = Shot(10, Crane(V(118, 1.8, -2.5), V(122, 7.0, -3.4), V(126, 15.5, -4.2), V(100, 1.4, 1.5), V(84, 2.6, 1.8), V(60, 6.0, 2.0), 44, 52, 0.03), exposure: 0.2)
                            .Line(2.0, truck ? "도시를 떠난 길 위에서도, 이어진 사람들이 있었다." : "사흘을 걸어, 남쪽에 닿았다.", null, 5000)
                            .FadeOut(ctx, 1.8);
                        if (truck) crane.With(() => c.Hide(JM)); // he rode on in the truck: the line walks on without him
                        shots.Add(crane);
                        return shots;
                    },
                },
            };
        }

        // ================================================================== missed: 텅 빈 집결지 → 사흘 뒤 두 번째 버스

        public static readonly (double x, double z) MissedSpot = (-61.2, -38.4);

        static List<EpilogueReel> Missed(EpilogueSet set)
        {
            var ctx = set.Ctx; var plan = set.Plan;
            var axes = (IReadOnlyDictionary<string, int>)null;
            string waited = plan.Waited;
            var reels = new List<EpilogueReel>
            {
                new EpilogueReel
                {
                    Name = "missed-empty", Level = "town", Spawn = "assembly", Env = "dusk", Ambience = "night",
                    States = { ("crowd", "none"), ("traffic", "none"), ("buses", "departed") },
                    Shots = s =>
                    {
                        var c = s.Cast;
                        c.Spawn(JM, "jeongmin", MissedSpot.x, MissedSpot.z, Facing(MissedSpot.x, MissedSpot.z, -66.5, -41.0), "idle", null, "backpack");
                        var shots = new List<CineShot>();
                        shots.Add(Shot(9, Move(V(-47, 6, -29), V(-50, 5.5, -30), V(-61.5, 1.2, -39.5), V(-62, 1.0, -41), 46, 42, 0.04), fade: true, exposure: 0.35)
                            .Title(ctx, "임시 집결지", "D+12 · 버스가 떠난 뒤")
                            .Focus(s.Lens, () => c.Head(JM), 6)
                            .Line(1.4, "버스는 이미 떠난 뒤였다. 다음 차량은 사흘 뒤라고 했다.", null, 5000));
                        shots.Add(Shot(8, Move(V(-59.4, 1.55, -37.7), V(-59.7, 1.55, -37.85), V(-61.2, 1.58, -38.4), V(-61.2, 1.57, -38.42), 34, 31, 0.01), exposure: 0.4)
                            .Focus(s.Lens, () => c.Head(JM), 1.8)
                            .Line(1.0, "빈 집결지에 바람만 불었다.", null, 3600)
                            .FadeOut(ctx, 1.6));
                        return shots;
                    },
                },
            };
            if (plan.World)
                reels.Add(new EpilogueReel
                {
                    Name = "missed-world", Level = "town", Env = "day", Ambience = "city",
                    States = { ("buses", "off") },
                    Shots = s => { var w = WorldBeat(s, plan.Ending) ?? new List<CineShot>(); if (w.Count > 0) { w[0].Fade = true; w[^1].FadeOut(ctx, 1.4); } return w; },
                });
            reels.Add(new EpilogueReel
            {
                Name = "missed-second", Level = "town", Env = "day", Ambience = "city",
                States = { ("crowd", "sparse"), ("buses", "on") }, // a few others waiting; the full assembly crowd stood where he does
                Shots = s =>
                {
                    var c = s.Cast;
                    c.Spawn(JM, "jeongmin", -60.4, -40.2, Facing(-60.4, -40.2, -63.2, -43.6), "idle", null, "backpack");
                    string who = waited == "manager" ? "manager" : waited == "guide" ? "guide" : null;
                    if (who != null) c.Spawn("w", who, -59.3, -41.4, Facing(-59.3, -41.4, -60.4, -40.2), "talk");
                    var shots = new List<CineShot>();
                    string line = waited switch
                    {
                        "manager" => "사흘째 되던 날, 박 소장이 문을 두드렸다. \"302호, 있어요? 다음 버스 명단에 올려 뒀어요.\"",
                        "guide" => "남긴 쪽지를 보고 대피 담당 공무원이 찾아왔다. 다음 버스 명단에 이름이 올랐다.",
                        "card" => "카드에 적어 둔 두 번째 만남의 장소, 행정복지센터에 가서 이름을 남겼다. 다음 버스 명단에 이름이 올랐다.",
                        _ => "사흘 동안 아무도 문을 두드리지 않았다. 두 번째 버스는 하루 늦게 왔다.",
                    };
                    shots.Add(Shot(9, Move(V(-52, 4.6, -27.5), V(-53.5, 3.9, -30), V(-61.0, 1.3, -40.5), V(-61.2, 1.25, -41.0), 44, 40, 0.03), fade: true, exposure: 0.15)
                        .Title(ctx, "임시 집결지", "D+15 · 아침")
                        .Focus(s.Lens, () => c.Head(JM), 5)
                        .Line(1.2, line, null, 6000));
                    if (who != null)
                        shots.Add(Shot(8, ShoulderAt(V(-60.4, EpilogueCast.Eye, -40.2), V(-59.3, EpilogueCast.Eye, -41.4), 0.95, -0.4, 0.06, 36, 32), exposure: 0.2)
                            .Focus(s.Lens, () => c.Head("w"), 2.0)
                            .Do(0.2, () => c.FaceTo(JM, "w"))
                            .Line(0.6, who == "manager" ? "\"먼저 가 있어요. 단지는 내가 지킬게요.\"" : "\"쪽지 덕분에 찾았어요. 다음에도 꼭 남겨 주세요.\"", who == "manager" ? "박 소장" : "대피 담당 공무원", 4400));
                    shots.AddRange(plan.Callbacks.Where(k => k.InPerson).Select(k => Meet(s, JM, (-60.4, -40.2), Facing(-60.4, -40.2, -55, -36), k, 0.8, 0.6)).SelectMany(x => x));
                    shots.Add(new CineShot
                    {
                        Dur = Cutscenes.BusDepartSeconds, Exposure = 0.2,
                        Setup = () =>
                        {
                            c.Hide(JM);
                            if (c.Has("w")) { c.Place("w", -61.6, -38.6, null, Facing(-61.6, -38.6, -60, -46)); c.Anim("w", "wave"); }
                            ctx.SetLevelState("town", "crowd", "boarded");
                            ctx.SetLevelState("town", "buses", "departing");
                            return null;
                        },
                        CamFn = (k, sec) => Cutscenes.BusDepartPose(sec),
                    }.Line(1.2, who != null ? "기다려 준 사람이 있어서, 두 번째 버스에 오를 수 있었다." : "두 번째 버스는 늦게 왔지만, 왔다.", null, 4600).FadeOut(ctx, 1.5));
                    return shots;
                },
            });
            _ = axes;
            return reels;
        }

        // ================================================================== world endings (town paths)

        /// <summary>
        /// The shots of a world ending's own beat, staged where it happens; null for an ending without one. The beat shares
        /// its reel's cast, so its people wait hidden until its first shot (they would otherwise stand in the reel's earlier
        /// shots: a second 정민 by the water queue), and the reel's 정민 steps out while the beat's own one (kj) is on.
        /// </summary>
        public static List<CineShot> WorldBeat(EpilogueSet s, string ending)
        {
            var c = s.Cast;
            var before = new HashSet<string>(c.All.Select(m => m.Name));
            var shots = WorldBeatShots(s, ending);
            if (shots == null || shots.Count == 0) return shots;
            var own = c.All.Where(m => !before.Contains(m.Name) && m.Visible).Select(m => m.Name).ToList();
            foreach (var n in own) c.Hide(n);
            // the reel's own people the beat stages again (its kj is 정민, its k1 may be 박 소장 or the elder): one of each
            // on screen. Crowd faces never repeat (DistinctFace), so these are the named people.
            var presets = new HashSet<string>(own.Select(n => c[n].Preset));
            var twins = c.All.Where(m => before.Contains(m.Name) && presets.Contains(m.Preset)).Select(m => m.Name).ToList();
            var away = new List<string>();
            shots[0].With(() =>
            {
                foreach (var n in own) c.Show(n);
                away.Clear();
                foreach (var n in twins) if (c[n].Visible) { away.Add(n); c.Hide(n); }
            });
            if (twins.Count > 0)
            {
                var last = shots[^1];
                var prev = last.Setup;
                // after the beat the reel's own people come back where they were (the shots after it are theirs)
                last.Setup = () => { var undo = prev?.Invoke(); return () => { undo?.Invoke(); foreach (var n in away) c.Show(n); }; };
            }
            return shots;
        }

        static List<CineShot> WorldBeatShots(EpilogueSet s, string ending)
        {
            var ctx = s.Ctx; var c = s.Cast; var plan = s.Plan;
            switch (ending)
            {
                case "commons":
                {
                    // in front of the management office (x 116..126, z 30..40): the residents' shared kitchen
                    c.Spawn("k1", "manager", 118.2, 27.6, Facing(118.2, 27.6, 115.5, 27.0), "talk");
                    c.Spawn("k2", "elder", 116.4, 28.4, Facing(116.4, 28.4, 117.5, 26.4), "idle");
                    c.Spawn("k3", "crowd2", 114.6, 26.6, Facing(114.6, 26.6, 117.2, 27.0), "idle");
                    c.Spawn("k4", "crowd5", 116.8, 25.6, Facing(116.8, 25.6, 117.0, 27.4), "talk");
                    c.Spawn("k5", "crowd6", 119.6, 26.2, Facing(119.6, 26.2, 117.0, 27.0), "idle");
                    c.Spawn("kj", "jeongmin", 115.4, 27.4, Facing(115.4, 27.4, 118.2, 27.6), "idle");
                    var sh = Shot(9, Move(V(110.4, 1.75, 22.6), V(111.2, 1.72, 23.1), V(117.2, 1.3, 27.2), V(117.2, 1.25, 27.3), 44, 40, 0.015), exposure: 0.25)
                        .Title(ctx, "관리사무소 앞", "D+14")
                        .Focus(s.Lens, () => c.Head("k1"), 3.2)
                        .Do(1.0, () => c.Clip("kj", "pickup"))
                        .Line(0.8, "관리사무소 앞에 남은 주민들이 쌀과 버너를 모아 공동 부엌을 꾸렸다.", null, 4400)
                        .Line(5.4, "박 소장은 끼니 명부를 붙였다. 누가 아직 못 왔는지를 보는 명부였다.", null, 3400);
                    if (plan.Did("stock_to_manager")) sh.Line(8.0, "첫 상자에는 '302호'라고 적혀 있었다.", null, 2600);
                    return new List<CineShot> { sh };
                }
                case "reopen":
                {
                    s.Ctx.Engine.Npc("clerkOutside")?.Let(n => n.Visible = false); // 수아 is ours here
                    c.Spawn("clerk", "clerk", 36.6, 11.2, Facing(36.6, 11.2, 36.0, 8.2), "talk");
                    c.Spawn("kj", "jeongmin", 35.6, 8.6, Facing(35.6, 8.6, 36.6, 11.2), "idle");
                    c.Spawn("k1", "crowd4", 38.4, 8.0, Facing(38.4, 8.0, 36.8, 11.5), "idle");
                    var sh = Shot(9, Move(V(34.0, 1.6, 3.6), V(34.6, 1.6, 4.1), V(36.4, 1.35, 10.8), V(36.4, 1.3, 10.9), 42, 38, 0.015), exposure: 0.2)
                        .Title(ctx, "바로편의점", "D+13")
                        .Focus(s.Lens, () => c.Head("clerk"), 2.4)
                        .Line(0.6, "D+13, 바로편의점 셔터가 다시 올라갔다. 수아가 돌아왔다.", null, 3600)
                        .Line(4.4, plan.Did("store_shuttered") ? "\"셔터 내려 주신 거, 쪽지 보고 알았어요. 덕분에 가게가 그대로였어요.\""
                            : "\"계산대 옆에 나눔 선반을 둘 거예요. 필요한 만큼 가져가고, 남는 건 두고 가는 선반이요.\"", "수아", 4400);
                    return new List<CineShot> { sh };
                }
                case "relief":
                {
                    // 한결물류 연무센터: the parcels in front of the office (x 70..104, z -48..-22)
                    c.Spawn("yoon", "coworker", 97.3, -19.6, Facing(97.3, -19.6, 94.6, -18.8), "talk");
                    c.Spawn("kj", "jeongmin", 94.6, -18.6, Facing(94.6, -18.6, 97.3, -19.6), "idle");
                    var sh = Shot(9, Move(V(88.4, 1.6, -13.4), V(89.2, 1.6, -13.9), V(95.6, 1.25, -19.0), V(95.7, 1.2, -19.1), 42, 38, 0.015), exposure: 0.2)
                        .Title(ctx, "한결물류 연무센터", "D+10")
                        .Focus(s.Lens, () => c.Head("kj"), 2.8)
                        .Do(2.2, () => c.Clip("kj", "pickup"))
                        .Line(0.6, "D+10, 윤 팀장의 전화로 구호물자 분류를 돕기 시작했다.", null, 3600)
                        .Line(4.2, "\"확인된 수량만 적고, 모르는 건 모른다고 적어요. 정민 씨 방식대로.\"", "윤 팀장", 4400);
                    return new List<CineShot> { sh };
                }
                case "board":
                {
                    // the centre's notice board (x -96.85..-95.15, z -20.45..-20.15)
                    c.Spawn("kj", "jeongmin", -96.0, -19.3, 0, "point");
                    c.Spawn("k1", "crowd1", -94.4, -18.6, Facing(-94.4, -18.6, -95.8, -20.3), "idle");
                    c.Spawn("k2", "crowd5", -97.6, -18.4, Facing(-97.6, -18.4, -96.2, -20.3), "idle");
                    var sh = Shot(9, Move(V(-92.3, 1.6, -15.6), V(-92.9, 1.6, -15.9), V(-96.0, 1.5, -20.1), V(-96.0, 1.5, -20.2), 42, 38, 0.012), exposure: 0.2)
                        .Title(ctx, "행정복지센터 게시판", "D+14")
                        .Focus(s.Lens, () => c.Head("kj"), 2.8)
                        .Cue(ctx, 1.2, "page")
                        .Line(0.6, "주민 게시판 정리를 자원봉사로 맡았다. 게시판을 세 칸으로 나눴다.", null, 3800)
                        .Line(4.6, "공식 안내, 현장에서 확인한 것, 확인 중.", null, 3800);
                    return new List<CineShot> { sh };
                }
                case "report":
                {
                    // a safety class in the park's open lawn: neighbours sitting on the grass, 정민 standing
                    var mid = (x: -9.6, z: 12.8);
                    string[] who = { "crowd1", "crowd4", "crowd5", "crowd2", "crowd6" };
                    for (int i = 0; i < who.Length; i++)
                    {
                        double a = Math.PI * (0.15 + 0.7 * i / (who.Length - 1));
                        double x = mid.x + Math.Cos(a) * 2.6, z = mid.z + Math.Sin(a) * 2.2;
                        c.Spawn("k" + i, who[i], x, z, Facing(x, z, mid.x, mid.z - 0.6), "sit");
                    }
                    c.Spawn("kj", "jeongmin", mid.x, mid.z - 0.6, Math.PI, "point");
                    var sh = Shot(9.5, Move(V(-4.6, 1.7, 17.6), V(-5.2, 1.68, 17.1), V(-9.6, 1.0, 12.6), V(-9.6, 1.05, 12.5), 44, 40, 0.015), exposure: 0.2)
                        .Title(ctx, "주민 안전 교실", "D+14")
                        .Focus(s.Lens, () => c.Head("kj"), 3.2)
                        .Line(0.6, "주민 안전 교실이 열렸다. 주제는 '전화 한 통, 문자 한 줄로 알리기'.", null, 4000)
                        .Line(4.8, "\"어디서, 무엇을, 본 것만. 짧고 정확하게.\"", "정민", 4000);
                    return new List<CineShot> { sh };
                }
                case "care":
                {
                    // 103동's entrance board (x 71.15..72.85, z 28.65..28.95): the rota sheet
                    c.Spawn("kj", "jeongmin", 72.0, 27.7, Math.PI, "point");
                    c.Spawn("k1", "elder", 73.4, 27.2, Facing(73.4, 27.2, 72.0, 28.6), "idle");
                    c.Spawn("k2", "crowd4", 70.4, 27.0, Facing(70.4, 27.0, 72.0, 28.6), "idle");
                    var sh = Shot(9, Move(V(68.9, 1.6, 24.0), V(69.6, 1.6, 24.4), V(72.0, 1.45, 28.5), V(72.0, 1.42, 28.55), 42, 38, 0.012), exposure: 0.25)
                        .Title(ctx, "103동 1층 현관", "D+14")
                        .Focus(s.Lens, () => c.Head("kj"), 2.6)
                        .Cue(ctx, 1.0, "page")
                        .Line(0.6, "103동 현관에 종이 한 장이 붙었다. 이름 옆에 칸이 셋이었다. 안부 묻기, 물 나르기, 아이 봐 주기.", null, 4800)
                        .Line(5.6, "칸이 비면 누구든 먼저 이름을 적었다.", null, 3200);
                    return new List<CineShot> { sh };
                }
                case "shut":
                {
                    // weeks later, in the water queue: he is the one who says hello first. On the volunteer path the
                    // reel's own queue (q1..q5) stands on these spots: weeks later it is other people, so it leaves at the
                    // cut (DistinctFace keeps the faces apart either way; the callers keep this beat's people hidden until then).
                    var queue = c.All.Where(m => m.Name.Length == 2 && m.Name[0] == 'q').Select(m => m.Name).ToList();
                    c.Spawn("kj", "jeongmin", -74.4, -18.4, Math.PI / 2, "idle");
                    c.Spawn("k1", "crowd13", -75.8, -18.4, Math.PI / 2, "idle");
                    c.Spawn("k2", "crowd18", -72.9, -18.5, Math.PI / 2, "idle");
                    var sh = Shot(9, Move(V(-73.0, 1.6, -15.6), V(-73.4, 1.6, -15.9), V(-75.4, 1.5, -18.4), V(-75.4, 1.48, -18.4), 38, 34, 0.012), exposure: 0.2)
                        .With(() => { foreach (var q in queue) c.Hide(q); foreach (var o in c.All.Where(m => m.Name.StartsWith("cb_", StringComparison.Ordinal)).ToList()) c.Hide(o.Name); })
                        .Title(ctx, "급수대 앞", "몇 주 뒤")
                        .Focus(s.Lens, () => c.Head("k1"), 2.2)
                        .Do(2.4, () => { c.Anim("kj", "talk"); })
                        .Do(4.2, () => { c.Face("k1", Facing(-75.8, -18.4, -74.4, -18.4)); c.Look("k1", "kj"); })
                        .Line(0.6, "복도의 문들은 대부분 닫혀 있었다. 아무도 먼저 문을 두드리지 않았다.", null, 3800)
                        .Line(4.6, "몇 주 뒤, 급수대 줄에서 먼저 인사를 건넨 건 정민이었다. 대답은 짧았지만, 대답은 있었다.", null, 4400);
                    return new List<CineShot> { sh };
                }
            }
            return null;
        }

        // ================================================================== callbacks

        /// <summary>
        /// Someone the player helped walks up to 정민 (standing at spot, facing yaw) from his right front and gestures; the
        /// camera looks over his shoulder at their face. A message callback is read on the phone instead.
        /// </summary>
        public static IEnumerable<CineShot> Meet(EpilogueSet s, string jm, (double x, double z) spot, double yaw, EpilogueCallback cb, double exposure, double fill)
        {
            if (cb == null) yield break;
            if (!cb.InPerson) { yield return Message(s, jm, cb, exposure, fill); yield break; }
            var c = s.Cast; var ctx = s.Ctx;
            string n = "cb_" + cb.Key;
            // they come from 30 degrees right of where he faces, 5 m out, and stop 1.5 m in front of him
            double a = yaw - Math.PI / 6;
            double fx = -Math.Sin(a), fz = -Math.Cos(a);
            var from = (x: spot.x + fx * 5.0, z: spot.z + fz * 5.0);
            var stop = (x: spot.x + fx * 1.5, z: spot.z + fz * 1.5);
            double eyeFar = cb.Preset == "elder" ? EpilogueCast.Eye - 0.12 : EpilogueCast.Eye;
            var shot = Shot(7.5, ShoulderAt(V(spot.x, EpilogueCast.Eye, spot.z), V(stop.x, eyeFar, stop.z), 1.0, 0.42, 0.05, 36, 32), exposure: exposure)
                .With(() =>
                {
                    foreach (var other in c.All.Where(m => m.Name.StartsWith("cb_", StringComparison.Ordinal) && m.Name != n).ToList()) c.Hide(other.Name); // one at a time
                    c.Place(jm, spot.x, spot.z, null, Facing(spot.x, spot.z, stop.x, stop.z));
                    c.Anim(jm, "idle");
                    c.Spawn(n, cb.Preset, from.x, from.z, Facing(from.x, from.z, spot.x, spot.z), "walk");
                    c.Move(n, new[] { stop }, 1.0, cb.Gesture == "wave" ? "wave" : "talk", Facing(stop.x, stop.z, spot.x, spot.z));
                    c.Look(jm, n);
                })
                .Focus(s.Lens, () => c.Head(n), 2.0, 1.2)
                .Line(3.4, cb.Line, cb.Speaker, 4000);
            // a fixed fill would reach 0 m for a camera inside it: a soft light by his shoulder for night shots
            if (fill > 0) shot.Fill = new CineFill { At = () => V(stop.x + 0.6, 2.0, stop.z + 0.4), I = fill, Color = "#ffe1c0", Range = 3.5 };
            if (cb.Gesture == "wave") shot.Do(4.6, () => c.Anim(jm, "wave"));
            yield return shot;
        }

        /// <summary>The three-quarter front framing of someone reading their phone where they stand now (see Message).</summary>
        public static CineCam PhoneFraming(EpilogueCast.Member m)
        {
            double x = m?.X ?? 0, z = m?.Z ?? 0, yaw = m?.Yaw ?? 0, y = m?.Y ?? 0;
            // a three-quarter front at arm's length, a little above his eyes, looking down at the phone and his face
            double a = yaw + Math.PI / 5;
            return Move(V(x - Math.Sin(a) * 1.5, y + 1.72, z - Math.Cos(a) * 1.5), V(x - Math.Sin(a) * 1.3, y + 1.7, z - Math.Cos(a) * 1.3),
                V(x, y + 1.45, z), V(x, y + 1.43, z), 34, 31, 0.01);
        }

        /// <summary>
        /// A message (a letter, a text) 정민 reads on his phone where he stands. Framed when the shot starts: by then he may
        /// have walked somewhere else since the reel was built (the bus reel walks him from the pavilion to the lamp).
        /// </summary>
        public static CineShot Message(EpilogueSet s, string jm, EpilogueCallback cb, double exposure, double fill)
        {
            var c = s.Cast;
            var shot = Shot(7, null, exposure: exposure)
                .Framed(() => PhoneFraming(c[jm]))
                .With(() =>
                {
                    // a visitor from the shot before has gone on their way: the message is his alone
                    foreach (var other in c.All.Where(m => m.Name.StartsWith("cb_", StringComparison.Ordinal)).ToList()) c.Hide(other.Name);
                    c.Stop(jm, "phone"); // the phone pose is a standing one: never while a walk still carries him
                    c.Look(jm, null);
                })
                .Focus(s.Lens, () => c.Head(jm), 2.0)
                .Cue(s.Ctx, 0.5, "phoneMessage")
                .Line(0.9, cb.Line, null, 5200);
            if (fill > 0)
                shot.Fill = new CineFill
                {
                    // the phone's glow, in front of him wherever he stands
                    At = () => { var m = c[jm]; return m == null ? null : V(m.X - Math.Sin(m.Yaw) * 0.45, m.Y + 1.35, m.Z - Math.Cos(m.Yaw) * 0.45); },
                    I = fill, Color = "#dfe8ff", Range = 1.6,
                };
            return shot;
        }

        /// <summary>
        /// A beat on the walk path that stops him at the roadside (a message, a call): the phone pose is a standing one, so
        /// he halts for it and walks on east at the end. The camera stands on the road's north side, clear of the line of
        /// walkers passing on the south lane behind him.
        /// </summary>
        static CineShot RoadsideHalt(EpilogueSet s, string jm, double dur, string pose)
        {
            var c = s.Cast;
            return Shot(dur, null, exposure: 0.2)
                .With(() =>
                {
                    c.Stop(jm, pose);
                    c.Look(jm, null);
                    // a step out of the line to the road's edge (the cut hides it): the walkers behind pass him, not through him
                    var m = c[jm];
                    if (m != null) c.Place(jm, m.X, WalkStart.z - RoadsideStep);
                })
                .Framed(() =>
                {
                    var m = c[jm];
                    if (m == null) return null;
                    double x = m.X, y = m.Y, z = m.Z;
                    return Move(V(x + 1.55, y + 1.66, z - 1.65), V(x + 1.4, y + 1.64, z - 1.5), V(x + 0.15, y + 1.48, z), V(x + 0.15, y + 1.46, z), 36, 33, 0.01);
                })
                .Do(Math.Max(0.5, dur - 0.7), () => c.Move(jm, new[] { (129.0, WalkStart.z) }, 1.1, "idle", -Math.PI / 2));
        }

        /// <summary>
        /// The walk path's driver_text beat (Endings' own line, split where the picture turns): the truck stays off screen
        /// behind the camera (the contract has no vehicle to stage). He stops, turns back toward the road at it, raises a hand
        /// and walks out of frame toward it; the line walks on past the empty spot, and the closing crane leaves him out.
        /// </summary>
        static CineShot TruckStops(EpilogueSet s)
        {
            var c = s.Cast;
            (double x, double z) at = (0, 0);
            return Shot(8.5, null, exposure: 0.2)
                .With(() =>
                {
                    var m = c[JM];
                    if (m == null) return;
                    c.Stop(JM, "idle");
                    c.Look(JM, null);
                    c.Place(JM, m.X, WalkStart.z - RoadsideStep); // out of the line, at the road's edge (see RoadsideHalt)
                    at = (m.X, m.Z);
                    c.Face(JM, Facing(m.X, m.Z, m.X - 6.0, m.Z - 0.8)); // back along the road, where it pulled in
                })
                .Framed(() =>
                {
                    var m = c[JM];
                    if (m == null) return null;
                    // in front of him on the road's north side, so what he looks at stands behind the camera
                    return Move(V(m.X - 2.2, m.Y + 1.6, m.Z - 1.5), V(m.X - 2.05, m.Y + 1.6, m.Z - 1.42), V(m.X, m.Y + 1.5, m.Z), V(m.X, m.Y + 1.48, m.Z), 36, 34, 0.012);
                })
                .Focus(s.Lens, () => c.Head(JM), 2.4)
                .Line(1.0, "국도에서 낯익은 화물차가 섰다. 문자를 받았던 김 기사님이었다.", null, 4200)
                .Do(2.4, () => c.Anim(JM, "wave"))
                .Do(5.2, () => c.Move(JM, new[] { (at.x - 1.4, at.z - 0.3), (at.x - 3.4, at.z - 0.1) }, 1.05, "idle"))
                .Line(5.6, "남은 길은 조수석에서 갔다.", null, 2800);
        }

        /// <summary>A message read on the walk path: he stops at the roadside to read it, then walks on.</summary>
        static CineShot MessageWalking(EpilogueSet s, string jm, EpilogueCallback cb) =>
            RoadsideHalt(s, jm, 7, "phone")
                .Focus(s.Lens, () => s.Cast.Head(jm), 2.2)
                .Cue(s.Ctx, 0.5, "phoneMessage")
                .Line(0.8, cb.Line, null, 5200);

        // ---- small helpers ----

        static CineShot WithCam(this CineShot s, Func<double, double, CinePose> fn) { s.Cam = null; s.CamFn = fn; return s; }

        /// <summary>A camera standing at p that turns to keep a moving subject in frame (fov eased from f0 to f1).</summary>
        static Func<double, double, CinePose> Pan(double[] p, Func<double[]> at, double[] aim, double f0, double f1)
        {
            double[] last = null;
            return (k, sec) =>
            {
                var a = at() ?? last ?? V(p[0], p[1], p[2] - 1);
                last = a;
                double e = k * k * (3 - 2 * k);
                return new CinePose(V(p[0], p[1], p[2]), V(a[0] + aim[0], a[1] + aim[1], a[2] + aim[2]), f0 + (f1 - f0) * e);
            };
        }

        static void Let<T>(this T x, Action<T> a) where T : class { if (x != null) a(x); }

        /// <summary>Over-the-shoulder from fixed heads (see EpilogueShots.Shoulder): near = whose shoulder, far = whose face.</summary>
        public static CineCam ShoulderAt(double[] near, double[] far, double back, double side, double lift, double fov0, double fov1)
        {
            double dx = far[0] - near[0], dz = far[2] - near[2], d = Math.Sqrt(dx * dx + dz * dz);
            if (d < 1e-3) { dx = 0; dz = -1; d = 1; }
            double ux = dx / d, uz = dz / d, rx = -uz, rz = ux;
            double[] P(double bk) => V(near[0] - ux * bk + rx * side, near[1] + lift, near[2] - uz * bk + rz * side);
            return Move(P(back), P(back - 0.15), far, V(far[0], far[1] - 0.02, far[2]), fov0, fov1, 0.012);
        }
    }
}
