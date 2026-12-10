// Local LARP integration: existing AMD installation, no automatic downloads or updates.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    internal static class LarpConfig
    {
        internal static string Get(string path, string key, string fallback, string section)
        {
            if (!File.Exists(path)) return fallback;
            string current = "";
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim().TrimStart('\ufeff');
                if (line.StartsWith("[")) { current = line.Trim('[', ']').Trim(); continue; }
                int eq = line.IndexOf('=');
                if (eq < 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                if (section != null && !string.Equals(current, section, StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(line.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase))
                    return line.Substring(eq + 1).Split(';', '#')[0].Trim();
            }
            return fallback;
        }
        internal static void Set(string path, string key, string value, string section)
        {
            var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
            string current = ""; int sectionAt = -1, end = lines.Count;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i].Trim().TrimStart('\ufeff');
                if (line.StartsWith("["))
                {
                    if (sectionAt >= 0) { end = i; break; }
                    current = line.Trim('[', ']').Trim();
                    if (section != null && string.Equals(current, section, StringComparison.OrdinalIgnoreCase)) sectionAt = i;
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq < 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                if ((section == null || string.Equals(current, section, StringComparison.OrdinalIgnoreCase)) &&
                    string.Equals(line.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase))
                { lines[i] = key + " = " + value; Write(path, lines); return; }
            }
            if (section != null && sectionAt < 0) { lines.Add(""); lines.Add("[" + section + "]"); end = lines.Count; }
            lines.Insert(end, key + " = " + value); Write(path, lines);
        }
        static void Write(string path, List<string> lines)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string staged = path + ".launcher-new";
            File.WriteAllLines(staged, lines, new UTF8Encoding(true));
            if (File.Exists(path)) File.Replace(staged, path, null); else File.Move(staged, path);
        }
    }

    partial class LauncherForm
    {
        // Le moteur est le même sur NVIDIA (DLSS en plus) : on ne dit « AMD » que sans carte NVIDIA.
        string LarpName { get { return hasNvidia ? "LARP" : "LARP AMD"; } }
        bool UseLarp { get { return EngineChoice == "larp"; } }
        string LarpDir { get { return ReadSetting("larp_dir") ?? Path.Combine(root, "larp"); } }
        string LarpExe { get { return Path.Combine(LarpDir, "bin", "larp.exe"); } }
        string LarpSettings { get { return Path.Combine(LarpDir, "data", TitleId, "settings.ini"); } }
        string LarpLogs { get { return Path.Combine(LarpDir, "logs"); } }
        static readonly string[][] LarpFields = {
            new[] { "console", "Console", "s", "s", "x" },
            new[] { "upscaler", "Upscaler", "default", "default", "off", "fsr", "dlss" },
            new[] { "upscaler_mode", "Mode FSR / DLSS", "default", "default", "quality", "balanced", "performance", "ultra performance" },
            new[] { "upscaler_sharpening", "Netteté", "default", "default", "off", "0.2", "0.4", "0.6", "0.8", "1" },
            new[] { "frame_generation", "Génération d'images", "off", "off", "2x" },
            new[] { "frame_generator", "Générateur", "fsr", "fsr", "dlss" },
            new[] { "frame_rate", "Limite de FPS", "60", "30", "40", "60" },
            new[] { "stream_budget", "Budget streaming (Mo)", "default", "default", "2000", "2500", "3000" },
            new[] { "texture_detail", "Détail des textures", "default", "default", "full", "1 level down", "2 levels down" },
            new[] { "controls", "Mode de contrôle", "pad", "auto", "pad", "mnk" },
            new[] { "prompts", "Boutons affichés", "playstation", "auto", "playstation", "xbox", "keys" },
            new[] { "ds_triggers", "Gâchettes DualSense", "1", "auto", "1", "0" },
            new[] { "dred", "Diagnostic GPU", "1", "1", "0" }
        };
        static bool LarpMenuKey(string key) { return key == "controls" || key == "prompts" || key == "ds_triggers"; }
        string LarpGet(string key)
        {
            var field = LarpFields.First(f => f[0] == key);
            if (key == "console" || key == "dred") return ReadSetting("larp_" + key) ?? field[2];
            bool launch = key == "frame_rate" || key == "stream_budget";
            return LarpConfig.Get(launch ? Path.Combine(LarpDir, "options.ini") : LarpSettings,
                key, field[2], launch ? null : LarpMenuKey(key) ? "menu" : "picture");
        }
        void LarpSet(string key, string value)
        {
            var field = LarpFields.First(f => f[0] == key);
            if (key == "frame_generation" && value == "2x")
            {
                if (!hasNvidia || LarpGet("upscaler") == "default" || LarpGet("upscaler") == "off") LarpSet("upscaler", "fsr");
                if (!hasNvidia) LarpSet("frame_generator", "fsr");
            }
            if (value == LarpGet(key)) return;
            if (!field.Skip(3).Contains(value)) throw new ArgumentException("Unsupported LARP value: " + key);
            if (key == "console" || key == "dred") { WriteSetting("larp_" + key, value); return; }
            bool launch = key == "frame_rate" || key == "stream_budget";
            LarpConfig.Set(launch ? Path.Combine(LarpDir, "options.ini") : LarpSettings,
                key, value, launch ? null : LarpMenuKey(key) ? "menu" : "picture");
        }
        // La 1.0.40 allégeait ces six réglages (ombres, herbe, arbres, petits objets, véhicules) pour réduire les appels de dessin d'une
        // RTX 3050. Le rapport #29 (1.0.42) montre qu'ils ne les réduisent pas (6 412 contre 6 500 à 8 500) : ils ne faisaient que
        // dégrader l'image. On remet « default » une seule fois, et seulement là où la valeur est encore celle que le lanceur avait écrite.
        static readonly string[][] LarpLowDraws = {
            new[] { "directional_shadow_quality", "low" }, new[] { "local_shadow_quality", "low" }, new[] { "small_cull_threshold", "2" },
            new[] { "grass_lod", "0.5" }, new[] { "tree_quality", "low" }, new[] { "vehicle_hd_count", "2" } };
        internal static int LarpUndoLowDraws(string ini)
        {
            int n = 0;
            foreach (var kv in LarpLowDraws)
                if (LarpConfig.Get(ini, kv[0], "default", "untested") == kv[1]) { LarpConfig.Set(ini, kv[0], "default", "untested"); n++; }
            return n;
        }
        void LarpLowDrawsUndoOnce()
        {
            if (!UseLarp || ReadSetting("larp_draws_v1") != "1" || ReadSetting("larp_draws_v2") != null || LarpGameUp() || !File.Exists(LarpSettings)) return;
            WriteSetting("larp_draws_v2", "1");
            int n = LarpUndoLowDraws(LarpSettings);
            if (n > 0) Log(T("Ombres, herbe, arbres et petits objets remis aux valeurs du jeu (", "Shadows, grass, trees and small objects back to the game's values (") + n + T(" réglages) : l'allègement de la 1.0.40 ne réduisait pas les appels de dessin.", " settings): the 1.0.40 lightening did not cut draw calls."));
        }
        // 1.0.55 : génération d'images FSR activée une fois par défaut (le joueur peut la recouper ensuite).
        void LarpFgDefaultOnce()
        {
            if (!UseLarp || integratedOnly || ReadSetting("larp_fg_v1") != null || LarpGameUp() || !File.Exists(LarpSettings)) return;
            WriteSetting("larp_fg_v1", "1");
            if (LarpGet("frame_generation") != "off") return;
            try { LarpSet("frame_generation", "2x"); Log(T("Génération d'images FSR activée (2×).", "FSR frame generation on (2×).")); }
            catch (Exception ex) { Log("LARP frame_generation : " + ex.Message); }
        }

        // Configurateur de démarrage : les meilleurs réglages LARP pour la machine détectée (carte, mémoire vidéo, RAM).
        // Pas de mesure : des paliers par mémoire vidéo, tirés des essais (RX 6600 8 Go : le mur est la carte et sa mémoire).
        // Retourne les réglages { clé, valeur } dans l'ordre où il faut les écrire, et le résumé de la machine.
        List<string[]> LarpAutoPlan(out string summary)
        {
            double v = vramGb, ram = ramGb;
            bool rtx40 = System.Text.RegularExpressions.Regex.IsMatch(gpuName ?? "", @"RTX\s*[45]0\d\d");
            // Console : Series X (plus de détail) seulement avec 12 Go et assez de RAM ; Series S sinon.
            string console = v >= 12 && ram >= 16 ? "x" : "s";
            string mode = v >= 10 ? "quality" : v >= 7 ? "balanced" : "performance";
            string tex = v >= 10 ? "full" : v >= 7 ? "1 level down" : "2 levels down";
            string stream = v >= 10 ? "3000" : "default"; // < 10 Go : LARP 1.3 baisse déjà le budget au tiers de la mémoire de la carte, ne pas le forcer plus bas (doc larpcity rc.3)
            // NVIDIA 8 Go ou moins (ex. RTX 3050 : budget réel ~7,2 Go, saturé avec « 1 level down ») : textures plus légères. AMD inchangé.
            if (hasNvidia && !hasRadeon && v <= 8) { tex = "2 levels down"; stream = "default"; } // LARP 1.3 : budget automatique (un budget trop bas laisse des textures manquantes et peut planter, 0x80000003)
            // DLSS sur GeForce RTX (la génération d'images DLSS seulement en RTX 40/50) ; FSR partout ailleurs.
            bool dlss = hasNvidia && anyRtx && !integratedOnly;
            var plan = new List<string[]> {
                new[] { "console", console }, new[] { "upscaler", dlss ? "dlss" : "fsr" }, new[] { "upscaler_mode", mode },
                new[] { "frame_generator", dlss && rtx40 ? "dlss" : "fsr" }, new[] { "frame_generation", integratedOnly ? "off" : "2x" },
                new[] { "texture_detail", tex }, new[] { "stream_budget", stream }, new[] { "frame_rate", "60" }, new[] { "dred", "0" } };
            LarpApplyProfile(plan);
            summary = string.Format("{0} · {1:0} {2} · RAM {3:0} {2}", gpuName, v, T("Go", "GB"), ram);
            return plan;
        }

        // Montre ce qui va changer, applique après accord. force = depuis le bouton (toujours demander).
        void LarpAutoConfigure()
        {
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de configurer LARP.", "Close the game before configuring LARP.")); return; }
            string summary; var plan = LarpAutoPlan(out summary);
            var lines = new List<string>();
            foreach (var p in plan) { string now = LarpGet(p[0]); lines.Add(" · " + LarpFields.First(f => f[0] == p[0])[1] + " : " + now + (now == p[1] ? "" : "  →  " + p[1])); }
            var msg = T("Machine détectée : ", "Detected machine: ") + summary + "\n\n" + string.Join("\n", lines.ToArray())
                + "\n\n" + T("Appliquer ces réglages ?", "Apply these settings?");
            if (MessageBox.Show(this, msg, T("Configurateur matériel", "Hardware setup"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            foreach (var p in plan) { try { LarpSet(p[0], p[1]); } catch (Exception ex) { Log("LARP " + p[0] + " : " + ex.Message); } }
            Log(T("Configurateur matériel : réglages appliqués pour ", "Hardware setup: settings applied for ") + summary);
            Refresh2(); if (leoPlay != null) leoPlay.Invalidate();
        }

        // ---------------------------------------------------------------- installation de LARP depuis GitHub
        // Télécharge la dernière version officielle (github.com/larpcity/larp) qui convient à la carte : le build « amd »
        // sur Radeon seule, le build standard (version stable) sinon. Vérifie le SHA-256 s'il est publié, extrait, puis propose
        // de préparer les shaders (le jeu les construit au premier démarrage : 30 à 60 minutes, une seule fois).
        bool LarpInstalled { get { return File.Exists(LarpExe); } }

        void LarpInstall()
        {
            if (busyNow || State() != GameState.None) { Log(T("Le moteur travaille déjà : attends la fin.", "The engine is already working: wait for it to finish.")); return; }
            bool update = LarpInstalled;
            if (MessageBox.Show(this, (update
                ? T("LARP est déjà installé. Télécharger la dernière version et la mettre à la place ?\n\nTes sauvegardes, réglages, mods et le cache des shaders sont gardés (le cache est reconstruit si le traducteur a changé).", "LARP is already installed. Download the latest version and install it over?\n\nYour saves, settings, mods and the shader cache are kept (the cache is rebuilt if the translator changed).")
                : T("Télécharger et installer LARP (moteur LarpCity officiel, environ 130 Mo) dans :\n", "Download and install LARP (the official LarpCity engine, about 130 MB) into:\n") + LarpDir + "\n\n" + T("Continuer ?", "Continue?")) + LarpNewsText(),
                "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            bool amdOnly = hasRadeon && !hasNvidia;
            string target = LarpDir;
            Busy(true);
            new System.Threading.Thread(() => {
                string error = null, version = null, tmp = Path.Combine(Path.GetTempPath(), "leonida-larp-" + Guid.NewGuid().ToString("N"));
                try
                {
                    System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072;
                    Action<string> say = m => Post(() => Log(m));
                    using (var web = new System.Net.WebClient())
                    {
                        web.Headers["User-Agent"] = "Leonida-Nights-launcher";
                        say(T("LARP : recherche de la dernière version…", "LARP: looking for the latest version…"));
                        var found = LarpFindRelease(web, amdOnly, LarpChannel);
                        if (found == null) throw new InvalidOperationException(T("Aucune version de LARP trouvée pour cette carte.", "No LARP version found for this card."));
                        string url = found.Url, name = found.Asset, shaUrl = found.SumsUrl;
                        Directory.CreateDirectory(tmp);
                        string zip = Path.Combine(tmp, name);
                        int last = -1;
                        web.DownloadProgressChanged += (s, e) => { int pct = e.ProgressPercentage / 10 * 10; if (pct != last) { last = pct; say("LARP : " + name + " " + pct + " %"); } };
                        say(T("LARP : téléchargement de ", "LARP: downloading ") + name);
                        web.DownloadFileTaskAsync(new Uri(url), zip).Wait();
                        if (shaUrl != null)
                        {
                            string sums = web.DownloadString(shaUrl), want = null;
                            foreach (var line in sums.Split('\n')) if (line.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) { want = line.Trim().Split(' ')[0].ToLowerInvariant(); break; }
                            if (want != null)
                            {
                                string got;
                                using (var sha = System.Security.Cryptography.SHA256.Create()) using (var f = File.OpenRead(zip)) got = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                                if (got != want) throw new InvalidOperationException(T("Le fichier téléchargé est corrompu (SHA-256 différent) : réessaie.", "The downloaded file is corrupt (SHA-256 differs): try again."));
                            }
                        }
                        say(T("LARP : extraction…", "LARP: extracting…"));
                        string ex = Path.Combine(tmp, "x");
                        System.IO.Compression.ZipFile.ExtractToDirectory(zip, ex);
                        string src = Directory.GetFiles(ex, "larp.exe", SearchOption.AllDirectories).Select(Path.GetDirectoryName).FirstOrDefault(d => Path.GetFileName(d) == "bin");
                        if (src == null) throw new InvalidOperationException(T("Le zip ne contient pas bin\\larp.exe.", "The zip has no bin\\larp.exe."));
                        src = Path.GetDirectoryName(src);
                        Directory.CreateDirectory(target);
                        LarpKeepCurrent(); // retour arrière possible (Extras.cs)
                        // On garde ce qui est au joueur : sauvegardes, cache, options, commandes, mods, dossier du jeu.
                        var keep = new[] { "data", "cache", "mods", "logs", "options.ini", "controls.ini", "game-dir.txt" };
                        foreach (var file in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
                        {
                            string rel = file.Substring(src.Length).TrimStart('\\');
                            string top = rel.Split('\\')[0];
                            string dest = Path.Combine(target, rel);
                            if (keep.Contains(top, StringComparer.OrdinalIgnoreCase) && File.Exists(dest)) continue;
                            Directory.CreateDirectory(Path.GetDirectoryName(dest));
                            File.Copy(file, dest, true);
                        }
                        version = name;
                    }
                }
                catch (Exception ex) { error = ex is AggregateException && ex.InnerException != null ? ex.InnerException.Message : ex.Message; }
                finally { try { Directory.Delete(tmp, true); } catch (Exception) { } try { if (busyNow) Busy(false); } catch (Exception) { } }
                Post(() => {
                    Refresh2(); if (leoPlay != null) leoPlay.Invalidate();
                    if (error != null) { Log(T("LARP : installation impossible : ", "LARP: install failed: ") + error); MessageBox.Show(this, error, "Leonida Nights", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                    larpNewTag = null; larpNewAt = DateTime.Now; Log(T("LARP installé : ", "LARP installed: ") + version);
                    if (wizardRun) { LarpWizardNext(); return; }
                    LarpPrepareShadersAsk();
                });
            }) { IsBackground = true }.Start();
        }

        // Le jeu construit le cache des shaders à son premier démarrage (sur l'écran d'accueil, avec une barre de progression).
        void LarpPrepareShadersAsk()
        {
            string ask = T("LARP est installé.\n\nPréparer les shaders maintenant ? Le jeu se lance et construit son cache : c'est LENT (30 à 60 minutes, barre de progression en haut de l'écran d'accueil), mais une seule fois. Ne le ferme pas avant la fin.", "LARP is installed.\n\nPrepare the shaders now? The game starts and builds its cache: it is SLOW (30 to 60 minutes, progress bar at the top of the landing screen), but only once. Do not close it before it finishes.");
            if (MessageBox.Show(this, ask, T("Préparer les shaders", "Prepare shaders"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            if (!playButton.Enabled) { Log(T("Choisis d'abord le dossier du jeu : le bouton Jouer doit être prêt.", "Choose the game folder first: the Play button must be ready.")); return; }
            Play();
        }

        void LarpCycle(string key, int dir)
        {
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de modifier LARP.", "Close the game before changing LARP.")); return; }
            var values = LarpFields.First(f => f[0] == key).Skip(3).ToArray();
            if (!hasNvidia && (key == "upscaler" || key == "frame_generator")) values = values.Where(v => v != "dlss").ToArray();
            int i = Array.IndexOf(values, LarpGet(key)); LarpSet(key, values[((i < 0 ? 0 : i) + dir + values.Length) % values.Length]);
        }
        void LarpOptions()
        {
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de modifier LARP.", "Close the game before changing LARP.")); return; }
            using (var form = new Form { Text = LarpName + " — options", Width = 600, Height = 670, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false })
            {
                var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true, Padding = new Padding(12) };
                panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48)); panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
                var fields = new Dictionary<string, ComboBox>();
                foreach (var field in LarpFields)
                {
                    panel.Controls.Add(new Label { Text = field[1], AutoSize = true, Padding = new Padding(0, 7, 0, 7) });
                    var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
                    var values = field.Skip(3).Where(v => hasNvidia || v != "dlss").ToArray(); box.Items.AddRange(values);
                    string selected = LarpGet(field[0]); if (!values.Contains(selected)) box.Items.Add(selected);
                    box.SelectedItem = selected; fields.Add(field[0], box); panel.Controls.Add(box);
                }
                var folder = new Button { Text = "Dossier LARP…", AutoSize = true };
                folder.Click += (s, e) => { using (var dialog = new FolderBrowserDialog { SelectedPath = LarpDir }) if (dialog.ShowDialog(form) == DialogResult.OK) {
                    if (!File.Exists(Path.Combine(dialog.SelectedPath, "bin", "larp.exe"))) { MessageBox.Show(form, "Choisis le dossier contenant bin\\larp.exe."); return; }
                    WriteSetting("larp_dir", dialog.SelectedPath); form.DialogResult = DialogResult.Cancel;
                } };
                panel.Controls.Add(folder);
                var money = new Button { Text = "Argent (F7)…", AutoSize = true };
                money.Click += (s, e) => MoneyMenu(); panel.Controls.Add(money);
                var logs = new Button { Text = "Journaux LARP", AutoSize = true };
                logs.Click += (s, e) => { Directory.CreateDirectory(LarpLogs); Process.Start(new ProcessStartInfo(LarpLogs) { UseShellExecute = true }); }; panel.Controls.Add(logs);
                var save = new Button { Text = "Enregistrer", AutoSize = true };
                save.Click += (s, e) => { try { foreach (var item in fields) LarpSet(item.Key, (string)item.Value.SelectedItem); form.DialogResult = DialogResult.OK; } catch (Exception ex) { MessageBox.Show(form, ex.Message); } };
                panel.Controls.Add(new Label { Text = "Choisir 2x active automatiquement FSR sur Radeon. Les réglages F10 du jeu sont conservés.", AutoSize = true, MaximumSize = new Size(260, 0) }); panel.Controls.Add(save);
                form.Controls.Add(panel); form.AcceptButton = save; form.ShowDialog(this);
            }
            Refresh2();
        }
        internal static string MoneyCommand(int amount)
        {
            if (amount < 1 || amount > 50000000) throw new ArgumentOutOfRangeException("amount");
            return "trainer money " + amount.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n";
        }
        internal static string ReadMoneyLog(string path)
        {
            // The trainer keeps its log open for writing throughout the session.
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8, true)) return reader.ReadToEnd();
        }
        void MoneyMenu()
        {
            using (var form = new Form { Text = "Leonida Nights — Argent", ClientSize = new Size(440, 230), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false })
            {
                var info = new Label { Text = "Charge ta partie puis reviens ici avec Alt+Tab.\r\nChoisis la somme à ajouter à ton personnage.", Left = 18, Top = 18, Width = 400, Height = 44 };
                var amount = new NumericUpDown { Minimum = 1, Maximum = 50000000, Value = 10000, ThousandsSeparator = true, Left = 18, Top = 76, Width = 210, AccessibleName = "Somme à ajouter" };
                var add = new Button { Text = "Ajouter l'argent", Left = 246, Top = 74, Width = 175, Height = 30 };
                var status = new Label { Left = 18, Top = 116, Width = 400, Height = 58, Text = "Le jeu doit être lancé depuis ce lanceur. Une copie de la sauvegarde est conservée avant installation." };
                var credit = new Label { Left = 18, Top = 185, Width = 400, Height = 36, Text = "Menu Leonida Nights · module local Xbox Game Trainer par edupode." };
                add.Click += (s, e) => {
                    try {
                        var proc = gameProc;
                        if (proc == null || proc.HasExited || !UseLarp) throw new InvalidOperationException("Lance LARP depuis ce lanceur et charge ta partie.");
                        string logs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "XboxGameTrainer", "logs");
                        var log = Directory.Exists(logs) ? new DirectoryInfo(logs).GetFiles("trainer-*-" + proc.Id + ".log").FirstOrDefault() : null;
                        if (log == null || !ReadMoneyLog(log.FullName).Contains("hooked the game's cheat-input handler")) throw new InvalidOperationException("Le module n'est pas encore prêt. Charge ta partie et réessaie.");
                        string path = Path.Combine(LarpDir, "leonida-money-command.txt");
                        if (File.Exists(path) && File.ReadAllText(path).Trim().Length != 0) throw new InvalidOperationException("Une demande est déjà en attente.");
                        File.WriteAllText(path, MoneyCommand((int)amount.Value), new UTF8Encoding(false));
                        status.Text = "Demande envoyée. Reviens en jeu pour vérifier le solde, puis sauvegarde pour le conserver.";
                    } catch (Exception ex) { status.Text = ex.Message; }
                };
                form.Controls.AddRange(new Control[] { info, amount, add, status, credit }); form.AcceptButton = add; form.ShowDialog(this);
            }
        }
        internal static ProcessStartInfo LarpStartInfo(string folder, string game, string console, string budget, string fps, string dred, string controls, string prompts, string triggers, string resolution = null)
        {
            if (console != "s" && console != "x") throw new ArgumentException("Console invalide.");
            ulong mb;
            if (budget != "default" && (!ulong.TryParse(budget, out mb) || mb == 0 || mb > 9999999)) throw new ArgumentException("Budget mémoire invalide.");
            if (!new[] { "30", "40", "60", "120", "240" }.Contains(fps)) throw new ArgumentException("Limite FPS invalide.");
            if (!File.Exists(Path.Combine(folder, "bin", "larp.exe"))) throw new FileNotFoundException("LARP introuvable : choisis son dossier.");
            var title = Path.Combine(game, "game_scarlett_master.exe");
            if (!File.Exists(title)) throw new FileNotFoundException("Choisis le dossier contenant game_scarlett_master.exe.");
            var psi = new ProcessStartInfo(Path.Combine(folder, "bin", "larp.exe"), "run \"" + title + "\" --execute --console series-" + console + (budget == "default" ? "" : " --stream-budget " + budget) + " -- -skipToIIS")
                { WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var key in psi.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)).ToArray()) psi.EnvironmentVariables.Remove(key);
            foreach (var pair in new[] { new[] { "CACHE_DIR", "cache" }, new[] { "DATA_DIR", "data" }, new[] { "DLSS_PATH", "bin/dlss" }, new[] { "FSR_PATH", "bin/fsr" }, new[] { "SDL_PATH", "bin" } })
                psi.EnvironmentVariables["LARP_" + pair[0]] = Path.Combine(folder, pair[1].Replace('/', Path.DirectorySeparatorChar));
            psi.EnvironmentVariables["LARP_FRAME_RATE"] = fps;
            if (System.Text.RegularExpressions.Regex.IsMatch(resolution ?? "", @"^\d+x\d+$")) psi.EnvironmentVariables["LARP_RESOLUTION"] = resolution;
            psi.EnvironmentVariables["LARP_D3D12_DRED"] = dred;
            psi.EnvironmentVariables["LARP_CONTROLS"] = controls;
            psi.EnvironmentVariables["LARP_PROMPTS"] = prompts;
            psi.EnvironmentVariables["LARP_DS_TRIGGERS"] = triggers;
            return psi;
        }
        // Our overlay/trainer mod ships inside the launcher; the old edupode module is removed (we no longer use it).
        void InstallMenuMod(string dir)
        {
            try {
                string mods = Path.Combine(dir, "mods"); Directory.CreateDirectory(mods);
                string old = Path.Combine(mods, "victory_cheats.dll");
                if (File.Exists(old)) File.Delete(old);
                using (var s = typeof(LauncherForm).Assembly.GetManifestResourceStream("leonida_menu.dll"))
                {
                    if (s == null) return;
                    var ms = new MemoryStream(); s.CopyTo(ms);
                    string target = Path.Combine(mods, "leonida_menu.dll");
                    if (!File.Exists(target) || !File.ReadAllBytes(target).SequenceEqual(ms.ToArray())) File.WriteAllBytes(target, ms.ToArray());
                }
            } catch (Exception ex) { Log("Mod Leonida Menu : " + ex.Message); } // a locked file must never stop the game
        }
        void PlayLarp(string gameDir, string unusedLog)
        {
            if (!File.Exists(LarpExe)) throw new FileNotFoundException("LARP introuvable : " + LarpExe);
            if (LarpGet("frame_generation") != "off" && (LarpGet("upscaler") == "default" || LarpGet("upscaler") == "off"))
                LarpSet("frame_generation", "2x");
            string dir = LarpDir;
            InstallMenuMod(dir);
            Directory.CreateDirectory(Path.Combine(dir, "cache")); Directory.CreateDirectory(LarpLogs);
            string log = Path.Combine(LarpLogs, "play-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
            var psi = LarpStartInfo(dir, gameDir, LarpGet("console"), LarpGet("stream_budget"), LarpGet("frame_rate"), LarpGet("dred"), LarpGet("controls"), LarpGet("prompts"), LarpGet("ds_triggers"), larpResOverride ?? ReadSetting("larp_resolution"));
            string commandFile = Path.Combine(dir, "leonida-money-command.txt");
            File.WriteAllText(commandFile, ""); // Never replay a command from a previous session.
            psi.EnvironmentVariables["VICTORY_CHEATS_WATCH_FILE"] = commandFile;
            Log("LARP : " + dir + " · " + log);
            TelemetryStart(Path.GetFileNameWithoutExtension(log)); // mesures toutes les 5 s + machine au lancement (Telemetry.cs)
            try {
            using (var writer = new StreamWriter(log, false, new UTF8Encoding(false)))
            using (var process = new Process { StartInfo = psi })
            {
                object gate = new object();
                DataReceivedEventHandler write = (s, e) => { if (e.Data != null) lock (gate) writer.WriteLine(e.Data); };
                process.OutputDataReceived += write; process.ErrorDataReceived += write;
                process.Start(); gameProc = process; process.BeginOutputReadLine(); process.BeginErrorReadLine(); Busy(false);
                try { process.WaitForExit(); Log("LARP : code " + process.ExitCode + " · " + log); }
                finally { if (gameProc == process) gameProc = null; }
            }
            } finally { TelemetryStop(); }
            TelemetryFinish(log); // analyse du journal entier, écrite dans logs\mesures
        }
    }
}
