using Photon.Realtime;
using UnityEngine;

namespace BouncyCastle
{
    internal sealed class Motion
    {
        internal float JumpUntil, Boost, BoostUntil;
        float fallSpeed, cooldown, ceiling, pushAt;
        Vector3 horizontal, drift;

        internal void Step(CastleItem castle, int actor, Rigidbody rb, Bounds bounds, float gravity, PlayerController pc)
        {
            if (rb.isKinematic || bounds.size.y < .1f || gravity <= 0) return;
            var room = castle.Room;
            var v = rb.linearVelocity;
            float dt = Time.fixedDeltaTime;
            float y = bounds.min.y;
            // Whatever is above right now: the canopy, or the deck when the castle is upside down.
            float headroom = Physics.SphereCast(bounds.center,.3f,Vector3.up,out var above,12,1,QueryTriggerInteraction.Ignore) ?
                above.distance+.15f-bounds.extents.y : 12;
            Vector3 feet = new Vector3(bounds.center.x,y,bounds.center.z);
            if ((feet-room.Center).sqrMagnitude > 200) return;

            // Sample the surface before the solver cancels the vertical velocity.
            fallSpeed = Mathf.Max(fallSpeed,-v.y);
            bool ground = Physics.Raycast(feet + Vector3.up*.35f, Vector3.down, out var hit,
                .405f + Mathf.Max(0,-v.y)*dt, 1, QueryTriggerInteraction.Ignore) && hit.normal.y > .48f;
            bool jump = pc && JumpUntil > Time.time;
            bool boosted = BoostUntil > Time.time;
            bool level = room.Tilted < 35;
            if (Time.time >= cooldown && v.y <= .45f && ground)
            {
                bool mushroom = room.Caps.Contains(hit.collider);
                bool slide = level && room.Slide.Contains(hit.collider);
                float speed = fallSpeed;
                fallSpeed = 0;
                if (slide && !jump)
                {
                    var along = Vector3.ProjectOnPlane(room.Rotation*Vector3.forward,Vector3.up).normalized;
                    float pace = Vector3.Dot(v,along), faster = Mathf.MoveTowards(pace,7,dt*30);
                    v += along*(faster-pace);
                    v.y = -faster * Vector3.Dot(hit.normal,along) / hit.normal.y;
                }
                else if (speed >= 1.8f || jump || boosted || mushroom)
                {
                    float lift = Rules.Launch(speed,gravity,castle.Air,castle.Strength,castle.MaxHeight,headroom,
                        jump,mushroom,boosted ? Boost : 0);
                    if (lift > 0)
                    {
                        v.y = lift;
                        ceiling = y + lift*lift/(2*gravity);
                        if (pc)
                        {
                            pc.CollisionGrounded.Grounded = pc.CollisionController.Grounded = false;
                            pc.CollisionGrounded.GroundedTimer = 0;
                            pc.CollisionController.GroundedDisableTimer = .12f;
                            pc.CollisionController.ResetFalling();
                        }
                        Manager.Land(castle,actor,hit.point,speed,lift,ceiling-y);
                        cooldown = Time.time+.14f;
                        BoostUntil = JumpUntil = 0;
                    }
                }
            }
            if (pc) Carry(room,pc,feet,ground,hit.normal,gravity,dt);
            // The probe can still see the deck just after takeoff.
            v.y = Rules.LimitRise(ref ceiling,ground,Time.time < cooldown,y,v.y,headroom,dt);
            if (!ground && pc)
            {
                var wanted = pc.transform.TransformDirection(pc.InputDirectionRaw);
                v += Vector3.ProjectOnPlane(wanted,Vector3.up)*(dt*6);
            }
            // Probe along the previous velocity so a resolved contact can still push back.
            if (Time.time >= pushAt && horizontal.sqrMagnitude > 1 &&
                Physics.SphereCast(bounds.center,.22f,horizontal.normalized,out var wall,.22f+horizontal.magnitude*dt,
                    1,QueryTriggerInteraction.Ignore) && Mathf.Abs(wall.normal.y) < .35f)
            {
                var n = Vector3.ProjectOnPlane(wall.normal,Vector3.up).normalized;
                float inward = -Vector3.Dot(n,horizontal);
                if (inward > .5f)
                {
                    v += n*(Mathf.Min(4,inward*.66f+.85f)*castle.Air - Vector3.Dot(v,n));
                    pushAt = Time.time+.18f;
                    drift = Vector3.zero;
                }
            }
            horizontal = Vector3.ProjectOnPlane(v,Vector3.up);
            rb.linearVelocity = v;
        }

        // Standing players hold their ground in the base game, whatever the slope.
        // Its moving-platform speed lets them slide and still walk against it.
        void Carry(Room room, PlayerController pc, Vector3 feet, bool ground, Vector3 normal, float gravity, float dt)
        {
            if (!ground) { drift = Vector3.MoveTowards(drift,Vector3.zero,dt*2); return; }
            bool tilted = room.Tilted > 2 || room.Spin.sqrMagnitude > .01f;
            if (tilted)
            {
                var slope = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(Vector3.down,normal),Vector3.up);
                drift += slope*(gravity*.55f*dt);
            }
            drift = Vector3.ClampMagnitude(drift*Mathf.Exp(-(tilted ? 1.2f : 6)*dt),7);
            if (!tilted && drift.sqrMagnitude < .04f) { drift = Vector3.zero; return; }
            pc.OverridePlatformVelocity(Vector3.ClampMagnitude(room.SurfaceVelocity(feet),8)+drift);
        }
    }

    internal sealed partial class Manager
    {
        internal static void Standing(PlayerController pc)
        {
            var c = Inside;
            if (!c || !c.Riders.TryGetValue(Local,out var r) || !pc.col || !pc.col.enabled || pc.playerAvatarScript.isTumbling) return;
            if (pc.JumpImpulse || pc.JumpInputBuffer > 0) r.Motion.JumpUntil = Time.time+.18f;
            pc.JumpImpulse = false;
            pc.JumpInputBuffer = 0;
            float gravity = pc.rb.useGravity ? -Physics.gravity.y + pc.CustomGravity/pc.rb.mass : .1f*pc.CustomGravity/pc.rb.mass;
            r.Motion.Step(c,Local,pc.rb,pc.col.bounds,gravity,pc);
        }

        void FixedUpdate()
        {
            if (!Host) return;
            foreach (var c in CastleItem.All)
            foreach (var pair in c.Riders)
            {
                var a = Avatar(pair.Key);
                if (!a || !a.tumble || !a.tumble.isTumbling) continue;
                var t = a.tumble;
                Bounds bounds = default;
                foreach (var col in t.colliders)
                {
                    if (!col || !col.enabled || col.isTrigger) continue;
                    if (bounds.size == Vector3.zero) bounds = col.bounds;
                    else bounds.Encapsulate(col.bounds);
                }
                pair.Value.Motion.Step(c,pair.Key,t.rb,bounds,-t.GravityAccelerationGet().y,null);
            }
        }

        internal static void Land(CastleItem c,int actor,Vector3 point,float speed,float launch,float height)
        {
            c.LastSpeed = launch; c.LastHeight = height;
            if (Host) LandHost(c,actor,point,speed);
            else Send(c,ReceiverGroup.MasterClient,Op.Impact,Mathf.Clamp(Mathf.RoundToInt(speed*10),1,400),point);
        }

        static void LandHost(CastleItem c, int actor, Vector3 pos, float speed)
        {
            c.Riders[actor].LastLand = Time.time;
            LandingEffect(c,pos,speed);
            Broadcast(c,Op.Impact,Mathf.RoundToInt(speed*10),pos);
            if (speed < 9 || c.Room.Tilted > 20 || c.Room.Local(pos).y > .3f) return;
            foreach (var pair in c.Riders)
            {
                if (pair.Key == actor || Time.time-pair.Value.LastLand < .3f) continue;
                var a = Avatar(pair.Key);
                if (!a) continue;
                var delta = BodyPosition(a)-pos;
                if (delta.y > .65f || delta.sqrMagnitude > 4 || !a.isGrounded && !a.isTumbling) continue;
                Boost(c,pair.Key,4.8f);
                Broadcast(c,Op.Kick,pair.Key,4.8f);
            }
        }

        static void Boost(CastleItem c,int actor,float power)
        {
            if (!c.Riders.TryGetValue(actor,out var rider)) return;
            rider.Motion.Boost = power;
            rider.Motion.BoostUntil = Time.time+.25f;
        }

        static void LandingEffect(CastleItem c,Vector3 point,float speed)
        {
            speed = Mathf.Max(speed,3);
            float pitch = Mathf.Clamp(.78f + speed*.033f,.8f,1.48f);
            if (Inside == c)
            {
                c.Room.Land(point,speed);
                Sound.Play(Cue.Boing,point,pitch);
            }
            else Sound.Play(Cue.Boing,c.Position,pitch,.48f);
        }

        internal static void Shake(CastleItem c)
        {
            if (!c.CanShake) return;
            Sway(c); Broadcast(c,Op.Sway,0,null);
        }

        static void Sway(CastleItem c)
        {
            c.StartWobble();
            if (Inside != c) Sound.Play(Cue.Boing,c.Position,.85f,.4f);
            else if (ModConfig.Shaking.Value) SemiFunc.CameraShake(3,.35f);
            foreach (var pair in c.Riders)
            {
                var a = Avatar(pair.Key);
                if (a && (a.isTumbling ? Host : pair.Key == Local && ModConfig.Shaking.Value))
                    Boost(c,pair.Key,Random.Range(.7f,1.2f));
            }
        }

        internal static void Effect(CastleItem c, Cue cue)
        {
            PlayEffect(c,cue);
            Broadcast(c,Op.Noise,(int)cue,null);
        }

        static void PlayEffect(CastleItem c,Cue cue)
        {
            if (cue == Cue.Bang || cue == Cue.Raspberry) c.Silence();
            Sound.Play(cue,c.Position);
            if (Inside == c) Sound.Play(cue,c.Room.Origin+Vector3.up*2);
            if (cue == Cue.Bang) Sound.Confetti(c.Position);
            if (cue == Cue.Pump) Hud.Stroke(c);
        }
    }
}
