using System;
using System.Collections.Generic;

namespace BouncyCastle
{
    internal enum Condition { Sound, Leaking, Flat, Filling, Burst }

    internal readonly struct RepairHold
    {
        internal readonly double Start, Seen;
        internal RepairHold(double start, double seen) { Start = start; Seen = seen; }
        internal bool Valid(double now, bool eligible) =>
            eligible && now - Seen <= 1 && now - Start <= 5;

        internal RepairHold? Update(double now, bool eligible, bool cancelled) =>
            !cancelled && Valid(now,eligible) ? new RepairHold(Start,now) : (RepairHold?)null;
    }

    internal sealed class Pressure
    {
        internal const double PumpStroke = .05;
        public double Air = 1;
        public Condition State;
        public int Patches;
        public double Rate;
        public bool Open => Air > 0 && State == Condition.Sound;
        public bool Pumpable => State == Condition.Sound && Air < .995;
        public bool Repairable => State == Condition.Flat || State == Condition.Leaking;

        double protectedUntil, clawSince = -1;
        int monster;
        readonly HashSet<int> sources = new HashSet<int>();
        bool impactSpent, wasHeld;
        double settled;

        // A hitbox can report the same explosion repeatedly until disabled.
        internal void EndSource(int id) => sources.Remove(id);

        // A flight ends on a fresh grab or sustained slow contact, never at its apex.
        internal void Motion(bool held, bool resting, double dt)
        {
            settled = resting ? settled + dt : 0;
            if ((held && !wasHeld) || settled >= .3) impactSpent = false;
            wasHeld = held;
        }

        internal bool ClawReady(int id, double now, bool repairing)
        {
            if (id == 0 || repairing || now < protectedUntil)
            {
                monster = 0;
                return false;
            }
            if (monster != id) { monster = id; clawSince = now; }
            if (now - clawSince < 2) return false;
            monster = 0;
            return true;
        }

        // Consume the event even when blocked. A blast owns its subsequent wall impacts.
        internal bool Hit(int budget, double now, double grace, bool repairing,
            int source = 0, bool impact = false, bool dev = false)
        {
            if (impact && impactSpent) return false;
            if (impact || source != 0)
            {
                impactSpent = true;
                settled = 0;
                if (source != 0 && !sources.Add(source)) return false;
            }
            if (!dev && (repairing || now < protectedUntil)) return false;
            if (State == Condition.Flat || State == Condition.Burst) return false;
            Puncture(budget);
            monster = 0;
            protectedUntil = now + grace;
            return true;
        }

        void Puncture(int budget)
        {
            if (State == Condition.Flat || State == Condition.Burst) return;
            if (State == Condition.Leaking || Patches >= budget)
            {
                Air = 0;
                State = Condition.Burst;
                return;
            }
            State = Air > 0 ? Condition.Leaking : Condition.Flat;
            Rate = Air / 12;
        }

        public void Patch()
        {
            if (!Repairable) return;
            Patches++;
            State = Condition.Filling;
            Rate = (1 - Air) / 8;
        }

        // One stroke of the hand pump. Holes need a patch first.
        public bool Pump()
        {
            if (!Pumpable) return false;
            Air = Math.Min(1, Air + PumpStroke);
            return true;
        }

        public void Tick(double dt, bool occupied, double drain, double refill)
        {
            switch (State)
            {
                case Condition.Sound:
                    Air = Math.Max(0, Math.Min(1, Air + (occupied ? -dt / drain : dt / refill)));
                    if (Air < 1e-9) Air = 0;
                    break;
                case Condition.Leaking:
                    Air -= Rate * dt;
                    if (Air <= 1e-9) { Air = 0; State = Condition.Flat; }
                    break;
                case Condition.Filling:
                    Air += Rate * dt;
                    if (Air >= 1 - 1e-9) { Air = 1; State = Condition.Sound; }
                    break;
            }
        }
    }

    internal static class Rules
    {
        // Energies are expressed as equivalent fall heights (v² / 2g).
        internal static float Launch(float speed, float gravity, float air, float strength,
            float maxHeight, float clearance, bool jump, bool mushroom, float boost)
        {
            if (gravity <= 0 || air <= 0 || clearance <= 0) return 0;
            float returned = speed * speed / (2 * gravity) * Math.Min(.91f, .68f * strength);
            float pumped = jump ? 1.95f * strength : 0;
            float height = Math.Max(boost, returned + pumped + (mushroom ? 1.7f * strength : 0));
            height = Math.Min(clearance, Math.Min(maxHeight, height) * air);
            return height < .06f ? 0 : (float)Math.Sqrt(2 * gravity * height);
        }

        internal static float LimitRise(ref float ceiling, bool ground, bool inCooldown, float y, float speed, float headroom, float dt)
        {
            if (ground && (!inCooldown || speed <= 0)) ceiling = 0;
            if (speed <= 0) return speed;
            float remaining = ceiling > 0 ? Math.Min(ceiling-y,headroom) : headroom;
            return Math.Min(speed,Math.Max(0,remaining/dt));
        }

        // Try the moving item, the last point known to be safe and finally the truck.
        internal static bool Choose<T>(T current, T last, bool hasLast, T truck, Func<T, bool> clear, out T target)
        {
            target = current;
            if (clear(current)) return true;
            if (hasLast && clear(last)) { target = last; return true; }
            target = truck;
            return clear(truck);
        }
    }
}
