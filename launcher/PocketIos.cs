using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    // Pocket-iOS (FaZeBuns, MIT + GPL) : un iPhone virtuel dans le téléphone 3D du jeu. Programme à part, avec son propre larp.exe :
    // le lanceur le télécharge à la demande (version et empreinte figées ici, rien n'est redistribué par nous) et le démarre.
    partial class LauncherForm
    {
        const string PocketTag = "v1.1.07", PocketSha = "7147d8976a5f2d232b613000d4ca5ea8ca84f91e8fd9f170dab3b9d455501f95";
        string PocketDir { get { return Path.Combine(root, "Pocket-iOS"); } }
        string PocketExe { get { return Path.Combine(PocketDir, "Pocket-iOS.exe"); } }

        bool PocketInstalled { get { return File.Exists(PocketExe); } }
        // Interrupteur « Jouer avec Pocket-iOS » : même moteur de jeu, mais celui de Pocket-iOS (bin\larp.exe) + l'iPhone virtuel.
        // Masqué sur NVIDIA (VODKA) tant que Pocket-iOS n'a pas de version compatible.
        bool PocketOn { get { return ReadSetting("pocket_ios") == "1" && PocketInstalled && UseLarp && !hasNvidia; } }
        // Tant que l'iPhone virtuel n'existe pas (sa fabrication dure des heures), on joue normalement avec le moteur habituel.
        bool PocketReady { get { return PocketOn && PocketVm() != null; } }
        string PocketApp { get { return Path.Combine(PocketDir, "vphone-runtime", "app"); } }

        // Dossier du téléphone virtuel (celui qui contient Disk.img) : réglage, dossier voisin, ou liste de vphone.
        string PocketVm()
        {
            var c = new System.Collections.Generic.List<string> { ReadSetting("pocket_vm"), Path.Combine(PocketDir, "vphone-ios27") };
            try { c.AddRange(File.ReadAllLines(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "vphone-windows", "vm-folder.txt"))); } catch { }
            foreach (var d in c) { string t = (d ?? "").Trim().Trim('"'); if (t.Length > 0 && File.Exists(Path.Combine(t, "Disk.img"))) return t; }
            return null;
        }
        string PocketPython()
        {
            foreach (var n in new[] { "py", "python" })
                try { using (var p = Process.Start(new ProcessStartInfo(n, "--version") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })) { p.WaitForExit(); if (p.ExitCode == 0) return n; } } catch { }
            return null;
        }
        bool PocketNeed(bool vm)
        {
            if (!PocketInstalled) { Log(T("Pocket-iOS n'est pas installé.", "Pocket-iOS is not installed.")); return false; }
            if (vm && PocketVm() == null) { Log(T("Pas d'iPhone virtuel : fais d'abord « Créer l'iPhone virtuel ».", "No virtual iPhone yet: do \"Create the virtual iPhone\" first.")); return false; }
            return true;
        }

        // Étape 2 (une fois) : l'assistant vphone télécharge le firmware iOS chez Apple et crée Disk.img. Conseil : le dossier vphone-ios27 dans Pocket-iOS\.
        void PocketCreateVm()
        {
            if (!PocketNeed(false)) return;
            Log(T("iPhone virtuel : l'assistant s'ouvre. Compte 2 à 4 heures (une seule fois), environ 150 Go libres et 10 Go de mémoire ; tu peux jouer sans l'iPhone en attendant. Crée-le dans ", "Virtual iPhone: the assistant opens. Allow 2 to 4 hours (once), about 150 GB free and 10 GB of memory; you can play without the iPhone meanwhile. Create it in ") + Path.Combine(PocketDir, "vphone-ios27"));
            // Priorité basse (les programmes lancés par l'assistant la gardent) : le PC reste utilisable, le jeu aussi (sans l'iPhone) pendant la fabrication.
            var mk = Process.Start(new ProcessStartInfo("powershell", "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(PocketApp, "vphone.ps1") + "\" -Gui") { WorkingDirectory = PocketApp });
            try { mk.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        }
        void PocketPickVm()
        {
            using (var d = new FolderBrowserDialog { Description = T("Dossier de l'iPhone virtuel (celui qui contient Disk.img)", "Virtual iPhone folder (the one holding Disk.img)") })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (!File.Exists(Path.Combine(d.SelectedPath, "Disk.img"))) { Log(T("Pas de Disk.img dans ce dossier.", "No Disk.img in that folder.")); return; }
                WriteSetting("pocket_vm", d.SelectedPath); SaveSettings(); Log("iPhone : " + d.SelectedPath);
            }
        }
        // Applications : copie dans Pocket-iOS\IPA (réinstallables) puis install_ipa.py, fenêtre visible (il démarre iOS, installe, l'arrête proprement).
        void PocketAddIpa()
        {
            if (!PocketNeed(true)) return;
            string py = PocketPython(); if (py == null) { Log(T("Python 3 manque : installe-le (python.org, « Add to PATH »).", "Python 3 is missing: install it (python.org, \"Add to PATH\").")); return; }
            if (State() != GameState.None || LarpGameUp()) { Log(T("Ferme le jeu avant d'installer des apps.", "Close the game before installing apps.")); return; }
            string[] files;
            using (var d = new OpenFileDialog { Filter = "IPA (*.ipa)|*.ipa", Multiselect = true, Title = T("Applications .ipa décryptées que vous possédez", "Decrypted .ipa apps you own") })
            { if (d.ShowDialog(this) != DialogResult.OK) return; files = d.FileNames; }
            string ipaDir = Path.Combine(PocketDir, "IPA"); Directory.CreateDirectory(ipaDir);
            string args = "\"" + Path.Combine(PocketDir, "scripts", "install_ipa.py") + "\" --vphone-app \"" + PocketApp + "\" --vm \"" + PocketVm() + "\"";
            foreach (var f in files) { string dest = Path.Combine(ipaDir, Path.GetFileName(f)); if (!string.Equals(f, dest, StringComparison.OrdinalIgnoreCase)) File.Copy(f, dest, true); args += " \"" + dest + "\""; }
            Busy(true);
            new System.Threading.Thread(() => {
                try { using (var p = Process.Start(new ProcessStartInfo(py, args) { UseShellExecute = false, WorkingDirectory = PocketDir })) p.WaitForExit(); }
                catch (Exception e) { Post(() => Log("Pocket-iOS : " + e.Message)); }
                Post(() => { Busy(false); Log(T("Applications installées (voir la fenêtre pour le détail).", "Apps installed (see the window for details).")); });
            }) { IsBackground = true }.Start();
        }
        void PocketRemoveIpa()
        {
            if (!PocketNeed(true)) return;
            string py = PocketPython(); if (py == null) { Log(T("Python 3 manque.", "Python 3 is missing.")); return; }
            Process.Start(new ProcessStartInfo("cmd", "/C \"" + py + " \"" + Path.Combine(PocketDir, "scripts", "uninstall_ipa.py") + "\" --vphone-app \"" + PocketApp + "\" --vm \"" + PocketVm() + "\" & pause\"") { WorkingDirectory = PocketDir });
        }

        // Avant la partie : réglages communs, iOS démarré en tâche de fond (sans fenêtre) et déverrouillé en parallèle.
        void PocketBefore(ProcessStartInfo psi, string gameDir)
        {
            if (remoteListener == null) RemoteStart(true); // Garage depuis le Safari de l'iPhone virtuel : cet ordinateur seulement, jamais le réseau
            Log(T("Garage sur l'iPhone : Options > Moteur > Garage sur l'iPhone copie l'adresse à ouvrir dans Safari.", "Garage on the iPhone: Options > Engine > Garage on the iPhone copies the address to open in Safari."));
            string vm = PocketVm();
            string app = PocketApp;
            var e = psi.EnvironmentVariables;
            e["LARP_GAME_DIR"] = gameDir; e["LARP_TRAINER"] = "0";
            e["LARP_SHADER_REPLACE"] = Path.Combine(PocketDir, "bin", "shader-replace");
            e["VICTORY_PHONE_SAVE"] = Path.Combine(PocketDir, "phone_arcade_save.toml");
            e["POCKET_IOS_RUNTIME_DIR"] = app; e["POCKET_IOS_VM_DIR"] = vm; e["POCKET_IOS_VPHONE_APP"] = app; e["POCKET_IOS_VPHONE_VM"] = vm;
            try { File.WriteAllText(Path.Combine(PocketDir, "pocket-ios.config.ini"), "GAME_DIR=" + gameDir + "\nLARP_DIR=" + Path.Combine(PocketDir, "bin") + "\nVPHONE_APP=" + app + "\nVPHONE_VM=" + vm + "\n"); } catch { } // pour Pocket-iOS.exe ouvert à la main
            if (Process.GetProcessesByName("qemu-system-aarch64").Length == 0)
            {
                var ios = new ProcessStartInfo("powershell", "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + Path.Combine(app, "vphone.ps1") + "\" -VM \"" + vm + "\" -NoBar") { UseShellExecute = false, CreateNoWindow = true };
                ios.EnvironmentVariables["REIMS_VGPU_SHM"] = "1";
                Process.Start(ios);
            }
            string pre = Path.Combine(PocketDir, "scripts", "prewarm_pocket_ios.py"), py = PocketPython();
            if (File.Exists(pre) && py != null) Process.Start(new ProcessStartInfo(py, "\"" + pre + "\" --vphoned \"" + Path.Combine(app, "vphoned.py") + "\"") { UseShellExecute = false, CreateNoWindow = true });
        }
        // Après la partie : iOS s'arrête proprement pour que Disk.img garde tout.
        void PocketAfter()
        {
            if (remoteLoop) RemoteStop(); // l'écoute locale n'a servi qu'à cette partie
            try { string vm = PocketVm(); if (vm != null) using (var p = Process.Start(new ProcessStartInfo("cmd", "/C \"" + Path.Combine(PocketApp, "vphone.cmd") + "\" -VM \"" + vm + "\" -Stop") { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit(60000); }
            catch (Exception ex) { Log("Pocket-iOS : " + ex.Message); }
        }

        void PocketInstall()
        {
            if (PocketInstalled) { Log(T("Pocket-iOS est déjà installé.", "Pocket-iOS is already installed.")); return; }
            if (busyNow || State() != GameState.None) { Log(T("Le moteur travaille déjà : attends la fin.", "The engine is already working: wait for it to finish.")); return; }
            if (MessageBox.Show(this, T("Télécharger Pocket-iOS (iPhone virtuel dans le jeu, par FaZeBuns, environ 260 Mo) dans :\n", "Download Pocket-iOS (a virtual iPhone in the game, by FaZeBuns, about 260 MB) into:\n") + PocketDir
                + "\n\n" + T("C'est un programme à part, qui embarque son propre moteur. Il télécharge ensuite le firmware iOS chez Apple (plusieurs Go) et demande ton propre GTA VI et tes propres .ipa. Continuer ?", "It is a separate program with its own engine. It then downloads iOS firmware from Apple (several GB) and needs your own GTA VI and .ipa files. Continue?"),
                "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Busy(true);
            new System.Threading.Thread(() => {
                string error = null, tmp = Path.Combine(root, "pocket-tmp-" + Guid.NewGuid().ToString("N")); // même volume que PocketDir : Directory.Move refuse de changer de disque
                try
                {
                    System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072;
                    Directory.CreateDirectory(tmp);
                    string zip = Path.Combine(tmp, "Pocket-iOS.exe.zip");
                    using (var web = new System.Net.WebClient())
                    {
                        web.Headers["User-Agent"] = "Leonida-Nights-launcher";
                        Post(() => Log(T("Pocket-iOS : téléchargement…", "Pocket-iOS: downloading…")));
                        web.DownloadFileTaskAsync(new Uri("https://github.com/FaZeBuns/Pocket-iOS-GTA6/releases/download/" + PocketTag + "/Pocket-iOS.exe.zip"), zip).Wait();
                    }
                    string got;
                    using (var sha = System.Security.Cryptography.SHA256.Create()) using (var f = File.OpenRead(zip)) got = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                    if (got != PocketSha) throw new InvalidOperationException(T("Le paquet Pocket-iOS téléchargé n'est pas celui attendu (SHA-256 différent) : réessaie.", "The downloaded Pocket-iOS pack is not the expected one (SHA-256 differs): try again."));
                    Post(() => Log(T("Pocket-iOS : extraction…", "Pocket-iOS: extracting…")));
                    string ex = Path.Combine(tmp, "x");
                    System.IO.Compression.ZipFile.ExtractToDirectory(zip, ex);
                    string src = Path.Combine(ex, "Pocket-iOS"); // le zip contient un dossier Pocket-iOS
                    if (!File.Exists(Path.Combine(src, "Pocket-iOS.exe"))) throw new InvalidOperationException(T("Le zip ne contient pas Pocket-iOS.exe", "The zip has no Pocket-iOS.exe"));
                    Directory.Move(src, PocketDir);
                }
                catch (Exception e) { error = (e.InnerException ?? e).Message; }
                try { Directory.Delete(tmp, true); } catch { }
                Post(() => {
                    Busy(false);
                    if (error != null) { Log("Pocket-iOS : " + error); MessageBox.Show(this, error, "Leonida Nights", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                    WriteSetting("pocket_ios", "1"); SaveSettings();
                    Log(T("Pocket-iOS installé et activé. Étape suivante : Créer l'iPhone virtuel.", "Pocket-iOS installed and on. Next: Create the virtual iPhone."));
                });
            }) { IsBackground = true }.Start();
        }
    }
}
