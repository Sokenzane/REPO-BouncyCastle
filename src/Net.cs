using System;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace BouncyCastle
{
    internal sealed partial class Manager
    {
        const byte Code = 170;
        const string Tag = "BouncyCastle/5";
        enum Op { Hello, Sync, Begin, Finish, Exit, Impact, Kick, Noise, Sway, Cancel, Refresh, Tilt }

        static void Send(CastleItem c, ReceiverGroup group, Op op, int arg, object value)
        {
            if (!SemiFunc.IsMultiplayer() || !PhotonNetwork.InRoom || c.Id == 0) return;
            PhotonNetwork.RaiseEvent(Code,new object[] { Tag,c.Id,c.Epoch,(int)op,arg,value },
                new RaiseEventOptions { Receivers = group }, op == Op.Impact || op == Op.Tilt ? SendOptions.SendUnreliable : SendOptions.SendReliable);
        }

        static void Broadcast(CastleItem c, Op op, int arg, object value) => Send(c,ReceiverGroup.Others,op,arg,value);

        static void Request(CastleItem c, ActionKind kind, bool begin)
        {
            if (Host) Handle(c,Local,kind,begin);
            else Send(c,ReceiverGroup.MasterClient,begin ? Op.Begin : Op.Finish,(int)kind,null);
        }

        static void PatchSignal(CastleItem c, Op op)
        {
            if (Host) UpdateRepair(c,Local,op);
            else Send(c,ReceiverGroup.MasterClient,op,(int)ActionKind.Patch,null);
        }

        internal static void NetworkTick(CastleItem c)
        {
            if (!SemiFunc.IsMultiplayer() || !PhotonNetwork.InRoom || c.Id == 0) return;
            if (Host)
            {
                if (c.Dirty || Time.unscaledTime >= c.NextSync) Publish(c,0);
            }
            else if ((c.Epoch == 0 || Time.unscaledTime-c.Received > 4) && Time.unscaledTime >= c.ChallengeAt)
            {
                c.ChallengeAt = Time.unscaledTime + 1;
                Send(c,ReceiverGroup.MasterClient,Op.Hello,c.Challenge,null);
            }
        }

        static void Publish(CastleItem c, int challenge)
        {
            if (c.Room == null) return;
            var state = new Snapshot { Origin = c.Room.Origin, Last = c.Last, HasLast = c.HasLast, Air = c.Air,
                State = c.Pressure.State, Rate = (float)c.Pressure.Rate, Patches = c.Pressure.Patches, Strength = c.Strength, Height = c.MaxHeight, Shake = c.CanShake };
            foreach (var pair in c.Riders)
            {
                state.Actors.Add(pair.Key);
                state.Entries.Add(pair.Value.Entry);
            }
            Broadcast(c,Op.Sync,challenge,Wire.Pack(state));
            // Repeated with each snapshot: a lost angle never lasts.
            SendTilt(c);
            c.Dirty = false;
            c.NextSync = Time.unscaledTime + (c.Occupied || c.Air < 1 ? .35f : 1);
        }

        internal static void SendTilt(CastleItem c) { if (c.Occupied) Broadcast(c,Op.Tilt,0,c.Tilted); }

        static void Sync(CastleItem c, Snapshot s)
        {
            c.Received = Time.unscaledTime;
            c.Epoch = s.Epoch;
            if (c.Room == null || c.Room.Origin != s.Origin)
            {
                c.Room?.Dispose();
                c.Room = new Room(s.Origin);
            }
            c.Pressure.Rate = s.Rate;
            c.Pressure.Air = s.Air; c.Pressure.State = s.State; c.Pressure.Patches = s.Patches;
            c.Strength = s.Strength; c.MaxHeight = s.Height; c.CanShake = s.Shake;
            c.HasLast = s.HasLast; c.Last = s.Last;
            leaving.Clear();
            foreach (int id in c.Riders.Keys) if (!s.Actors.Contains(id)) leaving.Add(id);
            foreach (int id in leaving) c.Riders.Remove(id);
            for (int i = 0; i < s.Actors.Count; i++)
            {
                int id = s.Actors[i];
                if (!c.Riders.ContainsKey(id)) c.Riders[id] = new Rider { Entry = s.Entries[i], Since = Time.time };
                if (id == Local && !Inside && !Ending)
                {
                    if (ModConfig.Enabled.Value) Arrive(c,s.Entries[i]);
                    else Request(c,ActionKind.Rescue,false);
                }
            }
            if (Inside == c && !c.Riders.ContainsKey(Local)) Back(c);
        }

        public void OnEvent(EventData ev)
        {
            if (ev.Code != Code || !(ev.CustomData is object[] data) || data.Length != 6 ||
                !(data[0] is string tag) || tag != Tag || !(data[1] is int id) || !(data[2] is int epoch) ||
                !(data[3] is int code) || !(data[4] is int arg) || !PhotonNetwork.InRoom || ev.Sender <= 0) return;
            CastleItem c = null;
            foreach (var candidate in CastleItem.All) if (candidate.Id == id) { c = candidate; break; }
            if (!c) return;
            var op = (Op)code;
            try
            {
                if (Host)
                {
                    if (op == Op.Hello && arg > 0) { Publish(c,arg); return; }
                    if (epoch == 0 || c.Epoch != epoch) return;
                    if ((op == Op.Cancel || op == Op.Refresh) && arg == (int)ActionKind.Patch)
                        UpdateRepair(c,ev.Sender,op);
                    if ((op == Op.Begin || op == Op.Finish) && arg >= 0 && arg <= (int)ActionKind.Pump)
                        Handle(c,ev.Sender,(ActionKind)arg,op == Op.Begin);
                    if (op == Op.Impact && data[5] is Vector3 pos && c.Riders.TryGetValue(ev.Sender,out var rider))
                    {
                        var a = Avatar(ev.Sender);
                        if (!a || a.isTumbling || Time.time-rider.LastLand < .16f || Escaped(c,pos) ||
                            !(Vector3.Distance(pos,a.transform.position) < 3) || arg < 1 || arg > 400) return;
                        LandHost(c,ev.Sender,pos,arg*.1f);
                    }
                    return;
                }
                if (ev.Sender != PhotonNetwork.MasterClient?.ActorNumber || epoch == 0) return;
                if (c.Epoch != epoch && (op != Op.Sync || arg != c.Challenge)) return;
                switch (op)
                {
                    case Op.Sync:
                        var snapshot = Wire.Unpack(epoch,data[5]);
                        if (snapshot != null) Sync(c,snapshot);
                        break;
                    case Op.Exit when data[5] is Vector3 feet:
                        c.Riders.Remove(arg);
                        if (arg == Local && Inside == c) { Inside = null; Travel.Warp(feet,false); }
                        break;
                    case Op.Impact when data[5] is Vector3 point: LandingEffect(c,point,arg*.1f); break;
                    case Op.Kick when data[5] is float power: Boost(c,arg,power); break;
                    case Op.Noise: PlayEffect(c,(Cue)arg); break;
                    case Op.Sway: Sway(c); break;
                    case Op.Tilt when data[5] is Quaternion angle: c.ReceiveTilt(angle); break;
                }
            }
            catch (Exception ex) { Plugin.Log.LogWarning(ex); }
        }
    }
}
