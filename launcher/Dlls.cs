// Leonida Nights : Outils > « Vérifier les DLL nécessaires ». Contrôle les DLL du moteur (dans bin\), celles de DLSS et
// de Streamline sur une carte NVIDIA, les DLL FSR, le runtime Visual C++ du système et le pilote NVIDIA, puis répare : DLL
// du moteur manquantes = réinstallation de LARP (sauvegardes, réglages et cache gardés), Visual C++ manquant = winget,
// fichiers bloqués par Windows (« Unblock-File ») = débloqués. Rapport #25 : bin\SDL3.dll absent sur la RTX 3050.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        // Les DLL que le moteur charge, chemin dans bin\. Les NVIDIA ne comptent que sur une carte NVIDIA.
        static readonly string[] DllCommon = {
            "SDL3.dll", "msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll", @"D3D12\D3D12Core.dll",
            @"fsr\amd_fidelityfx_loader_dx12.dll", @"fsr\amd_fidelityfx_upscaler_dx12.dll", @"fsr\amd_fidelityfx_framegeneration_dx12.dll" };
        static readonly string[] DllNvidia = {
            @"dlss\nvngx_dlss.dll", @"streamline\sl.interposer.dll", @"streamline\sl.common.dll", @"streamline\sl.dlss_g.dll",
            @"streamline\sl.pcl.dll", @"streamline\sl.reflex.dll", @"streamline\nvngx_dlssg.dll" };

        // Les DLL absentes ou vides dans un dossier bin\ (testé sur un dossier de fixture).
        internal static List<string> DllMissing(string binDir, bool nvidia)
        {
            var miss = new List<string>();
            foreach (var rel in nvidia ? DllCommon.Concat(DllNvidia) : DllCommon)
            {
                var f = new FileInfo(Path.Combine(binDir, rel));
                if (!f.Exists || f.Length == 0) miss.Add(rel);
            }
            return miss;
        }

        static bool VcRedistInstalled()
        {
            try { using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64")) return k != null && Convert.ToInt32(k.GetValue("Installed", 0)) == 1; }
            catch (Exception) { return false; }
        }

        // Le nombre de fichiers que Windows marque comme venus d'internet (ils peuvent refuser de se charger).
        static int DllBlockedCount(string binDir)
        {
            try
            {
                var psi = new ProcessStartInfo("powershell", "-NoProfile -Command \"(Get-ChildItem -LiteralPath '" + binDir.Replace("'", "''") + "' -Recurse -File -Filter *.dll | Where-Object { Get-Item -LiteralPath $_.FullName -Stream Zone.Identifier -ErrorAction SilentlyContinue }).Count\"")
                    { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                using (var p = Process.Start(psi)) { string o = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(20000); int n; return int.TryParse(o, out n) ? n : 0; }
            }
            catch (Exception) { return 0; }
        }

        void LarpDllCheck()
        {
            string bin = Path.Combine(LarpDir, "bin");
            if (!Directory.Exists(bin)) { MessageBox.Show(this, T("LARP n'est pas installé : rien à vérifier.", "LARP is not installed: nothing to check."), T("DLL nécessaires", "Required DLLs"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            var lines = new List<string>(); Action<bool, string> add = (ok, text) => lines.Add((ok ? "✔  " : "✘  ") + text);
            var missing = DllMissing(bin, hasNvidia);
            add(missing.Count == 0, T("DLL du moteur", "Engine DLLs") + (missing.Count == 0 ? "" : " : " + T("manquantes : ", "missing: ") + string.Join(", ", missing.ToArray())));
            bool vc = VcRedistInstalled(); add(vc, T("Visual C++ 2015-2022 (x64) installé", "Visual C++ 2015-2022 (x64) installed"));
            bool nvapi = true;
            if (hasNvidia) { nvapi = File.Exists(Path.Combine(Environment.SystemDirectory, "nvapi64.dll")); add(nvapi, T("Pilote NVIDIA (nvapi64.dll)", "NVIDIA driver (nvapi64.dll)") + (nvapi ? "" : T(" : absent, réinstalle le pilote", " : missing, reinstall the driver"))); }
            int blocked = DllBlockedCount(bin); add(blocked == 0, T("DLL bloquées par Windows : ", "DLLs blocked by Windows: ") + blocked);
            string msg = string.Join("\n", lines.ToArray());
            if (missing.Count == 0 && vc && blocked == 0) { MessageBox.Show(this, msg + "\n\n" + T("Rien à réparer : le problème de FPS ne vient pas des DLL.", "Nothing to repair: the FPS problem does not come from the DLLs."), T("DLL nécessaires", "Required DLLs"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            var todo = new List<string>();
            if (!vc) todo.Add(T("installer Visual C++ (winget)", "install Visual C++ (winget)"));
            if (blocked > 0) todo.Add(T("débloquer les DLL", "unblock the DLLs"));
            if (missing.Count > 0) todo.Add(T("réinstaller LARP (sauvegardes, réglages et cache gardés)", "reinstall LARP (saves, settings and cache kept)"));
            if (MessageBox.Show(this, msg + "\n\n" + T("Réparer maintenant : ", "Repair now: ") + string.Join(", ", todo.ToArray()) + " ?", T("DLL nécessaires", "Required DLLs"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            bool reinstall = missing.Count > 0;
            Log(T("DLL : réparation…", "DLLs: repairing…"));
            new System.Threading.Thread(() =>
            {
                if (!vc) { int rc = WingetRun("install --id Microsoft.VCRedist.2015+.x64 -e --silent --accept-source-agreements --accept-package-agreements", null); Log("Visual C++ : " + (rc == 0 || WingetNothingToDo.Contains(rc) ? "OK" : "code " + rc.ToString("X8"))); }
                if (blocked > 0)
                    try { Process.Start(new ProcessStartInfo("powershell", "-NoProfile -Command \"Get-ChildItem -LiteralPath '" + bin.Replace("'", "''") + "' -Recurse -File | Unblock-File\"") { UseShellExecute = false, CreateNoWindow = true }).WaitForExit(30000); Log(T("DLL débloquées.", "DLLs unblocked.")); } catch (Exception e) { Log(e.Message); }
                if (reinstall) Post(() => { if (!playButton.Enabled && State() != GameState.None) Log(T("Ferme le jeu avant de réinstaller LARP.", "Close the game before reinstalling LARP.")); else LarpInstall(); });
                else Log(T("DLL : réparation terminée.", "DLLs: repair done."));
            }) { IsBackground = true }.Start();
        }
    }
}
