// 2장 「304호의 계단」 at her door, staged (stream "scenes-people", Story/ElderPovScene.cs): while 304호 어르신 decides,
// the camera holds on her doorway, then on her beside the shoe cabinet with the candle (what she takes, what she
// leaves; the choices sit beside the candle and the cabinet), then down the long dark corridor to the stairs she cannot
// see the end of (wait or go sits beside it); 정민 and 박 소장 (spawned by the
// scene itself) are framed over her shoulder when they speak, and she is seen past them when she answers. She is the
// player here, so every shot keeps the player's body on screen (ShowPlayer). The long point-of-view card stays a card.
// Only Stage calls: under FakeStoryHost every member is a no-op and the scene records what it recorded before.
// Story frame: x east, y up, z south. The 3F corridor floor is y 5.6 and its walls stand at z -1.78 and z -0.12.
using System;
using System.Threading.Tasks;

namespace AiOn.Story
{
    public static class ElderPovStaging
    {
        static readonly double X = ElderPovScene.Door.X, Z = ElderPovScene.Door.Z, F = Cutscenes.F3;

        /// <summary>Her doorway: her, a step out of 304, the candlelit door behind her.</summary>
        public static readonly StageShot Doorway = new StageShot("elderpov.doorway", "apartment") { ShowPlayer = true }
            .From(StageRef.At(X - 2.0, F + 1.45, Z - 0.35)).Look(StageRef.At(X + 0.9, F + 1.1, Z + 0.65)).Lens(36)
            .Pushed(dolly: 0.3, seconds: 10).Shows("304호 어르신 at her door, the candle's glow inside");

        /// <summary>
        /// Her at the door with the shoe cabinet and its candle beside her: from the open side of the corridor, so she sits
        /// at the edge of the frame (the sight line passes about 0.45 m from her) and the candle she decides about is seen.
        /// </summary>
        public static readonly StageShot Hands = new StageShot("elderpov.hands", "apartment") { ShowPlayer = true }
            .From(StageRef.At(X - 0.8, F + 1.4, Z + 0.4)).Look(StageRef.At(X + 0.9, F + 0.95, Z + 0.5)).Lens(30)
            .Pushed(dolly: 0.2, seconds: 8).Shows("her at the frame's edge, the shoe cabinet and its candle beside her");

        /// <summary>From behind her, down the corridor toward the stairs: the dark she has to walk.</summary>
        public static readonly StageShot Corridor = new StageShot("elderpov.corridor", "apartment") { ShowPlayer = true }
            .From(StageRef.At(X + 1.0, F + 1.5, Z + 0.25)).Look(StageRef.At(X - 2.6, F + 1.2, Z - 0.15)).Lens(40)
            .Pushed(dolly: 0.25, seconds: 10).Shows("the dark 3F corridor toward the stairs, her shoulder in the foreground");

        /// <summary>정민 where the scene puts him (her door x - 2.3), over her shoulder.</summary>
        public static readonly StageShot AtJeongmin = new StageShot("elderpov.jeongmin", "apartment") { ShowPlayer = true }
            .From(StageRef.At(X + 0.9, F + 1.45, Z - 0.4)).Look(StageRef.At(X - 2.3, F + 1.55, Z - 0.1)).Lens(34)
            .Shows("정민 in the corridor, seen past her shoulder");

        /// <summary>박 소장 where the scene puts him (her door x - 2.2), over her shoulder.</summary>
        public static readonly StageShot AtManager = new StageShot("elderpov.manager", "apartment") { ShowPlayer = true }
            .From(StageRef.At(X + 0.9, F + 1.45, Z - 0.4)).Look(StageRef.At(X - 2.2, F + 1.6, Z - 0.1)).Lens(34)
            .Shows("박 소장 with his torch, seen past her shoulder");

        /// <summary>Her, when she answers, seen past whoever stands with her.</summary>
        public static readonly StageShot Her = new StageShot("elderpov.her", "apartment") { ShowPlayer = true }
            .From(StageRef.At(X - 3.4, F + 1.55, Z + 0.35)).Look(StageRef.At(X, F + 1.4, Z)).Lens(34)
            .Shows("304호 어르신 answering, the other person's shoulder in the foreground");

        public static readonly StageShot[] Shots = { Doorway, Hands, Corridor, AtJeongmin, AtManager, Her };

        /// <summary>Where her candle stands (ElderPovScene's own CandleAt, so the light and focus follow the real candle).</summary>
        static readonly StageRef Candle = StageRef.At(ElderPovScene.CandleAt.X, ElderPovScene.CandleAt.Y, ElderPovScene.CandleAt.Z);
        /// <summary>The shoe cabinet the bag would be packed at (just below the candle).</summary>
        static readonly StageRef Cabinet = StageRef.At(ElderPovScene.CandleAt.X, ElderPovScene.CandleAt.Y - 0.25, ElderPovScene.CandleAt.Z);
        /// <summary>Down the corridor toward the stairs (the Corridor shot's target).</summary>
        static readonly StageRef Stairward = StageRef.At(X - 2.6, F + 1.2, Z - 0.15);

        /// <summary>
        /// The hold over her minutes at the door, on her doorway with the candle's glow on her hands. Until disposed (the
        /// scene disposes it before her walk: the stairs are hers to walk).
        /// </summary>
        public static IDisposable Begin(StoryContext ctx)
        {
            var hold = Stage.Hold(ctx, Doorway, 0.8);
            Stage.Light(ctx, Candle, 1.6, "#ffb565", 3);
            return hold;
        }

        /// <summary>
        /// Her choice drawn beside what it is about, for the length of a using: "candle" (the candle on the cabinet),
        /// "bag" (the cabinet) or "stairs" (the corridor toward the stairs). A dummy for anything else or when staging is off.
        /// </summary>
        public static IDisposable Beside(StoryContext ctx, string what) => what switch
        {
            "candle" => Stage.Presenting(ctx, null, Candle, "left"),
            "bag" => Stage.Presenting(ctx, null, Cabinet, "left"),
            "stairs" => Stage.Presenting(ctx, null, Stairward, "right"),
            _ => Stage.Presenting(ctx, null),
        };

        /// <summary>A cut inside the hold (nothing without one).</summary>
        public static void To(StoryContext ctx, StageShot shot) => Stage.Cut(ctx, shot, 0.6);

        /// <summary>Who speaks to her: 정민 or 박 소장.</summary>
        public static void ToSpeaker(StoryContext ctx, string who) => To(ctx, who == "정민" ? AtJeongmin : AtManager);

        /// <summary>The candle: put out (the warm light goes), or left burning (the camera stays on it a moment longer).</summary>
        public static Task CandlePick(StoryContext ctx, string pick) => Stage.React(ctx, pick, new StageReactions
        {
            ["out"] = b => b.LightOff().Focus(Candle).Push(0.15, 0.9).For(1.1),
            ["*"] = b => b.Focus(Candle).Push(0.25, 1.2).For(1.2),
        });

        /// <summary>The candle goes out (the tip, a reminder): the warm light fades.</summary>
        public static void CandleOut(StoryContext ctx) => Stage.LightOff(ctx, 0, 0.6);

        /// <summary>What she takes: the hands for a light bag, a slow hold on the heavy bundle.</summary>
        public static Task TakePick(StoryContext ctx, string pick) => Stage.React(ctx, pick, new StageReactions
        {
            ["bundle"] = b => b.Push(-0.15, 1.2).For(1.3),
            ["*"] = b => b.Push(0.12, 0.8).For(0.8),
        });

        /// <summary>Wait at the door or go a flight first: the corridor comes a little closer for "go".</summary>
        public static Task WaitPick(StoryContext ctx, string pick) => Stage.React(ctx, pick, new StageReactions
        {
            ["go"] = b => b.Push(0.4, 1.2).For(1.2),
            ["*"] = b => b.Cut(Doorway).For(0.9),
        });
    }
}
