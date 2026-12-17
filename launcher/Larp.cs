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
        string LarpName { get { return UseVodka ? "VODKA" : hasNvidia ? "LARP" : "LARP AMD"; } }
        bool UseLarp { get { return EngineChoice == "larp"; } }
        // VODKA (skuza-oss/vodka, GPL-3.0) : version de LARP plus rapide, NVIDIA RTX seulement. Même chemin que LARP dans le
        // lanceur (toutes les options, le Garage, les rapports) ; son propre dossier (moteur, cache, journaux, mods),
        // mais les sauvegardes et réglages du jeu restent ceux du dossier LARP : on change de version sans perdre sa partie.
        // Depuis la 1.0.75 : VODKA est le moteur de toute carte NVIDIA, installé et mis à jour tout seul ; LARP reste pour AMD (et en secours
        // si VODKA n'a pas pu s'installer : réglage larp_build=larp, réessayé à chaque ouverture).
        bool UseVodka { get { return (hasNvidia && anyRtx && ReadSetting("larp_build") != "larp") || (VodkaRdnaPossible && ReadSetting("larp_build") == "vodka"); } }
        // Radeon (1.0.81) : VODKA 0.7.0 a un support Radeon expérimental (base vodka-rdna). Jamais par défaut : à choisir dans Réglages > Moteur,
        // LARP AMD reste le moteur de départ, le retour est en un clic. Mesuré sur RX 6600 : environ +20 à +40 % de FPS à dessins égaux.
        bool VodkaRdnaPossible { get { return hasRadeon && !hasNvidia; } } // VODKA : RTX seulement (une GTX garde LARP)
        string LarpHome { get { return ReadSetting("larp_dir") ?? Path.Combine(root, "larp"); } }
        string LarpDataDir { get { return Path.Combine(LarpHome, "data"); } }
        string LarpDir { get { return UseVodka ? Path.Combine(root, "vodka") : LarpHome; } }
        // Nom du processus du jeu : vodka.exe avec VODKA (NVIDIA RTX), larp.exe sinon. Les écrans « jeu en cours » et « arrêter le jeu » le cherchent par ce nom.
        string LarpProc { get { return UseVodka ? "vodka" : "larp"; } }
        string LarpExe { get { return Path.Combine(LarpDir, "bin", UseVodka ? "vodka.exe" : "larp.exe"); } }
        string LarpSettings { get { return Path.Combine(LarpDataDir, TitleId, "settings.ini"); } }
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
            if (!WriteSetting("larp_draws_v2", "1")) return;
            int n = LarpUndoLowDraws(LarpSettings);
            if (n > 0) Log(T("Ombres, herbe, arbres et petits objets remis aux valeurs du jeu (", "Shadows, grass, trees and small objects back to the game's values (") + n + T(" réglages) : l'allègement de la 1.0.40 ne réduisait pas les appels de dessin.", " settings): the 1.0.40 lightening did not cut draw calls."));
        }
        // 1.0.63 : l'ancien plan auto forçait 3000 Mo sur les cartes de 10 Go et plus (pertes de carte, #38 et #40) : retour une fois à l'automatique.
        void LarpStreamDefaultOnce()
        {
            if (!UseLarp || ReadSetting("larp_stream_v1") != null || LarpGameUp()) return;
            if (!WriteSetting("larp_stream_v1", "1")) return;
            if (LarpGet("stream_budget") != "3000") return;
            LarpSet("stream_budget", "default");
            Log(T("Budget de streaming remis en automatique : forcé à 3000 Mo, il faisait perdre la carte au jeu.", "Streaming budget back to automatic: forced to 3000 MB, it made the game lose the card."));
        }
        // Boutons LARP AMD / VODKA de l'accueil (Radeon) : change de moteur, puis règle tout seul d'après le matériel (calibrage automatique).
        void EngineSwitchHome(bool vodka)
        {
            if (!VodkaRdnaPossible || vodka == UseVodka) return;
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de changer de moteur.", "Close the game before changing engine.")); return; }
            if (vodka && !File.Exists(Path.Combine(LarpHome, "bin", "larp.exe")))
            {
                MessageBox.Show(this, T("VODKA reprend des composants de LARP AMD : installe d'abord LARP AMD (touche Entrée sur l'accueil), puis reviens choisir VODKA.", "VODKA takes components from LARP AMD: install LARP AMD first (Enter on the home page), then come back and pick VODKA."), "Leonida Nights");
                return;
            }
            VodkaUse(vodka);
            if (UseVodka != vodka) return; // refusé : le jeu tourne ou le moteur travaille
            if (vodka && !LarpInstalled && !busyNow) { WriteSetting("larp_build", "larp"); SaveSettings(); Log(T("VODKA non installé : retour à LARP AMD.", "VODKA not installed: back to LARP AMD.")); Refresh2(); if (leoPlay != null) leoPlay.Invalidate(); return; }
            LarpAutoApply();
        }
        // Applique sans question les réglages recommandés pour ce PC au moteur choisi (même plan que le configurateur matériel).
        void LarpAutoApply()
        {
            try
            {
                Directory.CreateDirectory(LarpDir);
                string summary; var plan = LarpAutoPlan(out summary);
                foreach (var p in plan) { try { LarpSet(p[0], p[1]); } catch (Exception ex) { Log("LARP " + p[0] + " : " + ex.Message); } }
                Log(T("Calibrage automatique pour ", "Automatic calibration for ") + LarpName + " : " + summary.Replace("\n", " · "));
            }
            catch (Exception ex) { Log("LARP : " + ex.Message); }
            Refresh2(); if (leoPlay != null) leoPlay.Invalidate();
        }
        // Jamais d'ouverture par association de fichier ni d'écriture depuis un lanceur en administrateur : le chemin est seulement indiqué.
        void LarpLaunchFileShow()
        {
            if (IsAdmin()) { Log(T("Lanceur en administrateur : ouvre toi-même ", "Launcher running as administrator: open yourself ") + LarpLaunchFile); return; }
            Process.Start(new ProcessStartInfo(LarpLaunchFile) { UseShellExecute = true });
        }
        // Le jeu s'arrête dans les 90 secondes avec un code d'erreur (et pas parce que le joueur l'a arrêté) : un fichier « last-launch.txt » dit
        // pourquoi (le code, sa raison probable, la machine, les dernières lignes du journal), et le lanceur propose de l'ouvrir. Reste sur le PC.
        string LarpLaunchFile { get { return Path.Combine(LarpDir, "diagnostic", "last-launch.txt"); } } // hors de logs\ : les rapports ne prennent jamais ce fichier
        void LarpLaunchDiagnostic(int code, TimeSpan ran, string log)
        {
            if (code == 0 || ran.TotalSeconds > 90 || stoppingGame || (DateTime.Now - lastStopAt).TotalSeconds < 180) return;
            try
            {
                string why = CrashHint(code) ?? T("Code inconnu : regarde les dernières lignes du journal plus bas.", "Unknown code: see the last log lines below.");
                string tail = "";
                try { var lines = ReadShared(log).Replace("\r", "").Split('\n'); tail = string.Join(Environment.NewLine, lines.Skip(Math.Max(0, lines.Length - 40)).ToArray()); } catch (Exception) { }
                var sb = new StringBuilder();
                sb.AppendLine("Leonida Nights " + Updater.Version + " · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine(T("Le jeu s'est arrêté au démarrage, après ", "The game stopped at start, after ") + ((int)ran.TotalSeconds) + " s.");
                sb.AppendLine(T("Moteur : ", "Engine: ") + LarpName + " " + LarpInstalledTag());
                sb.AppendLine(T("Code de sortie : ", "Exit code: ") + code + " (0x" + code.ToString("X8") + ")");
                sb.AppendLine(T("Raison probable : ", "Likely reason: ") + why);
                sb.AppendLine(T("Machine : ", "Machine: ") + gpuName + " · " + vramGb.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " " + T("Go", "GB") + " · RAM " + ramGb.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " " + T("Go", "GB") + " · " + T("pilote ", "driver ") + driverVersion);
                sb.AppendLine();
                sb.AppendLine(T("Dernières lignes du journal (nom d'utilisateur Windows masqué) :", "Last log lines (Windows user name hidden):"));
                sb.AppendLine(tail.Replace(Environment.UserName, "<utilisateur>"));
                bool admin = IsAdmin(); // pas d'écriture avec les droits administrateur dans un dossier modifiable
                if (!admin) { Directory.CreateDirectory(Path.GetDirectoryName(LarpLaunchFile)); File.WriteAllText(LarpLaunchFile, sb.ToString(), new UTF8Encoding(false)); }
                Log(T("Le jeu s'est arrêté au démarrage (code ", "The game stopped at start (code ") + code + "). " + why + (admin ? "" : " · " + LarpLaunchFile));
                string msg = T("Le jeu s'est arrêté au démarrage (code ", "The game stopped at start (code ") + code + ").\n\n" + why + "\n\n" + (admin ? "" : T("Un fichier de diagnostic est écrit sur ton PC, hors des journaux des rapports (rien n'est envoyé). L'ouvrir ?", "A diagnostic file is written on your PC, outside the report logs (nothing is sent). Open it?"));
                Post(() => { if (admin) MessageBox.Show(this, msg, "Leonida Nights", MessageBoxButtons.OK, MessageBoxIcon.Warning); else if (MessageBox.Show(this, msg, "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) LarpLaunchFileShow(); });
            }
            catch (Exception ex) { Log("Diagnostic : " + ex.Message); }
        }
        void LarpLaunchFileOpen()
        {
            if (File.Exists(LarpLaunchFile)) LarpLaunchFileShow();
            else Log(T("Aucun diagnostic de démarrage : le jeu ne s'est pas arrêté au lancement.", "No start-up diagnostic: the game has not stopped at launch."));
        }
        // Explique en une phrase les codes de sortie courants du jeu (null si le code est inconnu ou 0).
        string CrashHint(int code)
        {
            switch (code)
            {
                case -1073741819: return T("Plantage mémoire : ferme les surimpressions (Afterburner, ReShade, enregistreurs) et relance.", "Memory access crash: close overlays (Afterburner, ReShade, recorders) and retry.");
                case -1073740791: return T("Le pilote graphique a arrêté le jeu : mets le pilote à jour.", "The graphics driver stopped the game: update the driver.");
                case -2147483645: return T("Arrêt au démarrage ou sur un contrôle interne : essaie la console Series X dans les réglages.", "Stopped at start or on an internal check: try the Series X console in the settings.");
                case -2005270523: return T("La carte graphique a été réinitialisée (device removed) : mets le pilote à jour et retire tout surcadençage.", "The graphics card was reset (device removed): update the driver and remove any overclock.");
                case -2005270522: return T("La carte graphique s'est bloquée : mets le pilote à jour, retire tout surcadençage, baisse les réglages.", "The graphics card hung: update the driver, remove any overclock, lower the settings.");
                case -1073741515: return T("Un fichier nécessaire au jeu manque : vérifie l'installation du moteur.", "A file the game needs is missing: check the engine install.");
                default: return null;
            }
        }
        // Passe de LARP à VODKA (ou l'inverse) ; installe VODKA s'il manque.
        void VodkaUse(bool on, bool silent = false)
        {
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de changer de moteur.", "Close the game before changing engine.")); return; }
            if (on == UseVodka) return;
            string fromMods = Path.Combine(LarpDir, "mods");
            WriteSetting("larp_build", on ? "vodka" : "larp"); SaveSettings();
            // Le Garage garde l'argent et les 6 lieux dans le dossier mods du moteur : ils suivent le joueur d'un moteur à l'autre.
            try
            {
                string toMods = Path.Combine(LarpDir, "mods"); Directory.CreateDirectory(toMods);
                foreach (var f in new[] { "leonida-argent.txt", "leonida-lieux.txt" })
                    if (File.Exists(Path.Combine(fromMods, f))) File.Copy(Path.Combine(fromMods, f), Path.Combine(toMods, f), true);
            }
            catch (Exception ex) { Log("Garage : " + ex.Message); }
            larpNewAt = DateTime.MinValue; larpNewTag = null;
            Log(T("Moteur : ", "Engine: ") + LarpName + T(" (sauvegardes et réglages gardés).", " (saves and settings kept)."));
            if (on && !LarpInstalled) LarpInstall(silent);
            Refresh2(); if (leoPlay != null) leoPlay.Invalidate();
        }
        // VODKA sur Radeon : le zip de skuza (vodka.exe + shader-replace\, une partie de son dossier seulement) et, repris de LARP AMD
        // (déjà installé, signé AMD), DirectX 12, FSR et SDL3. Rien d'autre n'est téléchargé. Statique pour être testée sans fenêtre.
        internal static void VodkaRdnaPlace(string ex, string target, string runtimes, string tag)
        {
            if (!Directory.Exists(Path.Combine(runtimes, "D3D12")) || !Directory.Exists(Path.Combine(runtimes, "fsr")) || !File.Exists(Path.Combine(runtimes, "SDL3.dll")))
                throw new InvalidOperationException("Installe d'abord LARP AMD : VODKA lui reprend DirectX 12, FSR et SDL3. / Install LARP AMD first: VODKA takes DirectX 12, FSR and SDL3 from it.");
            string exe = Directory.GetFiles(ex, "vodka.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (exe == null) throw new InvalidOperationException("Le zip ne contient pas vodka.exe. / The zip has no vodka.exe.");
            string root = Path.GetDirectoryName(exe), bin = Path.Combine(target, "bin");
            Directory.CreateDirectory(bin);
            File.Copy(exe, Path.Combine(bin, "vodka.exe"), true);
            string rep = Path.Combine(root, "shader-replace"), repTo = Path.Combine(bin, "shader-replace");
            if (Directory.Exists(rep)) { if (Directory.Exists(repTo)) Directory.Delete(repTo, true); CopyTree(rep, repTo); }
            foreach (var d in new[] { "D3D12", "fsr" }) CopyTree(Path.Combine(runtimes, d), Path.Combine(bin, d));
            foreach (var f in new[] { "SDL3.dll", "msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll" })
                if (File.Exists(Path.Combine(runtimes, f))) File.Copy(Path.Combine(runtimes, f), Path.Combine(bin, f), true);
            File.WriteAllText(Path.Combine(target, "BUILD.txt"), tag + " (VODKA Radeon, skuza)\r\n");
        }
        // 1.0.68 : VODKA proposé une fois aux joueurs NVIDIA RTX (rapports RTX 3050 à ~15 FPS, carte à 100 %).
        // Mise à jour automatique : la version de VODKA installée suit celle du lanceur (VodkaTag), une tentative par ouverture.
        bool vodkaAutoTried;
        void VodkaAutoUpdate()
        {
            if (vodkaAutoTried || !hasNvidia || !anyRtx || !UseLarp || busyNow || State() != GameState.None || LarpGameUp()) return;
            if (UseVodka && LarpInstalled && LarpInstalledTag() == VodkaTag) return;
            vodkaAutoTried = true;
            Log(T("VODKA : installation ou mise à jour automatique (", "VODKA: automatic install or update (") + VodkaTag + ")");
            if (UseVodka) LarpInstall(true); else VodkaUse(true, true); // VodkaUse garde l'argent et les lieux du Garage
        }
        // Une fois VODKA installé à jour, l'ancien LARP (moteur, cache, copie de retour, fichiers d'aide) est supprimé : un seul moteur sur NVIDIA.
        // Les sauvegardes, réglages, mods et journaux (dossier LARP\data, mods, logs) restent : VODKA les partage.
        void LarpRemoveOld()
        {
            if (!UseVodka || !hasNvidia || busyNow || State() != GameState.None || LarpGameUp()) return; // Radeon : VODKA a besoin des composants de LARP AMD, on les garde
            string home = LarpHome;
            if (!File.Exists(Path.Combine(home, "bin", "larp.exe")) || !LarpInstalled || LarpInstalledTag() != VodkaTag) return;
            try
            {
                foreach (var d in new[] { "bin", "cache", "retour" }) { string p = Path.Combine(home, d); if (Directory.Exists(p)) Directory.Delete(p, true); }
                foreach (var f in Directory.GetFiles(home)) { string n = Path.GetFileName(f).ToLowerInvariant(); if (n.EndsWith(".cmd") || n.EndsWith(".md") || n == "license.txt" || n == "readme.txt" || n == "build.txt" || n == "controls.example.ini") File.Delete(f); }
                Log(T("Ancien moteur LARP supprimé (VODKA le remplace). Sauvegardes et réglages gardés.", "Old LARP engine removed (VODKA replaces it). Saves and settings kept."));
            }
            catch (Exception ex) { Log("LARP : " + ex.Message); }
        }
        // 1.0.69 : sous 40 vraies images/s, la génération d'images invente une image sur deux à partir d'images trop éloignées :
        // ce qui bouge vite se dédouble (Ludo, RX 6600 à ~22 FPS : le pare-chocs en double en conduisant). Coupée une fois après
        // une partie mesurée sous 40 ; le joueur peut la remettre, on ne la recoupe pas.
        void LarpFgLowOnce()
        {
            if (!UseLarp || ReadSetting("larp_fg_low_v1") != null || LarpGameUp() || LarpGet("frame_generation") == "off") return;
            var run = VeiRun(); if (run.Fps.Count < 5 || run.Avg >= 40) return;
            if (!WriteSetting("larp_fg_low_v1", "1")) return; SaveSettings();
            try { LarpSet("frame_generation", "off"); } catch (Exception ex) { Log("LARP frame_generation : " + ex.Message); return; }
            Log(string.Format(T("Génération d'images coupée : ta partie tournait à {0:0} vraies images/s, en dessous de 40 elle dédouble ce qui bouge vite. Tu peux la remettre dans les options.", "Frame generation off: your game ran at {0:0} real FPS; under 40 it doubles fast-moving things. You can turn it back on in the options."), run.Avg));
        }
        // 1.0.55 : génération d'images FSR activée une fois par défaut (le joueur peut la recouper ensuite).
        void LarpFgDefaultOnce()
        {
            if (!UseLarp || integratedOnly || ReadSetting("larp_fg_v1") != null || LarpGameUp() || !File.Exists(LarpSettings)) return;
            if (!WriteSetting("larp_fg_v1", "1")) return;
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
            // Budget automatique de LARP partout : forcé à 3000 Mo sur 12 Go (RTX 3060, rapports #38 et #40), le jeu voyait 4 millions de
            // chargements refusés et perdait la carte (0x887A0006) avec la mémoire à 70 % seulement.
            string stream = "default";
            // NVIDIA 8 Go ou moins (ex. RTX 3050 : budget réel ~7,2 Go, saturé avec « 1 level down ») : textures plus légères. AMD inchangé.
            if (hasNvidia && !hasRadeon && v <= 8) { tex = "2 levels down"; stream = "default"; } // LARP 1.3 : budget automatique (un budget trop bas laisse des textures manquantes et peut planter, 0x80000003)
            // DLSS sur GeForce RTX (la génération d'images DLSS seulement en RTX 40/50) ; FSR partout ailleurs.
            bool dlss = hasNvidia && anyRtx && !integratedOnly;
            // La dernière partie mesurée décide (sinon les seuls paliers ne changeraient jamais rien) : la génération d'images
            // n'aide qu'à partir de ~40 vraies images/s (en dessous : retard et flou, rapport de Ludo sur RX 6600 à 20 FPS).
            var run = VeiRun(); bool measured = run.Fps.Count >= 5;
            string fg = integratedOnly ? "off" : "2x";
            string[] modes = { "quality", "balanced", "performance", "ultra performance" }, texs = { "full", "1 level down", "2 levels down" };
            if (measured)
            {
                if (run.Avg < 40) fg = "off";
                if (run.MemAvg >= 95) tex = texs[Math.Min(2, Array.IndexOf(texs, tex) + 1)];
                else if (run.Avg < 30) mode = modes[Math.Min(2, Array.IndexOf(modes, mode) + 1)];
            }
            var plan = new List<string[]> {
                new[] { "console", console }, new[] { "upscaler", dlss ? "dlss" : "fsr" }, new[] { "upscaler_mode", mode },
                new[] { "frame_generator", dlss && rtx40 ? "dlss" : "fsr" }, new[] { "frame_generation", fg },
                new[] { "texture_detail", tex }, new[] { "stream_budget", stream }, new[] { "frame_rate", "60" }, new[] { "dred", "0" } };
            LarpApplyProfile(plan);
            if (fg == "off") plan.First(p => p[0] == "frame_generation")[1] = "off"; // la mesure passe avant les profils partagés
            summary = string.Format("{0} · {1:0} {2} · RAM {3:0} {2}", gpuName, v, T("Go", "GB"), ram)
                + (measured ? string.Format(System.Globalization.CultureInfo.CurrentCulture, T("\nDernière partie : {0:0.0} vraies images/s, mémoire de la carte {1:0} %", "\nLast game: {0:0.0} real FPS, card memory {1:0}%"), run.Avg, run.MemAvg)
                    + (fg == "off" && !integratedOnly ? T("\nGénération d'images coupée : sous 40 vraies images/s elle ajoute du retard et du flou.", "\nFrame generation off: under 40 real FPS it adds lag and blur.") : "")
                  : T("\nPas encore de partie mesurée : réglages d'après le matériel seul.", "\nNo game measured yet: settings from the hardware alone."));
            return plan;
        }

        // Montre ce qui va changer, applique après accord. force = depuis le bouton (toujours demander).
        void LarpAutoConfigure()
        {
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de configurer LARP.", "Close the game before configuring LARP.")); return; }
            string summary; var plan = LarpAutoPlan(out summary);
            var lines = new List<string>();
            foreach (var p in plan) { string now = LarpGet(p[0]); lines.Add(" · " + LarpFields.First(f => f[0] == p[0])[1] + " : " + now + (now == p[1] ? "" : "  →  " + p[1])); }
            bool same = plan.All(p => LarpGet(p[0]) == p[1]);
            var msg = T("Machine détectée : ", "Detected machine: ") + summary + "\n\n" + string.Join("\n", lines.ToArray())
                + "\n\n" + (same ? T("Ce sont déjà les meilleurs réglages pour ce PC : rien à changer.", "These are already the best settings for this PC: nothing to change.") : T("Appliquer ces réglages ?", "Apply these settings?"));
            if (same) { MessageBox.Show(this, msg, T("Configurateur matériel", "Hardware setup"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (MessageBox.Show(this, msg, T("Configurateur matériel", "Hardware setup"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            foreach (var p in plan) { try { LarpSet(p[0], p[1]); } catch (Exception ex) { Log("LARP " + p[0] + " : " + ex.Message); } }
            Log(T("Configurateur matériel : réglages appliqués pour ", "Hardware setup: settings applied for ") + summary);
            Refresh2(); if (leoPlay != null) leoPlay.Invalidate();
        }

        // ---------------------------------------------------------------- installation de LARP depuis GitHub
        // Installe LARP AMD (build larp-amd d'iceboerg00, version figée, miroir git.gtahub.st). Vérifie le SHA-256 figé, extrait, puis propose
        // de préparer les shaders (le jeu les construit au premier démarrage : 30 à 60 minutes, une seule fois).
        bool LarpInstalled { get { return File.Exists(LarpExe); } }

        void LarpInstall() { LarpInstall(false); }
        // silent : mise à jour automatique de VODKA, sans question ni fenêtre (le journal dit ce qui se passe).
        void LarpInstall(bool silent)
        {
            if (busyNow || State() != GameState.None) { Log(T("Le moteur travaille déjà : attends la fin.", "The engine is already working: wait for it to finish.")); return; }
            bool update = LarpInstalled;
            bool vodka = UseVodka, rdna = UseVodka && !hasNvidia; string nm = LarpName;
            if (!silent && MessageBox.Show(this, (rdna
                ? T("Installer VODKA 0.7.0 (essai sur Radeon, support expérimental, par skuza) dans :\n", "Install VODKA 0.7.0 (Radeon trial, experimental support, by skuza) into:\n") + LarpDir + "\n\n" + T("Environ 15 Mo, empreinte SHA-256 vérifiée. DirectX 12, FSR et SDL3 sont repris de LARP AMD (installé). Il a son propre cache : les shaders sont à reconstruire (environ 25 minutes, une fois). Tes sauvegardes et réglages sont ceux de LARP ; LARP AMD reste installé et tu peux y revenir à tout moment. Continuer ?", "About 15 MB, SHA-256 checked. DirectX 12, FSR and SDL3 are taken from LARP AMD (installed). It has its own cache: shaders are rebuilt (about 25 minutes, once). Your saves and settings are LARP's; LARP AMD stays installed and you can go back any time. Continue?")
                : vodka
                ? T("Installer ou mettre à jour VODKA (version de LARP plus rapide pour les cartes NVIDIA RTX, par skuza) dans :\n", "Install or update VODKA (a faster LARP for NVIDIA RTX cards, by skuza) into:\n") + LarpDir + "\n\n" + T("Le paquet contient aussi ses composants officiels (DirectX 12, DLSS, Streamline, FSR, SDL3), vérifiés par le lanceur. Il se mettra à jour tout seul. Tes sauvegardes et réglages sont les mêmes que ceux de LARP. Continuer ?", "The pack also holds its official parts (DirectX 12, DLSS, Streamline, FSR, SDL3), checked by the launcher. It updates itself. Your saves and settings are the same as LARP's. Continue?")
                : update
                ? T("LARP est déjà installé. Télécharger la dernière version et la mettre à la place ?\n\nTes sauvegardes, réglages, mods et le cache des shaders sont gardés (le cache est reconstruit si le traducteur a changé).", "LARP is already installed. Download the latest version and install it over?\n\nYour saves, settings, mods and the shader cache are kept (the cache is rebuilt if the translator changed).")
                : T("Télécharger et installer LARP (moteur LARP AMD, environ 130 Mo) dans :\n", "Download and install LARP (the LARP AMD engine, about 130 MB) into:\n") + LarpDir + "\n\n" + T("Continuer ?", "Continue?")) + LarpNewsText(),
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
                        say(nm + T(" : recherche de la dernière version…", ": looking for the latest version…"));
                        var found = rdna ? VodkaRdnaRelease() : vodka ? VodkaFindRelease(web) : LarpFindRelease(web, amdOnly, LarpChannel);
                        if (found == null) throw new InvalidOperationException(T("Aucune version trouvée pour cette carte : ", "No version found for this card: ") + nm);
                        string url = found.Url, name = found.Asset, shaUrl = found.SumsUrl;
                        Directory.CreateDirectory(tmp);
                        string zip = Path.Combine(tmp, name);
                        int last = -1;
                        web.DownloadProgressChanged += (s, e) => { int pct = e.ProgressPercentage / 10 * 10; if (pct != last) { last = pct; say(nm + " : " + name + " " + pct + " %"); } };
                        say(nm + T(" : téléchargement de ", ": downloading ") + name);
                        web.DownloadFileTaskAsync(new Uri(url), zip).Wait();
                        if (vodka)
                        {
                            string got;
                            using (var sha = System.Security.Cryptography.SHA256.Create()) using (var f = File.OpenRead(zip)) got = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                            if (got != (rdna ? VodkaRdnaSha : VodkaPackSha)) throw new InvalidOperationException(T("Le paquet VODKA téléchargé n'est pas celui attendu (SHA-256 différent) : réessaie.", "The downloaded VODKA pack is not the expected one (SHA-256 differs): try again."));
                        }
                        else if (amdOnly)
                        {
                            string got;
                            using (var sha = System.Security.Cryptography.SHA256.Create()) using (var f = File.OpenRead(zip)) got = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                            if (got != LarpAmdSha) throw new InvalidOperationException(T("Le paquet LARP AMD téléchargé n'est pas celui attendu (SHA-256 différent) : réessaie.", "The downloaded LARP AMD package is not the expected one (different SHA-256): try again."));
                        }
                        else if (shaUrl != null)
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
                        say(nm + T(" : extraction…", ": extracting…"));
                        string ex = Path.Combine(tmp, "x");
                        System.IO.Compression.ZipFile.ExtractToDirectory(zip, ex);
                        if (rdna) { VodkaRdnaPlace(ex, target, Path.Combine(LarpHome, "bin"), VodkaRdnaTag); version = name + " " + found.Tag; }
                        else {
                        string exeName = vodka ? "vodka.exe" : "larp.exe";
                        string src = Directory.GetFiles(ex, exeName, SearchOption.AllDirectories).Select(Path.GetDirectoryName).FirstOrDefault(d => Path.GetFileName(d) == "bin");
                        if (src == null) throw new InvalidOperationException(T("Le zip ne contient pas bin\\", "The zip has no bin\\") + exeName);
                        src = Path.GetDirectoryName(src);
                        Directory.CreateDirectory(target);
                        LarpKeepCurrent(); // retour arrière possible (Extras.cs)
                        // On garde ce qui est au joueur : sauvegardes, cache, options, commandes, mods, dossier du jeu.
                        var keep = new[] { "data", "cache", "mods", "logs", "options.ini", "controls.ini", "bindings.ini", "game-dir.txt" };
                        foreach (var file in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
                        {
                            string rel = file.Substring(src.Length).TrimStart('\\');
                            string top = rel.Split('\\')[0];
                            string dest = Path.Combine(target, rel);
                            if (keep.Contains(top, StringComparer.OrdinalIgnoreCase) && File.Exists(dest)) continue;
                            Directory.CreateDirectory(Path.GetDirectoryName(dest));
                            File.Copy(file, dest, true);
                        }
                        version = name + (vodka ? " " + found.Tag : "");
                        }
                    }
                }
                catch (Exception ex) { error = ex is AggregateException && ex.InnerException != null ? ex.InnerException.Message : ex.Message; }
                finally { try { Directory.Delete(tmp, true); } catch (Exception) { } try { if (busyNow) Busy(false); } catch (Exception) { } }
                Post(() => {
                    Refresh2(); if (leoPlay != null) leoPlay.Invalidate();
                    if (error != null) { if (vodka && !LarpInstalled) { WriteSetting("larp_build", "larp"); SaveSettings(); Log(T("Retour à LARP : VODKA n'a pas pu s'installer.", "Back to LARP: VODKA could not be installed.")); } Log(nm + T(" : installation impossible : ", ": install failed: ") + error); if (silent) return; MessageBox.Show(this, error, "Leonida Nights", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                    larpNewTag = null; larpNewAt = DateTime.Now; Log(nm + T(" installé : ", " installed: ") + version);
                    if (silent) return;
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
                var money = new Button { Text = "Garage (F7)…", AutoSize = true };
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
        // F7 et les anciens boutons « Argent » mènent à la page Garage de Veille.
        void MoneyMenu()
        {
            if (vei != null) VeiGo(7); else Log(T("Le garage est dans l'interface Veille (moteur LARP).", "The garage is in the Veille interface (LARP engine)."));
        }
        internal static ProcessStartInfo LarpStartInfo(string folder, string game, string console, string budget, string fps, string dred, string controls, string prompts, string triggers, string resolution = null, string data = null, bool vodka = false)
        {
            string exe = vodka ? "vodka.exe" : "larp.exe";
            if (console != "s" && console != "x") throw new ArgumentException("Console invalide.");
            ulong mb;
            if (budget != "default" && (!ulong.TryParse(budget, out mb) || mb == 0 || mb > 9999999)) throw new ArgumentException("Budget mémoire invalide.");
            if (!new[] { "30", "40", "60", "120", "240" }.Contains(fps)) throw new ArgumentException("Limite FPS invalide.");
            if (!File.Exists(Path.Combine(folder, "bin", exe))) throw new FileNotFoundException((vodka ? "VODKA" : "LARP") + " introuvable : choisis son dossier.");
            var title = Path.Combine(game, "game_scarlett_master.exe");
            if (!File.Exists(title)) throw new FileNotFoundException("Choisis le dossier contenant game_scarlett_master.exe.");
            var psi = new ProcessStartInfo(Path.Combine(folder, "bin", exe), "run \"" + title + "\" --execute --console series-" + console + (budget == "default" ? "" : " --stream-budget " + budget) + " -- -skipToIIS")
                { WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            foreach (var key in psi.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)).ToArray()) psi.EnvironmentVariables.Remove(key);
            foreach (var pair in new[] { new[] { "CACHE_DIR", "cache" }, new[] { "DATA_DIR", "data" }, new[] { "DLSS_PATH", "bin/dlss" }, new[] { "FSR_PATH", "bin/fsr" }, new[] { "SDL_PATH", "bin" } })
                psi.EnvironmentVariables["LARP_" + pair[0]] = Path.Combine(folder, pair[1].Replace('/', Path.DirectorySeparatorChar));
            if (data != null) psi.EnvironmentVariables["LARP_DATA_DIR"] = data; // sauvegardes partagées entre LARP et VODKA
            if (vodka)
            {
                // VODKA cherche ses mods à côté de vodka.exe (bin\mods) : on lui donne le dossier où le lanceur pose le mod Leonida Menu.
                psi.EnvironmentVariables["LARP_MODS_DIR"] = Path.Combine(folder, "mods");
                if (Directory.Exists(Path.Combine(folder, "bin", "streamline"))) psi.EnvironmentVariables["LARP_STREAMLINE_DIR"] = Path.Combine(folder, "bin", "streamline");
                string mfg = Path.Combine(folder, "bin", "mfg", "MFGUnlocker.dll"); // génération d'images DLSS sur RTX 20/30/40
                if (File.Exists(mfg)) psi.EnvironmentVariables["LARP_MFG_UNLOCKER"] = mfg;
            }
            psi.EnvironmentVariables["LARP_FRAME_RATE"] = fps;
            if (System.Text.RegularExpressions.Regex.IsMatch(resolution ?? "", @"^\d+x\d+$")) psi.EnvironmentVariables["LARP_RESOLUTION"] = resolution;
            psi.EnvironmentVariables["LARP_D3D12_DRED"] = dred;
            psi.EnvironmentVariables["LARP_CONTROLS"] = controls;
            psi.EnvironmentVariables["LARP_PROMPTS"] = prompts;
            psi.EnvironmentVariables["LARP_DS_TRIGGERS"] = triggers;
            return psi;
        }
        // Le mod Leonida Menu ne crée sa fenêtre qu'au premier appui sur la touche choisie (MenuKeyAsk) ; la page Garage
        // lui envoie aussi ses ordres. L'ancien module edupode est effacé.
        // La touche qui ouvre le menu dans le jeu : choisie une fois par le joueur, écrite dans mods\leonida-menu.ini (clé openkey = index).
        // Le même ordre que Settings.OPEN_VK du mod (D:\Logiciels_SOSINFOLUDO\Dev\LeonidaMenu\src\settings.rs).
        internal static readonly string[] MenuKeys = { "Insert", "Suppr", "Origine", "F9", "F10", "Pause" };
        int MenuKeyIndex() { int i; return int.TryParse(ReadSetting("menu_key2"), out i) && i >= 0 && i < MenuKeys.Length ? i : 0; }
        // force : le joueur vient de choisir dans le lanceur. Sinon la touche déjà dans le fichier gagne (changée dans le menu en jeu).
        // menu_key2 absent : l'ancienne liste (1.0.85) avait d'autres index, on repart de la valeur par défaut.
        void WriteMenuKeyIni(string mods, bool force)
        {
            try
            {
                string path = Path.Combine(mods, "leonida-menu.ini");
                var all = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();
                if (!force && ReadSetting("menu_key2") != null && all.Any(l => l.StartsWith("openkey="))) return;
                var lines = all.Where(l => !l.StartsWith("openkey=")).ToList();
                lines.Add("openkey=" + MenuKeyIndex());
                File.WriteAllLines(path, lines.ToArray());
            } catch (Exception ex) { Log("Touche du menu : " + ex.Message); }
        }
        // Boîte de choix : au premier lancement, puis depuis Réglages. Fermer par la croix garde la touche affichée.
        void MenuKeyAsk()
        {
            using (var f = new Form { Text = "Leonida Nights", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, ClientSize = new Size(440, 190), BackColor = Color.FromArgb(10, 24, 28), ForeColor = Color.FromArgb(232, 246, 244), Font = new Font("Segoe UI", 9.5f) })
            {
                var lab = new Label { Left = 22, Top = 18, Width = 396, Height = 84, Text = T("Choisis la touche qui ouvre le menu du jeu : véhicules, soins, argent, police, météo, sans repasser par le lanceur.\n\nElle sera prise en compte à la prochaine partie. Tu pourras la changer ici ou dans le menu lui-même.", "Pick the key that opens the in-game menu: vehicles, healing, money, police, weather, without going back to the launcher.\n\nIt applies from your next game. You can change it here or in the menu itself.") };
                var box = new ComboBox { Left = 22, Top = 112, Width = 190, DropDownStyle = ComboBoxStyle.DropDownList };
                box.Items.AddRange(MenuKeys); box.SelectedIndex = MenuKeyIndex();
                var ok = new Button { Text = "OK", Left = 318, Top = 140, Width = 100, Height = 30, DialogResult = DialogResult.OK };
                f.Controls.AddRange(new Control[] { lab, box, ok }); f.AcceptButton = ok;
                f.TopMost = true; f.Shown += (s, e) => f.Activate();
                f.ShowDialog(this);
                WriteSetting("menu_key2", box.SelectedIndex.ToString());
            }
            string dir = UseLarp ? LarpDir : null;
            if (dir != null && Directory.Exists(Path.Combine(dir, "mods"))) WriteMenuKeyIni(Path.Combine(dir, "mods"), true);
            Log(T("Touche du menu en jeu : ", "In-game menu key: ") + MenuKeys[MenuKeyIndex()]);
        }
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
                File.WriteAllText(Path.Combine(mods, "leonida-status.txt"), ""); // pas d'état d'une session précédente
                WriteMenuKeyIni(mods, false);
            } catch (Exception ex) { Log("Mod Leonida Menu : " + ex.Message); } // a locked file must never stop the game
        }
        // NVIDIA : le tas de shaders du pilote reste à 512 Mio par défaut, cause connue des pertes de carte 0x887A0005 (doc LARP,
        // rapport #38 : RTX 3060 perdue au bout de 1 min 40). LARP le règle avec « nv-profile --mb » en administrateur : on le
        // vérifie avant chaque partie et on le corrige une fois (2048 Mio dès 12 Go de mémoire carte, 1024 sinon).
        // Avant d'élever (UAC) vodka.exe : son SHA-256 doit être celui figé dans ce lanceur signé (VodkaExeSha, comme le paquet).
        // Le fichier reste ouvert en lecture seule (partage « lecture ») jusqu'à la fin de l'élévation : plus de remplacement entre le contrôle et le lancement.
        // Sans empreinte connue (LARP, mandy) : pas d'élévation. L'étape élevée ne part jamais de bin\ : voir NvProfileElevated (copie vérifiée, seule dans un dossier neuf).
        FileStream EngineGuard(string exe)
        {
            if (!UseVodka) { Log(T("Pas d'empreinte connue pour ce moteur : droits administrateur non demandés (VODKA les règle).", "No known fingerprint for this engine: administrator rights not requested (VODKA sets them).")); return null; }
            FileStream f = null;
            try
            {
                f = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read);
                string got; using (var sha = System.Security.Cryptography.SHA256.Create()) got = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                if (got == VodkaExeSha) return f;
                Log(T("vodka.exe n'est pas celui du paquet (empreinte différente) : droits administrateur refusés. Réinstalle VODKA depuis le lanceur.", "vodka.exe is not the one from the package (different fingerprint): administrator rights refused. Reinstall VODKA from the launcher."));
            }
            catch (Exception ex) { Log("vodka.exe : " + ex.Message); }
            if (f != null) f.Dispose();
            return null;
        }
        void LarpNvHeapFix()
        {
            if (!hasNvidia || ReadSetting("nv_heap_refused") == "1") return;
            string exe = LarpExe; // lu une seule fois : le même chemin pour le contrôle et pour l'élévation
            using (var guard = EngineGuard(exe)) { if (guard != null) NvHeapFixRun(exe, guard); }
        }
        // L'étape élevée (« vodka.exe nvprofile ») ne part jamais du dossier bin\, que l'utilisateur peut modifier : une copie de vodka.exe, relue
        // et vérifiée (SHA-256 figé), est posée seule dans un dossier neuf au nom imprévisible et tenue ouverte (ni écriture ni suppression) pendant la
        // demande de droits. Aucune DLL à côté d'elle, donc ni dxgi.dll (HDR) ni DLL plantée ne peuvent se charger avec les droits administrateur.
        int NvProfileElevated(FileStream original)
        {
            string dir = Path.Combine(Path.GetTempPath(), "leonida-nv-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(dir);
                string copy = Path.Combine(dir, "vodka.exe");
                original.Position = 0;
                using (var o = new FileStream(copy, FileMode.CreateNew, FileAccess.Write, FileShare.None)) original.CopyTo(o);
                using (var hold = new FileStream(copy, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    string got; using (var sha = System.Security.Cryptography.SHA256.Create()) got = BitConverter.ToString(sha.ComputeHash(hold)).Replace("-", "").ToLowerInvariant();
                    if (got != VodkaExeSha) { Log(T("Copie de vodka.exe invalide : droits administrateur refusés.", "Invalid vodka.exe copy: administrator rights refused.")); return 1; }
                    using (var p = Process.Start(new ProcessStartInfo(copy, "nvprofile") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = dir }))
                    { p.WaitForExit(30000); return p.HasExited ? p.ExitCode : 1; }
                }
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }
        void NvHeapFixRun(string exe, FileStream guard)
        {
            try
            {
                // VODKA : « nvprofile » sans réglage de taille ; code 0 posé, 2 = droits d'administrateur demandés, 3 = rien à faire.
                if (UseVodka)
                {
                    if (ReadSetting("vodka_nvprofile") == "1") return;
                    if (IsAdmin()) { int ra = NvProfileElevated(guard); if (ra == 0 || ra == 3) WriteSetting("vodka_nvprofile", "1"); return; } // déjà administrateur : jamais bin\vodka.exe, seulement la copie isolée
                    int rc;
                    using (var p = Process.Start(new ProcessStartInfo(exe, "nvprofile") { UseShellExecute = false, CreateNoWindow = true })) { p.WaitForExit(15000); rc = p.HasExited ? p.ExitCode : 1; }
                    if (rc == 2)
                    {
                        Log(T("Carte NVIDIA : réglage du tas de shaders du pilote pour VODKA (évite les pertes de carte). Windows demande l'autorisation une fois.", "NVIDIA card: setting the driver's shader heap for VODKA (avoids device losses). Windows asks for permission once."));
                        rc = NvProfileElevated(guard);
                    }
                    if (rc == 0 || rc == 3) WriteSetting("vodka_nvprofile", "1");
                    return;
                }
            }
            catch (System.ComponentModel.Win32Exception) { WriteSetting("nv_heap_refused", "1"); Log(T("Tas de shaders NVIDIA non réglé (autorisation refusée) : risque de pertes de carte.", "NVIDIA shader heap not set (permission refused): risk of device losses.")); }
            catch (Exception ex) { Log("nv-profile : " + ex.Message); }
        }
        // Lanceur en administrateur : le moteur démarre avec le jeton non élevé du bureau (Unelevated.cs) ; sa sortie va dans le journal via cmd.exe.
        int PlayUnelevated(ProcessStartInfo psi, string log)
        {
            Log(T("Lanceur en administrateur : le moteur démarre sans ces droits (jeton du bureau).", "Launcher running as administrator: the engine starts without those rights (desktop token)."));
            int pid = Unelevated.Start(Unelevated.CommandLine(psi, log), psi.WorkingDirectory, Unelevated.EnvBlock(psi.EnvironmentVariables));
            using (var process = Process.GetProcessById(pid))
            {
                gameProc = process; Busy(false);
                try { process.WaitForExit(); int code = process.ExitCode; Log("LARP : code " + code + " · " + log); string why = CrashHint(code); if (why != null) Log(why); return code; }
                finally { if (gameProc == process) gameProc = null; }
            }
        }
        void PlayLarp(string gameDir, string unusedLog)
        {
            bool pocket = PocketReady;
            if (!pocket && !File.Exists(LarpExe)) throw new FileNotFoundException("LARP introuvable : " + LarpExe);
            if (LarpGet("frame_generation") != "off" && (LarpGet("upscaler") == "default" || LarpGet("upscaler") == "off"))
                LarpSet("frame_generation", "2x");
            string dir = pocket ? PocketDir : LarpDir; // Pocket-iOS : son propre larp.exe, avec notre mod Garage dans Pocket-iOS\mods
            LarpNvHeapFix();
            InstallMenuMod(dir);
            Directory.CreateDirectory(Path.Combine(dir, "cache")); Directory.CreateDirectory(LarpLogs);
            string log = Path.Combine(LarpLogs, "play-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
            var psi = LarpStartInfo(dir, gameDir, LarpGet("console"), LarpGet("stream_budget"), LarpGet("frame_rate"), LarpGet("dred"), LarpGet("controls"), LarpGet("prompts"), LarpGet("ds_triggers"), larpResOverride ?? ReadSetting("larp_resolution"), LarpDataDir, UseVodka && !pocket);
            // Radeon : le shader du verre des voitures, activé par VODKA sur les RX 6000, est coupé (conseil de son README, partie stable avec).
            if (UseVodka && !hasNvidia && !pocket) psi.EnvironmentVariables["LARP_AMD_GLASS_PREPASS"] = "0";
            if (pocket) PocketBefore(psi, gameDir);
            Log("LARP : " + dir + " · " + log);
            TelemetryStart(Path.GetFileNameWithoutExtension(log)); // mesures toutes les 5 s + machine au lancement (Telemetry.cs)
            int code = 0; var startedAt = DateTime.Now;
            try {
            if (IsAdmin()) code = PlayUnelevated(psi, log); else
            using (var writer = new StreamWriter(log, false, new UTF8Encoding(false)))
            using (var process = new Process { StartInfo = psi })
            {
                object gate = new object();
                DataReceivedEventHandler write = (s, e) => { if (e.Data != null) lock (gate) writer.WriteLine(e.Data); };
                process.OutputDataReceived += write; process.ErrorDataReceived += write;
                process.Start(); gameProc = process; process.BeginOutputReadLine(); process.BeginErrorReadLine(); Busy(false);
                try { process.WaitForExit(); code = process.ExitCode; Log("LARP : code " + code + " · " + log); string why = CrashHint(code); if (why != null) Log(why); }
                finally { if (gameProc == process) gameProc = null; }
            }
            } finally { TelemetryStop(); if (pocket) PocketAfter(); }
            LarpLaunchDiagnostic(code, DateTime.Now - startedAt, log);
            TelemetryFinish(log); // analyse du journal entier, écrite dans logs\mesures
            Post(LarpFgLowOnce);
            // Envoi automatique après chaque partie (si le joueur l'a accepté) : un plantage part comme tel, sinon la partie
            // (matériel, réglages, FPS). Avant la 1.0.61, LARP n'envoyait jamais rien.
            string tail = ""; try { tail = ReadShared(log); tail = tail.Substring(Math.Max(0, tail.Length - 200000)); } catch (Exception) { }
            var crash = System.Text.RegularExpressions.Regex.Match(tail, @"unhandled exception (0x[0-9a-f]+) at ([^\s]+)");
            if (crash.Success || tail.Contains("BacktraceBreakpad"))
                SendReport("crash", "LARP : plantage du jeu" + (crash.Success ? " " + crash.Groups[1].Value + " à " + System.Text.RegularExpressions.Regex.Replace(crash.Groups[2].Value, @"larp-image-[0-9a-f]+\.dll", "jeu") : " (Breakpad, code " + code + ")"), true, false);
            else SendReport("hardware", "", true, false, false);
        }
    }
}
