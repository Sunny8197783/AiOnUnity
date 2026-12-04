// 3장 「산에서 내려온 사람들」 at home, staged (stream "scenes-people", Story/MountainScene.cs). Nobody comes on screen in
// this scene through the engine (MountainSceneTests: no SpawnPerson), so the shots hold on 302호 itself: 정민 with the
// phone in the living room while the group chat fills up (the front door instead when the phone is dead and the claim
// is a voice in the corridor), the radio on the living-room table for the official word (only when the radio works:
// otherwise the building's announcement plays over the room), the front door when 정민 reaches for the bag and 서연
// speaks through it, the door and the intercom's glow for the courier (the "intercom" skin, three chips, and the
// courier himself at the open door when 정민 opens it), and the living-room window for the object on the lawn (the lawn
// and the children are what the window view shows; nothing is built outside). The "phone" skin is kept for what is
// really on the phone: the group chat's reply. Only Stage calls: under FakeStoryHost every member is a no-op. The
// bodies (정민's stand-in, the courier) exist only through the stage's silent fx (never ctx.Engine.SpawnPerson).
// Story frame: x east, y up, z south. 302호's floor is y 5.75 (5.6 in the entry); eyes stand 1.5 to 1.7 m above it.
using System;
using System.Threading.Tasks;

namespace AiOn.Story
{
    public static class MountainStaging
    {
        // ---------------------------------------------------------------- shots

        /// <summary>정민 in the living room from the window side, a front quarter: the phone in his hands is seen.</summary>
        public static readonly StageShot Chat = new StageShot("mountain.chat", "apartment")
            .From(StageRef.Of("homeWindow").World(0, 1.55, -0.55)).Look(StageRef.Of("homeWindow").World(0.6, 1.38, -2.05)).Lens(52)
            .Pushed(dolly: 0.3, seconds: 12).Shows("정민 in the dim living room seen from the window side, the phone lit in his hands");

        /// <summary>The radio on the living-room table.</summary>
        public static readonly StageShot Radio = new StageShot("mountain.radio", "apartment")
            .From(StageRef.Of("homeRadio").World(0.9, 1.5, -1.6)).Look(StageRef.Of("homeRadio").Up(0.55)).Lens(32)
            .Pushed(dolly: 0.2, seconds: 8).Shows("the radio on the living-room table");

        /// <summary>The front door from the hall passage (서연 speaks through it).</summary>
        public static readonly StageShot Door = new StageShot("mountain.door", "apartment")
            .From(StageRef.Of("homeExitDoor").World(-0.4, 1.68, 2.6)).Look(StageRef.Of("homeExitDoor").World(0, 1.2, -0.35)).Lens(40)
            .Pushed(dolly: 0.2, seconds: 8).Shows("302호's front door, shut, from the hall");

        /// <summary>Closer on the door with the intercom screen glowing on the wall beside it.</summary>
        public static readonly StageShot Intercom = new StageShot("mountain.intercom", "apartment")
            .From(StageRef.Of("homeExitDoor").World(-0.475, 1.68, 2.1)).Look(StageRef.Of("homeExitDoor").World(-0.35, 1.3, -0.3)).Lens(36)
            .Pushed(dolly: 0.35, seconds: 10).Shows("the shut front door and the intercom's blue glow on the wall to its left");

        /// <summary>The living-room window: the car park's lawn is out there (the window view).</summary>
        public static readonly StageShot Window = new StageShot("mountain.window", "apartment")
            .From(StageRef.Of("homeWindow").World(0.7, 1.55, -2.05)).Look(StageRef.Of("homeWindow").World(0, 1.2, 0.3)).Lens(38)
            .Pushed(dolly: 0.4, seconds: 9).Shows("the living-room window, the lawn by the car park below it");

        /// <summary>From the entry passage through the open front door: the courier in the corridor.</summary>
        public static readonly StageShot CourierShot = new StageShot("mountain.courier", "apartment")
            .From(StageRef.Of("homeExitDoor").World(-0.475, 1.65, 1.4)).Look(StageRef.Of("homeExitDoor").World(0.375, 1.6, -1.4)).Lens(36)
            .Pushed(dolly: 0.15, seconds: 6).Shows("the open front door, the courier with his big bag in the corridor outside");

        public static readonly StageShot[] Shots = { Chat, Radio, Door, Intercom, Window, CourierShot };

        /// <summary>정민 standing in the living room with the phone (the stand-in's place and the chips' anchor).</summary>
        static readonly StageRef ChatSpot = StageRef.Of("homeWindow").World(0.6, 0, -2.05);
        static readonly StageRef ChatAnchor = StageRef.Of("homeWindow").World(0.6, 1.25, -2.05);
        /// <summary>Where the courier stands in the corridor: beside the doorway, clear of the leaf's outward swing.</summary>
        static readonly StageRef CourierAt = StageRef.Of("homeExitDoor").World(0.375, 0, -1.4);

        /// <summary>The intercom screen on the hall wall left of the door, at eye height (its glow and the chips' anchor).</summary>
        public static readonly StageRef IntercomScreen = StageRef.Of("homeExitDoor").World(-0.75, 1.55, -0.25);
        /// <summary>The screen's glow, a hand in front of it (World on a ref replaces its offset, so this is spelled out).</summary>
        public static readonly StageRef IntercomGlow = StageRef.Of("homeExitDoor").World(-0.75, 1.55, -0.13);

        // ---------------------------------------------------------------- the rumour

        /// <summary>
        /// The group chat: held on 정민 with the phone in the living room, the claim and his own judgement beside him in
        /// the plain box (RumorScene asks both in one go, and his judgement is not a chat message). When the phone is dead
        /// the claim is a voice in the corridor: held on the front door instead. Until disposed.
        /// </summary>
        public static Moment Rumour(StoryContext ctx, bool phone)
        {
            if (!phone)
            {
                var atDoor = new Moment(ctx) { Shot = Door, Hold = Stage.Moment(ctx, Door, new StagePresent(null, StageRef.Of("homeExitDoor").Up(1.4), "right"), 0.8) };
                Stage.StandAt(ctx, StageRef.Of("homeExitDoor").World(-0.475, 0, 2.2), 0); // in the hall, clear of the door's auto radius
                EntryLight(ctx);
                return atDoor;
            }
            var hold = new Moment(ctx) { Shot = Chat, Hold = Stage.Moment(ctx, Chat, new StagePresent(null, ChatAnchor, "right"), 0.8) };
            Stage.StandAt(ctx, ChatSpot, Math.PI);
            Stage.Actor(ctx, "jeongmin", ChatSpot, Math.PI, "idle", "self").Prop("phone");
            Stage.Focus(ctx, StageRef.Of("homeWindow").World(0.6, 1.1, -2.05), 2.8);
            return hold;
        }

        /// <summary>The group chat's reply, which really is on the phone: the "phone" skin beside 정민 until disposed.</summary>
        public static IDisposable ChatReply(StoryContext ctx) => Stage.Presenting(ctx, "phone", ChatAnchor, "right");

        /// <summary>
        /// The official word. With a working radio: a cut to the radio with the talk beside it; disposed, back to the
        /// rumour's own shot (정민 with the phone, or the front door).
        /// Without one the same words are the building's announcement (관리사무소 안내방송): no cut to a dead radio, the
        /// camera stays where it is and the talk is drawn plain.
        /// </summary>
        public static IDisposable OfficialWord(StoryContext ctx, bool radio, Moment rumour = null) =>
            radio ? new Aside(ctx, Radio, null, StageRef.Of("homeRadio").Up(0.6), "right", rumour?.Shot ?? Chat) : Stage.Presenting(ctx, null);

        /// <summary>
        /// 정민 reaches for the bag in the entry and 서연 speaks through the front door: a cut to the door, the talks beside
        /// it. The rumour's hold ends right after, so disposing it does not cut back (no second camera move).
        /// </summary>
        public static IDisposable ThroughTheDoor(StoryContext ctx)
        {
            var a = new Aside(ctx, Door, null, StageRef.Of("homeExitDoor").Up(1.4), "right", null);
            EntryLight(ctx);
            return a;
        }

        /// <summary>The entry lamp: without it the shut front door is a black frame in the blackout.</summary>
        static void EntryLight(StoryContext ctx) => Stage.Light(ctx, StageRef.Of("homeExitDoor").World(-0.3, 1.95, 1.1), 2.4, "#ffe6c4", 4, 1);

        /// <summary>A cut inside the rumour's hold to another shot with its own presentation, and back (when back is set).</summary>
        sealed class Aside : IDisposable
        {
            readonly StoryContext _ctx;
            readonly IDisposable _present;
            readonly StageShot _back;
            bool _done;
            public Aside(StoryContext ctx, StageShot shot, string skin, StageRef anchor, string side, StageShot back)
            {
                _ctx = ctx; _back = back;
                Stage.Cut(ctx, shot, 0.6);
                _present = Stage.Presenting(ctx, skin, anchor, side);
            }
            public void Dispose()
            {
                if (_done) return;
                _done = true;
                _present.Dispose();
                if (_back != null) Stage.Cut(_ctx, _back, 0.6);
            }
        }

        // ---------------------------------------------------------------- the courier

        /// <summary>
        /// The courier: held on the shut door, the intercom screen glowing beside it, the three answers drawn as the
        /// intercom. 정민 stands in the hall facing the door, further than the front door's auto radius (1.4 m from its
        /// middle), so the door stays shut while he decides. Until disposed.
        /// </summary>
        public static Moment Courier(StoryContext ctx)
        {
            var m = new Moment(ctx) { Hold = Stage.Moment(ctx, Intercom, new StagePresent("intercom", IntercomScreen, "left"), 0.7) };
            Stage.StandAt(ctx, StageRef.Of("homeExitDoor").World(-0.2, 0, 1.25), 0);
            Stage.Light(ctx, IntercomGlow, 2.2, "#9fd0ff", 2.2);
            Stage.Focus(ctx, IntercomScreen, 2.8);
            return m;
        }

        /// <summary>The courier's answer lands: the door swings into view for "open", the screen blinks again for "silent".</summary>
        public static Task CourierPick(StoryContext ctx, string pick) => Stage.React(ctx, pick, new StageReactions
        {
            ["open"] = b => b.Focus(StageRef.Of("homeExitDoor").Up(1.2)).Push(0.3, 0.9).For(1.0),
            ["silent"] = b => b.Light(IntercomGlow, 3.4, "#9fd0ff", 2.4).Push(-0.1, 0.8).For(1.1),
            ["ask"] = b => b.Push(0.18, 0.8).For(0.8),
            ["office"] = b => b.Light(IntercomGlow, 2.6, "#bfe3ff", 2.2).Push(0.12, 0.8).For(0.8),
            ["police"] = b => b.Push(-0.12, 0.8).For(0.8),
        });

        /// <summary>
        /// 정민 opened the door: he steps up to it (inside the door's auto radius, so the level's own front door swings
        /// open), and the courier stands in the corridor with his big bag while he thanks him, the talk beside him in the
        /// plain box (no longer the intercom's screen). Inside the Courier hold: the hold's end takes the courier away and
        /// puts 정민 back, and the door closes behind him.
        /// </summary>
        public static void CourierAtTheDoor(StoryContext ctx)
        {
            Stage.StandAt(ctx, StageRef.Of("homeExitDoor").World(0.25, 0, 0.55), 0);
            Stage.Cut(ctx, CourierShot, 0.7);
            Stage.ActorFacing(ctx, "crowd17", CourierAt, StageRef.Of("homeExitDoor"), "talk", "courier").Prop("backpack");
            Stage.Focus(ctx, CourierAt.Up(1.55), 2.8);
            Stage.Present(ctx, null, CourierAt.Up(1.4), "right");
        }

        // ---------------------------------------------------------------- the object on the lawn

        /// <summary>The object on the lawn: held at the window, the answers beside it. Until disposed.</summary>
        public static Moment Lawn(StoryContext ctx)
        {
            var m = new Moment(ctx) { Hold = Stage.Moment(ctx, Window, new StagePresent(null, StageRef.Of("homeWindow").World(0, 1.2, 0.3), "right"), 0.7) };
            Stage.StandAt(ctx, StageRef.Of("homeWindow").World(0.2, 0, -0.9), Math.PI);
            Stage.Focus(ctx, StageRef.Of("homeWindow").World(0, 1.1, 0.3), 2.8);
            return m;
        }

        /// <summary>A pick at the window: leaning in to shout, a step back from going down or the phone.</summary>
        public static Task LawnPick(StoryContext ctx, string pick) => Stage.React(ctx, pick, new StageReactions
        {
            ["shout"] = b => b.Push(0.35, 0.8).For(1.0),
            ["*"] = b => b.Push(-0.2, 0.8).For(0.9),
        });

        /// <summary>A held moment (Dispose is safe twice).</summary>
        public sealed class Moment : IDisposable
        {
            readonly StoryContext _ctx;
            internal IDisposable Hold;
            /// <summary>The shot the moment holds on (an aside cuts back to it).</summary>
            internal StageShot Shot;
            internal Moment(StoryContext ctx) { _ctx = ctx; }
            public void Dispose() => Hold?.Dispose();
        }
    }
}
