// D-2 이웃과 비상 연락 정하기, staged (stream "scenes-people", Story/PrepActions.cs TalkSeoyeon / TalkManager / TalkClerk):
// each of the three is introduced by a held shot on them and a gesture (서연 in 303's open door, 박 소장 come out to the
// lobby side of the management office window, 이수아 behind the store counter), and the answers sit beside the person
// they concern.
// Only Stage calls: under FakeStoryHost every member is a no-op and the chapter records what it recorded before.
// The NPCs are the level's own (borrowed: each goes back to how the level had them when the moment ends).
// Story frame: x east, y up, z south. The 3F corridor floor is y 5.6 (walls at z -1.78 and -0.12); the lobby and the
// store floors are y 0.
using System;
using System.Threading.Tasks;

namespace AiOn.Story
{
    public static class NeighbourStaging
    {
        /// <summary>303's open door from the corridor, 서연 standing in it.</summary>
        public static readonly StageShot Seoyeon = new StageShot("prep.meet.seoyeon", "apartment")
            .From(StageRef.Of("seoyeonDoor").World(-0.875, 1.55, -0.7)).Look(StageRef.Of("npc:seoyeon").Up(1.5)).Lens(36)
            .Pushed(dolly: 0.2, seconds: 9).Need("seoyeonDoor", "open").Shows("서연 in 303's open doorway, the corridor light on her");

        /// <summary>
        /// 박 소장 come out to the lobby side of his office window (the level keeps him behind the office wall at x 9, which
        /// the lobby cannot see through: Meet moves him to ManagerAt for the moment, as TownStaging does).
        /// </summary>
        public static readonly StageShot Manager = new StageShot("prep.meet.manager", "apartment")
            .From(StageRef.Of("managerWindow").World(-1.6, 1.6, 0.7)).Look(StageRef.Of("managerWindow").World(0.2, 1.5, -0.5)).Lens(34)
            .Pushed(dolly: 0.25, seconds: 10).Shows("박 소장 at the management office window, on the lobby side");

        /// <summary>Where 박 소장 stands for the meeting: in front of his window, on the lobby side (floor).</summary>
        public static readonly StageRef ManagerAt = StageRef.Of("managerWindow").World(0.2, 0, -0.5);

        /// <summary>이수아 behind the counter, from the aisle by the coffee machine.</summary>
        public static readonly StageShot Clerk = new StageShot("prep.meet.clerk", "store")
            .From(StageRef.Of("storeCounter").World(-0.8, 1.6, 1.2)).Look(StageRef.Of("npc:clerk").Up(1.5)).Lens(34)
            .Pushed(dolly: 0.2, seconds: 9).Shows("이수아 behind the counter, the shelves behind her");

        public static readonly StageShot[] Shots = { Seoyeon, Manager, Clerk };

        /// <summary>
        /// One neighbour: held on them, a greeting gesture, the talks and answers beside them, 정민 standing where the
        /// fiction has him. Dispose ends the moment.
        /// </summary>
        public static Meeting Meet(StoryContext ctx, string who)
        {
            var m = new Meeting(ctx);
            switch (who)
            {
                case "seoyeon":
                    m.Hold = Stage.Moment(ctx, Seoyeon, new StagePresent(null, StageRef.Of("npc:seoyeon").Up(1.3), "left"), 0.6);
                    Stage.StandAt(ctx, StageRef.Of("seoyeonDoor").World(-0.275, 0, -0.45), Math.PI);
                    m.Who = Stage.Npc(ctx, "seoyeon").Show().Anim("wave").LookAt("player");
                    break;
                case "manager":
                    m.Hold = Stage.Moment(ctx, Manager, new StagePresent(null, StageRef.Of("managerWindow").World(0.2, 1.3, -0.5), "left"), 0.6);
                    // 정민 a step back in the lobby, facing him (he goes back to his office when the moment ends)
                    Stage.StandAt(ctx, StageRef.Of("managerWindow").World(-0.9, 0, 0.1), StageMath.YawToward(-0.9, 0.1, 0.2, -0.5));
                    m.Who = Stage.Npc(ctx, "manager").MoveTo(ManagerAt, Math.PI / 2).Show().Anim("wave").LookAt("player");
                    break;
                case "clerk":
                    m.Hold = Stage.Moment(ctx, Clerk, new StagePresent(null, StageRef.Of("npc:clerk").Up(1.3), "left"), 0.6);
                    Stage.StandAt(ctx, StageRef.Of("storeCounter").World(-0.1, 0, 0), -Math.PI / 2);
                    m.Who = Stage.Npc(ctx, "clerk").Anim("wave").LookAt("player");
                    break;
            }
            return m;
        }

        public sealed class Meeting : IDisposable
        {
            readonly StoryContext _ctx;
            internal IDisposable Hold;
            internal StageActor Who = StageActor.None;
            internal Meeting(StoryContext ctx) { _ctx = ctx; }

            /// <summary>After the greeting: talking.</summary>
            public async Task Talk()
            {
                await Stage.Beat(_ctx, 0.9);
                Who.Anim("talk");
            }

            /// <summary>A gesture toward something (서연 shows her card, 박 소장 points the way out).</summary>
            public void Point() => Who.Anim("point");

            /// <summary>The answer lands on them: a nod, or (to a goodbye) a small wave.</summary>
            public Task React(string pick) => Stage.React(_ctx, pick, new StageReactions
            {
                ["bye"] = b => b.Anim(Who, "wave").For(1.1),
                ["no"] = b => b.Anim(Who, "idle").For(0.8),
                ["*"] = b => b.Nod(Who).Anim(Who, "talk").Push(0.15, 0.8).For(0.9),
            });

            public void Dispose() => Hold?.Dispose();
        }
    }
}
