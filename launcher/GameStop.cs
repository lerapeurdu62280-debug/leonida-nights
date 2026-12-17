// Leonida Nights : arrêter proprement le jeu (touche S) et copier les sauvegardes pendant la partie.
// Les copies sont celles d'avant chaque partie (BackupSavesBeforePlay, Saves.cs : seulement si les sauvegardes ont
// changé, les 15 dernières gardées, dossier du moteur choisi) ; on les restaure avec la page Sauvegardes.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        System.Windows.Forms.Timer saveGuard;
        bool stoppingGame, stopNoAsk; DateTime lastStopAt = DateTime.MinValue;
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wparam, IntPtr lparam);

        // Toutes les 5 minutes, tant que le jeu tourne : une copie des sauvegardes si elles ont changé (en cas de
        // plantage ou de sauvegarde abîmée, on perd au plus 5 minutes).
        void StartSaveGuard()
        {
            if (saveGuard != null) return;
            saveGuard = new System.Windows.Forms.Timer { Interval = 5 * 60 * 1000 };
            saveGuard.Tick += (s, e) => { if (State() != GameState.None) new Thread(BackupSavesPeriodic) { IsBackground = true }.Start(); };
            saveGuard.Start();
        }

        string[] GameProcessNames { get { return UseLarp ? new[] { LarpProc } : UseMandy ? new[] { "leonida" } : UseVamd ? new[] { VamdExeName } : new[] { "victory" }; } }

        void StopGameCleanly()
        {
            if (stoppingGame) return;
            var running = GameProcessNames.SelectMany(n => Process.GetProcessesByName(n)).ToList();
            if (running.Count == 0) { Log(T("Aucun jeu en cours.", "No game running.")); return; }
            bool ask = !stopNoAsk; stopNoAsk = false;
            if (ask && MessageBox.Show(this, T("Arrêter le jeu ?\r\n\r\nTes sauvegardes sont d'abord copiées en lieu sûr, puis le jeu est fermé normalement (forcé seulement s'il ne répond plus après 20 secondes).\r\n\r\nCe que le jeu n'a pas encore sauvegardé lui-même (depuis sa dernière sauvegarde) est perdu.",
                                        "Stop the game?\r\n\r\nYour saves are first copied somewhere safe, then the game is closed normally (forced only if it stops answering after 20 seconds).\r\n\r\nWhat the game has not saved itself yet (since its last save) is lost."),
                                T("Arrêter le jeu", "Stop the game"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            stoppingGame = true; lastStopAt = DateTime.Now;
            Log(T("Arrêt propre du jeu : copie des sauvegardes...", "Stopping the game cleanly: copying the saves..."));
            new Thread(() => {
                try
                {
                    BackupSavesPeriodic();
                    // Comme le bouton Fermer (WM_SYSCOMMAND, SC_CLOSE) : mandy ne ferme le jeu que sur celle-là ; un simple
                    // WM_CLOSE (CloseMainWindow) va au jeu, qui l'ignore, et l'arrêt finissait forcé (rapport #10).
                    foreach (var p in running) try { if (p.MainWindowHandle == IntPtr.Zero || !PostMessage(p.MainWindowHandle, 0x0112, (IntPtr)0xF060, IntPtr.Zero)) p.CloseMainWindow(); } catch (Exception) { }
                    var until = DateTime.Now.AddSeconds(20);
                    while (DateTime.Now < until && running.Any(p => { try { return !p.HasExited; } catch (Exception) { return false; } })) Thread.Sleep(500);
                    var stuck = running.Where(p => { try { return !p.HasExited; } catch (Exception) { return false; } }).ToList();
                    foreach (var p in stuck)
                        try { Process.Start(new ProcessStartInfo("taskkill", "/PID " + p.Id + " /T /F") { UseShellExecute = false, CreateNoWindow = true }).WaitForExit(); } catch (Exception) { }
                    BackupSavesPeriodic();
                    Log(stuck.Count == 0 ? T("Jeu arrêté proprement, sauvegardes copiées.", "Game stopped cleanly, saves copied.")
                                         : T("Le jeu ne répondait plus : arrêt forcé. Sauvegardes copiées.", "The game stopped answering: forced to stop. Saves copied."));
                }
                catch (Exception e) { Log(T("Arrêt du jeu : ", "Stopping the game: ") + e.Message); }
                finally { stoppingGame = false; foreach (var p in running) try { p.Dispose(); } catch (Exception) { } Post(Refresh2); }
            }) { IsBackground = true }.Start();
        }
    }
}
