using System.Collections.Generic;
using UnityEngine;

namespace BouncyCastle
{
    internal static class Travel
    {
        static readonly int floorMask = LayerMask.GetMask("Default", "PlayerOnlyCollision");
        static readonly List<(Vector3 point, float until, float radius)> reserved = new List<(Vector3,float,float)>();
        static readonly Vector3[] entries = {
            new Vector3(0,.05f,3), new Vector3(-1.6f,.05f,3), new Vector3(1.6f,.05f,3),
            new Vector3(0,.05f,4.5f), new Vector3(-1.6f,.05f,4.5f), new Vector3(1.6f,.05f,4.5f)
        };
        static float Radius(Vector3 half) => Mathf.Max(.5f,Mathf.Sqrt(half.x*half.x+half.z*half.z));

        static bool Clear(Vector3 feet, Vector3 half = default)
        {
            for (int i = reserved.Count-1; i >= 0; i--)
            {
                if (reserved[i].until < Time.unscaledTime) reserved.RemoveAt(i);
                else
                {
                    float spacing = Radius(half)+reserved[i].radius;
                    if ((feet-reserved[i].point).sqrMagnitude < spacing*spacing) return false;
                }
            }
            if (half != Vector3.zero && Physics.CheckBox(feet+Vector3.up*half.y,half,Quaternion.identity,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) return false;
            return !Physics.CheckCapsule(feet + Vector3.up*.39f,feet + Vector3.up*1.58f,.37f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        internal static bool Entry(Room room, out Vector3 feet)
        {
            if (room.Tilted > 8)
            {
                // The pads are on a slope or on the ceiling. Drop in from the middle of the room.
                for (int i = 0; i < 7; i++)
                {
                    float angle = i*Mathf.PI/3;
                    feet = room.Center+Vector3.down*.8f + (i == 0 ? Vector3.zero : new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*1.6f);
                    if (Clear(feet)) { Reserve(feet); return true; }
                }
                feet = default;
                return false;
            }
            foreach (var p in entries)
            {
                feet = room.World(p);
                if (Clear(feet)) { Reserve(feet); return true; }
            }
            // Extra players can enter through the open centre when all six pads are busy.
            for (int i = -3; i <= 3; i++)
            for (int j = 0; j <= 1; j++)
            {
                feet = room.World(new Vector3(i,.05f,j*1.25f));
                if (Clear(feet)) { Reserve(feet); return true; }
            }
            feet = default;
            return false;
        }

        static void Reserve(Vector3 feet, Vector3 half = default) => reserved.Add((feet,Time.unscaledTime+1.1f,Radius(half)));

        internal static bool FindNear(Vector3 center, out Vector3 feet, int rings = 2, Vector3 half = default)
        {
            feet = default;
            if (!(center.y > -45 && center.y < 150 && center.x < 495)) return false;
            for (int ring = 0; ring < rings; ring++)
            for (int i = 0; i < 12; i++)
            {
                float angle = i*Mathf.PI/6;
                var p = center + new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(.95f+ring*.68f);
                if (!Physics.Raycast(p+Vector3.up*.65f,Vector3.down,out var hit,6.65f,floorMask,QueryTriggerInteraction.Ignore) ||
                    hit.normal.y < .8f || hit.rigidbody || hit.point.y < -45) continue;
                var candidate = hit.point + Vector3.up*.06f;
                if (!Clear(candidate,half)) continue;
                // Reject the far side of a wall and positions on a narrow lip.
                var eye = center+Vector3.up*.35f;
                if (Physics.Linecast(eye,candidate+Vector3.up*.8f,1,QueryTriggerInteraction.Ignore)) continue;
                bool supported = true;
                for (int j = 0; j < 4; j++)
                {
                    var offset = (j < 2 ? Vector3.right : Vector3.forward) *
                        (j%2 == 0 ? 1 : -1)*Mathf.Max(.26f,j < 2 ? half.x : half.z);
                    if (!Physics.Raycast(candidate+offset+Vector3.up*.15f,Vector3.down,.5f,floorMask,QueryTriggerInteraction.Ignore))
                        supported = false;
                }
                if (!supported) continue;
                feet = candidate;
                return true;
            }
            return false;
        }

        // Last resort when every nearby standing capsule is occupied. Search the truck
        // and original entry area for clear floor, including the anchor itself.
        static bool Emergency(Vector3 anchor, out Vector3 feet, Vector3 half)
        {
            feet = default;
            for (int ring = 0; ring <= 16; ring++)
            {
                int count = 1 + 6*ring;
                for (int i = 0; i < count; i++)
                {
                    float angle = 2*Mathf.PI*i/count;
                    var point = anchor + new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*(ring*.5f);
                    if (!Physics.Raycast(point+Vector3.up,Vector3.down,out var hit,5,floorMask,QueryTriggerInteraction.Ignore)
                        || hit.rigidbody || hit.normal.y < .85f || hit.point.y < -45) continue;
                    feet = hit.point+Vector3.up*.06f;
                    if (Clear(feet,half)) return true;
                }
            }
            return false;
        }

        internal static Vector3 Outside(CastleItem castle, Vector3 fallback, Vector3 half = default)
        {
            var truck = TruckSafetySpawnPoint.instance ? TruckSafetySpawnPoint.instance.transform.position : fallback;
            Vector3 spot = default;
            bool Probe(Vector3 at)
            {
                if (at == castle.Last && castle.HasLast && Clear(at,half) &&
                    Physics.Raycast(at + Vector3.up*.1f,Vector3.down,.35f,floorMask,QueryTriggerInteraction.Ignore))
                { spot = at; return true; }
                return FindNear(at,out spot,at == truck ? 6 : 2,half);
            }
            if (!Rules.Choose(castle.Position,castle.Last,castle.HasLast,truck,Probe,out _))
            {
                // Both anchors may be blocked by a newly closed door or dropped loot.
                if (!Emergency(truck,out spot,half) && !Emergency(fallback,out spot,half))
                {
                    // Scene teardown can remove all floor colliders before the item is disabled.
                    Plugin.Log.LogWarning("No remaining clear floor found. Using the game's rescue point.");
                    spot = truck;
                }
            }
            Reserve(spot,half);
            return spot;
        }

        internal static void ReturnObjects(CastleItem castle, Vector3 fallback)
        {
            if (!Manager.Host || castle.Room == null || !RoundDirector.instance) return;
            var objects = RoundDirector.instance.physGrabObjects;
            for (int i = objects.Count-1; i >= 0; i--)
            {
                var obj = objects[i];
                if (!obj || !obj.rb || obj.dead || obj.isPlayer || obj.gameObject == castle.gameObject ||
                    (SemiFunc.IsMultiplayer() && (!obj.photonView || obj.photonView.ViewID == 0))) continue;
                var rb = obj.rb;
                var p = castle.Room.Local(rb.worldCenterOfMass);
                if (Mathf.Abs(p.x) > 8 || Mathf.Abs(p.z) > 8 || p.y < -1 || p.y > 10 ||
                    obj.GetComponentInParent<PlayerDeathHead>() || obj.GetComponentInParent<PlayerAvatar>() ||
                    obj.GetComponentInParent<PlayerTumble>()) continue;

                for (int j = obj.playerGrabbing.Count-1; j >= 0; j--)
                {
                    var holder = obj.playerGrabbing[j];
                    if (holder) holder.OverrideGrabRelease(SemiFunc.IsMultiplayer() ? obj.photonView.ViewID : -1,.65f);
                }
                obj.OverrideGrabForceZero();
                obj.OverrideGrabDisable(.65f);
                obj.lightBreakImpulse = obj.mediumBreakImpulse = obj.heavyBreakImpulse = false;
                obj.lightImpactImpulse = obj.mediumImpactImpulse = obj.heavyImpactImpulse = false;
                obj.OverrideIndestructible(Mathf.Max(1.5f,obj.timerAlterIndestructible));
                if (obj.impactDetector)
                {
                    var detector = obj.impactDetector;
                    detector.isIndestructible = true;
                    detector.ImpactDisable(Mathf.Max(1.5f,detector.impactDisabledTimer));
                    detector.previousVelocity = detector.previousVelocityRaw = detector.previousPreviousVelocityRaw = Vector3.zero;
                }
                if (!rb.isKinematic) rb.linearVelocity = rb.angularVelocity = Vector3.zero;
                var bounds = new Bounds(rb.worldCenterOfMass,Vector3.one*.05f);
                foreach (var col in obj.GetComponentsInChildren<Collider>())
                    if (col.enabled && !col.isTrigger && col.attachedRigidbody == rb) bounds.Encapsulate(col.bounds);
                var feet = Outside(castle,fallback,bounds.extents);
                obj.Teleport(feet + Vector3.up*bounds.extents.y + (rb.position-bounds.center),rb.rotation);
            }
        }

        internal static void Release()
        {
            var g = PhysGrabber.instance;
            if (!g) return;
            if (g.grabbed) g.ReleaseObject(-1,.65f);
            g.OverrideGrabDisable(.65f);
        }

        internal static void Warp(Vector3 feet, bool entering)
        {
            var a = PlayerAvatar.instance;
            var p = PlayerController.instance;
            if (!a || !p || !p.rb) return;
            Release();
            float offset = p.col && p.col.enabled ? Mathf.Clamp(p.transform.position.y-p.col.bounds.min.y,0,1.1f) : .15f;
            Vector3 target = feet + Vector3.up*offset;
            var rot = entering ? Quaternion.LookRotation(Vector3.back) : p.transform.rotation;
            if (CameraAim.Instance)
            {
                if (entering) CameraAim.Instance.SetPlayerAim(rot,true);
                CameraAim.Instance.OverrideNoSmooth(.25f);
            }
            p.transform.SetPositionAndRotation(target,rot);
            p.rb.position = target; p.rb.rotation = rot;
            if (!p.rb.isKinematic) p.rb.linearVelocity = Vector3.zero;
            p.Velocity = p.VelocityImpulse = Vector3.zero;
            p.JumpImpulse = false;
            p.JumpInputBuffer = p.JumpGroundedBuffer = 0;
            p.JumpGroundedObjects.Clear();
            a.transform.SetPositionAndRotation(target,rot);
            a.rb.position = target; a.rb.rotation = rot;
            if (!a.rb.isKinematic) a.rb.linearVelocity = Vector3.zero;
            a.clientPosition = a.clientPositionCurrent = target;
            a.clientRotation = a.clientRotationCurrent = rot;
            if (a.playerAvatarVisuals) a.playerAvatarVisuals.visualPosition = target;
            a.FallDamageResetSet(2);
            if (a.playerHealth) a.playerHealth.InvincibleSet(Mathf.Max(2,a.playerHealth.invincibleTimer));
            p.CollisionController.ResetFalling();
            Manager.Fade();
            Sound.Play(Cue.Travel,target);
        }
    }
}
