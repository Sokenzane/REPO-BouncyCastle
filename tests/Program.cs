using System;
using BouncyCastle;
using ExitGames.Client.Photon;
using UnityEngine;

static class Program
{
    static int checks;
    static void Check(bool success, string label)
    {
        checks++;
        if (!success) throw new Exception(label);
    }
    static void Near(double a, double b, string label) => Check(Math.Abs(a-b)<.0001, label);

    static void Air(int fps)
    {
        var p = new Pressure();
        void Run(int seconds, bool occupied = true)
        {
            for (int i = 0; i < fps*seconds; i++) p.Tick(1d/fps,occupied,120,60);
        }
        Check(p.Open && !p.Repairable,"fresh");
        p.Patch();
        Check(p.Patches == 0,"cannot waste tape");
        Run(60);
        Near(p.Air,.5,"half air");
        Run(60);
        Check(p.Air == 0 && !p.Open && !p.Repairable,"empty but intact");
        Run(30,false);
        Near(p.Air,.5,"automatic refill");
        p.Hit(2,0,0,false);
        Run(6,false);
        Near(p.Air,.25,"leak drains remaining air in twelve seconds");
        Check(!p.Open && p.Repairable,"repair while leaking");
        Run(6,false);
        Check(p.Air == 0 && p.State == Condition.Flat,"flat");
        Run(30,false);
        Check(p.Air == 0,"flat stays flat");
        p.Patch(); p.Patch();
        Run(4,false);
        Near(p.Air,.5,"four seconds into patch");
        Check(p.Patches == 1 && !p.Open,"one patch");
        Run(4,false);
        Check(p.Open && p.Air == 1,"repaired");
        p.Hit(2,0,0,false); Run(3); p.Patch(); Run(8,false);
        Check(p.Open && p.Patches == 2,"second repair");
        p.Hit(2,0,0,false);
        Check(p.State == Condition.Burst && !p.Repairable,"budget exhausted");
        p.Patch(); Run(60,false);
        Check(p.Air == 0 && !p.Open,"permanent");
        p = new Pressure();
        p.Hit(2,0,0,false); Run(1); p.Hit(2,1,0,false);
        Check(p.State == Condition.Burst,"double puncture");
        p = new Pressure();
        p.Hit(0,0,0,false);
        Check(p.State == Condition.Burst,"no tape allowed");
        p = new Pressure();
        Check(!p.Pump() && p.Air == 1,"cannot pump a full castle");
        p.Air = 0;
        Check(p.Pumpable && p.Pump() && p.Open,"pump an empty castle");
        for (int i = 0; i < 19; i++) p.Pump();
        Near(p.Air,1,"twenty strokes fill it");
        p.Air = .98;
        Check(p.Pump() && p.Air == 1 && !p.Pump(),"never above full");
        p.Hit(2,0,0,false);
        Check(!p.Pump(),"no pumping through a hole");
        p.Tick(12,false,120,60);
        Check(p.State == Condition.Flat && !p.Pump() && p.Air == 0,"punctured flat needs a patch");
        p.Patch();
        Check(!p.Pump(),"patch inflates by itself");
    }

    static void Damage(int fps)
    {
        double dt = 1d/fps;
        var p = new Pressure();
        Check(p.Hit(2,0,8,false,source:1),"first puncture");
        for (int i = 1; i < 8*fps; i++) p.Tick(dt,true,120,60);
        Check(!p.Hit(2,8-dt,8,false,source:2) && p.State == Condition.Leaking,"last protected frame");
        p.Tick(dt,true,120,60);
        p.Tick(dt,true,120,60);
        Check(!p.Hit(2,8+dt,8,false,impact:true),"blocked blast cannot hit after grace");
        Check(p.Hit(2,8+dt,8,false,source:3) && p.State == Condition.Burst,"first frame past grace");

        p = new Pressure();
        p.Hit(2,0,8,false);
        for (int i = 0; i < 10*fps; i++)
            Check(!p.ClawReady(7,i*dt,false),"no early claw");
        Check(p.ClawReady(7,10,false),"full two seconds after grace");
        Check(!p.ClawReady(7,10+dt,false),"one claw");
        Check(!p.ClawReady(7,12+dt,true) && !p.ClawReady(7,13,false),"repair resets claw");
        Check(!p.ClawReady(8,15,false),"different monster starts over");

        p = new Pressure();
        p.Hit(2,0,0,false,source:1);
        Check(!p.Hit(2,dt,0,false,source:1),"same explosion");
        p.EndSource(1);
        for (int i = 0; i < fps; i++) p.Motion(false,false,dt);
        Check(!p.Hit(2,1,0,false,impact:true) && p.State == Condition.Leaking,"delayed wall hit");
        Check(p.Hit(2,1+dt,0,false,source:1) && p.State == Condition.Burst,"new activation while leaking");
        p = new Pressure();
        p.Hit(2,0,0,false,impact:true);
        Check(!p.Hit(2,.8,0,false,impact:true),"throw rebounds once");
        p.Motion(true,false,dt);
        p.Motion(false,false,dt);
        Check(p.Hit(2,1,0,false,impact:true) && p.State == Condition.Burst,"fresh throw");
        p = new Pressure();
        p.Hit(2,0,0,false);
        p.Tick(4,false,120,60);
        p.Patch();
        Check(p.Hit(2,4,0,false,source:11) && p.State == Condition.Leaking,"blast during refill");
        Check(!p.Hit(2,5,0,false,impact:true) && p.State == Condition.Leaking,"refill blast wall");
        for (int i = 0; i < fps; i++) p.Motion(false,true,dt);
        Check(p.Hit(2,6,0,false,impact:true),"new impact after settling");

        p = new Pressure();
        p.Hit(2,0,0,false);
        var hold = new RepairHold(0,.75);
        Check(hold.Valid(1,true) && !p.Hit(2,1,0,hold.Valid(1,true),source:2),"valid patch blocks hit");
        var refreshed = hold.Update(1,true,false);
        Check(refreshed.HasValue && refreshed.Value.Start == 0 && refreshed.Value.Valid(1.9,true),"refresh preserves start");
        Check(!hold.Update(1,false,false).HasValue && !hold.Update(2,true,false).HasValue,"lost player or expired hold cannot renew");
        var released = hold.Update(1+dt,true,true);
        Check(!released.HasValue && p.Hit(2,1+dt,0,released.HasValue,source:3)
            && p.State == Condition.Burst,"release removes protection immediately");
        Check(!hold.Valid(1.75+dt,true) && !new RepairHold(0,5).Valid(5+dt,true),"stale and overlong holds");
        p = new Pressure();
        p.Hit(2,0,8,false);
        Check(!p.Hit(2,dt,8,false,impact:true),"throw during grace");
        Check(!p.Hit(2,9,8,false,impact:true),"same flight after grace");
        p = new Pressure();
        p.Hit(2,0,8,false);
        Check(p.Hit(2,dt,8,true,dev:true) && p.State == Condition.Burst,"dev bypass");
        p = new Pressure();
        p.Hit(2,0,0,false,source:12);
        Check(p.Hit(2,dt,0,false,source:13) && p.State == Condition.Burst,"zero grace distinct events");
    }

    static void Bounces(int fps)
    {
        const float gravity = 29.81f;
        float Launch(float speed, bool jump = false, float air = 1, float room = 6, bool mushroom = false, float kick = 0) =>
            Rules.Launch(speed,gravity,air,1,5,room,jump,mushroom,kick);
        float Height(float v) => v*v/(2*gravity);
        float v = Launch(0,true);
        Near(Height(v),1.95,"standing jump");
        Near(Height(Launch(v)),1.95*.68,"energy returned");
        Check(Launch(v,false,1,6,true)>Launch(v),"mushroom");
        Near(Height(Launch(0,kick:4.8f)),4.8,"double bounce");
        Near(Height(Launch(55,true,.5f)),2.5,"pressure cap");
        Near(Height(Launch(55,true,1,.7f)),.7,"roof cap");
        Check(Launch(20,true,0)==0 && Launch(20,true,1,-1)==0,"no clearance");
        // Render frames feed a fixed 50 Hz physics clock. Use the same launch law at every landing.
        double accumulator = 0, y = 0, speed = v, peak = 0;
        const double step = .02;
        int landings = 0;
        for (int frame = 0; frame < fps*25; frame++)
        {
            accumulator += 1d/fps;
            while (accumulator+1e-10 >= step)
            {
                accumulator -= step;
                if (y == 0 && speed == 0) continue;
                speed -= gravity*step;
                y += speed*step;
                peak = Math.Max(peak,y);
                if (y <= 0)
                {
                    y = 0;
                    bool pump = landings++ < 10;
                    float next = Launch((float)-speed,pump);
                    if (!pump) Check(next < -speed,"decaying impact speed");
                    speed = next;
                }
            }
        }
        Check(peak > 4.65 && peak <= 5 && landings > 10,"reaches cap without crossing it");
        Check(y == 0 && speed == 0,"settles");
        Console.WriteLine($"{fps} fps / {landings} landings / {peak:F3} m peak");
    }

    static void ClimbAfterBounce()
    {
        const float gravity = 29.81f, dt = .02f, deck = 16;
        float lift = Rules.Launch(3,gravity,1,1,5,6,false,false,0);
        float ceiling = deck + lift*lift/(2*gravity);
        Check(ceiling > deck && ceiling < deck+.2f,"small deck bounce");
        float Rise(bool ground, bool cooldown, float y, float speed, float space) =>
            Rules.LimitRise(ref ceiling,ground,cooldown,deck+y,speed,space,dt);
        Near(Rise(true,true,0,lift,6),lift,"launch");
        Check(ceiling > deck,"floor probe at takeoff retains cap");
        Rise(false,false,.08f,-1,5);
        Check(ceiling > deck,"airborne cap survives cooldown");
        Rise(true,false,0,0,6);
        Check(ceiling == 0,"settling without a launch clears cap");
        ceiling = deck + lift*lift/(2*gravity);
        Rise(true,true,0,-1,6);
        Check(ceiling == 0,"short bounce can land before cooldown ends");
        for (int step = 0; step <= 135; step++)
        {
            float y = step*dt;
            Near(Rise(true,false,y,1,6-y),1,"walk up to 2.7 m");
        }
        Near(Rise(false,false,2.7f,1,.01f),.5,"roof still applies after settling");

        lift = Rules.Launch(25,gravity,1,1,5,6,true,false,0);
        ceiling = deck + lift*lift/(2*gravity);
        // Force a potential overshoot on the next step, including when the roof sags.
        Near(Rise(false,false,4.98f,4,1),1,"normal bounce stops at 5 m");
        Near(Rise(false,false,5,4,1),0,"cannot rise past apex");
        Near(Rise(false,false,3,4,.03f),1.5,"lower roof takes precedence");
        Near(Rise(false,false,3.03f,4,0),0,"cannot rise through roof");
    }

    static void Snapshots()
    {
        var castles = new[] {
            new Snapshot { Epoch = 123, Origin = new Vector3(512,16,512), Last = new Vector3(-3,4,5),
                Air = 0, State = Condition.Flat, Rate = .08f, Strength = .25f, Height = 1 },
            new Snapshot { Epoch = 987654321, Origin = new Vector3(544,16,512), Last = new Vector3(2,-1,7),
                HasLast = true, Air = .37f, State = Condition.Leaking, Rate = .05f, Patches = 1,
                Strength = 1.15f, Height = 3.75f, Shake = true },
            new Snapshot { Epoch = 789, Origin = new Vector3(576,16,544), Last = new Vector3(-5.75f,1,6),
                HasLast = true, Air = 1, State = Condition.Sound, Patches = 2, Strength = 2, Height = 5 }
        };
        castles[1].Actors.Add(17);
        castles[1].Entries.Add(new Vector3(1.5f,-3,6));
        castles[2].Actors.AddRange(new[] { 9, 3, 101 });
        castles[2].Entries.AddRange(new[] { new Vector3(1,2,3), new Vector3(-4,5.25f,6), new Vector3(7,8,-9) });

        foreach (var protocol in new IProtocol[] { new Protocol16(), new Protocol18() })
        for (int iCastle = 0; iCastle < castles.Length; iCastle++)
        {
            var s = castles[iCastle];
            int id = 42 + iCastle;
            object[] payload = Wire.Pack(s);
            Check(payload.Length == 2 && payload[0] is int[] && payload[1] is float[],"primitive snapshot");
            object[] message = { "BouncyCastle/4", id, s.Epoch, 1, 567, payload };
            var data = (object[])protocol.Deserialize(protocol.Serialize(message));
            Check(data.Length == 6 && (string)data[0] == "BouncyCastle/4" && (int)data[1] == id &&
                (int)data[3] == 1 && (int)data[4] == 567,"sync header and challenge");
            var copy = Wire.Unpack((int)data[2],data[5]);
            Check(copy != null && copy.Epoch == s.Epoch,"epoch");
            Check(copy.Origin.Equals(s.Origin) && copy.HasLast == s.HasLast && copy.Last.Equals(s.Last),"anchors");
            Check(copy.Air == s.Air && copy.Rate == s.Rate && copy.State == s.State && copy.Patches == s.Patches,"pressure");
            Check(copy.Strength == s.Strength && copy.Height == s.Height && copy.Shake == s.Shake,"settings");
            Check(copy.Actors.Count == s.Actors.Count && copy.Entries.Count == s.Entries.Count,"occupant counts");
            for (int i = 0; i < s.Actors.Count; i++)
                Check(copy.Actors[i] == s.Actors[i] && copy.Entries[i].Equals(s.Entries[i]),"actor and entry");
        }
        InvalidSnapshots(castles[2]);
    }

    static void InvalidSnapshots(Snapshot s)
    {
        var packed = Wire.Pack(s);
        var ints = (int[])packed[0];
        var floats = (float[])packed[1];
        void Reject(object payload) => Check(Wire.Unpack(s.Epoch,payload) == null,"invalid snapshot accepted");
        void Bad(object a, object b) => Reject(new object[] { a,b });
        Reject(null);
        Reject(new object[] { ints });
        Reject(new object[] { ints,floats,0 });
        Bad(null,floats);
        Bad(ints,null);
        Bad(floats,ints);
        Check(Wire.Unpack(0,packed) == null,"zero epoch");
        for (int n = 0; n < ints.Length; n++) Bad(ints[..n],floats);
        for (int n = 0; n < floats.Length; n++) Bad(ints,floats[..n]);
        Bad(new int[] { 3,0,2,1,0,9,3,101,17 },floats);
        Bad(ints,new float[floats.Length+1]);
        var oversized = new int[5+256];
        oversized[0] = 256;
        for (int i = 0; i < 256; i++) oversized[5+i] = i+1;
        var entries = new float[10+3*256];
        floats.CopyTo(entries,0);
        Bad(oversized,entries);
        foreach (var (index,value) in new[] {
            (0,-1), (0,2), (0,4), (0,int.MaxValue), (1,-1), (1,5), (2,-1), (2,3),
            (3,2), (4,-1), (5,0), (6,-3), (7,ints[5]) })
        {
            var broken = (int[])ints.Clone();
            broken[index] = value;
            Bad(broken,floats);
        }
        for (int i = 0; i < floats.Length; i++)
        foreach (float x in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            var broken = (float[])floats.Clone();
            broken[i] = x;
            Bad(ints,broken);
        }
        foreach (var (index,value) in new[] {
            (0,-.01f), (0,1.01f), (1,-.01f), (1,.13f), (2,.24f), (2,2.1f), (3,.9f), (3,5.1f) })
        {
            var broken = (float[])floats.Clone();
            broken[index] = value;
            Bad(ints,broken);
        }
    }

    static System.Numerics.Vector3 Down(float degrees, float heading)
    {
        double a = degrees*Math.PI/180, h = heading*Math.PI/180;
        return new System.Numerics.Vector3((float)(Math.Sin(a)*Math.Cos(h)),-(float)Math.Cos(a),(float)(Math.Sin(a)*Math.Sin(h)));
    }

    static void Tilting()
    {
        const float dt = .02f;
        float Settle(Tilt t, System.Numerics.Vector3 down, float max, float seconds)
        {
            for (float s = 0; s < seconds; s += dt)
            {
                var before = t.Rotation;
                t.Step(Tilt.Target(t.Rotation,down,max),dt);
                float moved = 2*(float)(Math.Acos(Math.Min(1,Math.Abs(System.Numerics.Quaternion.Dot(before,t.Rotation))))*180/Math.PI);
                Check(moved <= Tilt.MaxRate*dt+.1f,"turns too fast");
                Check(Math.Abs(t.Rotation.Length()-1) < .001f && !float.IsNaN(t.Rotation.X),"valid rotation");
            }
            return Tilt.Angle(t.Rotation);
        }
        for (int heading = 0; heading < 360; heading += 15)
        {
            Check(Settle(new Tilt(),Down(4,heading),180,1) < .1f,"small tilts ignored");
            foreach (float angle in new[] { 20f,35,90,150,179,180 })
            {
                var t = new Tilt();
                Check(Math.Abs(Settle(t,Down(angle,heading),180,4)-angle) < .5f,"follows the castle");
                // The castle's own "down" ends up pointing at the ground.
                var d = System.Numerics.Vector3.Transform(Down(angle,heading),t.Rotation);
                Check(d.Y < -.999f,"right side down");
                Check(Settle(t,Down(0,0),180,4) < .1f,"levels out");
                Check(Settle(new Tilt(),Down(angle,heading),25,3) < 25.1f,"limit");
                Check(Settle(new Tilt(),Down(angle,heading),0,3) < .1f,"off");
            }
        }
        // A carrier turning on the spot leaves the room alone, even slightly tipped.
        var still = new Tilt();
        Settle(still,Down(0,0),180,1);
        Check(still.Rotation == System.Numerics.Quaternion.Identity,"no spin");
        var flip = new Tilt();
        float time = 0;
        while (Tilt.Angle(flip.Rotation) < 170 && time < 5) { flip.Step(Tilt.Target(flip.Rotation,Down(180,0),180),dt); time += dt; }
        Check(time > 1.1f && time < 1.4f,"full flip takes "+time);
        foreach (var (angle,steep) in new[] { (0f,false),(20,false),(35,true),(45,true),(55,true),(70,false),(90,false),(135,true),(180,false) })
        {
            var t = new Tilt(); Settle(t,Down(angle,0),180,4);
            Check(Tilt.Steep(t.Rotation) == steep,"steep at "+angle);
        }
        var bad = Tilt.Target(flip.Rotation,default,180);
        Check(bad == flip.Rotation,"no direction");
    }

    static void Main()
    {
        Tilting();
        ClimbAfterBounce();
        Snapshots();
        foreach (int fps in new[] { 30,60,144 }) { Air(fps); Damage(fps); Bounces(fps); }
        bool Choose(bool last, int mask, out int spot) => Rules.Choose(1,2,last,4,x => (mask&x)!=0,out spot);
        Check(Choose(true,7,out int target) && target==1,"beside miniature");
        Check(Choose(true,6,out target) && target==2,"last safe floor");
        Check(Choose(false,6,out target) && target==4,"no recorded floor");
        Check(Choose(true,4,out target) && target==4,"truck");
        Check(!Choose(true,0,out _),"all anchors blocked");
        Console.WriteLine($"{checks} checks passed");
    }
}
