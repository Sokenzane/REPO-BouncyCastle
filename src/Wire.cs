using System.Collections.Generic;
using UnityEngine;

namespace BouncyCastle
{
    internal sealed class Snapshot
    {
        public int Epoch, Patches;
        public Vector3 Origin, Last;
        public bool HasLast, Shake;
        public float Air, Strength, Height, Rate;
        public Condition State;
        public readonly List<int> Actors = new List<int>();
        public readonly List<Vector3> Entries = new List<Vector3>();
    }

    // One castle per event. The epoch travels in the common event header.
    internal static class Wire
    {
        const int FixedInts = 5, FixedFloats = 10, MaxActors = 255;

        internal static object[] Pack(Snapshot s)
        {
            int count = s.Actors.Count;
            var ints = new int[FixedInts + count];
            var floats = new float[FixedFloats + 3 * count];
            ints[0] = count;
            ints[1] = (int)s.State;
            ints[2] = s.Patches;
            ints[3] = s.HasLast ? 1 : 0;
            ints[4] = s.Shake ? 1 : 0;
            floats[0] = s.Air;
            floats[1] = s.Rate;
            floats[2] = s.Strength;
            floats[3] = s.Height;
            Write(floats,4,s.Origin);
            Write(floats,7,s.Last);
            for (int i = 0; i < count; i++)
            {
                ints[FixedInts + i] = s.Actors[i];
                Write(floats,FixedFloats + 3 * i,s.Entries[i]);
            }
            return new object[] { ints, floats };
        }

        internal static Snapshot Unpack(int epoch, object payload)
        {
            if (epoch <= 0 || !(payload is object[] parts) || parts.Length != 2 ||
                !(parts[0] is int[] ints) || !(parts[1] is float[] floats) || ints.Length < FixedInts) return null;
            int count = ints[0];
            if (count < 0 || count > MaxActors || ints.Length != FixedInts + count ||
                floats.Length != FixedFloats + 3 * count) return null;
            foreach (float x in floats) if (float.IsNaN(x) || float.IsInfinity(x)) return null;
            var state = (Condition)ints[1];
            // The fastest pressure change is a full refill in eight seconds.
            if (state < Condition.Sound || state > Condition.Burst || ints[2] < 0 || ints[2] > 2 ||
                ints[3] < 0 || ints[3] > 1 || ints[4] < 0 || ints[4] > 1 ||
                floats[0] < 0 || floats[0] > 1 || floats[1] < 0 || floats[1] > .125f ||
                floats[2] < .25f || floats[2] > 2 || floats[3] < 1 || floats[3] > 5) return null;

            var s = new Snapshot {
                Epoch = epoch, State = state, Patches = ints[2], HasLast = ints[3] == 1, Shake = ints[4] == 1,
                Air = floats[0], Rate = floats[1], Strength = floats[2], Height = floats[3],
                Origin = Read(floats,4), Last = Read(floats,7)
            };
            for (int i = 0; i < count; i++)
            {
                int actor = ints[FixedInts + i];
                if (actor <= 0 || s.Actors.Contains(actor)) return null;
                s.Actors.Add(actor);
                s.Entries.Add(Read(floats,FixedFloats + 3 * i));
            }
            return s;
        }

        static void Write(float[] values, int i, Vector3 v)
        {
            values[i] = v.x;
            values[i+1] = v.y;
            values[i+2] = v.z;
        }

        static Vector3 Read(float[] values, int i) => new Vector3(values[i],values[i+1],values[i+2]);
    }
}
