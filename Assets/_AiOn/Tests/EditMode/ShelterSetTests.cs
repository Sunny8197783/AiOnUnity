using System.Collections.Generic;
using System.Linq;
using AiOn.People;
using AiOn.UI.Studio;
using NUnit.Framework;
using UnityEngine;

namespace AiOn.Tests
{
    /// <summary>
    /// The CPR picture's shelter (UI/Studio/ShelterSet, final update): its pieces stay out of the action (the
    /// grandfather, the rescuer's knees and shins, the AED and its leads) and out of every camera's line to them, for
    /// the framings CprStudio uses; the watchers are crowd faces, never a rescuer; the new floor and mat maps tile.
    /// </summary>
    public class ShelterSetTests
    {
        // the hands' spot as the Rocketbox grandfather puts it (CprStudio: his shoulder line + 0.15 toward his feet), a
        // little either way for the measured bones
        static readonly float[] ChestXs = { -0.5f, -0.41f, -0.32f };

        static Vector3 Chest(float x) => new(x, CprStudio.ChestTop, 0f);

        /// <summary>What must stay clear (set space): him, the rescuer kneeling at his right, the AED box and its leads.</summary>
        static IEnumerable<(string name, Bounds box)> Action(Vector3 c)
        {
            yield return ("patient", new Bounds(new Vector3(-0.05f, 0.18f, 0.02f), new Vector3(1.85f, 0.36f, 0.62f)));
            yield return ("rescuer", new Bounds(new Vector3(c.x, 0.55f, -0.58f), new Vector3(0.9f, 1.1f, 1.16f)));
            // the box by his head on the rescuer's side (notch - 0.6 toward his head, 0.34 toward the rescuer), and the leads
            // round his head on the mat to the pads (CprStudio.BuildAed)
            yield return ("aed", new Bounds(new Vector3(c.x - 0.75f, 0.12f, -0.34f), new Vector3(0.42f, 0.24f, 0.42f)));
            yield return ("leads", new Bounds(new Vector3(c.x - 0.6f, 0.03f, -0.05f), new Vector3(0.5f, 0.06f, 0.9f)));
        }

        /// <summary>The camera framings (eye, what it must see) CprStudio and CprScreen use, for a hands' spot at <paramref name="c"/>.</summary>
        static IEnumerable<(string name, Vector3 eye, Vector3[] sees)> Framings(Vector3 c)
        {
            var head = new Vector3(c.x - 0.35f, 0.12f, 0f);
            var notch = c - new Vector3(CprStudio.HandsFromNotch, 0, 0);
            var unit = new Vector3(notch.x - 0.6f, 0.06f, -0.34f);
            var padA = new Vector3(notch.x + 0.075f, CprStudio.ChestTop + 0.012f, -0.07f);
            var padB = new Vector3(notch.x + 0.17f, CprStudio.ChestTop - 0.085f, 0.16f);
            var face = new Vector3(c.x, 0.95f, -0.45f); // the rescuer's face over his hands
            var subject = new[] { c, head, c + new Vector3(0, 0.06f, 0), face };
            yield return ("press", c + CprStudio.EyeOffset, subject.Concat(new[] { unit }).ToArray());
            yield return ("wide", c + CprStudio.WideEye, new[] { c, head, new Vector3(0.6f, 0.1f, 0f) });
            yield return ("check", head + CprStudio.CheckEye, new[] { head, c });
            yield return ("breath", c + CprStudio.BreathEye, new[] { c, head });
            yield return ("handover", c + new Vector3(0.9f, 2.1f, 1.7f), new[] { c, head, face });
            // the AED framing (CprStudio.FrameAed): from above on his left, toward his head, round the unit and the pads
            var pads = (padA + padB) * 0.5f;
            var centre = Vector3.Lerp(unit, pads, 0.55f);
            float r = Mathf.Max(Vector3.Distance(centre, unit), Mathf.Max(Vector3.Distance(centre, padA), Vector3.Distance(centre, padB))) + CprStudio.AedMargin;
            float dist = r / Mathf.Tan(CprStudio.AedFov * 0.5f * Mathf.Deg2Rad);
            var dir = (Vector3.forward * CprStudio.AedFrom.x + Vector3.up * CprStudio.AedFrom.y + Vector3.right * CprStudio.AedFrom.z).normalized;
            yield return ("aed", centre + dir * dist, new[] { unit, padA, padB, c });
        }

        [Test]
        public void SetPiecesStayOutOfTheAction()
        {
            foreach (float x in ChestXs)
            {
                var c = Chest(x);
                foreach (var (piece, box) in ShelterSet.Footprints(c))
                    foreach (var (what, keep) in Action(c))
                        Assert.IsFalse(box.Intersects(keep), $"{piece} intrudes on the {what} (hands at x={x})");
            }
        }

        [Test]
        public void NoSetPieceBlocksACamerasViewOfTheSubject()
        {
            foreach (float x in ChestXs)
            {
                var c = Chest(x);
                foreach (var (shot, eye, sees) in Framings(c))
                    foreach (var p in sees)
                    {
                        var ray = new Ray(eye, (p - eye).normalized);
                        float len = Vector3.Distance(eye, p);
                        foreach (var (piece, box) in ShelterSet.Footprints(c))
                        {
                            Assert.IsFalse(box.Contains(eye), $"the {shot} camera is inside the {piece}");
                            if (box.IntersectRay(ray, out float d)) Assert.Greater(d, len, $"the {piece} blocks the {shot} framing's view of {p} (hands at x={x})");
                        }
                    }
            }
        }

        [Test]
        public void WatchersAreCrowdFacesNotTheRescuers()
        {
            Assert.That(ShelterSet.Onlookers.Length, Is.InRange(1, 3), "a few watchers, not a crowd (three skinned bodies at most)");
            foreach (var o in ShelterSet.Onlookers)
            {
                var e = RocketboxCast.ForPreset(o.Preset);
                Assert.IsNotNull(e, o.Preset + " is a cast preset");
                Assert.AreEqual(RocketboxCast.Tier.Crowd, e.Tier, o.Preset + " is a crowd face");
                Assert.AreNotEqual(CprStudio.Neighbour, o.Preset, "the neighbour takes over the presses");
                Assert.AreNotEqual(CprStudio.Volunteer, o.Preset, "the volunteer takes over the presses");
                Assert.That(o.State, Is.EqualTo("sit").Or.EqualTo("crouch"), "sitting or crouching, out of the way");
                Assert.Less(o.At.z, -1.3f, o.Preset + " stays beyond the rescuer's row");
            }
            Assert.AreEqual(ShelterSet.Onlookers.Length, ShelterSet.Onlookers.Select(o => o.Preset).Distinct().Count(), "three different people");
        }

        [Test]
        public void TheShelterIsLitNotBlack()
        {
            // the set's ambient alone lights the floor's green to a visible level (the old 0.055 left it near black)
            Assert.Greater(ShelterSet.AmbientAll.grayscale, 0.12f);
            Assert.Greater(ShelterSet.Background.maxColorComponent, 0.05f, "even a gap shows the shelter's dark, not black");
            var floor = StudioTextures.ColourOf(StudioTextures.Surface.Epoxy, 0.13f, 0.41f);
            Assert.Greater(floor.g, floor.r, "the epoxy floor is the level's green");
            Assert.Greater(floor.g, 0.3f);
        }

        [Test]
        public void EpoxyFloorHasJointsAndWear()
        {
            // the saw-cut joint at the map's edge is darker than the paint beside it
            var joint = StudioTextures.ColourOf(StudioTextures.Surface.Epoxy, 0.0005f, 0.37f);
            var paint = StudioTextures.ColourOf(StudioTextures.Surface.Epoxy, 0.05f, 0.37f);
            Assert.Less(joint.grayscale, paint.grayscale * 0.7f);
            Assert.Less(StudioTextures.HeightOf(StudioTextures.Surface.Epoxy, 0.0005f, 0.37f), StudioTextures.HeightOf(StudioTextures.Surface.Epoxy, 0.05f, 0.37f));
        }
    }
}
