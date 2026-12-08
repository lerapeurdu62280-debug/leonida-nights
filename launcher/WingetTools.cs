// Leonida Nights : la fenêtre « Logiciels (winget) » du menu Outils : une liste de logiciels utiles pour jouer
// (runtimes que le jeu charge, mesure, capture, pilotes), l'état installé de chacun, l'installation de la sélection
// et la mise à jour de tout. Séparée du compilateur de shaders (ShaderCompiler.cs).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        // { identifiant winget, nom, à quoi ça sert }. Tous vérifiés avec « winget show » le 08/12/2026.
        static readonly string[][] WingetCatalog = {
            new[] { "Microsoft.VCRedist.2015+.x64", "Visual C++ 2015-2022 (x64)", "Le jeu charge msvcp140 et vcruntime140 : base de tout." },
            new[] { "Microsoft.VCRedist.2015+.x86", "Visual C++ 2015-2022 (x86)", "Pour les outils 32 bits." },
            new[] { "Microsoft.DirectX", "DirectX (composants anciens)", "d3dx9, xinput 1.3, etc. que certains jeux demandent." },
            new[] { "Microsoft.GameInput", "Microsoft GameInput", "Manettes, que le jeu appelle par GameInput." },
            new[] { "Microsoft.DotNet.DesktopRuntime.8", ".NET Desktop 8", "Pour les outils récents (HWiNFO, PowerToys…)." },
            new[] { "KhronosGroup.VulkanSDK", "Vulkan SDK (glslc + DXC)", "Le compilateur de shaders du lanceur (menu Compilateur de shaders)." },
            new[] { "REALiX.HWiNFO", "HWiNFO", "Températures, fréquences, puissance : pour comprendre un FPS bas." },
            new[] { "TechPowerUp.GPU-Z", "GPU-Z", "Carte, mémoire, ReBAR, lien PCIe." },
            new[] { "CPUID.CPU-Z", "CPU-Z", "Processeur et vitesse réelle de la RAM (XMP)." },
            new[] { "Guru3D.Afterburner", "MSI Afterburner", "Courbe de ventilation, limite de puissance, affichage des FPS." },
            new[] { "Nvidia.NvidiaApp", "NVIDIA App", "Pilote Game Ready et réglages DLSS (cartes NVIDIA)." },
            new[] { "AMD.AdrenalinEdition", "AMD Adrenalin", "Pilote et réglages (cartes Radeon)." },
            new[] { "Wagnardsoft.DisplayDriverUninstaller", "DDU", "Nettoyer un pilote graphique avant d'en remettre un propre." },
            new[] { "OBSProject.OBSStudio", "OBS Studio", "Enregistrer et streamer." },
            new[] { "7zip.7zip", "7-Zip", "Archives (zip, 7z, rar)." },
            new[] { "voidtools.Everything", "Everything", "Retrouver n'importe quel fichier tout de suite." },
            new[] { "Microsoft.PowerToys", "PowerToys", "Outils Windows (redimensionner, raccourcis, sélecteur de couleur)." },
        };

        // winget rend ces codes quand il n'y a rien à faire : ce n'est pas un échec.
        static readonly int[] WingetNothingToDo = { unchecked((int)0x8A150061), unchecked((int)0x8A15002B), unchecked((int)0x8A15010B) };

        static int WingetRun(string args, StringBuilder output)
        {
            var psi = new ProcessStartInfo("winget", args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
            try
            {
                using (var p = Process.Start(psi))
                {
                    string text = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();
                    if (output != null) output.Append(text);
                    return p.ExitCode;
                }
            }
            catch (System.ComponentModel.Win32Exception) { return int.MinValue; } // winget absent
        }

        void WingetWindow()
        {
            var form = new Form { Text = T("Logiciels (winget)", "Software (winget)"), StartPosition = FormStartPosition.CenterParent, Size = new Size(720, 600), BackColor = Theme.Back, ForeColor = Theme.Text, MinimizeBox = false };
            var list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, BackColor = Theme.Back, ForeColor = Theme.Text, BorderStyle = BorderStyle.None, IntegralHeight = false };
            var note = new Label { Dock = DockStyle.Top, Height = 38, Padding = new Padding(8, 8, 8, 0), Text = T("Coche ce que tu veux, puis « Installer la sélection ». Les logiciels déjà présents sont marqués « installé ». Windows peut demander une autorisation.", "Tick what you want, then \"Install selection\". Software already there is marked \"installed\". Windows may ask for permission.") };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, Padding = new Padding(6) };
            var install = new Button { Text = T("Installer la sélection", "Install selection"), AutoSize = true };
            var upgrade = new Button { Text = T("Tout mettre à jour", "Update everything"), AutoSize = true };
            var status = new Label { AutoSize = true, Padding = new Padding(8, 6, 0, 0) };
            bar.Controls.AddRange(new Control[] { install, upgrade, status });
            form.Controls.Add(list); form.Controls.Add(bar); form.Controls.Add(note);

            Action<string> say = s => { try { if (!form.IsDisposed) form.BeginInvoke(new Action(() => status.Text = s)); } catch (Exception) { } };
            var installed = new HashSet<string>();
            Action refresh = () =>
            {
                list.Items.Clear();
                foreach (var p in WingetCatalog)
                    list.Items.Add(p[1] + (installed.Contains(p[0]) ? "  (" + T("installé", "installed") + ")" : "") + "  —  " + p[2], false);
            };
            Action reload = () =>
            {
                say(T("Lecture de ce qui est installé…", "Reading what is installed…"));
                new Thread(() =>
                {
                    var sb = new StringBuilder();
                    int rc = WingetRun("list --accept-source-agreements", sb);
                    if (rc == int.MinValue) { say(T("winget est absent (Programme d'installation d'application, Microsoft Store).", "winget is missing (App Installer, Microsoft Store).")); return; }
                    var found = new HashSet<string>(WingetCatalog.Where(p => sb.ToString().IndexOf(p[0], StringComparison.OrdinalIgnoreCase) >= 0).Select(p => p[0]));
                    try { form.BeginInvoke(new Action(() => { installed = found; refresh(); status.Text = ""; })); } catch (Exception) { }
                }) { IsBackground = true }.Start();
            };
            refresh();

            Action<bool> setBusy = b => { try { form.BeginInvoke(new Action(() => { install.Enabled = upgrade.Enabled = !b; })); } catch (Exception) { } };
            install.Click += (s, e) =>
            {
                var picks = Enumerable.Range(0, WingetCatalog.Length).Where(i => list.GetItemChecked(i)).Select(i => WingetCatalog[i]).ToList();
                if (picks.Count == 0) { status.Text = T("Rien de coché.", "Nothing ticked."); return; }
                setBusy(true);
                new Thread(() =>
                {
                    int ok = 0, fail = 0;
                    foreach (var p in picks)
                    {
                        say(T("Installation : ", "Installing: ") + p[1] + "…");
                        int rc = WingetRun("install --id " + p[0] + " -e --silent --accept-source-agreements --accept-package-agreements", null);
                        bool good = rc == 0 || WingetNothingToDo.Contains(rc);
                        if (good) ok++; else fail++;
                        Log("winget " + p[1] + " : " + (good ? "OK" : "code " + rc.ToString("X8")));
                    }
                    say(string.Format(T("Terminé : {0} réussi(s), {1} échec(s).", "Done: {0} succeeded, {1} failed."), ok, fail));
                    setBusy(false);
                    reload();
                }) { IsBackground = true }.Start();
            };
            upgrade.Click += (s, e) =>
            {
                setBusy(true); say(T("Mise à jour de tout… (plusieurs minutes)", "Updating everything… (several minutes)"));
                new Thread(() =>
                {
                    int rc = WingetRun("upgrade --all --silent --include-unknown --accept-source-agreements --accept-package-agreements", null);
                    Log("winget upgrade --all : " + (rc == 0 || WingetNothingToDo.Contains(rc) ? "OK" : "code " + rc.ToString("X8")));
                    say(rc == 0 || WingetNothingToDo.Contains(rc) ? T("Tout est à jour.", "Everything is up to date.") : T("Terminé, certains logiciels n'ont pas pu être mis à jour.", "Done, some software could not be updated."));
                    setBusy(false);
                }) { IsBackground = true }.Start();
            };
            form.Shown += (s, e) => reload();
            form.ShowDialog(this);
        }
    }
}
