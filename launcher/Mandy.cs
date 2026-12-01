// Notre lanceur : le 3e moteur, mandy (ProjectLeonida/mandy, GPL-3.0), avec nos correctifs locaux.
// Il démarre le jeu comme le raccourci Bureau « Leonida mandy FSR.cmd » : play-d3d12.ps1 de mandy,
// Series S, FSR 3.1 d'AMD (ou DLSS sur les RTX), aucune image d'avance (LEONIDA_SUBMIT_FRAMES=0).
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        // Le clone de mandy où notre leonida.exe patché est compilé (#2670, unjitter, FSR).
        static string MandyDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AmericasLauncher", "sources", "mandy"); } }

        bool UseMandy { get { return EngineChoice == "mandy"; } }

        // Ce que la fiche vérifie, selon le moteur choisi (et non plus toujours victory.exe et le cache d'edupode).
        // mandy compile son leonida.exe au premier lancement : son script suffit pour jouer.
        string EngineExe
        {
            get
            {
                if (UseMandy) { var s = Path.Combine(MandyDir, "scripts", "play-d3d12.ps1"); return File.Exists(s) ? s : null; }
                if (UseVamd) { var v = Path.Combine(VamdDir, "victory.exe"); return File.Exists(v) ? v : null; }
                return VictoryExe;
            }
        }
        string EngineCacheDir
        {
            get
            {
                if (UseVamd) return Path.Combine(VamdDir, "cache");
                if (!UseMandy) return ActiveCacheDir;
                // Le cache de mandy : le plus récent des dossiers cache-N de %LOCALAPPDATA%\Leonida\d3d12.
                var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Leonida\d3d12");
                try { return Directory.GetDirectories(root, "cache-*").OrderByDescending(Directory.GetLastWriteTime).FirstOrDefault() ?? root; }
                catch (Exception) { return root; }
            }
        }

        // Démarre le jeu avec mandy et attend sa fin ; la sortie du script va dans le log de la session.
        // P « Tout préparer », pour le moteur choisi seulement : rien d'un autre moteur n'est touché.
        // edupode : sa page Installation. mandy : son script (compilation si besoin, shaders, pipelines),
        // arrêté dès que la fenêtre du jeu s'ouvre. victory-amd : son propre mode -Warm.
        void PrepareEngine()
        {
            if (!UseMandy && !UseVamd) { Show(PageSetup); return; }
            if (busyNow || State() != GameState.None) { Log("Le moteur travaille déjà (jeu ou préparation) : attends la fin."); return; }
            var dir = gameBox.Text.Trim();
            if (!File.Exists(GameExe)) { Log("Choisis d'abord le dossier du jeu."); return; }
            bool mandy = UseMandy;
            var log = Path.Combine(dataRoot, "logs", "prepare-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
            Log("Préparation de " + (mandy ? "mandy" : "victory-amd") + " : quelques secondes si tout est prêt, plusieurs minutes après une mise à jour. Log : " + log);
            Busy(true);
            new System.Threading.Thread(() => {
                try
                {
                    if (mandy) PlayMandy(dir, log, true);
                    else
                    {
                        VamdSet("GameDir", dir);
                        var p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(VamdDir, "VIctory.ps1") + "\" -Warm")
                            { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = VamdDir });
                        p.WaitForExit();
                        Log(p.ExitCode == 0 ? "victory-amd est prêt : appuie sur Entrée pour jouer." : "La préparation de victory-amd s'est arrêtée (code " + p.ExitCode + ") : voir " + Path.Combine(VamdDir, "logs"));
                    }
                }
                catch (Exception ex) { Log("Préparation : " + ex.Message); }
                finally { try { if (busyNow) Busy(false); } catch (Exception) { } Post(Refresh2); }
            }) { IsBackground = true }.Start();
        }

        void PlayMandy(string gameDir, string log, bool prepareOnly = false)
        {
            var script = Path.Combine(MandyDir, "scripts", "play-d3d12.ps1");
            if (!File.Exists(script))
            {
                Log("mandy introuvable : " + script);
                return;
            }
            var fsr = Path.Combine(MandyDir, "d3d12", "amd-sdk", "FidelityFX", "bin", "amd_fidelityfx_upscaler_dx12.dll");
            // Les réglages de la page Jouer (thème Leonida) : upscaler, console simulée, images d'avance.
            var more = "LEONIDA_SUBMIT_FRAMES='" + MandyFrames + "'";
            if (MandyFsr == "3.1") more += string.Format("; LEONIDA_FSR_DLL='{0}'; LEONIDA_FSR_VERSION='{1}'", fsr.Replace("'", "''"), MandyFsr);
            // DLSS : rien à passer, mandy le prend tout seul en Series S quand les fichiers NVIDIA sont là.
            // FSR ou aucun sur une NVIDIA : -NoDlss, sinon DLSS passerait devant (sur AMD il n'est jamais là).
            var flags = MandySeriesS ? " -SeriesS" : "";
            if (hasNvidia && MandyFsr != "dlss") flags += " -NoDlss";
            if (MandyFg == "fsr") flags += " -FsrFrameGen";
            else if (MandyFg == "dlss") flags += " -FrameGen 2";
            else if (hasNvidia) flags += " -NoFrameGen"; // sinon mandy l'allume seul sur RTX 40/50
            var command = string.Format("& '{0}' -Game '{1}'{2} -Log -More @{{{3}}}",
                script.Replace("'", "''"), gameDir.Replace("'", "''"), flags, more);
            var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + command + "\"")
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, WorkingDirectory = MandyDir,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(log));
            using (var writer = new StreamWriter(log, true, new UTF8Encoding(false)) { AutoFlush = true })
            {
                var gate = new object();
                DataReceivedEventHandler keep = (s, e) => { if (e.Data != null) lock (gate) writer.WriteLine(e.Data); };
                Log("Moteur mandy : " + script);
                var p = new Process { StartInfo = psi };
                p.OutputDataReceived += keep;
                p.ErrorDataReceived += keep;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (prepareOnly)
                {
                    // Prêt quand la fenêtre du jeu s'ouvre : le jeu n'a encore rien chargé ni écrit, on l'arrête là.
                    while (!p.WaitForExit(2000))
                    {
                        if (!Process.GetProcessesByName("leonida").Any(x => { try { return x.MainWindowHandle != IntPtr.Zero; } catch (Exception) { return false; } })) continue;
                        foreach (var x in Process.GetProcessesByName("leonida")) try { x.Kill(); } catch (Exception) { }
                        try { Process.Start(new ProcessStartInfo("taskkill", "/PID " + p.Id + " /T /F") { UseShellExecute = false, CreateNoWindow = true }).WaitForExit(); } catch (Exception) { }
                        Log("mandy est prêt (moteur, shaders et pipelines) : appuie sur Entrée pour jouer.");
                        return;
                    }
                    Log("La préparation de mandy s'est arrêtée avant la fin (code " + p.ExitCode + "). Log : " + log);
                    return;
                }
                Busy(false);
                p.WaitForExit();
                Log(p.ExitCode == 0 ? "Jeu fermé (mandy)." : string.Format("mandy s'est arrêté avec le code {0}. Log : {1}", p.ExitCode, log));
            }
        }
    }
}
