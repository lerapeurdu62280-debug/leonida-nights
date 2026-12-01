// Notre lanceur : le moteur « victory-amd » (github.com/eikkapine/victory-amd, GPL-3.0, d'eikkapine), le fork de
// VIctory réglé pour les Radeon RDNA2/3/4. Sa version publiée est dans C:\Games\VI\victory-amd ; ses réglages sont
// dans son victory.ini, que la page Jouer modifie, et son propre lanceur (VIctory.ps1 -NoGui) démarre le jeu avec.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.IO.Compression;
using System.Net;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        // Le 01/12/2026, victory-amd est devenu « jaxe » (github.com/eikkapine/jaxe) : jaxe.exe, jaxe.ps1, jaxe.ini.
        // Son dossier : C:\Games\VI\jaxe s'il y a un jaxe.exe, sinon C:\Games\VI\victory-amd (ancienne ou nouvelle version).
        string VamdDir { get { var j = Path.Combine(root, "jaxe"); return File.Exists(Path.Combine(j, "jaxe.exe")) ? j : Path.Combine(root, "victory-amd"); } }
        bool VamdJaxe { get { return File.Exists(Path.Combine(VamdDir, "jaxe.exe")); } }
        // Le nom du programme (et de son processus) et celui à montrer.
        string VamdExeName { get { return VamdJaxe ? "jaxe" : "victory"; } }
        string VamdLabel { get { return VamdJaxe ? "jaxe" : "victory-amd"; } }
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

        string VamdIni
        {
            get
            {
                if (!VamdJaxe) return Path.Combine(VamdDir, "victory.ini");
                // Comme jaxe.ps1 : les réglages de l'ancien nom passent une fois au nouveau (avant que VamdSet écrive jaxe.ini).
                var ini = Path.Combine(VamdDir, "jaxe.ini"); var old = Path.Combine(VamdDir, "victory.ini");
                try { if (!File.Exists(ini) && File.Exists(old)) File.Copy(old, ini); } catch (Exception) { }
                return ini;
            }
        }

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
            var script = Path.Combine(VamdDir, VamdJaxe ? "jaxe.ps1" : "VIctory.ps1");
            if (!File.Exists(script)) { Log(VamdLabel + T(" introuvable : ", " not found: ") + script); return; }
            VamdSet("GameDir", gameDir);
            var started = DateTime.Now;
            Log(T("Moteur ", "Engine ") + VamdLabel + " : " + VamdDir);
            var p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -NoGui")
                { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = VamdDir });
            p.WaitForExit();
            // Son script rend la main dès que victory.exe est lancé : on suit ce processus-là.
            var game = Process.GetProcessesByName(VamdExeName).Where(x => { try { return x.StartTime >= started.AddSeconds(-2); } catch (Exception) { return false; } }).FirstOrDefault();
            if (game == null) { Log(VamdLabel + T(" n'a pas démarré le jeu (voir ", " did not start the game (see ") + Path.Combine(VamdDir, "logs") + ")."); return; }
            Busy(false);
            game.WaitForExit();
            int code = 0; try { code = game.ExitCode; } catch (Exception) { }
            if (code != 0) SendReport("crash", VamdLabel + " : code " + code, true, false);
            Log(code == 0 ? T("Jeu fermé (", "Game closed (") + VamdLabel + ")." : string.Format(VamdLabel + T(" s'est arrêté avec le code {0}. Logs : {1}", " stopped with code {0}. Logs: {1}"), code, Path.Combine(VamdDir, "logs")));
        }
        // jaxe depuis sa release GitHub (eikkapine/jaxe) : dans C:\Games\VI\jaxe, en gardant ses réglages, son cache et
        // ses sauvegardes (mise à jour), avec ceux de l'ancien victory-amd la première fois. Le zip n'est installé que si
        // son SHA-256 est celui que la release annonce.
        bool installingJaxe;
        void InstallJaxe()
        {
            if (installingJaxe) { Log(T("jaxe se télécharge déjà.", "jaxe is already downloading.")); return; }
            if (busyNow || State() != GameState.None) { Log(T("Ferme d'abord le jeu (ou attends la fin de la préparation).", "Close the game first (or wait for the preparation to end).")); return; }
            var dest = Path.Combine(root, "jaxe");
            bool update = File.Exists(Path.Combine(dest, "jaxe.exe"));
            var ask = (update ? T("Mettre jaxe à jour avec la dernière version de github.com/eikkapine/jaxe ?\r\n\r\nTes réglages, ton cache de shaders et tes sauvegardes sont gardés.\r\n\r\n",
                                   "Update jaxe to the latest version from github.com/eikkapine/jaxe?\r\n\r\nYour settings, shader cache and saves are kept.\r\n\r\n")
                              : T("Télécharger jaxe (le nouveau nom de victory-amd, d'eikkapine) depuis github.com/eikkapine/jaxe dans " + dest + " ?\r\n\r\nEnviron 40 Mo. Tes réglages et tes sauvegardes de victory-amd sont repris s'il y en a. Ensuite, le lanceur prépare ses shaders (plusieurs minutes).\r\n\r\n",
                                  "Download jaxe (victory-amd's new name, by eikkapine) from github.com/eikkapine/jaxe into " + dest + "?\r\n\r\nAbout 40 MB. Your victory-amd settings and saves are carried over if there are any. Then the launcher prepares its shaders (several minutes).\r\n\r\n"))
                + T("⚠  Avertissement : jaxe est un projet de fans, non affilié à Rockstar Games. Il te faut ta propre copie du jeu. Rien n'est garanti : le jeu peut planter.",
                    "⚠  Warning: jaxe is a fan project, not affiliated with Rockstar Games. You need your own copy of the game. Nothing is guaranteed: the game may crash.");
            if (MessageBox.Show(this, ask, update ? T("Mettre jaxe à jour", "Update jaxe") : T("Installer jaxe", "Install jaxe"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            installingJaxe = true;
            Log(T("Téléchargement de jaxe depuis GitHub...", "Downloading jaxe from GitHub..."));
            new System.Threading.Thread(() => {
                string zip = null;
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                    string json;
                    using (var w = new WebClient())
                    {
                        w.Headers[HttpRequestHeader.UserAgent] = "Leonida-Nights";
                        w.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                        json = Encoding.UTF8.GetString(w.DownloadData("https://api.github.com/repos/eikkapine/jaxe/releases/latest"));
                    }
                    var rel = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json);
                    var tag = rel["tag_name"] as string ?? "?";
                    var asset = ((object[])rel["assets"]).Cast<Dictionary<string, object>>()
                        .FirstOrDefault(a => { var n = a["name"] as string ?? ""; return n.StartsWith("jaxe-") && n.EndsWith(".zip"); });
                    var url = asset == null ? null : asset["browser_download_url"] as string;
                    if (url == null || !url.StartsWith("https://github.com/eikkapine/jaxe/releases/download/")) throw new Exception(T("pas de zip jaxe dans la dernière release", "no jaxe zip in the latest release"));
                    // Le SHA-256 du zip : celui que GitHub calcule à l'envoi (« digest »), sinon celui que la release écrit
                    // (« **SHA256** `...` »). Sans aucun des deux, rien n'est installé.
                    object dg; var digest = asset.TryGetValue("digest", out dg) ? dg as string ?? "" : "";
                    var sha = digest.StartsWith("sha256:") ? digest.Substring(7) : Regex.Match(rel["body"] as string ?? "", "SHA256\\W+([0-9A-Fa-f]{64})").Groups[1].Value;
                    if (sha.Length != 64) throw new Exception(T("la release n'annonce pas de SHA-256 : refusé", "the release gives no SHA-256: refused"));
                    zip = Path.Combine(Path.GetTempPath(), "jaxe-" + tag + ".zip");
                    using (var w = new WebClient()) { w.Headers[HttpRequestHeader.UserAgent] = "Leonida-Nights"; w.DownloadFile(url, zip); }
                    if (!string.Equals(Sha256(zip), sha, StringComparison.OrdinalIgnoreCase)) throw new Exception(T("le zip ne correspond pas au SHA-256 annoncé : refusé", "the zip does not match the announced SHA-256: refused"));
                    var full = Path.GetFullPath(dest) + "\\";
                    using (var z = ZipFile.OpenRead(zip))
                        foreach (var e in z.Entries)
                        {
                            if (e.Name.Length == 0) continue;
                            var to = Path.GetFullPath(Path.Combine(dest, e.FullName.Replace('/', '\\')));
                            if (!to.StartsWith(full, StringComparison.OrdinalIgnoreCase)) continue; // jamais hors du dossier jaxe
                            Directory.CreateDirectory(Path.GetDirectoryName(to));
                            e.ExtractToFile(to, true);
                        }
                    // La première fois : les réglages et les sauvegardes de l'ancien victory-amd (copiés, jamais déplacés).
                    var old = Path.Combine(root, "victory-amd");
                    if (!File.Exists(Path.Combine(dest, "jaxe.ini")) && File.Exists(Path.Combine(old, "victory.ini"))) File.Copy(Path.Combine(old, "victory.ini"), Path.Combine(dest, "jaxe.ini"));
                    var oldSaves = Path.Combine(old, "data", TitleId, "saves"); var newSaves = Path.Combine(dest, "data", TitleId, "saves");
                    if (Directory.Exists(oldSaves) && !Directory.Exists(newSaves))
                        foreach (var f in Directory.GetFiles(oldSaves, "*", SearchOption.AllDirectories))
                        {
                            var to = newSaves + f.Substring(oldSaves.Length);
                            Directory.CreateDirectory(Path.GetDirectoryName(to));
                            File.Copy(f, to);
                        }
                    Log("jaxe " + tag + T(" est installé : préparation des shaders.", " is installed: preparing the shaders."));
                    Post(() => { Refresh2(); if (UseVamd) PrepareEngine(); });
                }
                catch (Exception e) { Log(T("jaxe non installé : ", "jaxe not installed: ") + e.Message); }
                finally { installingJaxe = false; try { if (zip != null) File.Delete(zip); } catch (Exception) { } Post(Refresh2); }
            }) { IsBackground = true }.Start();
        }
    }
}
