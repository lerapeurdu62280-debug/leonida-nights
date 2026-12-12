using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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

        // Étape 2 (une fois) : vphone-make.ps1 (WSL) télécharge le firmware iOS chez Apple et crée Disk.img. Sans fenêtre : le lanceur suit le journal,
        // affiche l'étape en cours, empêche la veille, et « Annuler » passe par le fichier .cancel (l'assistant sait reprendre où il s'est arrêté).
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        string PocketMakeLog { get { return Path.Combine(PocketDir, "make.log"); } }
        System.Windows.Forms.Timer pocketTimer; long pocketLogPos;

        // La création en cours, quel que soit celui qui l'a lancée (ce lanceur, un ancien, à la main) : on cherche vphone-make.ps1 dans les lignes de commande
        // (une deuxième création échouerait : le journal et le verrou WSL sont pris). Résultat gardé 3 s, la page se redessine chaque seconde.
        Process pocketProc; DateTime pocketProcAt = DateTime.MinValue;
        Process PocketMakeProc()
        {
            if ((DateTime.Now - pocketProcAt).TotalSeconds < 3) { try { return pocketProc != null && !pocketProc.HasExited ? pocketProc : null; } catch { return null; } }
            pocketProcAt = DateTime.Now; pocketProc = null;
            try
            {
                using (var q = new System.Management.ManagementObjectSearcher("SELECT ProcessId FROM Win32_Process WHERE Name = 'powershell.exe' AND CommandLine LIKE '%vphone-make.ps1%'"))
                    foreach (System.Management.ManagementObject o in q.Get()) { try { pocketProc = Process.GetProcessById(Convert.ToInt32(o["ProcessId"])); break; } catch { } }
            }
            catch { }
            return pocketProc;
        }
        // Deuxième signal, sans lire de ligne de commande : une création lancée avec d'autres droits (administrateur) est invisible pour ce lanceur,
        // mais sa distribution WSL « vphone-make » tourne. Interrogée en arrière-plan toutes les 5 s (wsl.exe -l -q --running).
        bool pocketWslBusy; DateTime pocketWslAt = DateTime.MinValue;
        bool PocketMakeBusy()
        {
            if (PocketMakeProc() != null) return true;
            if ((DateTime.Now - pocketWslAt).TotalSeconds >= 5)
            {
                pocketWslAt = DateTime.Now;
                System.Threading.ThreadPool.QueueUserWorkItem(delegate
                {
                    bool b = false;
                    try
                    {
                        using (var p = Process.Start(new ProcessStartInfo("wsl.exe", "-l -q --running") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }))
                        { string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(5000); b = o.Replace("\0", "").Split('\n').Any(l => l.Trim() == "vphone-make"); }
                    }
                    catch { }
                    pocketWslBusy = b;
                });
            }
            return pocketWslBusy;
        }
        // Disque de destination : celui du lanceur s'il a la place (64 Go + marge), sinon le disque fixe le plus libre.
        string PocketMakeDest()
        {
            string d = ReadSetting("pocket_make_dest"); if (!string.IsNullOrEmpty(d)) return d;
            const long need = 130L * 1024 * 1024 * 1024; string best = null; long bestFree = 0;
            foreach (var dr in DriveInfo.GetDrives())
                try { if (dr.DriveType == DriveType.Fixed && dr.IsReady && dr.AvailableFreeSpace > bestFree) { bestFree = dr.AvailableFreeSpace; best = dr.RootDirectory.FullName; } } catch { }
            string own = Path.GetPathRoot(PocketDir);
            try { var o = new DriveInfo(own); if (o.AvailableFreeSpace >= need) return Path.Combine(PocketDir, "vphone-ios27"); } catch { }
            return best != null ? Path.Combine(best, "Pocket-iOS-iPhone") : Path.Combine(PocketDir, "vphone-ios27");
        }
        // « Étape 5/6 · 1 h 12 » d'après la dernière ligne STEP du journal.
        string PocketMakeStatus()
        {
            var p = PocketMakeProc(); if (p == null) return PocketMakeBusy() ? T("En cours", "Running") : null;
            string step = "";
            try { using (var fs = new FileStream(PocketMakeLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var r = new StreamReader(fs)) { string l; while ((l = r.ReadLine()) != null) if (l.StartsWith("STEP ")) step = l; } } catch { }
            string el = ""; try { var t = DateTime.Now - p.StartTime; el = " · " + (int)t.TotalHours + " h " + t.Minutes.ToString("00"); } catch { }
            return (step.Length > 0 ? step.Replace("STEP ", T("Étape ", "Step ")) : T("Démarrage", "Starting")) + el;
        }
        void PocketCreateVm()
        {
            if (!PocketNeed(false)) return;
            if (PocketMakeBusy()) // déjà en cours : le bouton est « Annuler », avec confirmation (l'étape en cours serait à refaire)
            {
                if (MessageBox.Show(this, T("La création de l'iPhone est en cours.\r\n\r\nL'arrêter ? Elle pourra reprendre, mais l'étape en cours sera à refaire (jusqu'à 1 h 30).", "The iPhone is being made.\r\n\r\nStop it? It can resume, but the current step will be redone (up to 1 h 30)."), T("Arrêter la création", "Stop the creation"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                try { File.WriteAllText(PocketMakeLog + ".cancel", "cancel"); } catch { }
                Log(T("iPhone virtuel : arrêt demandé, la création pourra reprendre où elle en est.", "Virtual iPhone: stop requested, creation can resume where it stopped."));
                return;
            }
            string dest = PocketMakeDest();
            try { Directory.CreateDirectory(dest); File.Delete(PocketMakeLog + ".cancel"); } catch (Exception ex) { Log("iPhone : " + ex.Message); return; }
            WriteSetting("pocket_make_dest", dest); SaveSettings();
            Log(T("iPhone virtuel : création lancée dans ", "Virtual iPhone: creation started in ") + dest + T(" (2 à 4 h la première fois, elle reprend si on l'arrête). Garde le PC allumé.", " (2-4 h the first time, it resumes if stopped). Keep the PC on."));
            var psi = new ProcessStartInfo("powershell", "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(PocketApp, "vphone-make.ps1") + "\" -Destination \"" + dest.TrimEnd('\\') + "\" -Log \"" + PocketMakeLog + "\" -Device \"iPhone17,3\"") { WorkingDirectory = PocketApp, UseShellExecute = false, CreateNoWindow = true };
            var mk = Process.Start(psi);
            pocketProc = mk; pocketProcAt = DateTime.Now;
            try { pocketLogPos = new FileInfo(PocketMakeLog).Length; } catch { pocketLogPos = 0; }
            PocketMakeWatch();
        }
        // Une fois par 15 s : relaie les étapes dans le journal du lanceur, garde le PC éveillé, conclut (DONE / FAILED).
        void PocketMakeWatch()
        {
            if (pocketTimer != null) return;
            pocketTimer = new System.Windows.Forms.Timer { Interval = 15000 };
            pocketTimer.Tick += delegate
            {
                bool alive = PocketMakeBusy();
                SetThreadExecutionState(alive ? 0x80000001u : 0x80000000u); // ES_CONTINUOUS (| ES_SYSTEM_REQUIRED tant que ça tourne)
                try
                {
                    using (var fs = new FileStream(PocketMakeLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        if (pocketLogPos > fs.Length) pocketLogPos = 0;
                        fs.Seek(pocketLogPos, SeekOrigin.Begin);
                        using (var r = new StreamReader(fs))
                        {
                            string l;
                            while ((l = r.ReadLine()) != null)
                            {
                                if (l.StartsWith("STEP ") || l.StartsWith("PROGRESS ")) Log("iPhone : " + l);
                                else if (l.StartsWith("DONE")) { string dn = l.Substring(4).Trim(); if (dn.Length == 0) dn = ReadSetting("pocket_make_dest"); WriteSetting("pocket_make_dest", dn); WriteSetting("pocket_vm", dn); SaveSettings(); Log(T("iPhone virtuel prêt ! ", "Virtual iPhone ready! ") + dn); } // le dossier réel est dans la ligne DONE (la création a pu être lancée ailleurs)
                                else if (l.StartsWith("FAILED")) Log("iPhone : " + (l.Length > 300 ? l.Substring(0, 300) : l) + T(" — relance « Créer » pour reprendre.", " — press \"Create\" to resume."));
                            }
                            pocketLogPos = fs.Position;
                        }
                    }
                }
                catch { }
                if (!alive) { pocketTimer.Stop(); pocketTimer.Dispose(); pocketTimer = null; }
            };
            pocketTimer.Start();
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

        // ------------------------------------------------------------ la page iPhone (catégorie à part de la planche de bord)
        void PocketCopyGarage()
        {
            try { Clipboard.SetText("http://10.0.2.2:" + RemotePort + "/g?k=" + RemoteToken()); if (remoteListener == null) RemoteStart(true); Log(T("Adresse copiée.", "Address copied.")); } catch (Exception) { }
        }
        string[] PocketLogLines()
        {
            try { using (var fs = new FileStream(PocketMakeLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var r = new StreamReader(fs)) return r.ReadToEnd().Replace("\r", "").Split('\n'); } catch { return new string[0]; }
        }
        // Étape atteinte (1 à 6) d'après la dernière exécution du journal ; 0 = jamais lancé. shortcut : déduit des marqueurs « STEP n/6 » et « ▶ cfw » de l'outil, à revoir si son journal change.
        int PocketReached(string[] lines, out bool done, out string failed)
        {
            done = false; failed = null; if (lines.Length == 0) return 0;
            int start = 0; for (int i = 0; i < lines.Length; i++) if (lines[i].StartsWith("PROGRESS Making")) start = i;
            int r = 1; bool cfw = false;
            for (int i = start; i < lines.Length; i++)
            {
                string l = lines[i];
                if (l.StartsWith("STEP 3/")) r = Math.Max(r, 2);
                else if (l.StartsWith("STEP 5/")) r = Math.Max(r, 3);
                else if (l.StartsWith("STEP 6/")) r = 6;
                else if (l.Contains("\u25B6 cfw")) { cfw = true; r = Math.Max(r, 4); }
                else if (cfw && l.Contains("\u25B6 ") && r < 5) r = 5;
                if (l.StartsWith("DONE")) done = true;
                if (l.StartsWith("FAILED")) failed = l;
            }
            return r;
        }
        void PaintIphone(Graphics g, Rectangle a)
        {
            var lines = PocketLogLines(); bool done; string failed;
            int reached = PocketReached(lines, out done, out failed);
            var proc = PocketMakeProc(); bool running = PocketMakeBusy(); bool ready = PocketVm() != null && !running;
            if (ready) reached = 7;
            if (running) PocketMakeWatch();
            string btn = !PocketInstalled ? T("Installer Pocket-iOS", "Install Pocket-iOS") : running ? T("Annuler", "Cancel") : ready ? null : (reached > 0 ? T("Reprendre", "Resume") : T("Créer l'iPhone", "Create the iPhone"));
            Action act = !PocketInstalled ? (Action)PocketInstall : PocketCreateVm;
            // L'état en toutes lettres, à gauche du bouton : en cours / arrêtée / prête.
            string chip = running ? T("EN COURS · PC GARDÉ ÉVEILLÉ", "RUNNING · PC KEPT AWAKE") : ready ? T("PRÊT", "READY") : failed != null ? T("ARRÊTÉE", "STOPPED") : null;
            if (chip != null)
            {
                var cf = Vei.F(8.6f, true, mono: true); int cwid = Vei.W(g, chip, cf) + 40; int bwid = btn != null ? PillW(g, btn) + 12 + 14 : 0;
                var cr = new Rectangle(a.Right - bwid - cwid, a.Y + 18, cwid, 28); Color cc = failed != null && !running ? Vei.Warn : Vei.Teal;
                Vei.Fill(g, cr, 14, Color.FromArgb(34, cc)); Vei.Outline(g, cr, 14, Color.FromArgb(150, cc));
                Vei.Glow(g, cr.X + 16, cr.Y + 14, running ? 9 + (Environment.TickCount / 300 % 3) * 2 : 8, cc, 120);
                using (var b = new SolidBrush(cc)) g.FillEllipse(b, cr.X + 12, cr.Y + 10, 8, 8);
                Vei.Txt(g, chip, cf, cc, cr.X + 28, cr.Y + 7);
            }
            int y = PageHead(g, a, T("IPHONE VIRTUEL", "VIRTUAL IPHONE"), ready ? T("Ton iPhone est prêt", "Your iPhone is ready") : T("Fabrication de l'iPhone virtuel", "Making the virtual iPhone"), btn, act, !running && !ready);
            string sub = ready ? PocketVm() : running ? T("Une seule fois. Tu peux jouer pendant ce temps, et tout reprend où ça s'est arrêté.", "Once only. You can play meanwhile, and it resumes where it stopped.") : failed != null ? T("S'est arrêtée : « Reprendre » repart du dernier point.", "Stopped: \"Resume\" restarts from the last point.") : T("Une seule fois : compte 2 à 4 heures et 64 Go libres.", "Once only: allow 2-4 hours and 64 GB free.");
            Vei.Txt(g, sub, Vei.F(9.4f), failed != null && !running ? Vei.Warn : Vei.Dim, a.X + 4, a.Y + 52);

            string[] sn = { T("Vérifications", "Checks"), T("Outils de fabrication", "Build tools"), T("Installation d'iOS 27", "Installing iOS 27"), T("Patch du système", "System patch"), T("Premier démarrage", "First start"), T("Copie vers le disque", "Copy to the disk") };
            string[] sd = { T("WSL, mémoire, place sur le disque", "WSL, memory, disk space"), T("Téléchargés et prêts", "Downloaded and ready"), T("Firmware Apple, restauration du disque", "Apple firmware, disk restore"), T("Réglages pour qu'iOS démarre dans le jeu", "Settings so iOS starts inside the game"), T("Test, déverrouillage, veille jamais", "Test, unlock, never sleep"), T("Disque Windows, puis contrôle", "Windows disk, then check") };
            int[] wt = { 2, 3, 70, 65, 12, 25 }; double total = wt.Sum(), doneW = 0;
            for (int i = 0; i < 6; i++) if (i + 1 < reached) doneW += wt[i];
            if (reached >= 1 && reached <= 6 && running) doneW += wt[reached - 1] * 0.5;
            double pct = ready ? 1 : doneW / total, left = ready ? 0 : total - doneW;

            int gap = 14, barH = 64, logH = 112, ringW = Math.Min(360, a.Width / 3);
            int topH = a.Bottom - y - barH - gap - logH - gap;
            var rc = new Rectangle(a.X, y, ringW, topH); Vei.CardBox(g, rc, 22);
            int rr = Math.Max(40, Math.Min(rc.Width - 60, rc.Height - 104) / 2); float cx = rc.X + rc.Width / 2f, cy = rc.Y + 26 + rr;
            var ring = new RectangleF(cx - rr, cy - rr, rr * 2, rr * 2);
            using (var pen = new Pen(Color.FromArgb(34, Vei.Ion), 10f)) g.DrawEllipse(pen, ring);
            if (pct > 0.003)
            {
                using (var halo = new Pen(Color.FromArgb(50, Vei.Ion), 16f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(halo, ring, -90, (float)(360 * pct));
                using (var pen = new Pen(Vei.Ion, 10f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pen, ring, -90, (float)(360 * pct));
            }
            string pc = ready ? "OK" : Math.Round(pct * 100) + "%";
            Vei.In(g, pc, Vei.F(ready ? 30f : 34f, title: true), Vei.Foam, new Rectangle((int)cx - rr, (int)cy - 30, rr * 2, 50), true);
            Vei.In(g, ready ? T("PRÊT", "READY") : reached > 0 ? T("ÉTAPE ", "STEP ") + Math.Min(reached, 6) + T(" SUR 6", " OF 6") : T("PAS COMMENCÉ", "NOT STARTED"), Vei.F(8f, true, mono: true), Vei.Dim, new Rectangle((int)cx - rr, (int)cy + 22, rr * 2, 18), true);
            string el = "-"; try { if (running) { var t = DateTime.Now - proc.StartTime; el = (int)t.TotalHours + " h " + t.Minutes.ToString("00"); } } catch { }
            string rest = ready || !running ? "-" : (int)(left / 60) + " h " + ((int)left % 60).ToString("00");
            string dest = PocketMakeDest(), free = "-"; try { free = (new DriveInfo(Path.GetPathRoot(dest)).AvailableFreeSpace / (1L << 30)) + " Go"; } catch { }
            int cw3 = (rc.Width - 36) / 3, ey = rc.Bottom - 62;
            string[] ek = { T("ÉCOULÉ", "ELAPSED"), T("RESTE ~", "LEFT ~"), T("DISQUE", "DISK") }, ev = { el, rest, free };
            for (int i = 0; i < 3; i++)
            {
                int ex = rc.X + 18 + i * cw3;
                Vei.Txt(g, ek[i], Vei.F(7.4f, mono: true), Vei.Dim, ex, ey);
                Vei.Txt(g, ev[i], Vei.F(12.5f, title: true), i == 1 ? Vei.Sun : Vei.Foam, ex, ey + 16);
            }

            var sc = new Rectangle(a.X + ringW + gap, y, a.Width - ringW - gap, topH); Vei.CardBox(g, sc, 22);
            Vei.Txt(g, T("LES 6 ÉTAPES", "THE 6 STEPS"), Vei.F(8f, true, mono: true), Vei.Dim, sc.X + 24, sc.Y + 16);
            int rowH = Math.Max(30, (sc.Height - 44) / 6 - 2), ry = sc.Y + 40;
            for (int i = 0; i < 6; i++)
            {
                int n = i + 1; bool isDone = n < reached, isRun = n == reached && !ready;
                bool bad = isRun && !running && failed != null;
                var rw = new Rectangle(sc.X + 14, ry, sc.Width - 28, rowH);
                if (isRun) Vei.Fill(g, rw, 14, Color.FromArgb(34, bad ? Vei.Warn : Vei.Ion));
                var dot = new Rectangle(rw.X + 10, rw.Y + (rw.Height - 30) / 2, 30, 30);
                Color dc = isDone ? Vei.Teal : isRun ? (bad ? Vei.Warn : Vei.Ion) : Vei.Dim;
                if (isRun) { Vei.Fill(g, dot, 15, dc); } else Vei.Outline(g, dot, 15, Color.FromArgb(isDone ? 200 : 90, dc));
                Vei.In(g, isDone ? "\u2713" : n.ToString(), Vei.F(9f, true, mono: true), isRun ? Color.FromArgb(2, 19, 26) : dc, new Rectangle(dot.X, dot.Y + 6, dot.Width, 20), true);
                var nf = Vei.F(10.6f, true);
                if (rowH >= 44) { Vei.Txt(g, sn[i], nf, isDone || isRun ? Vei.Foam : Vei.Dim, rw.X + 54, rw.Y + 5); Vei.Txt(g, sd[i], Vei.F(8.6f), Vei.Dim, rw.X + 54, rw.Y + 5 + 19); }
                else { int ty = rw.Y + (rw.Height - 18) / 2; Vei.Txt(g, sn[i], nf, isDone || isRun ? Vei.Foam : Vei.Dim, rw.X + 54, ty); Vei.Txt(g, sd[i], Vei.F(8.6f), Vei.Dim, rw.X + 54 + Vei.W(g, sn[i], nf) + 14, ty + 2); } // fenêtre basse : description sur la même ligne
                string st = isDone ? T("fait", "done") : isRun ? (bad ? T("arrêtée", "stopped") : running ? T("en cours", "running") : "") : "~ " + wt[i] + " min";
                Vei.Right(g, st, Vei.F(8.6f, mono: true), isDone ? Vei.Teal : isRun ? dc : Vei.Dim, rw.Right - 14, rw.Y + (rw.Height - 16) / 2);
                if (isRun && running && rw.Height >= 44)
                {
                    var bar = new Rectangle(rw.X + 54, rw.Bottom - 9, rw.Width - 54 - 130, 4);
                    Vei.Fill(g, bar, 2, Color.FromArgb(34, Vei.Ion));
                    int sw = bar.Width / 4, sx = bar.X + (int)((Environment.TickCount / 12L) % (bar.Width + sw)) - sw; // barre sans valeur : l'outil ne dit pas l'avancement d'une étape
                    var seg = Rectangle.Intersect(new Rectangle(sx, bar.Y, sw, bar.Height), bar); if (seg.Width > 2) Vei.Fill(g, seg, 2, Vei.Ion);
                }
                ry += rowH + 2;
            }

            // Le journal (à gauche) et les applications (à droite).
            int ly = a.Bottom - barH - gap - logH, lw = a.Width - ringW - gap;
            var lc = new Rectangle(a.X, ly, a.Width - 330 - gap, logH); Vei.CardBox(g, lc, 20);
            Vei.Txt(g, T("JOURNAL", "LOG"), Vei.F(8f, true, mono: true), Vei.Dim, lc.X + 18, lc.Y + 12);
            var keep = lines.Where(l => l.Length > 0 && !l.StartsWith("  [") && !l.Contains("Warning:") && !l.StartsWith("**") && !l.StartsWith("PROGRESS Making")).Select(l => Regex.Replace(l, "\u001b?\\[[0-9;]*m", "").Trim()).Where(l => l.Length > 0).ToArray();
            for (int i = 0; i < 4 && i < keep.Length; i++)
            {
                string l = keep[keep.Length - 1 - i]; if (l.Length > 92) l = l.Substring(0, 92) + "\u2026";
                Vei.In(g, l, Vei.F(8.4f, mono: true), i == 0 ? Vei.Foam : Vei.Dim, new Rectangle(lc.X + 18, lc.Bottom - 30 - i * 17, lc.Width - 36, 18));
            }
            if (keep.Length == 0) Vei.Txt(g, T("Rien pour l'instant.", "Nothing yet."), Vei.F(9f), Vei.Dim, lc.X + 18, lc.Bottom - 30);
            var ac = new Rectangle(lc.Right + gap, ly, 330, logH); Vei.CardBox(g, ac, 20);
            Vei.Txt(g, T("DANS L'IPHONE", "ON THE IPHONE"), Vei.F(8f, true, mono: true), Vei.Sun, ac.X + 18, ac.Y + 12);
            bool vm = PocketVm() != null && PocketInstalled; int bw2 = (ac.Width - 18 * 2 - 8) / 2;
            Pill(g, new Rectangle(ac.X + 18, ac.Y + 34, bw2, 30), T("Ajouter des apps", "Add apps"), false, PocketAddIpa, vm && !running);
            Pill(g, new Rectangle(ac.X + 26 + bw2, ac.Y + 34, bw2, 30), T("Retirer une app", "Remove an app"), false, PocketRemoveIpa, vm && !running);
            Pill(g, new Rectangle(ac.X + 18, ac.Y + 70, bw2, 30), T("Garage (adresse)", "Garage (address)"), false, PocketCopyGarage, PocketInstalled);
            Pill(g, new Rectangle(ac.X + 26 + bw2, ac.Y + 70, bw2, 30), T("Autre dossier", "Other folder"), false, PocketPickVm, PocketInstalled && !running);

            // La barre du bas : les vérifications et les actions.
            var bc = new Rectangle(a.X, a.Bottom - barH, a.Width, barH); Vei.CardBox(g, bc, 22);
            bool power = SystemInformation.PowerStatus.PowerLineStatus != PowerLineStatus.Offline;
            string[][] chips = { new[] { Path.GetPathRoot(dest).TrimEnd('\\'), free + " " + T("libres", "free"), "1" }, new[] { "WSL", File.Exists(Path.Combine(Environment.SystemDirectory, "wsl.exe")) ? T("présent", "present") : T("absent", "missing"), File.Exists(Path.Combine(Environment.SystemDirectory, "wsl.exe")) ? "1" : "0" }, new[] { T("Secteur", "Power"), power ? T("branché", "plugged") : T("sur batterie", "battery"), power ? "1" : "0" }, new[] { T("Veille", "Sleep"), running ? T("bloquée", "blocked") : T("normale", "normal"), "1" } };
            int cx2 = bc.X + 20;
            foreach (var ch in chips)
            {
                var cf = Vei.F(9f, true); var cf2 = Vei.F(9f); int cwid = Vei.W(g, ch[0], cf) + Vei.W(g, ch[1], cf2) + 44; var cr = new Rectangle(cx2, bc.Y + (bc.Height - 30) / 2, cwid, 30);
                Color cc = ch[2] == "1" ? Vei.Teal : Vei.Warn;
                Vei.Fill(g, cr, 15, Color.FromArgb(70, 2, 8, 13)); Vei.Outline(g, cr, 15, Color.FromArgb(70, Vei.Ion));
                Vei.Txt(g, "\u25CF", Vei.F(7f), cc, cr.X + 12, cr.Y + 9);
                Vei.Txt(g, ch[0], cf, Vei.Foam, cr.X + 26, cr.Y + 7); Vei.Txt(g, ch[1], cf2, Vei.Dim, cr.X + 30 + Vei.W(g, ch[0], cf), cr.Y + 7);
                cx2 += cwid + 8;
            }
            int bx = bc.Right - 20;
            string play = T("Jouer en attendant", "Play meanwhile"); int pw2 = PillW(g, play); bx -= pw2;
            Pill(g, new Rectangle(bx, bc.Y + (bc.Height - 38) / 2, pw2, 38), play, true, () => VeiGo(0));
            string op = T("Ouvrir le dossier", "Open the folder"); int ow = PillW(g, op); bx -= ow + 10;
            Pill(g, new Rectangle(bx, bc.Y + (bc.Height - 38) / 2, ow, 38), op, false, () => { try { Process.Start("explorer.exe", "\"" + dest + "\""); } catch { } }, Directory.Exists(dest));
        }
    }
}
