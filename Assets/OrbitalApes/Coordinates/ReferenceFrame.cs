using System;
using Unity.Mathematics;
using UnityEngine;

namespace OrbitalApes.Coordinates
{
    // All vectors in SI. Columns are local axes expressed in Universe.
    // Spin is instantaneous angular velocity in Universe radians/second.
    public readonly struct ReferenceFrame
    {
        public readonly double3 Centre, Velocity, Spin;
        public readonly double3x3 Axes;
        public static ReferenceFrame Universe => new(default, double3x3.identity);

        public ReferenceFrame(double3 centre, double3x3 axes, double3 velocity = default, double3 spin = default)
        {
            Validate(centre);
            Validate(velocity);
            Validate(spin);
            Validate(axes.c0);
            Validate(axes.c1);
            Validate(axes.c2);
            const double tolerance = 1e-10;
            if (math.abs(math.lengthsq(axes.c0) - 1) > tolerance ||
                math.abs(math.lengthsq(axes.c1) - 1) > tolerance ||
                math.abs(math.dot(axes.c0, axes.c1)) > tolerance ||
                math.distance(math.cross(axes.c0, axes.c1), axes.c2) > tolerance)
                throw new ArgumentException("Expected right-handed orthonormal axes.", nameof(axes));
            Centre = centre;
            Axes = axes;
            Velocity = velocity;
            Spin = spin;
        }

        public static void Validate(double3 point)
        {
            if (!math.all(math.isfinite(point))) throw new ArgumentOutOfRangeException(nameof(point));
        }

        public double3 ToUniverse(double3 point) => Centre + math.mul(Axes, point);
        public double3 FromUniverse(double3 point) => math.mul(math.transpose(Axes), point - Centre);
        public double3 VelocityToUniverse(double3 point, double3 velocity) =>
            Velocity + math.cross(Spin, math.mul(Axes, point)) + math.mul(Axes, velocity);
        public double3 VelocityFromUniverse(double3 worldPoint, double3 worldVelocity) =>
            math.mul(math.transpose(Axes), worldVelocity - Velocity - math.cross(Spin, worldPoint - Centre));

        // Planet, vessel and other child poses are snapshots, not integrators.
        public ReferenceFrame Child(double3 point, double3x3 axes, double3 velocity = default, double3 spin = default) =>
            new(ToUniverse(point), math.mul(Axes, axes), VelocityToUniverse(point, velocity),
                Spin + math.mul(Axes, spin));

        // Local Y is the outward normal. Use a second meridian at the poles.
        public ReferenceFrame Surface(double3 radial, double radius)
        {
            Validate(radial);
            if (!double.IsFinite(radius) || radius <= 0 || math.lengthsq(radial) < 1e-24)
                throw new ArgumentOutOfRangeException();
            var up = math.normalize(radial);
            var pole = math.abs(up.y) < 0.999999 ? new double3(0, 1, 0) : new double3(0, 0, 1);
            var right = math.normalize(math.cross(up, pole));
            return Child(up * radius, new double3x3(right, up, math.cross(right, up)));
        }
    }

    public static class RenderSpace
    {
        public static Vector3 Local(double3 global, double3 origin)
        {
            var d = global - origin;
            return new Vector3((float)d.x, (float)d.y, (float)d.z);
        }

        public static double3 Global(Vector3 local, double3 origin) =>
            origin + new double3(local.x, local.y, local.z);
    }
}
