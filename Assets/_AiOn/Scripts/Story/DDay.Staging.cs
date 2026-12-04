// 2장 staging (Stage, Story/Staging: every call a no-op under FakeStoryHost, so no recorded call changes). The other half
// of DDay (DDay.cs holds the story).
//
// The blackout menu in the dark flat: the choice over the living room, the pick answered by a cut to its place (the
// radio, the phone, the window, the front door, the candle on the table) and a light change. The shelter's two texts:
// over 서연 and 정민 by their mats, a reaction to each. Places are the apartment's and shelter's points.
using System;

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

        /// <summary>서연 at the first text (the 경계경보 downgrade): she looks up at 정민 and nods.</summary>
        static void ShelterFirstReaction(StageBeat b, StageActor seo) =>
            b.Cut(ShelterSeoyeon).LookAt(seo, StageRef.Of("player")).Nod(seo).For(1.2);

        /// <summary>At the all-clear the hall seems lighter and 서연 turns toward her way out (C, the ramp).</summary>
        static void ShelterAllClearReaction(StageBeat b, StageActor seo, StageActor me) =>
            b.Cut(ShelterMat).Anim(me, "idle").LookAt(seo, null)
                .Light(StageRef.Of("npc:seoyeon").World(-0.75, 2.4, -0.25), 2.4, "#ffe7c2", 7, 0).Face(seo, SeoyeonWayOut).For(1.3);
    }
}
