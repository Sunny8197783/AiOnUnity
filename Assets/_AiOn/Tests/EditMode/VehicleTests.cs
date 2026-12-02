using System.Collections.Generic;
using System.Linq;
using AiOn.Game;
using AiOn.Levels.Town;
using AiOn.Levels.Vehicles;
using AiOn.Story;
using NUnit.Framework;
using UnityEngine;

namespace AiOn.Tests
{
    /// <summary>The realistic vehicles' pure choices (Levels/Vehicles): models, paint, plates, parked poses, wheels, lamps.</summary>
    public class VehicleTests
    {
        [Test]
        public void ModelFor_MapsTheOriginalTypes_AndMixesInHatchbacks()
        {
            Assert.That(VehicleLook.ModelFor("suv", 3), Is.EqualTo("Suv"));
            Assert.That(VehicleLook.ModelFor("truck", 3), Is.EqualTo("Truck"));
            var sedans = Enumerable.Range(0, 600).Select(s => VehicleLook.ModelFor("sedan", s)).ToList();
            Assert.That(sedans.All(m => m == "Sedan" || m == "Hatch"), Is.True);
            int hatch = sedans.Count(m => m == "Hatch");
            Assert.That(hatch, Is.InRange(140, 260), "about a third of the sedan slots are hatchbacks");
            Assert.That(VehicleLook.ModelFor("sedan", 42), Is.EqualTo(VehicleLook.ModelFor("sedan", 42)), "seeded");
            Assert.That(VehicleLook.ModelFor("unknown", 1), Is.EqualTo("Sedan").Or.EqualTo("Hatch"));
        }

        [Test]
        public void PaintFor_KeepsThePalette_AndTrucksStayWhiteSilverOrBlue()
        {
            foreach (var hex in VehicleLook.PaintHexes())
                Assert.That(VehicleLook.PaintFor("Sedan", "#" + hex), Is.EqualTo(hex));
            Assert.That(VehicleLook.PaintFor("Truck", "#16181b"), Is.EqualTo("F2F2EF"), "no black 1-ton trucks");
            Assert.That(VehicleLook.PaintFor("Truck", "#8e1f22"), Is.EqualTo("F2F2EF"));
            Assert.That(VehicleLook.PaintFor("Truck", "#1f2f4f"), Is.EqualTo("1F2F4F"));
            Assert.That(VehicleLook.PaintFor("Sedan", "#123456"), Is.EqualTo("F2F2EF"), "an unknown colour falls back to white");
            Assert.That(VehicleLook.PaintHexes().Count(), Is.EqualTo(TownTraffic.Palette.Length));
        }

        [Test]
        public void PaletteHex_IsWeighted_WhiteMostCommon()
        {
            var counts = Enumerable.Range(0, 4000).Select(VehicleLook.PaletteHex).GroupBy(h => h).ToDictionary(g => g.Key, g => g.Count());
            Assert.That(counts.Keys, Is.SubsetOf(VehicleLook.PaintHexes()));
            Assert.That(counts.OrderByDescending(kv => kv.Value).First().Key, Is.EqualTo("F2F2EF"));
            Assert.That(counts.Count, Is.GreaterThanOrEqualTo(6), "the street shows most of the palette");
        }

        [Test]
        public void Plates_BusYellow_CarsWhite()
        {
            Assert.That(VehicleLook.PlateFor(5, true), Is.EqualTo(7));
            Assert.That(Enumerable.Range(0, 200).Select(s => VehicleLook.PlateFor(s, false)), Is.All.InRange(0, 6));
        }

        [Test]
        public void Wheels_TurnOnceAroundPerCircumference()
        {
            Assert.That(VehicleLook.SpinDegrees(2 * Mathf.PI * 0.335f, 0.335f), Is.EqualTo(360f).Within(1e-3));
            Assert.That(VehicleLook.SpinDegrees(-1f, 0.5f), Is.LessThan(0), "rolling back turns them back");
            Assert.That(VehicleLook.SpinDegrees(1f, 0f), Is.EqualTo(0));
        }

        [Test]
        public void BrakeLamps_OnWhileSlowingOrWaiting()
        {
            Assert.That(VehicleLook.Braking(0.1, 0.0, 0.02), Is.True, "standing at the light");
            Assert.That(VehicleLook.Braking(9.6, 9.6, 0.02), Is.False, "cruising");
            Assert.That(VehicleLook.Braking(9.0, 9.1, 0.02), Is.False, "pulling away");
            Assert.That(VehicleLook.Braking(9.0, 8.9, 0.02), Is.True, "5 m/s² of braking");
            Assert.That(VehicleLook.Braking(9.0, 8.995, 0.02), Is.False, "rolling off the throttle");
        }

        /// <summary>A box of a car's vertices: length along `axis`, centred at c, and its cabin glass offset along the axis.</summary>
        static (List<Vector3> body, List<Vector3> glass) Car(Vector3 c, Vector3 axis, float length, float width, float glassOffset)
        {
            var side = new Vector3(-axis.z, 0, axis.x);
            var body = new List<Vector3>();
            for (int i = 0; i < 8; i++)
            {
                float a = (i & 1) == 0 ? -length / 2 : length / 2, s = (i & 2) == 0 ? -width / 2 : width / 2, y = (i & 4) == 0 ? 0.27f : 1.45f;
                body.Add(c + axis * a + side * s + Vector3.up * y);
            }
            var glass = new List<Vector3>();
            for (int i = 0; i < 4; i++) glass.Add(c + axis * (glassOffset + ((i & 1) == 0 ? -0.5f : 0.5f)) + side * ((i & 2) == 0 ? -0.7f : 0.7f) + Vector3.up * 1.2f);
            return (body, glass);
        }

        [Test]
        public void SplitParked_FindsEachCarsCentreAxisAndNose()
        {
            var a = Car(new Vector3(10, 0, 5), Vector3.right, 4.7f, 1.8f, 0.48f);   // sedan: glass toward +x -> nose -x
            var b = Car(new Vector3(-3, 0, -8), Vector3.forward, 4.7f, 1.8f, -0.48f); // glass toward -z -> nose +z
            var body = a.body.Concat(b.body).ToList();
            var glass = a.glass.Concat(b.glass).ToList();
            var poses = VehicleLook.SplitParked(body, 8, glass, 4, cabFront: false, clearance: 0.27f);
            Assert.That(poses.Count, Is.EqualTo(2));
            Assert.That(Vector3.Distance(poses[0].Centre, new Vector3(10, 0, 5)), Is.LessThan(1e-3));
            Assert.That(poses[0].Centre.y, Is.EqualTo(0).Within(1e-4), "standing on the ground under the body");
            Assert.That(Vector3.Dot(poses[0].Forward, Vector3.left), Is.GreaterThan(0.999f));
            Assert.That(poses[0].Length, Is.EqualTo(4.7f).Within(1e-3));
            Assert.That(poses[0].Width, Is.EqualTo(1.8f).Within(1e-3));
            Assert.That(Vector3.Dot(poses[1].Forward, Vector3.forward), Is.GreaterThan(0.999f));

            // a cab-over truck: the glass is over the nose
            var t = Car(new Vector3(0, 0, 0), Vector3.right, 5.1f, 1.76f, 2.09f);
            var tp = VehicleLook.SplitParked(t.body, 8, t.glass, 4, cabFront: true);
            Assert.That(Vector3.Dot(tp[0].Forward, Vector3.right), Is.GreaterThan(0.999f));
        }

        [Test]
        public void SplitParked_IgnoresBadInput()
        {
            Assert.That(VehicleLook.SplitParked(null, 8, null, 0, false), Is.Empty);
            Assert.That(VehicleLook.SplitParked(new List<Vector3> { Vector3.zero }, 8, null, 0, false), Is.Empty);
            var a = Car(Vector3.zero, Vector3.right, 4.7f, 1.8f, 0.48f);
            Assert.That(VehicleLook.SplitParked(a.body, 8, null, 4, false).Count, Is.EqualTo(1), "no glass: still placed");
        }

        [Test]
        public void PerCar_DividesThePool()
        {
            Assert.That(VehicleLook.PerCar(12120, 10), Is.EqualTo(1212));
            Assert.That(VehicleLook.PerCar(12121, 10), Is.EqualTo(0));
            Assert.That(VehicleLook.PerCar(100, 0), Is.EqualTo(0));
        }

        [Test]
        public void ParseParked_ReadsTheExportNames()
        {
            Assert.That(StreetVehicles.ParseParked("car:sedan:body:parked:0,-1~469"), Is.EqualTo(("sedan", "body", "0,-1")));
            Assert.That(StreetVehicles.ParseParked("car:truck:lamp:parked:-1,0"), Is.EqualTo(("truck", "lamp", "-1,0")));
            Assert.That(StreetVehicles.ParseParked("shelter:car:glass~112"), Is.EqualTo(("sedan", "glass", "shelter")));
            Assert.That(StreetVehicles.ParseParked("car:sedan:body~465"), Is.Null, "the moving pool is not parked");
            Assert.That(StreetVehicles.ParseParked("car:bike:body:parked:0,0"), Is.Null);
            Assert.That(StreetVehicles.ParseParked("Mesh~198"), Is.Null);
            Assert.That(StreetVehicles.BaseName("buses~447"), Is.EqualTo("buses"));
        }

        [Test]
        public void BakedCounts_MatchTheOriginalsVehicleGeometry()
        {
            // town.glb: 10 sedans / 10 SUVs / 6 trucks in the moving pool meshes (12120, 11760, 6624 body vertices)
            Assert.That(VehicleLook.PerCar(12120, 10), Is.EqualTo(StreetVehicles.Baked["sedan"].body));
            Assert.That(VehicleLook.PerCar(11760, 10), Is.EqualTo(StreetVehicles.Baked["suv"].body));
            Assert.That(VehicleLook.PerCar(6624, 6), Is.EqualTo(StreetVehicles.Baked["truck"].body));
            // the shelter's car park: 9696 body vertices = 8 sedans
            Assert.That(9696 % StreetVehicles.Baked["sedan"].body, Is.EqualTo(0));
        }

        [Test]
        public void Bikes_StandInTheRacks_OffTheRoads()
        {
            Assert.That(StreetVehicles.Bikes.Length, Is.EqualTo(13));
            foreach (var (x, z, fx, fz) in StreetVehicles.Bikes.Concat(new[] { StreetVehicles.ShopScooter }))
            {
                Assert.That(fx * fx + fz * fz, Is.EqualTo(1).Within(1e-9));
                foreach (var r in TownMap.Roads)
                    Assert.That(x > r.Rect.X0 && x < r.Rect.X1 && z > r.Rect.Z0 && z < r.Rect.Z1, Is.False, $"({x}, {z}) stands on {r.Id}");
            }
        }

        [Test]
        public void BusSteer_FollowsTheRouteRightThenLeft()
        {
            Assert.That(BusDepartFx.BusSteer(1, 0.5), Is.EqualTo(0).Within(0.5f), "straight out of the bay");
            var angles = Enumerable.Range(0, 300).Select(i => BusDepartFx.BusSteer(1, i * 0.1)).ToList();
            Assert.That(angles.Max(), Is.GreaterThan(5f), "turns right toward the bay's open side");
            Assert.That(angles.Min(), Is.LessThan(-5f), "then left up 문화로");
            Assert.That(angles, Is.All.InRange(-35f, 35f));
            Assert.That(BusDepartFx.BusSteer(0, 60), Is.EqualTo(0).Within(0.5f), "straight up the lane at the end");
        }

        [Test]
        public void Buses_ShutTheirDoors_BeforeTheyMove()
        {
            for (int b = 0; b < 2; b++)
            {
                Assert.That(BusRoute.Delay[b], Is.GreaterThanOrEqualTo(BusRoute.DoorCloseSeconds), $"bus {b} waits for its doors");
                var shut = BusRoute.At(b, BusRoute.DoorCloseSeconds);
                Assert.That(shut.x, Is.EqualTo(BusRoute.Parked[b].x).Within(1e-9));
                Assert.That(shut.z, Is.EqualTo(BusRoute.Parked[b].z).Within(1e-9), $"bus {b} has not moved while its doors closed");
                Assert.That(BusDepartFx.BusSteer(b, BusRoute.DoorCloseSeconds * 0.5), Is.EqualTo(0));
            }
            Assert.That(BusRoute.Delay[0] - BusRoute.Delay[1], Is.EqualTo(2.4).Within(1e-9), "the second bus still follows 2.4 s behind");
            Assert.That(BusRoute.Gone(Cutscenes.BusDepartSeconds + 10), Is.True);
        }

        [Test]
        public void Fallback_CarsBecomeSedans_BasketBikesPlainBikes()
        {
            Assert.That(VehicleLook.Fallback("Hatch"), Is.EqualTo("Sedan"));
            Assert.That(VehicleLook.Fallback("Suv"), Is.EqualTo("Sedan"));
            Assert.That(VehicleLook.Fallback("Truck"), Is.EqualTo("Sedan"));
            Assert.That(VehicleLook.Fallback("BicycleBasket"), Is.EqualTo("Bicycle"));
            Assert.That(VehicleLook.Fallback("Sedan"), Is.Null, "nothing below the sedan: the baked cars stay");
            Assert.That(VehicleLook.Fallback("Bus"), Is.Null);
            Assert.That(VehicleLook.Fallback(null), Is.Null);
        }

        [Test]
        public void LodHeight_AccountsForTheLodBias()
        {
            // a 4.75 m sedan at the PC level's lodBias 2 and the player's 70 degree FOV
            Assert.That(VehicleLook.LodHeight(4.75f, 15f), Is.EqualTo(0.452f).Within(0.002f));
            Assert.That(VehicleLook.LodDistance(4.75f, 0.12f), Is.EqualTo(56.5f).Within(0.5f), "the old 0.12 threshold meant LOD0 out to 57 m");
            Assert.That(VehicleLook.LodDistance(4.75f, VehicleLook.LodHeight(4.75f, 45f)), Is.EqualTo(45f).Within(1e-3f));
            Assert.That(VehicleLook.LodHeight(4.75f, 15f, lodBias: 1f), Is.EqualTo(VehicleLook.LodHeight(4.75f, 30f)).Within(1e-5f), "half the bias, half the distance");
        }
    }
}
