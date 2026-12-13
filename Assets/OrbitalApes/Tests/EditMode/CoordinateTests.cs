using System;
using System.IO;
using NUnit.Framework;
using OrbitalApes.Coordinates;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Tests
{
    public sealed class CoordinateTests
    {
        [Serializable]
        class Results
        {
            public double[] originScaleM = { 0, 1.2e6, 1e9, 1e11, 1e12 };
            public double[] maxStorageM = new double[5];
            public double[] maxRestoreM = new double[5], maxLocalCastM = new double[5];
            public double framePositionM, velocityMps, orientationError, relativeM, globalDriftM, cameraM;
            public int shifts;
        }

        readonly Results results = new();

        [OneTimeTearDown]
        public void Record()
        {
            Directory.CreateDirectory("Temp/OA-PE-002");
            File.WriteAllText("Temp/OA-PE-002/Precision.json", JsonUtility.ToJson(results, true));
        }

        [TestCase(0), TestCase(1), TestCase(2), TestCase(3), TestCase(4)]
        public void NearbyOffsetsSurviveFloatProjection(int index)
        {
            var random = new Unity.Mathematics.Random(731);
            double scale = results.originScaleM[index];
            var centre = new double3(scale, -scale * .83, scale * .71);
            for (int i = 0; i < 4096; i++)
            {
                double3 delta = i == 0 ? new double3(.01, -.01, .01) : random.NextDouble3(-1024, 1024);
                var world = centre + delta;
                results.maxStorageM[index] = math.max(results.maxStorageM[index],
                    math.distance(delta, world - centre));
                var local = RenderSpace.Local(world, centre);
                var back = RenderSpace.Global(local, centre);
                results.maxRestoreM[index] = math.max(results.maxRestoreM[index], math.distance(world, back));
                results.maxLocalCastM[index] = math.max(results.maxLocalCastM[index],
                    math.distance(world - centre, new double3(local.x, local.y, local.z)));
            }
            // One binary32 spacing at 1024 m plus one binary64 spacing at 1e12 m per axis.
            Assert.Less(results.maxStorageM[index], .00011);
            Assert.Less(results.maxLocalCastM[index], 0.00011);
            Assert.Less(results.maxRestoreM[index], 0.00043);
        }

        [Test]
        public void DoubleVectorAndInvalidInput()
        {
            var v = new double3(3, 0, 4);
            Assert.AreEqual(5, math.length(v), 1e-14);
            Assert.AreEqual(1, math.dot(math.normalize(v), v / 5), 1e-14);
            Assert.Less(math.distance(math.cross(v, new double3(0, 1, 0)), new double3(-4, 0, 3)), 1e-14);
            Assert.Throws<ArgumentOutOfRangeException>(() => ReferenceFrame.Validate(new double3(double.NaN)));
            Assert.Throws<ArgumentOutOfRangeException>(() => ReferenceFrame.Validate(new double3(double.PositiveInfinity)));
            Assert.Throws<ArgumentException>(() => new ReferenceFrame(default, default));
        }

        [Test]
        public void RigidFramesComposeAndInvertWithVelocity()
        {
            var planet = ReferenceFrame.Universe.Child(new double3(1e12, -2e11, 5e10),
                new double3x3(Math.Cos(.73), 0, Math.Sin(.73), 0, 1, 0, -Math.Sin(.73), 0, Math.Cos(.73)), new double3(30500, 50, -20), new double3(0, 0.00015, 0));
            var surface = planet.Surface(new double3(.7, .4, -1), 1200000);
            var vessel = surface.Child(new double3(60, 110, -42), new double3x3(1, 0, 0, 0, Math.Cos(.23), -Math.Sin(.23), 0, Math.Sin(.23), Math.Cos(.23)),
                new double3(30, 0, 0), new double3(.01, .02, -.03));
            foreach (var frame in new[] { ReferenceFrame.Universe, planet, surface, vessel,
                         planet.Surface(new double3(0, 1, 0), 1200000), planet.Surface(new double3(0, -1, 0), 1200000) })
            {
                var p = new double3(12.345, -710.125, 53.347);
                var v = new double3(39.12, -15.222, 21.33);
                var global = frame.ToUniverse(p);
                var velocity = frame.VelocityToUniverse(p, v);
                results.framePositionM = math.max(results.framePositionM, math.distance(p, frame.FromUniverse(global)));
                results.velocityMps = math.max(results.velocityMps, math.distance(v, frame.VelocityFromUniverse(global, velocity)));
                results.orientationError = math.max(results.orientationError, math.length(
                    math.mul(math.transpose(frame.Axes), math.mul(frame.Axes, v)) - v));
            }
            Assert.Less(results.framePositionM, .00022);
            Assert.Less(results.velocityMps, .00001);
            Assert.Less(results.orientationError, 1e-11);
            Assert.Less(math.distance(planet.FromUniverse(surface.Centre), math.normalize(new double3(.7,.4,-1))*1200000), .00022);
        }

        [Test]
        public void RotatingPointHasExpectedTangentialSpeed()
        {
            var frame = new ReferenceFrame(default, double3x3.identity, new double3(1, 0, 0), new double3(0, 0, 2));
            Assert.Less(math.distance(frame.VelocityToUniverse(new double3(5, 0, 0), default),
                new double3(1, 10, 0)), 1e-12);
        }

        [Test]
        public void ShiftSequencePreservesStateAndNotifiesAfterProjection()
        {
            var manager = new GameObject("Frame").AddComponent<FloatingOrigin>();
            var objects = new UniversePosition[5];
            var truth = new double3[5];
            var basePoint = new double3(1e12, -2e11, 9.5e10);
            try
            {
                for (int i = 0; i < objects.Length; i++)
                {
                    objects[i] = new GameObject().AddComponent<UniversePosition>();
                    truth[i] = basePoint + new double3(i * 35.127, i * .121, -17.314 * i);
                    objects[i].Bind(manager, truth[i]);
                }
                manager.Focus = objects[0];
                int events = 0;
                manager.Shifted += shift =>
                {
                    events++;
                    foreach (var item in objects)
                        Assert.Less(Vector3.Distance(item.transform.position, RenderSpace.Local(item.Global, shift.After)), 1e-6);
                };
                for (int i = 1; i <= 256; i++)
                {
                    manager.ShiftTo(basePoint + new double3(i * 1.2345, -i * .53, 360 * Math.Sin(i)));
                    var camera = objects[0].transform.position;
                    results.cameraM = math.max(results.cameraM, math.distance(truth[0], RenderSpace.Global(camera, manager.Origin)));
                    for (int j = 0; j < objects.Length; j++)
                    {
                        results.globalDriftM = math.max(results.globalDriftM, math.distance(truth[j], objects[j].Global));
                        double local = Vector3.Distance(camera, objects[j].transform.position);
                        results.relativeM = math.max(results.relativeM, math.abs(local - math.distance(truth[0], truth[j])));
                    }
                }
                results.shifts = manager.ShiftCount;
                Assert.AreEqual(256, events);
                Assert.AreEqual(256, results.shifts);
                Assert.Less(results.globalDriftM, 1e-6);
                Assert.Less(results.cameraM, .00043);
                Assert.Less(results.relativeM, .00015);
                Assert.Throws<ArgumentOutOfRangeException>(() => manager.ShiftTo(new double3(double.NaN)));
                Assert.Throws<ArgumentOutOfRangeException>(() => manager.Threshold = 0);
                manager.Threshold = 50;
                manager.ShiftTo(basePoint + new double3(49, 0, 0));
                manager.Synchronize();
                Assert.AreEqual(257, events);
                manager.ShiftTo(basePoint + new double3(50, 0, 0));
                manager.Synchronize();
                Assert.AreEqual(259, events);
            }
            finally
            {
                foreach (var item in objects) if (item) UnityEngine.Object.DestroyImmediate(item.gameObject);
                UnityEngine.Object.DestroyImmediate(manager.gameObject);
            }
        }
    }
}
