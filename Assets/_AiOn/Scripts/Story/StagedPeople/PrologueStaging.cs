// The prologue's office stretch, staged (stream "scenes-people", Story/Prologue.cs): the five signals at the desk each get
// a held shot on the medium the signal came through (the dashboard on the desk monitor, the partner's mail read on the
// same monitor, the colleague beside the desk, the phone on the desk, 정민 on a call) with the three labels as "desk"
// chips beside it and a small reaction per pick; 윤 팀장, seated at the lead desk, is framed over 정민's shoulder when he
// speaks. Only Stage calls: under FakeStoryHost every member here is a no-op and Prologue
// records exactly what it recorded before (StagedPeopleTests).
// Story frame: x east, y up, z south. The office floor is y 0; eyes stand 1.35 to 1.6 m above it.
using System;
using System.Threading.Tasks;

namespace AiOn.Story
{
    public static class PrologueStaging
    {
        // ---------------------------------------------------------------- shots (QA finds them: StageShots.Discover)

        /// <summary>Over the chair at the desk monitor (the dashboard is drawn at desk + (-0.26, 1.04, -1.11)).</summary>
        public static readonly StageShot Monitor = new StageShot("prologue.signal.cancel", "office")
            .From(StageRef.Of("desk").World(0.45, 1.35, 0.55)).Look(StageRef.Of("desk").World(-0.26, 1.04, -1.11)).Lens(30)
            .Pushed(dolly: 0.22, seconds: 7).Shows("the desk monitor, the dashboard's cancellations row in the middle");

        /// <summary>
        /// The partner's notice came by mail ("B물류 공식 메일"), so it is read where 정민 reads mail: on the desk monitor,
        /// closer and from over the chair (the dashboard's "서해안 노선 · 운송 지연 공지" row is on the same screen).
        /// </summary>
        public static readonly StageShot Mail = new StageShot("prologue.signal.partner", "office")
            .From(StageRef.Of("desk").World(0.15, 1.32, 0.4)).Look(StageRef.Of("desk").World(-0.26, 1.0, -1.11)).Lens(24)
            .Pushed(dolly: 0.12, seconds: 7).Shows("the desk monitor up close, where the partner's mail is read");

        /// <summary>The colleague standing by the next chair, talking to the desk; seen past the desk's east end.</summary>
        public static readonly StageShot Colleague = new StageShot("prologue.signal.cause", "office")
            .From(StageRef.Of("desk").World(0.75, 1.5, 0.75)).Look(StageRef.Of("desk").World(-1.15, 1.5, 0.7)).Lens(32)
            .Pushed(dolly: 0.15, seconds: 6).Shows("the colleague by the next chair, half turned to 정민's seat");

        /// <summary>Down at the phone lying by the keyboard (the chat lights it up).</summary>
        public static readonly StageShot Phone = new StageShot("prologue.signal.water", "office")
            .From(StageRef.Of("desk").World(0.45, 1.45, 0.75)).Look(StageRef.Of("desk").World(0.25, 0.78, -0.7)).Lens(28)
            .Pushed(dolly: 0.12, seconds: 6).Shows("the phone on the desk, its screen glowing");

        /// <summary>정민 at his seat on a call, from the aisle east of the desk.</summary>
        public static readonly StageShot Call = new StageShot("prologue.signal.embassy", "office")
            .From(StageRef.Of("desk").World(1.8, 1.5, 0.6)).Look(StageRef.Of("desk").World(0, 1.45, -0.05)).Lens(32)
            .Pushed(dolly: 0.15, seconds: 6).Shows("정민 at the desk, phone to his ear");

        /// <summary>
        /// 윤 팀장 seated behind the lead desk, over 정민's right shoulder: 정민 stands at LeadSpot facing east (his
        /// stand-in is in the frame), the eye 0.9 m behind him and 0.45 m to his right, looking at 윤 팀장's head.
        /// </summary>
        public static readonly StageShot Lead = new StageShot("prologue.lead", "office")
            .From(StageRef.Of("npc:coworker").World(-2.8, 1.6, 0.45)).Look(StageRef.Of("npc:coworker").Up(1.2)).Lens(32)
            .Pushed(dolly: 0.2, seconds: 9).Shows("윤 팀장 seated at the lead desk, over 정민's shoulder");

        /// <summary>Where 정민 stands across the lead desk from 윤 팀장 (facing east, toward him).</summary>
        static readonly StageRef LeadSpot = StageRef.Of("npc:coworker").World(-1.9, 0, 0);

        public static readonly StageShot[] Shots = { Monitor, Mail, Colleague, Phone, Call, Lead };

        /// <summary>The signal's shot, by Prologue.Signals id (null for an unknown id: the talk plays plain).</summary>
        public static StageShot ShotOf(string signalId) => signalId switch
        {
            "cancel" => Monitor, "partner" => Mail, "cause" => Colleague, "water" => Phone, "embassy" => Call, _ => null,
        };

        /// <summary>Where the label chips sit for a signal: beside the thing itself.</summary>
        public static StageRef AnchorOf(string signalId) => signalId switch
        {
            "cancel" => StageRef.Of("desk").World(-0.26, 1.25, -1.11),
            "partner" => StageRef.Of("desk").World(-0.26, 1.2, -1.11),
            "cause" => StageRef.Of("desk").World(-1.15, 1.45, 0.7),
            "water" => StageRef.Of("desk").World(0.25, 0.85, -0.7),
            "embassy" => StageRef.Of("desk").World(0, 1.45, 0),
            _ => null,
        };

        /// <summary>The side of the anchor the chips take (the side away from the wall or the subject's face).</summary>
        public static string SideOf(string signalId) => signalId switch
        {
            "cancel" => "right", "partner" => "left", "cause" => "right", "water" => "left", "embassy" => "left", _ => null,
        };

        /// <summary>The seat: 정민 sits facing the monitor (north).</summary>
        static readonly StageRef Seat = StageRef.Of("spawn:desk");

        // ---------------------------------------------------------------- the desk

        /// <summary>
        /// The desk hold: the camera settles on the monitor (the "five signals" card comes over it) and stays on the desk
        /// until disposed. 정민 is put at his seat so the colleague turns to him.
        /// </summary>
        public static DeskHold Desk(StoryContext ctx)
        {
            var d = new DeskHold(ctx) { Hold = Stage.Hold(ctx, Monitor, 0.8) };
            Stage.StandAt(ctx, Seat, 0);
            return d;
        }

        /// <summary>
        /// The desk hold. A body a signal brought stays in its shot until the next signal's cut has moved the camera away
        /// (it does not vanish on screen); the last one goes with the hold.
        /// </summary>
        public sealed class DeskHold : IDisposable
        {
            readonly StoryContext _ctx;
            internal IDisposable Hold;
            internal StageActor Left = StageActor.None;
            internal DeskHold(StoryContext ctx) { _ctx = ctx; }

            /// <summary>The next signal at this desk (see PrologueStaging.Signal).</summary>
            public Task<SignalBeat> Signal(string signalId) => PrologueStaging.Signal(_ctx, signalId, this);

            public void Dispose() => Hold?.Dispose();
        }

        /// <summary>
        /// One signal: a cut to its shot, who is in it, the "desk" chips beside the thing, a beat for the move to land.
        /// Dispose ends the chips; the body the signal brought is taken away after the next cut (inside a DeskHold) or at
        /// once (without one).
        /// </summary>
        public static async Task<SignalBeat> Signal(StoryContext ctx, string signalId, DeskHold desk = null)
        {
            var beat = new SignalBeat(ctx, desk);
            var shot = ShotOf(signalId);
            if (shot == null || !Stage.Staged(ctx)) return beat;
            Stage.Cut(ctx, shot, 0.7);
            var left = desk == null ? StageActor.None : desk.Left; // the previous signal's body, still in the old shot
            if (desk != null) desk.Left = StageActor.None;
            switch (signalId)
            {
                case "cause":
                    beat.Who = Stage.ActorFacing(ctx, "crowd4", StageRef.Of("desk").World(-1.15, 0, 0.7), Seat, "talk", "colleague");
                    break;
                case "water":
                    Stage.Light(ctx, StageRef.Of("desk").World(0.25, 0.95, -0.7), 1.4, "#a8d4ff", 1.6, 1);
                    beat.Glow = true;
                    break;
                case "embassy":
                    beat.Who = Stage.Actor(ctx, "jeongmin", Seat, -1.5, "phone", "self");
                    break;
            }
            Stage.Focus(ctx, AnchorOf(signalId), 2.4);
            beat.Present = Stage.Presenting(ctx, "desk", AnchorOf(signalId), SideOf(signalId));
            await Stage.Beat(ctx, 0.45);
            left.Remove(); // the camera has mostly left the old shot by now
            return beat;
        }

        /// <summary>What one signal brought on: the person, the glow and the chips. Dispose is safe twice.</summary>
        public sealed class SignalBeat : IDisposable
        {
            readonly StoryContext _ctx;
            readonly DeskHold _desk;
            internal StageActor Who = StageActor.None;
            internal IDisposable Present;
            internal bool Glow;
            bool _done;

            internal SignalBeat(StoryContext ctx, DeskHold desk = null) { _ctx = ctx; _desk = desk; }

            /// <summary>The small answer to a pick: a nod and a lean in when it was right, a step back when it was not.</summary>
            public Task React(bool right)
            {
                var who = Who;
                return Stage.React(_ctx, right ? "ok" : "miss", new StageReactions
                {
                    ["ok"] = b => b.Nod(who).Push(0.22, 0.8).For(0.9),
                    ["miss"] = b => b.LookAt(who, "player").Push(-0.12, 0.7).For(0.8),
                });
            }

            public void Dispose()
            {
                if (_done) return;
                _done = true;
                Present?.Dispose();
                if (Glow) Stage.LightOff(_ctx, 1);
                Stage.Focus(_ctx, null);
                if (_desk != null) _desk.Left = Who; // still in frame: the next cut takes it away
                else Who.Remove();
            }
        }

        // ---------------------------------------------------------------- 윤 팀장

        /// <summary>
        /// 윤 팀장 when 정민 comes to the lead desk: held on him over 정민's shoulder (a stand-in in the frame), the two
        /// answers beside him. He stays in his chair (the level seats him; there is no seated talking clip, so only his
        /// head turns and nods). Dispose ends the moment (he goes back to how the level had him).
        /// </summary>
        public static LeadMoment Leader(StoryContext ctx)
        {
            var m = new LeadMoment(ctx);
            m.Hold = Stage.Moment(ctx, Lead, new StagePresent(null, StageRef.Of("npc:coworker").Up(1.2), "left"), 0.6);
            Stage.StandAt(ctx, LeadSpot, -Math.PI / 2);
            Stage.Actor(ctx, "jeongmin", LeadSpot, -Math.PI / 2, "idle", "self");
            m.Who = Stage.Npc(ctx, "coworker").LookAt("player");
            return m;
        }

        public sealed class LeadMoment : IDisposable
        {
            readonly StoryContext _ctx;
            internal IDisposable Hold;
            internal StageActor Who = StageActor.None;
            internal LeadMoment(StoryContext ctx) { _ctx = ctx; }

            /// <summary>He hears the answer: a still beat and the camera leaning in for "war", a nod for "ok".</summary>
            public Task React(string pick)
            {
                var who = Who;
                return Stage.React(_ctx, pick, new StageReactions
                {
                    ["war"] = b => b.Push(0.18, 0.9).For(1.1),
                    ["*"] = b => b.Nod(who).Push(0.12, 0.8).For(0.9),
                });
            }

            /// <summary>His last lines: he looks up at 정민 again (seated: no standing talk clip).</summary>
            public void Talk() => Who.LookAt("player");

            public void Dispose() => Hold?.Dispose();
        }
    }
}
