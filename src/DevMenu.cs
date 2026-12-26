using UnityEngine;
using UnityEngine.InputSystem;
using static BouncyCastle.Lang;

namespace BouncyCastle
{
    internal sealed partial class DevMenu : MonoBehaviour
    {
        internal static DevMenu Instance;
        internal bool IsOpen;
        internal static readonly Color Accent = new Color(1,.74f,.14f);
        const int Count = 12;
        readonly DevPanel.Row[] rows = new DevPanel.Row[Count];
        readonly string[] info = new string[2];
        int choice;
        string status = "";
        Key key;
        string raw;
        float refresh;

        void Awake() => Instance = this;

        CastleItem Nearest()
        {
            if (Manager.Inside) return Manager.Inside;
            CastleItem best = null;
            float distance = float.PositiveInfinity;
            foreach (var c in CastleItem.All)
            {
                if (!c.Available) continue;
                float d = (c.Position-PlayerAvatar.instance.transform.position).sqrMagnitude;
                if (d < distance) { distance = d; best = c; }
            }
            return best;
        }

        string Label(int i) => i switch
        {
            0 => T("Spawn in front of me","Faire apparaître devant moi"),
            1 => T("Enter","Entrer"), 2 => T("Leave","Sortir"),
            3 => "Air 100 %", 4 => "Air 50 %", 5 => "Air 5 %",
            6 => T("Puncture","Percer"), 7 => T("Burst","Faire éclater"),
            8 => T("Patch","Réparer"), 9 => T("Shake","Secouer"),
            11 => T("Tip the room","Faire basculer la salle"),
            _ => T("Bounce strength","Puissance du rebond")
        };

        // Stands in for a carrier, so the tilt can be tried alone.
        static string TiltName(CastleItem c) => (c ? c.TestTilt : 0) switch
        {
            1 => "35°", 2 => "90°", 3 => "180°", 4 => T("Walking","Marche"), _ => T("Off","Non")
        };

        static void ChangeTilt(CastleItem c, int step) { if (c) c.TestTilt = (c.TestTilt+step+5)%5; }

        bool Run()
        {
            var p = PlayerAvatar.instance;
            if (choice == 0)
            {
                if (Manager.Inside || !CastlePrefab.Item || !Camera.main) return false;
                var t = Camera.main.transform;
                return REPOLib.Modules.Items.SpawnItem(CastlePrefab.Item,t.position+t.forward*1.2f,Quaternion.Euler(0,t.eulerAngles.y+180,0));
            }
            var c = Nearest();
            if (!c) return false;
            switch (choice)
            {
                case 1: return Manager.Enter(c,p);
                case 2:
                    if (!Manager.Inside) return false;
                    Manager.Leave(c,Manager.Local,false); break;
                case 3: case 4: case 5:
                    c.Pressure.State = Condition.Sound;
                    c.Pressure.Air = choice == 3 ? 1 : choice == 4 ? .5 : .05; break;
                case 6: c.Hit(true); break;
                case 7: c.Empty(true); break;
                case 8:
                    if (!c.Pressure.Repairable) return false;
                    c.Pressure.Patch(); break;
                case 9: Manager.Shake(c); break;
                case 11: ChangeTilt(c,1); break;
            }
            c.Dirty = true;
            return true;
        }

        void Update()
        {
            if (!ModConfig.DevMenuEnabled.Value || !Manager.Host || !PlayerAvatar.instance || !RoundDirector.instance)
            { IsOpen = false; return; }
            var kb = Keyboard.current;
            if (kb == null || !SemiFunc.NoTextInputsActive()) return;
            if (raw != ModConfig.DevMenuKey.Value) key = KeyChoices.Parse(raw = ModConfig.DevMenuKey.Value,Key.Delete);
            if (kb[key].wasPressedThisFrame) IsOpen = !IsOpen;
            if (!IsOpen) return;
            if (kb.upArrowKey.wasPressedThisFrame) choice = (choice+Count-1)%Count;
            if (kb.downArrowKey.wasPressedThisFrame) choice = (choice+1)%Count;
            if (choice == 10)
            {
                int delta = kb.leftArrowKey.wasPressedThisFrame ? -1 : kb.rightArrowKey.wasPressedThisFrame ? 1 : 0;
                if (delta != 0) ModConfig.Strength.Value = Mathf.Clamp(ModConfig.Strength.Value+delta*.05f,.25f,2);
            }
            if (choice == 11)
            {
                int delta = kb.leftArrowKey.wasPressedThisFrame ? -1 : kb.rightArrowKey.wasPressedThisFrame ? 1 : 0;
                if (delta != 0) ChangeTilt(Nearest(),delta);
            }
            if (!kb.enterKey.wasPressedThisFrame && !kb.numpadEnterKey.wasPressedThisFrame) return;
            DevPanel.Remember(Title,Label(choice));
            try { status = Run() ? Label(choice) : T("Unavailable","Indisponible"); }
            catch (System.Exception ex) { Plugin.Log.LogError(ex); status = ex.Message; }
        }

        static string[] Facts(CastleItem c) => new[]
        {
            c ? $"{Status(c.Pressure.State)}   Air {100*c.Air:0}%   {T("Inside","À bord")} {c.Riders.Count}   {T("Patches","Rustines")} {c.Pressure.Patches}" :
                T("No castle","Aucun château"),
            c ? $"{T("Last bounce","Dernier rebond")}   {c.LastSpeed:0.0} m/s   {c.LastHeight:0.00} m" : ""
        };

        void OnGUI()
        {
            if (!IsOpen || !PlayerAvatar.instance || Event.current.type != EventType.Repaint) return;
            if (Time.unscaledTime >= refresh)
            {
                refresh = Time.unscaledTime+.15f;
                for (int i = 0; i < 10; i++) rows[i] = Label(i);
                rows[10] = DevPanel.Row.Choice(Label(10),ModConfig.Strength.Value.ToString("0.00"));
                var c = Nearest();
                rows[11] = DevPanel.Row.Choice(Label(11),TiltName(c));
                var facts = Facts(c);
                info[0] = facts[0]; info[1] = facts[1];
            }
            DevPanel.Draw(Title,Accent,null,rows,choice,null,status,info,
                T("Up/Down choose   Left/Right change   Enter run","Haut/Bas choisir   Gauche/Droite modifier   Entrée lancer"));
        }
    }
}
