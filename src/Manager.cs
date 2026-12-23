using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using static BouncyCastle.Lang;

namespace BouncyCastle
{
    internal enum ActionKind { Enter, Patch, Leave, Walk, Rescue, Pump }

    internal sealed class Rider
    {
        internal Vector3 Entry, Return;
        internal float Since, LastLand;
        internal readonly Motion Motion = new Motion();
    }

    internal sealed partial class Manager : MonoBehaviour, Photon.Realtime.IOnEventCallback
    {
        internal static CastleItem Inside;
        internal static bool Ending;
        internal static bool Host => GameManager.instance && SemiFunc.IsMasterClientOrSingleplayer();
        internal static int Local => SemiFunc.IsMultiplayer() ? PhotonNetwork.LocalPlayer?.ActorNumber ?? 0 : 1;
        internal static int Actor(PlayerAvatar a) => !SemiFunc.IsMultiplayer() ? a.isLocal ? 1 : a.GetInstanceID() :
            a.photonView ? a.photonView.Owner?.ActorNumber ?? 0 : 0;
        internal static PlayerAvatar Avatar(int actor)
        {
            if (GameDirector.instance)
            foreach (var a in GameDirector.instance.PlayerList)
                if (a && Actor(a) == actor && (!SemiFunc.IsMultiplayer() || a.photonView.Owner?.IsInactive == false)) return a;
            return null;
        }
        internal static CastleItem For(int actor)
        {
            foreach (var c in CastleItem.All) if (c.Riders.ContainsKey(actor)) return c;
            return null;
        }

        static readonly Dictionary<PlayerAvatar,Vector3> heads = new Dictionary<PlayerAvatar,Vector3>();
        static readonly Dictionary<int,float> strokes = new Dictionary<int,float>();
        static readonly List<int> leaving = new List<int>();
        static readonly List<int> expired = new List<int>();
        static RoundDirector round;
        static Vector3 returnPoint;
        static float fade;
        CastleItem focus;
        ActionKind action;
        bool sent;
        float held, nextWalk, refreshAt;
        static int consumedFrame = -1;
        const float TapTime = .3f;
        string prompt, airLabel;
        int airShown = -1;
        bool airFrench;
        CastleItem gauge;
        GUIStyle style;
        bool french;

        void OnEnable() => PhotonNetwork.AddCallbackTarget(this);
        void OnDisable()
        {
            ResetHold();
            PhotonNetwork.RemoveCallbackTarget(this);
            EvacuateAll();
        }

        internal static void EvacuateAll()
        {
            foreach (var c in CastleItem.All) Evacuate(c);
        }

        internal static void Evacuate(CastleItem c, bool tumble = false, bool keepRepairs = false)
        {
            if (Host)
            {
                leaving.Clear();
                foreach (int id in c.Riders.Keys) leaving.Add(id);
                if (!c.Occupied) Travel.ReturnObjects(c,c.HasLast ? c.Last : c.Position);
                foreach (int id in leaving) Leave(c,id,tumble);
            }
            if (Inside == c) Back(c);
            c.Riders.Clear();
            if (!keepRepairs) c.Holds.Clear();
            else
            {
                expired.Clear();
                foreach (var pair in c.Holds)
                    if (pair.Value.action != ActionKind.Patch) expired.Add(pair.Key);
                foreach (int id in expired) c.Holds.Remove(id);
            }
        }

        internal static void CheckRiders(CastleItem c)
        {
            leaving.Clear();
            foreach (var pair in c.Riders)
            {
                var a = Avatar(pair.Key);
                if (!a || a.isDisabled || a.deadSet) { leaving.Add(pair.Key); continue; }
                a.FallDamageResetSet(.5f);
                if (Time.time-pair.Value.Since < 1.5f) continue;
                var point = BodyPosition(a);
                if (Escaped(c,point) || AtDoor(c,point)) leaving.Add(pair.Key);
            }
            foreach (int id in leaving) Leave(c,id,false);
        }

        static Vector3 BodyPosition(PlayerAvatar a) => a.tumble && a.tumble.isTumbling ? a.tumble.transform.position : a.transform.position;
        static bool Escaped(CastleItem c, Vector3 pos)
        {
            var p = pos-c.Room.Origin;
            return p.y < -1 || p.y > c.Room.Ceiling+1 || Mathf.Abs(p.x)>8 || Mathf.Abs(p.z)>8;
        }
        static bool AtDoor(CastleItem c, Vector3 pos) => c.Room.Exit.bounds.Contains(pos);

        internal static bool Enter(CastleItem c, PlayerAvatar a)
        {
            int id = Actor(a);
            if (!Host || !c.Available || Ending || !ModConfig.Enabled.Value || !c.Pressure.Open ||
                a.isDisabled || a.deadSet || a.isTumbling || a.tumble && a.tumble.isTumbling || For(id) ||
                !Travel.Entry(c.Room,out var entry)) return false;
            if (a.physGrabber && a.physGrabber.grabbed) a.physGrabber.OverrideGrabRelease(-1,.65f);
            c.Riders[id] = new Rider { Entry = entry, Return = a.transform.position, Since = Time.time };
            c.Dirty = true;
            if (id == Local) Arrive(c,entry);
            return true;
        }

        static void Arrive(CastleItem c, Vector3 point)
        {
            if (!PlayerAvatar.instance || !PlayerController.instance || Inside == c || PlayerAvatar.instance.deadSet || PlayerAvatar.instance.isDisabled) return;
            returnPoint = PlayerAvatar.instance.transform.position;
            Inside = c;
            Travel.Warp(point,true);
        }

        static void Back(CastleItem c)
        {
            if (Inside != c) return;
            Inside = null;
            if (PlayerAvatar.instance && PlayerController.instance)
                Travel.Warp(Travel.Outside(c,returnPoint),false);
        }

        internal static void Leave(CastleItem c, int id, bool tumble)
        {
            if (!c.Riders.TryGetValue(id,out var rider)) return;
            c.Riders.Remove(id);
            c.Holds.Remove(id);
            c.Dirty = true;
            var a = Avatar(id);
            if (!a)
            {
                if (Inside == c && id == Local) Back(c);
                if (!c.Occupied) Travel.ReturnObjects(c,rider.Return);
                return;
            }
            var spot = Travel.Outside(c,rider.Return);
            if (a.deadSet || a.isDisabled)
            {
                heads[a] = spot + Vector3.up*.55f;
                if (a.playerDeathHead && a.playerDeathHead.triggered) MoveHead(a.playerDeathHead);
                tumble = false;
            }
            if (id == Local) { Inside = null; Travel.Warp(spot,false); }
            Broadcast(c,Op.Exit,id,spot);
            if (a.tumble && (tumble || a.tumble.isTumbling))
            {
                if (a.physGrabber && a.physGrabber.grabbed) a.physGrabber.OverrideGrabRelease(-1,.65f);
                if (tumble && !a.deadSet)
                {
                    a.tumble.TumbleSet(true,false,true);
                    a.tumble.TumbleOverrideTime(.75f);
                }
                a.tumble.physGrabObject.Teleport(spot+Vector3.up*.55f,Quaternion.identity);
                if (!a.tumble.rb.isKinematic)
                {
                    a.tumble.rb.linearVelocity = Vector3.zero;
                    a.tumble.rb.angularVelocity = Vector3.zero;
                }
                if (!tumble) a.tumble.TumbleSet(false,false);
            }
            a.FallDamageResetSet(2);
            if (!c.Occupied) Travel.ReturnObjects(c,rider.Return);
        }

        internal static void MoveHead(PlayerDeathHead head)
        {
            if (!Host || !head.playerAvatar) return;
            var a = head.playerAvatar;
            var c = For(Actor(a));
            if (c) Leave(c,Actor(a),false);
            if (!heads.TryGetValue(a,out var pos)) return;
            heads.Remove(a);
            head.triggeredPosition = pos;
            head.physGrabObject.Teleport(pos,Quaternion.identity);
        }

        static float Duration(ActionKind kind) => kind == ActionKind.Patch ? 4 : .8f;

        static bool InReach(CastleItem c, PlayerAvatar a)
        {
            if (!a || a.deadSet || a.isDisabled || a.isTumbling || a.tumble && a.tumble.isTumbling ||
                !a.localCamera || For(Actor(a))) return false;
            Vector3 eye = a.localCamera.GetOverrideTransform().position;
            var nearest = c.Box.ClosestPoint(eye);
            return (nearest-eye).sqrMagnitude <= 4.5f && !Physics.Linecast(eye,nearest,1,QueryTriggerInteraction.Ignore);
        }

        static void UpdateRepair(CastleItem c, int actor, Op op)
        {
            if (!c.Holds.TryGetValue(actor,out var hold) || hold.action != ActionKind.Patch) return;
            bool eligible = op != Op.Cancel && c.Available && c.Pressure.Repairable && InReach(c,Avatar(actor));
            var next = hold.clock.Update(Time.time,eligible,op == Op.Cancel);
            if (next.HasValue) c.Holds[actor] = (ActionKind.Patch,next.Value);
            else c.Holds.Remove(actor);
        }

        internal static bool Repairing(CastleItem c)
        {
            bool active = false;
            expired.Clear();
            foreach (var pair in c.Holds)
            {
                if (pair.Value.action != ActionKind.Patch) continue;
                if (c.Pressure.Repairable && pair.Value.clock.Valid(Time.time,InReach(c,Avatar(pair.Key)))) active = true;
                else expired.Add(pair.Key);
            }
            foreach (int id in expired) c.Holds.Remove(id);
            return active;
        }

        static void Handle(CastleItem c, int actor, ActionKind kind, bool begin)
        {
            if (!Host || !c.Available || Ending || !ModConfig.Enabled.Value) return;
            var a = Avatar(actor);
            if (!a || a.deadSet || a.isDisabled) return;
            var current = For(actor);
            var position = BodyPosition(a);
            if (kind == ActionKind.Rescue)
            {
                if (current == c) Leave(c,actor,false);
                return;
            }
            if (kind == ActionKind.Walk)
            {
                if (current == c && (AtDoor(c,position) || Escaped(c,position))) Leave(c,actor,false);
                return;
            }
            if (kind == ActionKind.Pump)
            {
                if (begin || strokes.TryGetValue(actor,out var last) && Time.time >= last && Time.time-last < .1f ||
                    !InReach(c,a) || !c.Pressure.Pump()) return;
                strokes[actor] = Time.time;
                c.Holds.Remove(actor);
                c.Dirty = true;
                Effect(c,Cue.Pump);
                return;
            }
            if (kind == ActionKind.Leave)
            {
                if (current != c || (c.Room.Exit.ClosestPoint(position)-position).sqrMagnitude > 5.3f) return;
            }
            else
            {
                if (!InReach(c,a)) return;
                if (kind == ActionKind.Patch ? !c.Pressure.Repairable : kind != ActionKind.Enter || !c.Pressure.Open) return;
            }
            if (begin)
            {
                foreach (var other in CastleItem.All) other.Holds.Remove(actor);
                c.Holds[actor] = (kind,new RepairHold(Time.time,Time.time));
                return;
            }
            if (!c.Holds.TryGetValue(actor,out var hold) || hold.action != kind) return;
            c.Holds.Remove(actor);
            if (kind == ActionKind.Patch && !hold.clock.Valid(Time.time,true)) return;
            double duration = Time.time - hold.clock.Start;
            if (duration < Duration(kind)-.13f || duration > Duration(kind)+2) return;
            if (kind == ActionKind.Enter) Enter(c,a);
            else if (kind == ActionKind.Leave) Leave(c,actor,false);
            else { c.Pressure.Patch(); c.Dirty = true; }
        }

        void Update()
        {
            prompt = null;
            gauge = null;
            fade = Mathf.Max(0,fade-Time.unscaledDeltaTime);
            if (round != RoundDirector.instance)
            {
                round = RoundDirector.instance;
                Ending = false;
                heads.Clear();
                strokes.Clear();
                ResetHold();
            }
            if (!GameManager.instance || !GameDirector.instance || !PlayerAvatar.instance || !PlayerController.instance || Ending)
            { ResetHold(); return; }
            if (CastlePrefab.Item && french != French)
            {
                french = French;
                CastlePrefab.Item.itemName = Title;
                CastlePrefab.Item.description = Description;
                foreach (var c in CastleItem.All) c.GetComponent<ItemAttributes>().RefreshLocalizations();
            }
            var a = PlayerAvatar.instance;
            if (Inside)
            {
                if (!Host && (!PhotonNetwork.InRoom || Time.unscaledTime-Inside.Received > 5))
                {
                    var c = Inside;
                    ResetHold(); Back(c); c.Riders.Clear(); c.Epoch = 0;
                    return;
                }
                if (!ModConfig.Enabled.Value)
                {
                    ResetHold();
                    if (Time.time >= nextWalk)
                    {
                        nextWalk = Time.time+.25f;
                        Request(Inside,ActionKind.Rescue,false);
                    }
                    return;
                }
                var pc = PlayerController.instance;
                a.FallDamageResetSet(.5f);
                a.playerHealth.InvincibleSet(Mathf.Max(.5f,a.playerHealth.invincibleTimer));
                pc.CollisionController.ResetFalling();
                pc.CollisionController.OverrideDisableFalling();
                var pos = BodyPosition(a);
                if (Time.time >= nextWalk && (AtDoor(Inside,pos) || Escaped(Inside,pos)))
                {
                    nextWalk = Time.time+.25f;
                    ResetHold();
                    Request(Inside,AtDoor(Inside,pos) ? ActionKind.Walk : ActionKind.Rescue,false);
                    return;
                }
                if (Inside && Inside.Riders.TryGetValue(Local,out var r) && !GameDirector.instance.DisableInput &&
                    SemiFunc.NoTextInputsActive() && SemiFunc.InputHold(InputKey.Jump))
                    r.Motion.JumpUntil = Time.time+.18f;
            }
            bool usable = TryAction(out var target,out var kind);
            gauge = Inside ? Inside : target;
            if (!usable) { ResetHold(); return; }
            prompt = kind == ActionKind.Pump ? T("Tap E to pump it up","Tapote E pour le gonfler") :
                kind == ActionKind.Enter ? target.Pressure.Pumpable ?
                    T("Hold E to enter, tap E to pump","Maintiens E pour entrer, tapote E pour gonfler") :
                    T("Hold E to enter","Maintiens E pour entrer") :
                kind == ActionKind.Patch ? T("Hold E to patch","Maintiens E pour réparer") : T("Hold E to leave","Maintiens E pour sortir");
            if (!SemiFunc.InputHold(InputKey.Interact))
            {
                // A quick tap is one pump stroke. A longer press was an entry the player gave up on.
                if (focus == target && !sent && held < TapTime && target.Pressure.Pumpable &&
                    (action == ActionKind.Enter || action == ActionKind.Pump)) Request(target,ActionKind.Pump,false);
                ResetHold();
                return;
            }
            consumedFrame = Time.frameCount;
            if (focus != target || action != kind)
            {
                ResetHold(); focus = target; action = kind;
                if (kind != ActionKind.Pump) Request(target,kind,true);
                refreshAt = Time.time + .25f;
            }
            else if (!sent && kind == ActionKind.Patch && Time.time >= refreshAt)
            {
                PatchSignal(target,Op.Refresh);
                refreshAt = Time.time + .25f;
            }
            held += Time.deltaTime;
            if (!sent && kind != ActionKind.Pump && held >= Duration(kind))
            {
                sent = true;
                Request(target,kind,false);
            }
        }

        static bool TryAction(out CastleItem target, out ActionKind kind)
        {
            var a = PlayerAvatar.instance;
            target = null;
            kind = ActionKind.Enter;
            if (!GameManager.instance || !GameDirector.instance || !a || !PlayerController.instance || Ending ||
                !ModConfig.Enabled.Value || CastleItem.All.Count == 0 ||
                a.isDisabled || a.deadSet || !SemiFunc.NoTextInputsActive() || GameDirector.instance.DisableInput || !Camera.main) return false;
            var cam = Camera.main.transform;
            var ray = new Ray(cam.position,cam.forward);
            if (Inside)
            {
                if (Inside.Room.Exit.Raycast(ray,out _,2) || Inside.Room.Exit.bounds.Contains(cam.position))
                { target = Inside; kind = ActionKind.Leave; }
            }
            else if (!a.isTumbling && (!a.tumble || !a.tumble.isTumbling))
            {
                float best = 2;
                foreach (var c in CastleItem.All)
                {
                    if (!c.Available || !c.Box.Raycast(ray,out var hit,best) ||
                        Physics.Linecast(ray.origin, hit.point,1,QueryTriggerInteraction.Ignore)) continue;
                    target = c; best = hit.distance;
                    kind = c.Pressure.Repairable ? ActionKind.Patch : c.Pressure.Open ? ActionKind.Enter : ActionKind.Pump;
                }
            }
            return target && (kind != ActionKind.Pump || target.Pressure.Pumpable);
        }

        // ItemToggle can run first. Query the same live aim on the down frame.
        internal static bool ConsumesInteract() => consumedFrame == Time.frameCount || TryAction(out _,out _);

        void ResetHold()
        {
            if (focus && !sent && action == ActionKind.Patch && GameManager.instance) PatchSignal(focus,Op.Cancel);
            focus = null; sent = false; held = 0;
        }
        internal static void Fade() => fade = .28f;
        void DrawAir(CastleItem c, float x, float y)
        {
            float air = Mathf.Clamp01(c.Air), scale = Mathf.Clamp(Screen.height/1080f,.8f,2);
            bool leaking = c.Pressure.State == Condition.Leaking;
            int shown = Mathf.CeilToInt(air*100) + (leaking ? 1000 : 0);
            if (shown != airShown || airFrench != French)
            {
                airShown = shown; airFrench = French;
                airLabel = (leaking ? T("LEAK! AIR ","FUITE ! AIR ") : "AIR ") + Mathf.CeilToInt(air*100) + " %";
            }
            float w = 320*scale, h = 30*scale, edge = 3*scale;
            GUI.color = new Color(.03f,.025f,.05f,.85f);
            GUI.DrawTexture(new Rect(x-w/2,y,w,h),Texture2D.whiteTexture);
            var color = air > .5f ? new Color(.2f,.62f,.27f) : air > .2f ? new Color(.78f,.5f,.08f) : new Color(.8f,.16f,.12f);
            if (leaking && Mathf.Repeat(Time.unscaledTime,.5f) < .25f) color = new Color(1,.3f,.2f);
            GUI.color = color;
            GUI.DrawTexture(new Rect(x-w/2+edge,y+edge,(w-2*edge)*air,h-2*edge),Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(x-w/2,y,w,h),airLabel,style);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || (prompt == null && fade <= 0 && !gauge)) return;
            var saved = GUI.color;
            float x = Screen.width*.5f, y = Screen.height*.56f;
            style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            style.fontSize = Mathf.Clamp(Screen.height/55,14,30);
            if (gauge && GameDirector.instance && !GameDirector.instance.DisableInput)
                DrawAir(gauge,x,Inside ? Screen.height*.84f : y+76);
            if (prompt != null)
            {
                float half = Mathf.Max(210,style.fontSize*14);
                GUI.color = new Color(.03f,.025f,.05f,.85f);
                GUI.DrawTexture(new Rect(x-half,y+25,2*half,42),Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(x-half,y+25,2*half,42),prompt,style);
                if (action != ActionKind.Pump || !focus)
                for (int i = 0; i < 40; i++)
                {
                    float angle = i*Mathf.PI/20;
                    GUI.color = i < 40*held/Duration(action) ? Color.yellow : Color.gray;
                    GUI.DrawTexture(new Rect(x+17*Mathf.Sin(angle)-1.5f,y-17*Mathf.Cos(angle)-1.5f,3,3),Texture2D.whiteTexture);
                }
            }
            if (fade > 0)
            {
                GUI.color = new Color(.05f,.025f,.04f,Mathf.Clamp01(fade*5));
                GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            }
            GUI.color = saved;
        }
    }
}
