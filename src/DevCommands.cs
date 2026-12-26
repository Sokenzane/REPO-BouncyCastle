using System;
using System.Collections.Generic;
using static BouncyCastle.DevCommand;
using static BouncyCastle.Lang;

namespace BouncyCastle
{
    // The same commands, for the Dev Menu's F9 window. The three "Air" lines are one line there.
    internal sealed partial class DevMenu
    {
        int air;

        internal IEnumerable<Dictionary<string, object>> Commands()
        {
            string Ready() => !PlayerAvatar.instance || !RoundDirector.instance ? T("Start a run first.", "Lance d'abord une partie.")
                : !Manager.Host ? T("Host only.", "Hôte seulement.") : null;
            string Castle() => Ready() ?? (Nearest() ? null : T("No castle here.", "Aucun château ici."));
            string Do(int row) { choice = row; return status = Run() ? Label(row) : T("Unavailable", "Indisponible"); }
            Dictionary<string, object> Line(string id, string category, int row, Func<string> blocked) =>
                Make(id, category, () => Label(row), () => Do(row), blocked: blocked);

            yield return Make("spawn", Items, () => T("Spawn a castle in front of me", "Faire apparaître un château devant moi"), () => Do(0), blocked: Ready);
            yield return Line("enter", Moves, 1, Castle);
            yield return Line("leave", Moves, 2, () => Castle() ?? (Manager.Inside ? null : T("You are not inside.", "Tu n'es pas dedans.")));
            yield return Line("puncture", Actions, 6, Castle);
            yield return Line("burst", Actions, 7, Castle);
            yield return Line("patch", Actions, 8, Castle);
            yield return Line("shake", Actions, 9, Castle);
            yield return Make("air", Settings, () => "Air", () => Do(3 + air), () => air == 0 ? "100 %" : air == 1 ? "50 %" : "5 %", step => air = (air + step + 3) % 3, null, Castle);
            yield return Make("tilt", Settings, () => Label(11), null, () => TiltName(Nearest()), step => ChangeTilt(Nearest(), step), null, Castle);
            yield return Make("strength", Settings, () => Label(10), null, () => ModConfig.Strength.Value.ToString("0.00"),
                step => ModConfig.Strength.Value = UnityEngine.Mathf.Clamp(ModConfig.Strength.Value + step * .05f, .25f, 2), null, Ready);
        }

        internal IEnumerable<string> Info()
        {
            if (!PlayerAvatar.instance) yield break;
            var c = Nearest();
            foreach (var line in Facts(c)) yield return line;
        }
    }
}
