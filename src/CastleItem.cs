using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using static BouncyCastle.Manager;

namespace BouncyCastle
{
    internal sealed class CastleItem : MonoBehaviour
    {
        internal static readonly List<CastleItem> All = new List<CastleItem>();
        internal readonly Pressure Pressure = new Pressure();
        internal readonly Dictionary<int, Rider> Riders = new Dictionary<int, Rider>();
        internal readonly Dictionary<int, (ActionKind action, RepairHold clock)> Holds = new Dictionary<int, (ActionKind,RepairHold)>();
        internal Room Room;
        internal BoxCollider Box;
        internal Vector3 Position => transform.position;
        internal int Id => view ? view.ViewID : 0;
        internal int Epoch;
        internal float Strength, MaxHeight, Received, LastSpeed, LastHeight;
        internal bool Available => Epoch != 0 && !Stored && grab && !grab.dead && grab.isActive && Pressure.State != Condition.Burst && isActiveAndEnabled && Position.y > -45 && Position.x < 495;
        bool Stored => equip && (equip.currentState != ItemEquippable.ItemState.Idle || equip.wasEquippedTimer > 0);
        internal Vector3 Last;
        internal bool HasLast;
        internal bool Shop;
        internal bool Dirty = true;
        internal float NextSync;
        internal float ChallengeAt;
        internal int Challenge;
        internal bool CanShake;
        internal float Air => (float)Pressure.Air;
        internal bool Occupied => Riders.Count > 0;

        PhotonView view;
        ItemEquippable equip;
        ItemAttributes attributes;
        PhysGrabObject grab;
        Rigidbody body;
        Model.Skin skin;
        AudioSource hiss;
        float quietUntil, shakeAt, callAt, checkAt, probeAt, flutterAt;
        bool unavailable, contact;
        Vector3 velocity;
        Enemy claw;
        bool started, removed, wobbling;
        float wobbleAt, wobbleSide = 1;
        Transform vinyl;
        float shape = -1, displayAir = -1;
        Condition seen;
        int patchCount;

        void Awake()
        {
            view = GetComponent<PhotonView>();
            body = GetComponent<Rigidbody>();
            attributes = GetComponent<ItemAttributes>();
            equip = GetComponent<ItemEquippable>();
            grab = GetComponent<PhysGrabObject>();
            Box = transform.Find("CastleCollider").GetComponent<BoxCollider>();
            vinyl = transform.Find("Vinyl");
            skin = new Model.Skin(vinyl, "Castle");
        }

        void Start()
        {
            Shop = SemiFunc.RunIsShop() || RunManager.instance.levelIsShop;
            started = true;
            Register();
        }

        void Register()
        {
            if (!All.Contains(this)) All.Add(this);
            Challenge = Random.Range(1,int.MaxValue);
            if (Host && Epoch == 0)
            {
                Epoch = Random.Range(1,int.MaxValue);
                int slot = 0;
                while (true)
                {
                    Vector3 origin = new Vector3(512 + 32 * (slot % 6), 16, 512 + 32 * (slot / 6));
                    bool used = false;
                    foreach (var other in All)
                        if (other != this && other.Room != null && other.Room.Origin == origin) used = true;
                    if (!used) { Room = new Room(origin); break; }
                    slot++;
                }
                ReadSettings();
            }
        }

        void OnEnable() { if (started) Register(); }
        void OnDisable()
        {
            if (!started) return;
            Evacuate(this);
            All.Remove(this);
            Room?.Dispose();
            Room = null;
            Epoch = 0;
            Dirty = true;
            Holds.Clear();
            if (hiss) hiss.Stop();
        }
        void OnDestroy()
        {
            skin?.Dispose();
        }

        // Snapshots can arrive after the final sound. Keep the leak from starting again.
        internal void Silence()
        {
            quietUntil = Time.time + 1.5f;
            if (hiss) hiss.Stop();
        }

        internal void StartWobble()
        {
            wobbling = true;
            wobbleAt = Time.time;
            wobbleSide = -wobbleSide;
        }

        // The vinyl rocks and settles like jelly. Colliders stay still, so nobody is thrown through a wall.
        void Wobble()
        {
            if (!wobbling) return;
            float t = Time.time-wobbleAt;
            wobbling = t < 1.4f;
            float fade = wobbling ? Mathf.Exp(-3.2f*t)*(1-t/1.4f) : 0;
            float side = wobbleSide*fade*Mathf.Sin(17*t), front = fade*Mathf.Sin(13*t);
            vinyl.localRotation = Quaternion.Euler(9*front,0,16*side);
            float squash = .14f*fade*Mathf.Sin(21*t);
            vinyl.localScale = new Vector3(1-squash*.5f,1+squash,1-squash*.5f);
            Room.Sway(ModConfig.Shaking.Value ? new Vector3(1.6f*front,0,2.4f*side) : Vector3.zero);
        }

        void ReadSettings()
        {
            Strength = ModConfig.Strength.Value;
            MaxHeight = ModConfig.MaxHeight.Value;
            CanShake = ModConfig.Shaking.Value;
        }

        void Update()
        {
            if (removed || !GameManager.instance) return;
            if (Host)
            {
                if (Epoch == 0) Register();
                ReadSettings();
                HostTick();
            }
            NetworkTick(this);
            if (Room == null) return;
            // Throttle mesh and collider updates. Landings still animate every rendered frame.
            if (Host || displayAir < 0 || Air <= 0 || Mathf.Abs(displayAir-Air) > .15f) displayAir = Air;
            else displayAir = Mathf.MoveTowards(displayAir,Air,Time.deltaTime*.2f);
            float a = Mathf.Round(displayAir*500)/500;
            if (shape != a || patchCount != Pressure.Patches)
            {
                shape = a; patchCount = Pressure.Patches;
                skin.Update(a,patchCount);
                var size = CastlePrefab.BoxSize;
                size.y = Mathf.Lerp(.055f,size.y,a);
                Box.size = size;
                Box.center = Vector3.up*(size.y/2-CastlePrefab.HalfHeight);
            }
            Wobble();
            bool leaking = Pressure.State == Condition.Leaking;
            Room.Update(a, Inside == this, leaking);
            if (leaking && Time.time >= quietUntil)
            {
                if (!hiss) hiss = Sound.Loop(transform);
                hiss.transform.position = Inside == this ? Room.Origin + Vector3.up*2 : Position;
                hiss.volume = ModConfig.Volume.Value;
                if (!hiss.isPlaying) hiss.Play();
            }
            else if (hiss && hiss.isPlaying) hiss.Stop();
            if (seen != Pressure.State)
            {
                if (Pressure.State == Condition.Filling) Sound.Play(Cue.Patch,Position);
                seen = Pressure.State;
            }
        }

        void HostTick()
        {
            if (!Available || !ModConfig.Enabled.Value || Ending)
            {
                claw = null;
                Pressure.ClawReady(0,Time.time,false);
                if (!unavailable || Occupied) Evacuate(this);
                unavailable = true;
                return;
            }
            unavailable = false;
            if (Holds.Count > 0) Repairing(this);
            if (Time.time >= probeAt)
            {
                probeAt = Time.time + .6f;
                if (Travel.FindNear(Position,out var spot)) { Last = spot; HasLast = true; }
            }
            CheckRiders(this);
            var before = Pressure.State;
            bool hadAir = Air > 0;
            if (!Shop || Pressure.State != Condition.Sound)
                Pressure.Tick(Time.deltaTime,Occupied,ModConfig.Drain.Value,ModConfig.Refill.Value);
            if (hadAir && Air <= 0) Empty(false);
            if (before != Pressure.State) Dirty = true;
            if (Shop || Air <= 0) { claw = null; Pressure.ClawReady(0,Time.time,false); }
            if (!Shop && Time.time >= checkAt && Air > 0)
            {
                checkAt = Time.time + .2f;
                Monsters();
            }
        }

        void Monsters()
        {
            bool call = Occupied && Time.time >= callAt;
            if (call) callAt = Time.time + ModConfig.Interval.Value;
            Enemy near = null;
            if (EnemyDirector.instance && EnemyDirector.instance.enemiesSpawned != null)
            foreach (var entry in EnemyDirector.instance.enemiesSpawned)
            {
                if (!entry || !entry.Spawned || !entry.Enemy) continue;
                var e = entry.Enemy;
                if (e.HasHealth && e.Health && (e.Health.dead || e.Health.deadImpulse)) continue;
                float d = Vector3.Distance(e.transform.position, Position);
                if (call && d <= ModConfig.Radius.Value && e.HasStateInvestigate && e.StateInvestigate && !e.CheckChase())
                    e.StateInvestigate.Set(Position,false);
                if (d <= 1.5f && (!near || e == claw)) near = e;
            }
            claw = near;
            if (Pressure.ClawReady(near ? near.GetInstanceID() : 0,Time.time,Repairing(this))) Hit();
        }

        void FixedUpdate()
        {
            if (!Host) return;
            if (Occupied && Position.y < -45) Evacuate(this);
            if (!Available || !ModConfig.Enabled.Value || !body || body.isKinematic) return;
            Pressure.Motion(grab.playerGrabbing.Count > 0,body.IsSleeping() || contact && body.linearVelocity.sqrMagnitude < 1,Time.fixedDeltaTime);
            contact = false;
            if (Occupied && CanShake && Time.time >= shakeAt &&
                ((body.linearVelocity-velocity).magnitude > 3 || body.linearVelocity.sqrMagnitude > 36 || body.angularVelocity.sqrMagnitude > 36))
            {
                Shake(this); shakeAt = Time.time + 1.25f;
            }
            velocity = body.linearVelocity;
            if (Pressure.State == Condition.Leaking && !grab.grabbed && Time.time >= flutterAt)
            {
                flutterAt = Time.time + .38f;
                body.AddForce(Vector3.up*2.7f + Random.insideUnitSphere*1.6f, ForceMode.VelocityChange);
                body.AddTorque(Random.insideUnitSphere*3,ForceMode.VelocityChange);
            }
        }

        void OnCollisionStay(Collision _) => contact = true;

        void OnCollisionEnter(Collision collision)
        {
            if (collision.relativeVelocity.sqrMagnitude >= ModConfig.Threshold.Value*ModConfig.Threshold.Value) Hit(impact:true);
        }

        internal void Hit(bool dev = false, int source = 0, bool impact = false)
        {
            if (!Host || !Available || !ModConfig.Enabled.Value || !dev && (Shop || Ending)) return;
            if (source != 0) Pressure.Motion(grab.playerGrabbing.Count > 0,false,0);
            if (!Pressure.Hit(ModConfig.Patches.Value,Time.time,ModConfig.PunctureGraceSeconds.Value,
                Repairing(this),source,impact,dev)) return;
            Dirty = true;
            if (Pressure.State == Condition.Burst) Empty(true);
        }

        internal void Empty(bool burst)
        {
            if (removed) return;
            Effect(this, burst ? Cue.Bang : Cue.Raspberry);
            Evacuate(this,true,keepRepairs:!burst && Pressure.Repairable);
            Dirty = true;
            if (!burst) return;
            removed = true;
            if (attributes && !string.IsNullOrEmpty(attributes.instanceName) && StatsManager.instance &&
                StatsManager.instance.item.ContainsKey(attributes.instanceName)) StatsManager.instance.ItemRemove(attributes.instanceName);
            if (grab && grab.impactDetector)
            {
                for (int i = grab.playerGrabbing.Count-1; i >= 0; i--)
                    if (grab.playerGrabbing[i]) grab.playerGrabbing[i].OverrideGrabRelease(-1,.5f);
                grab.impactDetector.DestroyObject(true,true);
            }
            else if (SemiFunc.IsMultiplayer()) PhotonNetwork.Destroy(gameObject);
            else Destroy(gameObject);
        }
    }
}
