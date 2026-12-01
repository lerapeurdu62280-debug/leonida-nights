// Notre lanceur : le moteur « victory-amd » (github.com/eikkapine/victory-amd, GPL-3.0, d'eikkapine), le fork de
// VIctory réglé pour les Radeon RDNA2/3/4. Sa version publiée est dans C:\Games\VI\victory-amd ; ses réglages sont
// dans son victory.ini, que la page Jouer modifie, et son propre lanceur (VIctory.ps1 -NoGui) démarre le jeu avec.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        string VamdDir { get { return Path.Combine(root, "victory-amd"); } }
        bool UseVamd { get { return EngineChoice == "vamd"; } }
        string VamdVersion { get { try { return File.ReadAllText(Path.Combine(VamdDir, "version.txt")).Trim().TrimStart('v'); } catch (Exception) { return "?"; } } }

        // victory.ini de victory-amd : des lignes clé=valeur, ses valeurs par défaut quand une clé manque.
        static readonly Dictionary<string, string> VamdDefaults = new Dictionary<string, string> {
            { "Quality", "Auto" }, { "Console", "Auto" }, { "Upscaler", "Auto" }, { "FrameGen", "Off" } };
        public static readonly Dictionary<string, string[]> VamdChoices = new Dictionary<string, string[]> {
            { "Quality", new[] { "Auto", "High", "Medium", "Low" } },
            { "Console", new[] { "Auto", "Series S", "Series X (heavier)" } },
            { "Upscaler", new[] { "Auto", "FSR 4", "FSR 3", "Off" } },
            { "FrameGen", new[] { "Off", "Auto (newest for this card)", "FSR 3 FG" } } };

        string VamdIni { get { return Path.Combine(VamdDir, "victory.ini"); } }

        string VamdGet(string key)
        {
            try
            {
                if (File.Exists(VamdIni))
                    foreach (var line in File.ReadAllLines(VamdIni))
                        if (line.StartsWith(key + "=")) return line.Substring(key.Length + 1);
            }
            catch (Exception) { }
            string d;
            return VamdDefaults.TryGetValue(key, out d) ? d : "";
        }

        // Écrit une clé sans toucher aux autres (le lanceur de victory-amd garde les siennes).
        void VamdSet(string key, string value)
        {
            var lines = File.Exists(VamdIni) ? File.ReadAllLines(VamdIni).ToList() : new List<string>();
            int i = lines.FindIndex(l => l.StartsWith(key + "="));
            if (i >= 0) lines[i] = key + "=" + value; else lines.Add(key + "=" + value);
            File.WriteAllLines(VamdIni, lines, new UTF8Encoding(true));
        }

        void VamdCycle(string key, int dir)
        {
            var all = VamdChoices[key];
            int i = Array.IndexOf(all, VamdGet(key));
            VamdSet(key, all[((i < 0 ? 0 : i) + dir + all.Length) % all.Length]);
        }

        // Démarre le jeu par le lanceur de victory-amd (préparation des shaders comprise) et attend la fin de victory.exe.
        void PlayVamd(string gameDir, string log)
        {
            var script = Path.Combine(VamdDir, "VIctory.ps1");
            if (!File.Exists(script)) { Log(T("victory-amd introuvable : ", "victory-amd not found: ") + script); return; }
            VamdSet("GameDir", gameDir);
            var started = DateTime.Now;
            Log(T("Moteur victory-amd : ", "victory-amd engine: ") + VamdDir);
            var p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -NoGui")
                { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = VamdDir });
            p.WaitForExit();
            // Son script rend la main dès que victory.exe est lancé : on suit ce processus-là.
            var game = Process.GetProcessesByName("victory").Where(x => { try { return x.StartTime >= started.AddSeconds(-2); } catch (Exception) { return false; } }).FirstOrDefault();
            if (game == null) { Log(T("victory-amd n'a pas démarré le jeu (voir ", "victory-amd did not start the game (see ") + Path.Combine(VamdDir, "logs") + ")."); return; }
            Busy(false);
            game.WaitForExit();
            int code = 0; try { code = game.ExitCode; } catch (Exception) { }
            Log(code == 0 ? "Jeu fermé (victory-amd)." : string.Format("victory-amd s'est arrêté avec le code {0}. Logs : {1}", code, Path.Combine(VamdDir, "logs")));
        }
    }
}
