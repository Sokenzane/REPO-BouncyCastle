using System;
using System.Numerics;

namespace BouncyCastle
{
    // The room's orientation while the castle is carried. No Unity types, so the tests can run it.
    internal sealed class Tilt
    {
        internal const float Dead = 5, Ramp = 10, MaxRate = 150, Smoothing = .12f;
        const float Deg = (float)Math.PI/180;
        internal Quaternion Rotation = Quaternion.Identity;

        // Angle between the room's own floor and level ground, in degrees.
        internal static float Angle(Quaternion q) =>
            (float)Math.Acos(Math.Max(-1,Math.Min(1,Vector3.Transform(Vector3.UnitY,q).Y)))/Deg;

        // True when no face of the room is close to horizontal: nobody can stand.
        internal static bool Steep(Quaternion q)
        {
            var up = Vector3.Transform(Vector3.UnitY,Quaternion.Conjugate(q));
            return Math.Max(Math.Abs(up.X),Math.Max(Math.Abs(up.Y),Math.Abs(up.Z))) < .86f;
        }

        // Small tilts are ignored, then the angle catches up with the real one.
        internal static float Shape(float angle, float max) =>
            Math.Min(max,angle <= Dead ? 0 : angle < Dead+Ramp ? (angle-Dead)*(Dead+Ramp)/Ramp : angle);

        // localDown says where "down" is as seen from the castle. Only that direction counts:
        // a carrier turning on the spot does not spin the room.
        internal static Quaternion Target(Quaternion room, Vector3 localDown, float max)
        {
            if (!(localDown.LengthSquared() > 1e-6f)) return room;
            localDown = Vector3.Normalize(localDown);
            float angle = (float)Math.Acos(Math.Max(-1,Math.Min(1,-localDown.Y)))/Deg;
            var axis = Vector3.Cross(-Vector3.UnitY,localDown);
            axis = axis.LengthSquared() > 1e-8f ? Vector3.Normalize(axis) : Vector3.UnitZ;
            var down = Vector3.Transform(-Vector3.UnitY,Quaternion.CreateFromAxisAngle(axis,Shape(angle,max)*Deg));
            return Quaternion.Normalize(Arc(Vector3.Transform(down,room))*room);
        }

        // Shortest rotation that brings a world direction to straight down.
        static Quaternion Arc(Vector3 from)
        {
            float w = 1-from.Y;
            if (w < 1e-4f) return Quaternion.CreateFromAxisAngle(Vector3.UnitZ,(float)Math.PI);
            var axis = Vector3.Cross(from,-Vector3.UnitY);
            return Quaternion.Normalize(new Quaternion(axis,w));
        }

        internal void Step(Quaternion target, float dt, float smoothing = Smoothing, float rate = MaxRate)
        {
            float dot = Math.Abs(Quaternion.Dot(Rotation,target));
            float angle = 2*(float)Math.Acos(Math.Min(1,dot))/Deg;
            if (angle < .02f) { Rotation = target; return; }
            float step = Math.Min(angle*(1-(float)Math.Exp(-dt/smoothing)),rate*dt);
            Rotation = Quaternion.Normalize(Quaternion.Slerp(Rotation,target,step/angle));
        }
    }
}
