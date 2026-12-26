using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using static BouncyCastle.Model;

namespace BouncyCastle
{
    internal sealed class Room
    {
        internal readonly Vector3 Origin;
        internal readonly BoxCollider Exit;
        internal readonly HashSet<Collider> Caps = new HashSet<Collider>(), Slide = new HashSet<Collider>();
        internal float Ceiling { get; private set; }
        // The room turns around its middle. Colliders follow, gravity does not change.
        internal static readonly Vector3 Middle = new Vector3(0,3.6f,0);
        internal Vector3 Center => Origin+Middle;
        internal Quaternion Rotation { get; private set; } = Quaternion.identity;
        internal Vector3 Spin { get; private set; }
        internal float Tilted => Vector3.Angle(Rotation*Vector3.up,Vector3.up);
        readonly Rigidbody body;
        readonly Transform root, visuals, door, needle;
        readonly Skin skin;
        readonly List<Action<float>> resize = new List<Action<float>>();
        readonly Light[] lamps = new Light[2];
        readonly Material lenses;
        readonly PhysicsMaterial slick;
        float previous = -1;

        internal Room(Vector3 origin)
        {
            Origin = origin;
            root = Child(null, "Bouncy Castle room", origin);
            body = root.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true; body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            visuals = Child(root, "Inside");
            visuals.gameObject.SetActive(false);
            Draw(visuals, "Room", Interior);
            skin = new Skin(visuals, "Room");
            door = Child(visuals, "Door");
            Draw(door, "Exit", Interior);
            needle = Draw(door, "GaugeNeedle", Interior);
            needle.localPosition = new Vector3(0, 3.52f, 6.62f);
            lenses = new Material(Interior);
            lenses.EnableKeyword("_EMISSION");
            Draw(door, "Lamps", lenses);
            for (int i = 0; i < 2; i++)
                lamps[i] = LightAt(door, new Vector3(i == 0 ? -1.69f : 1.69f, 2.38f, 6.3f), 5, 2);
            foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
            {
                var light = LightAt(visuals, new Vector3(3*x, 5, 3*z), 11, 1.7f);
                resize.Add(a => light.transform.localPosition = new Vector3(3*x, Ceiling * .61f, 3*z));
            }

            // Thick shells: a turning wall must not pass over a player in one physics step.
            Box(new Vector3(0,-.6f,0), new Vector3(18,1.2f,18));
            Exit = Box(new Vector3(0,1.2f,6.1f), new Vector3(2.24f,2.6f,1));
            Exit.isTrigger = true;
            // Four slanted panels follow the canopy, which becomes the floor upside down.
            for (int i = 0; i < 4; i++)
            {
                var side = Quaternion.Euler(0,90*i,0);
                var panel = Child(root,"Canopy").gameObject.AddComponent<BoxCollider>();
                panel.size = new Vector3(8,1.2f,18);
                resize.Add(a =>
                {
                    float peak = 4.1f+4.4f*a, eaves = 4+3.7f*a;
                    var rot = side*Quaternion.Euler(0,0,-Mathf.Atan2(peak-eaves,6.8f)*Mathf.Rad2Deg);
                    panel.transform.localRotation = rot;
                    panel.transform.localPosition = side*new Vector3(3.4f,(peak+eaves)/2,0)+rot*Vector3.up*.6f;
                });
            }
            foreach (int sign in new[] { -1, 1 })
            {
                var side = Box(default, Vector3.one);
                var end = Box(default, Vector3.one);
                resize.Add(a =>
                {
                    side.center = new Vector3(7.6f*sign, Ceiling/2, 0);
                    end.center = new Vector3(0, Ceiling/2, 7.6f*sign);
                    side.size = new Vector3(1.6f, Ceiling+.8f, 18);
                    end.size = new Vector3(18, Ceiling+.8f, 1.6f);
                });
                Post(6.66f * sign, 6.66f, 1.2f);
                Post(6.66f * sign, -6.66f, 1.2f);
                Capsule(new Vector3(1.42f * sign,1.18f,6.88f), .26f, 2.88f);
            }
            Post(-4.68f,-2.36f,.78f);
            Post(4.36f,3.30f,.78f);
            var frame = Box(default, Vector3.one);
            var gauge = root.gameObject.AddComponent<SphereCollider>();
            gauge.radius = .68f;
            resize.Add(a =>
            {
                float y = .83f + .17f*a;
                door.localScale = new Vector3(1,y,1);
                frame.center = new Vector3(0,2.47f*y,6.79f);
                frame.size = new Vector3(3.6f,.72f*y,.58f);
                gauge.center = new Vector3(0,3.52f*y,7.18f);
            });
            Mushroom(-3.87f,2.18f);
            Mushroom(-1.32f,-4.24f);
            slick = new PhysicsMaterial("Slide") { dynamicFriction = 0, staticFriction = 0, frictionCombine = PhysicsMaterialCombine.Minimum };
            BuildSlide();
            Update(1, false, false);
        }

        static Light LightAt(Transform t, Vector3 pos, float range, float intensity)
        {
            var l = Child(t, "Bulb", pos).gameObject.AddComponent<Light>();
            l.type = LightType.Point; l.range = range; l.intensity = intensity;
            l.color = new Color(1,.84f,.65f);
            return l;
        }

        BoxCollider Box(Vector3 pos, Vector3 size)
        {
            var b = root.gameObject.AddComponent<BoxCollider>();
            b.center = pos; b.size = size;
            return b;
        }

        CapsuleCollider Capsule(Vector3 pos, float radius, float height)
        {
            var c = root.gameObject.AddComponent<CapsuleCollider>();
            c.center = pos; c.radius = radius; c.height = height;
            return c;
        }

        void Post(float x, float z, float radius)
        {
            var c = Capsule(default, radius, 10);
            resize.Add(a => { c.center = new Vector3(x, Ceiling/2, z); c.height = Ceiling + 2*radius; });
        }

        static float H(float x, float y, float z, float a) =>
            y - (1-a)*Mathf.Max(0,y-.08f)*(.487f+.037f*Mathf.Cos(.79f*x)*Mathf.Cos(.79f*z));

        void Mushroom(float x, float z)
        {
            var stem = Capsule(new Vector3(x,.42f,z), .52f, 1.5f);
            var cap = root.gameObject.AddComponent<SphereCollider>();
            cap.radius = .98f; Caps.Add(cap);
            resize.Add(a =>
            {
                float h = H(x,1.51f,z,a);
                cap.center = new Vector3(x,h-.98f,z);
                stem.center = new Vector3(x,h*.28f,z); stem.height = Mathf.Max(1.04f,h);
            });
        }

        void BuildSlide()
        {
            float[] z = { -6.8f,-4.84f,-4.40f,-.42f,.39f,.89f,1.04f };
            float[] y = { 2.69f,2.69f,2.59f,.60f,.33f,.21f,0 };
            for (int i = 1; i < z.Length; i++)
            {
                Lane(2.885f,2.59f,z[i-1],z[i],y[i-1],y[i],true);
                Lane(5.08f,1.8f,z[i-1],z[i],y[i-1]+.1f,y[i]+(i==6 ? 0 : .1f),false);
                foreach (float x in new[] {1.59f,4.18f,5.98f})
                {
                    if (x == 4.18f && i < 2) continue;
                    Rail(new Vector3(x,y[i-1]+.1f,x == 4.18f && i==2 ? -4.73f : i==1 ? -6.38f : z[i-1]),
                         new Vector3(x,i==6 ? .219f : y[i]+.1f,i==6 ? 1.065f : z[i]),.29f);
                }
            }
            Rail(new Vector3(1.6f,2.78f,-6.38f),new Vector3(6,2.78f,-6.38f),.30f);
        }

        void Rail(Vector3 p, Vector3 q, float radius)
        {
            var c = Child(root, "Rail").gameObject.AddComponent<CapsuleCollider>();
            c.radius = radius; c.direction = 2;
            resize.Add(a =>
            {
                var from = new Vector3(p.x,H(p.x,p.y,p.z,a),p.z);
                var to = new Vector3(q.x,H(q.x,q.y,q.z,a),q.z);
                c.transform.localPosition = (from+to)/2;
                c.transform.localRotation = Quaternion.LookRotation(to-from);
                c.height = (to-from).magnitude + 2*radius;
            });
        }

        void Lane(float x, float width, float z0, float z1, float y0, float y1, bool sliding)
        {
            var ramp = Child(root, "Slope").gameObject.AddComponent<BoxCollider>();
            if (sliding) { ramp.sharedMaterial = slick; Slide.Add(ramp); }
            // Short supports follow the underside of long slopes without poking through.
            var fill = new BoxCollider[Mathf.CeilToInt((z1-z0)/.35f)];
            for (int i = 0; i < fill.Length; i++) fill[i] = Box(default,Vector3.one);
            resize.Add(a =>
            {
                float top = H(x,y0,z0,a), bottom = H(x,y1,z1,a);
                var delta = new Vector3(0,bottom-top,z1-z0);
                var rot = Quaternion.LookRotation(delta);
                ramp.transform.localRotation = rot;
                ramp.transform.localPosition = new Vector3(x,(top+bottom)/2,(z0+z1)/2) - rot*Vector3.up*.15f;
                ramp.size = new Vector3(width,.3f,delta.magnitude);
                float step = (z1-z0)/fill.Length;
                for (int i = 0; i < fill.Length; i++)
                {
                    float h = Mathf.Max(.01f,Mathf.Lerp(top,bottom,(i+1f)/fill.Length)-.06f);
                    fill[i].center = new Vector3(x,h/2,z0+(i+.5f)*step);
                    fill[i].size = new Vector3(width,h,step);
                }
            });
        }

        internal void Sway(Vector3 angles) => visuals.localRotation = Quaternion.Euler(angles);

        // Dents only exist in the deck.
        internal void Land(Vector3 world, float speed)
        {
            var p = Local(world);
            if (p.y < 3) skin.Land(p,speed);
        }

        internal Vector3 Local(Vector3 world) => root.InverseTransformPoint(world);
        internal Vector3 World(Vector3 local) => root.TransformPoint(local);
        Vector3 Pivot(Quaternion q) => Origin+Middle-q*Middle;

        internal bool AtDoor(Vector3 world)
        {
            var p = Local(world)-Exit.center;
            return Mathf.Abs(p.x) <= Exit.size.x/2 && Mathf.Abs(p.y) <= Exit.size.y/2 && Mathf.Abs(p.z) <= Exit.size.z/2;
        }

        // Speed of the vinyl at a point, so players ride a moving floor.
        internal Vector3 SurfaceVelocity(Vector3 world) => Vector3.Cross(Spin,world-Center);

        internal void Turn(Quaternion to, bool snap = false)
        {
            if (snap)
            {
                Spin = Vector3.zero; Rotation = to;
                root.SetPositionAndRotation(Pivot(to),to);
                body.position = Pivot(to); body.rotation = to;
                Physics.SyncTransforms();
                return;
            }
            if (to == Rotation && Spin == Vector3.zero) return;
            (to*Quaternion.Inverse(Rotation)).ToAngleAxis(out float angle,out var axis);
            if (angle > 180) angle -= 360;
            Spin = Mathf.Abs(angle) < .001f ? Vector3.zero : axis*(angle*Mathf.Deg2Rad/Time.fixedDeltaTime);
            Rotation = to;
            body.MovePosition(Pivot(to)); body.MoveRotation(to);
        }

        internal void Update(float air, bool visible, bool alarm)
        {
            if (previous != air)
            {
                Ceiling = 4.1f + 4.4f*air;
                foreach (var apply in resize) apply(air);
                previous = air;
            }
            if (visuals.gameObject.activeSelf != visible) visuals.gameObject.SetActive(visible);
            if (!visible) return;
            skin.Update(air);
            needle.localRotation = Quaternion.Euler(0,0,116-232*air);
            var color = alarm ? new Color(1,.04f,.01f) : new Color(.55f,1,.48f);
            float power = alarm ? 3 + 2*Mathf.Sin(10*Time.time) : 1.6f;
            foreach (var lamp in lamps) { lamp.color = color; lamp.intensity = power; }
            if (lenses.HasProperty("_EmissionColor")) lenses.SetColor("_EmissionColor", color*power);
        }

        internal void Dispose()
        {
            skin.Dispose();
            Object.Destroy(root.gameObject); Object.Destroy(lenses); Object.Destroy(slick);
        }
    }
}
