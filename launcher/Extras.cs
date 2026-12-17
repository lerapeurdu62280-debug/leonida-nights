// Leonida Nights : les grandes nouveautés du moteur LARP, dans le menu Outils.
//   · retour à la version précédente de LARP (une copie est gardée à chaque mise à jour) ;
//   · historique des parties et comparaison avant/après (écrit à la fin de chaque partie) ;
//   · « Santé de ma partie » : verdict, courbe des FPS, historique, réglages conseillés en un clic ;
//   · essais automatiques : 3 ou 4 parties de 3 minutes avec des réglages différents, le meilleur est proposé ;
//   · réglages tirés des rapports envoyés par les joueurs (dépôt public du lanceur) ;
//   · rapport pour les développeurs de LARP (zip des journaux + page GitHub préremplie, rien ne part sans le joueur) ;
//   · assistant de premier lancement ;
//   · télécommande par téléphone sur le réseau local (désactivée par défaut, protégée par un code).
// Rien ne change dans les réglages ni sur le réseau sans l'accord du joueur.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        // ---------------------------------------------------------------- lecture d'une partie
        internal class LarpRun
        {
            public readonly List<double> Fps = new List<double>(), Mem = new List<double>();
            public double Avg { get { return Fps.Count > 0 ? Fps.Average() : 0; } }
            public double Low { get { if (Fps.Count == 0) return 0; var s = Fps.OrderBy(x => x).ToList(); return s[(int)(s.Count * 0.05)]; } }
            public double MemAvg { get { return Mem.Count > 0 ? Mem.Average() : 0; } }
            public double MemMax { get { return Mem.Count > 0 ? Mem.Max() : 0; } }
        }

        // Les relevés « en jeu » (plus de 1000 appels de dessin : sans menus ni chargements) d'un journal play-*.log.
        internal static LarpRun ParseRun(string text)
        {
            text = Regex.Replace(text ?? "", "\u001b\\[[0-9;]*m", "");
            var r = new LarpRun();
            foreach (Match m in Regex.Matches(text, @"(\d+(?:\.\d+)?) fps, [\d.]+ ms/frame .*?, (\d+) draws/frame"))
                if (int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) > 1000) r.Fps.Add(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture));
            foreach (Match m in Regex.Matches(text, @"own in use (\d+) MB of a budget of (\d+) MB"))
            {
                double b = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                if (b > 0) r.Mem.Add(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 100.0 / b);
            }
            return r;
        }

        string LarpNewestPlayLog()
        {
            try
            {
                var dir = new DirectoryInfo(LarpLogs);
                var f = dir.Exists ? dir.GetFiles("play-*.log").OrderByDescending(x => x.LastWriteTime).FirstOrDefault() : null;
                return f == null ? null : f.FullName;
            }
            catch (Exception) { return null; }
        }

        string LarpSettingsSignature()
        {
            return string.Join(" | ", new[] { "console", "upscaler", "upscaler_mode", "texture_detail", "stream_budget", "frame_generation" }.Select(k => k + "=" + LarpGet(k)).ToArray());
        }

        // ---------------------------------------------------------------- historique et avant/après
        string HistoryFile { get { return Path.Combine(root, "historique-larp.csv"); } }

        internal class HistRow { public string At, Tag, Settings; public double Avg, Low, Mem; public int N; }

        List<HistRow> HistoryRead()
        {
            var list = new List<HistRow>();
            try
            {
                if (!File.Exists(HistoryFile)) return list;
                foreach (var line in File.ReadAllLines(HistoryFile))
                {
                    var p = line.Split(';');
                    if (p.Length < 7) continue;
                    var h = new HistRow { At = p[0], Tag = p[1], Settings = p[6] };
                    if (!double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out h.Avg)) continue;
                    double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out h.Low);
                    double.TryParse(p[4], NumberStyles.Float, CultureInfo.InvariantCulture, out h.Mem);
                    int.TryParse(p[5], out h.N);
                    list.Add(h);
                }
            }
            catch (Exception) { }
            return list;
        }

        static string Delta(double before, double after)
        {
            if (before <= 0) return "";
            double pc = (after - before) * 100.0 / before;
            return string.Format(CultureInfo.InvariantCulture, " ({0}{1:0} %)", pc >= 0 ? "+" : "", pc);
        }

        // Ce qui a changé entre deux lignes d'historique : les réglages et la version du moteur.
        static string WhatChanged(HistRow a, HistRow b)
        {
            var parts = new List<string>();
            if (a.Tag != b.Tag) parts.Add("LARP " + a.Tag + " → " + b.Tag);
            var x = a.Settings.Split('|').Select(s => s.Trim()).ToArray(); var y = b.Settings.Split('|').Select(s => s.Trim()).ToArray();
            for (int i = 0; i < Math.Min(x.Length, y.Length); i++) if (x[i] != y[i]) parts.Add(x[i].Replace("=", " ") + " → " + y[i].Substring(y[i].IndexOf('=') + 1));
            return string.Join(", ", parts.ToArray());
        }

        // Fin de partie : une ligne d'historique, et le avant/après dans le journal du lanceur.
        void ExtrasAfterGame(string playLog)
        {
            try
            {
                var run = ParseRun(ReadShared(playLog));
                if (run.Fps.Count < 10) return;
                var prev = HistoryRead().LastOrDefault();
                var now = new HistRow { At = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), Tag = LarpInstalledTag(), Settings = LarpSettingsSignature(), Avg = run.Avg, Low = run.Low, Mem = run.MemAvg, N = run.Fps.Count };
                File.AppendAllText(HistoryFile, string.Format(CultureInfo.InvariantCulture, "{0};{1};{2:0.0};{3:0.0};{4:0};{5};{6}\r\n", now.At, now.Tag, now.Avg, now.Low, now.Mem, now.N, now.Settings), new UTF8Encoding(false));
                if (prev != null)
                {
                    string what = WhatChanged(prev, now);
                    Log(string.Format(CultureInfo.InvariantCulture, T("Avant/après : {0:0.0} → {1:0.0} FPS{2} · mémoire carte {3:0} % → {4:0} %", "Before/after: {0:0.0} → {1:0.0} FPS{2} · card memory {3:0}% → {4:0}%"), prev.Avg, now.Avg, Delta(prev.Avg, now.Avg), prev.Mem, now.Mem)
                        + (what.Length > 0 ? T(" · changé : ", " · changed: ") + what : T(" · mêmes réglages", " · same settings")));
                }
            }
            catch (Exception) { }
        }

        // ---------------------------------------------------------------- retour à la version précédente de LARP
        string LarpKeepDir { get { return Path.Combine(LarpDir, "retour"); } }

        static void CopyTree(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(from)) CopyTree(d, Path.Combine(to, Path.GetFileName(d)));
        }

        // Le moteur (bin\ et les petits fichiers à la racine) sans les données du joueur : data, cache, logs, mods, options.
        void LarpSnapshot(string dest)
        {
            if (Directory.Exists(dest)) Directory.Delete(dest, true);
            Directory.CreateDirectory(dest);
            string bin = Path.Combine(LarpDir, "bin");
            if (Directory.Exists(bin)) CopyTree(bin, Path.Combine(dest, "bin"));
            foreach (var f in Directory.GetFiles(LarpDir)) { string n = Path.GetFileName(f); if (n.Equals("options.ini", StringComparison.OrdinalIgnoreCase) || n.Equals("controls.ini", StringComparison.OrdinalIgnoreCase) || n.Equals("game-dir.txt", StringComparison.OrdinalIgnoreCase)) continue; File.Copy(f, Path.Combine(dest, n), true); }
            File.WriteAllText(Path.Combine(dest, "retour-tag.txt"), LarpInstalledTag());
        }

        // Appelé juste avant qu'une mise à jour n'écrase le moteur : la version actuelle est mise de côté.
        void LarpKeepCurrent()
        {
            try { if (LarpInstalled && LarpInstalledTag().Length > 0) LarpSnapshot(Path.Combine(LarpKeepDir, "version")); }
            catch (Exception ex) { Post(() => Log(T("Copie de l'ancienne version de LARP impossible : ", "Could not keep the old LARP version: ") + ex.Message)); }
        }

        string LarpKeptTag()
        {
            try { var f = Path.Combine(LarpKeepDir, "version", "retour-tag.txt"); return File.Exists(f) ? File.ReadAllText(f).Trim() : ""; }
            catch (Exception) { return ""; }
        }

        void LarpRestorePrevious()
        {
            string tag = LarpKeptTag();
            if (tag.Length == 0) { MessageBox.Show(this, T("Pas de version précédente gardée : elle l'est à chaque mise à jour de LARP.", "No previous version kept: one is kept at every LARP update."), "Leonida Nights"); return; }
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de changer de version de LARP.", "Close the game before changing the LARP version.")); return; }
            if (MessageBox.Show(this, string.Format(T("Revenir à LARP {0} (tu as {1}) ?\n\nTes sauvegardes, réglages et le cache des shaders ne bougent pas. La version actuelle est gardée : tu pourras y retourner de la même façon. Les mises à jour de LARP ne sont plus proposées tant que tu es sur cette version (canal « stable seulement » conseillé).\n\nLe premier démarrage reconstruit les pipelines une fois.", "Go back to LARP {0} (you have {1})?\n\nYour saves, settings and shader cache do not change. The current version is kept: you can return to it the same way.\n\nThe first start sets the pipelines up again once."), tag, LarpInstalledTag()),
                "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Busy(true);
            new System.Threading.Thread(() =>
            {
                string error = null;
                try
                {
                    string keep = Path.Combine(LarpKeepDir, "version"), swap = Path.Combine(LarpKeepDir, "echange");
                    LarpSnapshot(swap);
                    string oldBin = Path.Combine(LarpDir, "bin");
                    if (Directory.Exists(oldBin)) Directory.Delete(oldBin, true);
                    foreach (var f in Directory.GetFiles(keep)) { string n = Path.GetFileName(f); if (n != "retour-tag.txt") File.Copy(f, Path.Combine(LarpDir, n), true); }
                    CopyTree(Path.Combine(keep, "bin"), Path.Combine(LarpDir, "bin"));
                    Directory.Delete(keep, true);
                    Directory.Move(swap, keep);
                }
                catch (Exception ex) { error = ex.Message; }
                finally { try { if (busyNow) Busy(false); } catch (Exception) { } }
                Post(() => { Refresh2(); if (leoPlay != null) leoPlay.Invalidate(); Log(error != null ? T("Retour impossible : ", "Could not go back: ") + error : T("LARP est revenu à la version ", "LARP is back to version ") + LarpInstalledTag()); });
            }) { IsBackground = true }.Start();
        }

        // ---------------------------------------------------------------- Santé de ma partie
        sealed class GraphPanel : Panel
        {
            public List<double> Fps = new List<double>(), Mem = new List<double>();
            public GraphPanel() { DoubleBuffered = true; BackColor = Color.FromArgb(22, 22, 26); }
            static void Curve(Graphics g, List<double> v, double max, Rectangle r, Color c)
            {
                if (v.Count < 2 || max <= 0) return;
                var pts = new List<PointF>();
                for (int i = 0; i < v.Count; i++) pts.Add(new PointF(r.Left + (float)(r.Width * (double)i / (v.Count - 1)), r.Bottom - (float)(r.Height * Math.Min(1.0, v[i] / max))));
                using (var pen = new Pen(c, 2f)) g.DrawLines(pen, pts.ToArray());
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var r = new Rectangle(40, 12, Width - 56, Height - 30);
                double max = Math.Max(30, Fps.Count > 0 ? Math.Ceiling(Fps.Max() / 10) * 10 : 30);
                using (var font = new Font("Segoe UI", 8f)) using (var grid = new Pen(Color.FromArgb(55, 55, 62))) using (var dim = new SolidBrush(Color.FromArgb(150, 150, 160)))
                {
                    for (int i = 0; i <= 4; i++)
                    {
                        int y = r.Bottom - r.Height * i / 4;
                        g.DrawLine(grid, r.Left, y, r.Right, y);
                        g.DrawString((max * i / 4).ToString("0"), font, dim, 6, y - 8);
                    }
                    if (Fps.Count < 2) g.DrawString("Pas de mesure : lance une partie.", font, dim, r.Left + 10, r.Top + 10);
                    g.DrawString("FPS", font, new SolidBrush(Color.FromArgb(255, 170, 60)), r.Right - 90, r.Top - 2);
                    g.DrawString("mémoire carte", font, new SolidBrush(Color.FromArgb(110, 170, 255)), r.Right - 90, r.Top + 10);
                }
                Curve(g, Mem, 100, r, Color.FromArgb(110, 170, 255));
                Curve(g, Fps, max, r, Color.FromArgb(255, 170, 60));
            }
        }

        void LarpHealth()
        {
            string log = LarpNewestPlayLog();
            var run = log == null ? new LarpRun() : ParseRun(ReadShared(log));
            var sb = new StringBuilder();
            List<string[]> changes = new List<string[]>();
            if (run.Fps.Count < 5) sb.AppendLine(T("Pas assez de mesures dans la dernière partie (le jeu doit tourner en partie, pas au menu).", "Not enough measures in the last game (the game must be in a game, not at the menu)."));
            else
            {
                string why;
                changes = LarpTune(run.Avg, run.Low, run.MemAvg, out why);
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, T("Dernière partie : {0:0.0} FPS en moyenne · creux {1:0.0} FPS · mémoire de la carte {2:0} % (jusqu'à {3:0} %)", "Last game: {0:0.0} FPS on average · low {1:0.0} FPS · card memory {2:0}% (up to {3:0}%)"), run.Avg, run.Low, run.MemAvg, run.MemMax));
                sb.AppendLine(); sb.AppendLine(why);
                if (changes.Count > 0) { sb.AppendLine(); sb.AppendLine(T("Réglages conseillés :", "Suggested settings:")); foreach (var c in changes) sb.AppendLine(" · " + LarpFields.First(f => f[0] == c[0])[1] + " : " + LarpGet(c[0]) + "  →  " + c[1]); }
                try
                {
                    string ana = Path.Combine(MesuresDir, "analyse-" + Path.GetFileNameWithoutExtension(log).Replace("play-", "play-") + ".txt");
                    if (File.Exists(ana))
                    {
                        var hints = File.ReadAllLines(ana).Where(l => l.StartsWith("* ")).ToList();
                        if (hints.Count > 0) { sb.AppendLine(); sb.AppendLine(T("Indices du moteur :", "Engine hints:")); foreach (var h in hints) sb.AppendLine(" " + h); }
                    }
                }
                catch (Exception) { }
            }
            var hist = HistoryRead();
            if (hist.Count > 0)
            {
                sb.AppendLine(); sb.AppendLine(T("Historique (les plus récentes en bas) :", "History (newest last):"));
                for (int i = Math.Max(0, hist.Count - 8); i < hist.Count; i++)
                {
                    var h = hist[i]; string what = i > 0 ? WhatChanged(hist[i - 1], h) : "";
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, " {0} · {1:0.0} FPS{2} · carte {3:0} %{4}", h.At, h.Avg, i > 0 ? Delta(hist[i - 1].Avg, h.Avg) : "", h.Mem, what.Length > 0 ? " · " + what : ""));
                }
            }
            using (var form = new Form { Text = T("Santé de ma partie", "My game's health"), Width = 700, Height = 640, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false })
            {
                var graph = new GraphPanel { Location = new Point(12, 12), Size = new Size(660, 190), Fps = run.Fps, Mem = run.Mem };
                var box = new TextBox { Location = new Point(12, 212), Size = new Size(660, 332), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Text = sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n"), Font = new Font("Segoe UI", 9.5f) };
                var apply = new Button { Text = T("Appliquer les réglages conseillés", "Apply suggested settings"), Location = new Point(12, 556), Size = new Size(260, 32), Enabled = changes.Count > 0 };
                apply.Click += (s, e) => { if (LarpApplyChanges(changes)) form.Close(); };
                var close = new Button { Text = T("Fermer", "Close"), Location = new Point(572, 556), Size = new Size(100, 32), DialogResult = DialogResult.OK };
                form.Controls.AddRange(new Control[] { graph, box, apply, close });
                form.CancelButton = close;
                form.ShowDialog(this);
            }
        }

        bool LarpApplyChanges(List<string[]> changes)
        {
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de changer les réglages.", "Close the game before changing the settings.")); return false; }
            foreach (var c in changes) { try { LarpSet(c[0], c[1]); } catch (Exception ex) { Log("LARP " + c[0] + " : " + ex.Message); } }
            Log(T("Réglages appliqués.", "Settings applied.")); Refresh2(); if (leoPlay != null) leoPlay.Invalidate();
            return true;
        }

        // ---------------------------------------------------------------- essais automatiques
        bool essaiOn;
        int essaiIdx;
        List<string[][]> essaiList = new List<string[][]>();
        List<double[]> essaiResults = new List<double[]>();
        string[][] essaiOrig;

        static int EssaiStep(string[] order, string v) { int i = Array.IndexOf(order, v); return i < 0 ? 0 : i; }

        void LarpEssaiStart()
        {
            if (!UseLarp || !LarpInstalled) { Log(T("Installe LARP d'abord.", "Install LARP first.")); return; }
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de lancer les essais.", "Close the game before starting the trials.")); return; }
            if (!playButton.Enabled) { Log(T("Choisis d'abord le dossier du jeu : le bouton Jouer doit être prêt.", "Choose the game folder first: the Play button must be ready.")); return; }
            string[] tex = { "full", "1 level down", "2 levels down" }, mode = { "quality", "balanced", "performance", "ultra performance" };
            string curTex = LarpGet("texture_detail"), curMode = LarpGet("upscaler_mode"), up = LarpGet("upscaler");
            int ti = EssaiStep(tex, curTex), mi = EssaiStep(mode, curMode);
            bool canMode = up != "default" && up != "off" && mi < 2, canTex = ti < 2;
            var list = new List<string[][]> { new string[0][] };
            if (canTex) list.Add(new[] { new[] { "texture_detail", tex[ti + 1] } });
            if (canMode) list.Add(new[] { new[] { "upscaler_mode", mode[mi + 1] } });
            if (canTex && canMode) list.Add(new[] { new[] { "texture_detail", tex[ti + 1] }, new[] { "upscaler_mode", mode[mi + 1] } });
            if (list.Count < 2) { MessageBox.Show(this, T("Tes réglages sont déjà au plus bas : il n'y a rien à essayer.", "Your settings are already at the lowest: nothing to try."), "Leonida Nights"); return; }
            if (MessageBox.Show(this, string.Format(T("{0} essais de 3 minutes chacun (1 minute de chauffe, 2 minutes mesurées), avec des réglages différents :\n\n{1}\n\nÀ chaque essai le jeu se relance : recharge ta partie et joue au même endroit, de la même façon.\nÀ la fin, Leonida Nights te propose le meilleur réglage. Tes réglages d'avant sont remis si tu ne valides pas ou si le jeu se ferme avant la fin.\n\nCommencer ?",
                "{0} trials of 3 minutes each (1 minute warm-up, 2 minutes measured), with different settings:\n\n{1}\n\nThe game restarts for each trial: load your game and play at the same place, the same way.\nAt the end Leonida Nights suggests the best setting. Your previous settings are put back if you do not confirm or if the game closes early.\n\nStart?"),
                list.Count, string.Join("\n", list.Select((c, i) => " " + (i + 1) + ". " + EssaiName(c)).ToArray())), T("Essais automatiques", "Automatic trials"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            essaiOrig = new[] { new[] { "texture_detail", curTex }, new[] { "upscaler_mode", curMode } };
            essaiList = list; essaiResults.Clear(); essaiIdx = 0; essaiOn = true;
            EssaiRun();
        }

        string EssaiName(string[][] c)
        {
            return c.Length == 0 ? T("Tes réglages actuels", "Your current settings") : string.Join(" + ", c.Select(x => LarpFields.First(f => f[0] == x[0])[1] + " " + x[1]).ToArray());
        }

        void EssaiRun()
        {
            try
            {
                foreach (var o in essaiOrig) LarpSet(o[0], o[1]);
                foreach (var c in essaiList[essaiIdx]) LarpSet(c[0], c[1]);
            }
            catch (Exception ex) { Log("Essais : " + ex.Message); EssaiAbort(); return; }
            Log(string.Format(T("Essai {0}/{1} : {2}", "Trial {0}/{1}: {2}"), essaiIdx + 1, essaiList.Count, EssaiName(essaiList[essaiIdx])));
            testOn = true; testFirst = DateTime.MinValue; testFps.Clear(); testMem.Clear();
            Play();
        }

        void EssaiRestore()
        {
            if (essaiOrig == null) return;
            foreach (var o in essaiOrig) { try { LarpSet(o[0], o[1]); } catch (Exception) { } }
            Refresh2(); if (leoPlay != null) leoPlay.Invalidate();
        }

        void EssaiAbort()
        {
            if (!essaiOn) return;
            essaiOn = false; testOn = false;
            EssaiRestore();
            Log(T("Essais automatiques interrompus : tes réglages d'avant sont remis.", "Automatic trials stopped: your previous settings are back."));
        }

        // Une mesure de 3 minutes est finie (TestFeed) : on garde le résultat et on passe à l'essai suivant, ou on conclut.
        void EssaiReport()
        {
            if (testFps.Count < 5) { Log(T("Essais : pas assez de mesures (le jeu doit tourner en partie, pas au menu).", "Trials: not enough measures (the game must be in a game, not at the menu).")); EssaiAbort(); return; }
            var sorted = testFps.OrderBy(x => x).ToList();
            essaiResults.Add(new[] { testFps.Average(), sorted[(int)(sorted.Count * 0.05)], testMem.Count > 0 ? testMem.Average() : 0 });
            essaiIdx++;
            stopNoAsk = true; StopGameCleanly(); stopNoAsk = false;
            new System.Threading.Thread(() =>
            {
                var until = DateTime.Now.AddSeconds(60);
                while (DateTime.Now < until && (State() != GameState.None || stoppingGame)) System.Threading.Thread.Sleep(500);
                Post(() => { if (!essaiOn) return; if (essaiIdx < essaiList.Count) EssaiRun(); else EssaiFinish(); });
            }) { IsBackground = true }.Start();
        }

        void EssaiFinish()
        {
            essaiOn = false;
            // Le meilleur : moyenne et creux ensemble ; une mémoire de carte pleine (95 % ou plus) coûte des points. Les réglages actuels gardent la place s'ils sont à moins de 5 % du meilleur.
            Func<double[], double> score = r => 0.5 * r[0] + 0.5 * r[1] - (r[2] >= 95 ? 3 : 0);
            int best = 0;
            for (int i = 1; i < essaiResults.Count; i++) if (score(essaiResults[i]) > score(essaiResults[best])) best = i;
            if (best != 0 && score(essaiResults[best]) < score(essaiResults[0]) * 1.05) best = 0;
            var sb = new StringBuilder();
            for (int i = 0; i < essaiResults.Count; i++)
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0} {1} : {2:0.0} FPS · creux {3:0.0} · carte {4:0} %", i == best ? "★" : " ", EssaiName(essaiList[i]), essaiResults[i][0], essaiResults[i][1], essaiResults[i][2]));
            string msg = sb.ToString() + "\n" + (best == 0 ? T("Tes réglages actuels sont les meilleurs de ceux essayés : rien à changer.", "Your current settings are the best of those tried: nothing to change.")
                : string.Format(T("Meilleur : {0}.\n\nL'appliquer ?", "Best: {0}.\n\nApply it?"), EssaiName(essaiList[best])));
            Log(T("Essais automatiques terminés.", "Automatic trials finished."));
            bool apply = best != 0 && MessageBox.Show(this, msg, T("Essais automatiques", "Automatic trials"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
            if (best == 0) MessageBox.Show(this, msg, T("Essais automatiques", "Automatic trials"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            EssaiRestore();
            if (apply) LarpApplyChanges(essaiList[best].ToList());
        }

        // ---------------------------------------------------------------- réglages tirés des rapports des joueurs
        static string GpuKey(string name)
        {
            var m = Regex.Match(name ?? "", @"(RTX|GTX|RX|ARC)\s*[A-Z]?\s*(\d{3,4})\s*(TI|XT|XTX|SUPER)?", RegexOptions.IgnoreCase);
            return m.Success ? (m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value).ToUpperInvariant() : "";
        }

        internal class CommunityRow { public string Gpu, Mode, Tex, FrameGen, Engine; public double Fps, Mem; }

        // Un rapport « [matériel] » du lanceur : carte, moteur, FPS en jeu, mémoire de la carte, réglages du jeu.
        internal static CommunityRow ParseReport(string body)
        {
            if (string.IsNullOrEmpty(body)) return null;
            var g = Regex.Match(body, @"GPU: (.+?)\s+\(\d+ GB\)");
            var play = body.IndexOf("-- En jeu", StringComparison.Ordinal);
            if (!g.Success || play < 0) return null;
            string tail = body.Substring(play);
            var f = Regex.Match(tail, @"FPS : moyenne ([\d.]+)");
            if (!f.Success) return null;
            var r = new CommunityRow { Gpu = g.Groups[1].Value, Fps = double.Parse(f.Groups[1].Value, CultureInfo.InvariantCulture) };
            var m = Regex.Match(tail, @"Mémoire propre de la carte : moyenne (\d+) %"); if (m.Success) r.Mem = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            m = Regex.Match(body, @"(?m)^upscaler_mode = (.+?)\s*$"); r.Mode = m.Success ? m.Groups[1].Value : null;
            m = Regex.Match(body, @"(?m)^texture_detail = (.+?)\s*$"); r.Tex = m.Success ? m.Groups[1].Value : null;
            m = Regex.Match(body, @"(?m)^frame_generation = (.+?)\s*$"); r.FrameGen = m.Success ? m.Groups[1].Value : null;
            m = Regex.Match(body, @"Engine: (.+?)\s+preset"); r.Engine = m.Success ? m.Groups[1].Value : "";
            return r;
        }

        void LarpCommunity()
        {
            string key = GpuKey(gpuName);
            if (key.Length == 0) { MessageBox.Show(this, T("Je ne reconnais pas le modèle de ta carte : pas de comparaison possible.", "I do not recognise your card model: no comparison possible."), "Leonida Nights"); return; }
            Log(T("Rapports : lecture des rapports des joueurs…", "Reports: reading the players' reports…"));
            new System.Threading.Thread(() =>
            {
                var rows = new List<CommunityRow>(); string error = null;
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                    using (var web = new WebClient())
                    {
                        web.Headers["User-Agent"] = "Leonida-Nights-launcher"; web.Encoding = Encoding.UTF8;
                        for (int page = 1; page <= 3; page++)
                        {
                            var items = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(web.DownloadString("https://api.github.com/repos/lerapeurdu62280-debug/leonida-nights/issues?state=all&per_page=100&page=" + page + "&labels=mat%C3%A9riel")) as object[];
                            if (items == null || items.Length == 0) break;
                            foreach (Dictionary<string, object> it in items)
                            {
                                var row = ParseReport(it.ContainsKey("body") ? it["body"] as string : null);
                                if (row != null && GpuKey(row.Gpu) == key && row.Mode != null && row.Tex != null) rows.Add(row);
                            }
                            if (items.Length < 100) break;
                        }
                    }
                }
                catch (Exception ex) { error = ex.Message; }
                Post(() => LarpCommunityShow(rows, error));
            }) { IsBackground = true }.Start();
        }

        void LarpCommunityShow(List<CommunityRow> rows, string error)
        {
            if (error != null) { MessageBox.Show(this, T("Lecture des rapports impossible : ", "Could not read the reports: ") + error, "Leonida Nights"); return; }
            rows = rows.Where(r => r.Mem <= 97).ToList();
            if (rows.Count == 0) { MessageBox.Show(this, T("Aucun rapport utilisable pour ta carte pour l'instant (il faut une partie mesurée sans mémoire de carte saturée). Plus il y en a, meilleur sera le conseil.", "No usable report for your card yet (a measured game without a full card memory is needed). The more there are, the better the advice."), "Leonida Nights"); return; }
            var best = rows.OrderByDescending(r => r.Fps).First();
            var ch = new List<string[]>();
            string[] valid;
            valid = LarpFields.First(f => f[0] == "upscaler_mode").Skip(3).ToArray(); if (best.Mode != null && valid.Contains(best.Mode) && best.Mode != LarpGet("upscaler_mode")) ch.Add(new[] { "upscaler_mode", best.Mode });
            valid = LarpFields.First(f => f[0] == "texture_detail").Skip(3).ToArray(); if (best.Tex != null && valid.Contains(best.Tex) && best.Tex != LarpGet("texture_detail")) ch.Add(new[] { "texture_detail", best.Tex });
            string msg = string.Format(CultureInfo.InvariantCulture, T("{0} rapport(s) de joueurs avec une carte comme la tienne ({1}).\nLe meilleur : {2:0.0} FPS, mémoire de la carte {3:0} %, mode {4}, textures {5}.\n", "{0} report(s) from players with a card like yours ({1}).\nThe best: {2:0.0} FPS, card memory {3:0}%, mode {4}, textures {5}.\n"), rows.Count, GpuKey(gpuName), best.Fps, best.Mem, best.Mode, best.Tex)
                + (rows.Count < 3 ? "\n" + T("Peu de rapports : à prendre comme une piste, pas comme une preuve.", "Few reports: take it as a lead, not as proof.") + "\n" : "");
            if (ch.Count == 0) { MessageBox.Show(this, msg + "\n" + T("Tes réglages sont déjà ceux du meilleur rapport.", "Your settings are already those of the best report."), T("Réglages des rapports", "Settings from reports"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            msg += "\n" + string.Join("\n", ch.Select(c => " · " + LarpFields.First(f => f[0] == c[0])[1] + " : " + LarpGet(c[0]) + "  →  " + c[1]).ToArray()) + "\n\n" + T("Appliquer ces réglages ?", "Apply these settings?");
            if (MessageBox.Show(this, msg, T("Réglages des rapports", "Settings from reports"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) LarpApplyChanges(ch);
        }

        // ---------------------------------------------------------------- rapport pour les développeurs de LARP
        void LarpDevReport()
        {
            if (!LarpInstalled) { Log(T("Installe LARP d'abord.", "Install LARP first.")); return; }
            if (IsAdmin()) { Log(T("Rapport impossible en administrateur : relance le lanceur normalement.", "Report impossible as administrator: restart the launcher normally.")); return; }
            if (MessageBox.Show(this, T("Préparer un rapport pour Leonida Nights (github.com/lerapeurdu62280-debug/leonida-nights) ?\n\n1. LARP fabrique un zip de ses journaux et réglages, posé sur ton Bureau : relis-le avant de le partager (il peut contenir ton nom d'utilisateur Windows).\n2. Ton navigateur ouvre une page de rapport déjà remplie (carte, mémoire, version, FPS). Rien n'est envoyé : c'est toi qui publies, et tu joins le zip.\n\nContinuer ?",
                "Prepare a report for Leonida Nights (github.com/lerapeurdu62280-debug/leonida-nights)?\n\n1. LARP builds a zip of its logs and settings, put on your Desktop: read it before sharing (it may contain your Windows user name).\n2. Your browser opens a report page already filled in (card, memory, version, FPS). Nothing is sent: you publish it, and attach the zip.\n\nContinue?"),
                T("Rapport pour LARP", "Report for LARP"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            var run = LarpNewestPlayLog() == null ? new LarpRun() : ParseRun(ReadShared(LarpNewestPlayLog()));
            string tag = LarpInstalledTag(), desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            new System.Threading.Thread(() =>
            {
                string zip = null, error = null;
                try
                {
                    var before = DateTime.Now.AddSeconds(-5);
                    var psi = new ProcessStartInfo(LarpExe, "zip-logs") { WorkingDirectory = LarpDir, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                    string output;
                    using (var p = Process.Start(psi)) { output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd(); p.WaitForExit(60000); }
                    var m = Regex.Match(output, @"[A-Za-z]:\\[^\r\n""]+?\.zip");
                    string found = m.Success && File.Exists(m.Value) ? m.Value : Directory.GetFiles(LarpDir, "*.zip", SearchOption.AllDirectories).Where(f => File.GetLastWriteTime(f) >= before).OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
                    if (found == null) throw new FileNotFoundException(T("LARP n'a pas indiqué où il a écrit le zip.", "LARP did not say where it wrote the zip."));
                    zip = Path.Combine(desktop, "LARP-logs-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".zip");
                    File.Copy(found, zip, true);
                }
                catch (Exception ex) { error = ex.Message; }
                Post(() =>
                {
                    if (error != null) { MessageBox.Show(this, error, "Leonida Nights"); return; }
                    string body = string.Format(CultureInfo.InvariantCulture, "LARP {0} (via Leonida Nights {1})\nCarte : {2} ({3:0} Go) · RAM {4:0} Go\nDernière partie : {5:0.0} FPS en moyenne, creux {6:0.0}, mémoire de la carte {7:0} %\nRéglages : {8}\n\n(Décris ici le problème. Le zip des journaux est à joindre.)", tag, Updater.Version, gpuName, vramGb, ramGb, run.Avg, run.Low, run.MemAvg, LarpSettingsSignature());
                    Process.Start(new ProcessStartInfo("https://github.com/lerapeurdu62280-debug/leonida-nights/issues/new?title=" + Uri.EscapeDataString("[" + GpuKey(gpuName) + "] ") + "&body=" + Uri.EscapeDataString(body)) { UseShellExecute = true });
                    Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + zip + "\"") { UseShellExecute = true });
                    Log(T("Rapport LARP : zip sur le Bureau, page GitHub ouverte (rien n'est envoyé).", "LARP report: zip on the Desktop, GitHub page open (nothing is sent)."));
                });
            }) { IsBackground = true }.Start();
        }

        // ---------------------------------------------------------------- assistant de premier lancement
        bool wizardRun;

        void LarpWizard()
        {
            if (!UseLarp) { Log(T("L'assistant sert au moteur LARP : choisis-le d'abord.", "The assistant is for the LARP engine: pick it first.")); return; }
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de lancer l'assistant.", "Close the game before starting the assistant.")); return; }
            WriteSetting("wizard_done", "1");
            string steps = LarpInstalled
                ? T("1. Régler LARP pour ce PC.\n2. Préparer les shaders si le cache est vide.", "1. Tune LARP for this PC.\n2. Prepare the shaders if the cache is empty.")
                : T("1. Télécharger et installer LARP (environ 130 Mo).\n2. Le régler pour ce PC.\n3. Préparer les shaders (30 à 60 minutes, une seule fois).", "1. Download and install LARP (about 130 MB).\n2. Tune it for this PC.\n3. Prepare the shaders (30 to 60 minutes, once).");
            string summary; LarpAutoPlan(out summary);
            if (MessageBox.Show(this, T("Assistant de premier lancement.\n\nMachine détectée : ", "First-start assistant.\n\nDetected machine: ") + summary + "\n\n" + steps + T("\n\nChaque étape demande ton accord. Commencer ?", "\n\nEach step asks for your approval. Start?"), "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            if (!LarpInstalled) { wizardRun = true; LarpInstall(); return; }
            LarpWizardNext();
        }

        // Après l'installation (ou tout de suite si LARP est là) : réglages, puis shaders.
        void LarpWizardNext()
        {
            wizardRun = false;
            LarpAutoConfigure();
            if (LarpShaderCount() < 1000 && playButton.Enabled) PipelinePrepStart();
        }

        // ---------------------------------------------------------------- télécommande par téléphone
        TcpListener remoteListener;
        System.Threading.Thread remoteThread;
        const int RemotePort = 8765;

        string RemoteToken()
        {
            string t = ReadSetting("remote_token");
            // 128 bits tirés d'un générateur cryptographique ; les anciens codes de 48 bits (graine de 32 bits) sont remplacés.
            // Version 2 : les codes d'avant sont partis dans des rapports publics (1.0.100 et avant) : tous sont remplacés une fois.
            if (string.IsNullOrEmpty(t) || t.Length < 32 || ReadSetting("remote_token_v") != "2") t = RemoteRegenerate();
            return t;
        }

        string RemoteRegenerate()
        {
            var b = new byte[16]; using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(b);
            string t = BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
            WriteSetting("remote_token", t); WriteSetting("remote_token_v", "2"); SaveSettings();
            return t;
        }

        string RemoteAddress()
        {
            string ip = Dns.GetHostEntry(Dns.GetHostName()).AddressList.Where(a => a.AddressFamily == AddressFamily.InterNetwork && !a.ToString().StartsWith("169.254")).Select(a => a.ToString()).FirstOrDefault() ?? "ip-du-pc";
            return "http://" + ip + ":" + RemotePort + "/?k=" + RemoteToken();
        }

        // loopback : seulement cet ordinateur (l'iPhone virtuel de Pocket-iOS y arrive par 10.0.2.2) ; sinon tout le réseau local, sur choix du joueur.
        bool remoteLoop;
        bool RemoteLan { get { return remoteListener != null && !remoteLoop; } }
        void RemoteStart(bool loopback = false)
        {
            if (remoteListener != null) return;
            try
            {
                remoteLoop = loopback;
                remoteListener = new TcpListener(loopback ? IPAddress.Loopback : IPAddress.Any, RemotePort); remoteListener.Start();
                var listener = remoteListener;
                remoteThread = new System.Threading.Thread(() =>
                {
                    while (true)
                    {
                        TcpClient c;
                        try { c = listener.AcceptTcpClient(); } catch (Exception) { return; }
                        try { RemoteHandle(c); } catch (Exception) { } finally { try { c.Close(); } catch (Exception) { } }
                    }
                }) { IsBackground = true };
                remoteThread.Start();
                Log(T("Télécommande active : ", "Remote active: ") + RemoteAddress());
            }
            catch (Exception ex) { remoteListener = null; Log(T("Télécommande impossible : ", "Remote not possible: ") + ex.Message); }
        }

        void RemoteStop()
        {
            try { if (remoteListener != null) remoteListener.Stop(); } catch (Exception) { }
            remoteListener = null; remoteThread = null;
            Log(T("Télécommande arrêtée.", "Remote stopped."));
        }

        void RemoteToggle()
        {
            if (RemoteLan) { WriteSetting("remote", "0"); RemoteStop(); return; }
            if (MessageBox.Show(this, T("Activer la télécommande ?\n\nTon téléphone, sur le même réseau (Wi-Fi), pourra voir l'état du jeu (FPS, mémoire de la carte) et lancer ou arrêter le jeu, avec un code secret dans l'adresse. Rien ne sort sur Internet. Windows peut demander d'autoriser le pare-feu : choisis « Réseaux privés ».\n\nL'adresse va s'afficher et être copiée.", "Turn the remote on?\n\nYour phone, on the same network (Wi-Fi), can see the game's state (FPS, card memory) and start or stop the game, with a secret code in the address. Nothing goes out to the Internet. Windows may ask to allow the firewall: choose \"Private networks\".\n\nThe address will be shown and copied."),
                T("Télécommande", "Remote"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            RemoteStop(); WriteSetting("remote", "1"); RemoteStart(); // coupe d'abord l'écoute locale de Pocket-iOS si elle tourne
            if (remoteListener != null) { string a = RemoteAddress(); try { Clipboard.SetText(a); } catch (Exception) { } MessageBox.Show(this, T("Ouvre cette adresse sur ton téléphone (copiée) :\n\n", "Open this address on your phone (copied):\n\n") + a, T("Télécommande", "Remote")); }
        }

        string RemoteStatusJson()
        {
            bool up = LarpGameUp();
            return string.Format(CultureInfo.InvariantCulture, "{{\"game\":{0},\"fps\":{1:0.0},\"card\":{2},\"larp\":\"{3}\",\"busy\":{4}}}", up ? "true" : "false", up ? larpFps : 0, up ? larpMemPct : 0, LarpInstalledTag().Replace("\"", ""), busyNow ? "true" : "false");
        }

        void RemoteHandle(TcpClient c)
        {
            c.ReceiveTimeout = 3000; c.SendTimeout = 3000;
            var ns = c.GetStream();
            var buf = new byte[2048]; int n = ns.Read(buf, 0, buf.Length);
            string req = Encoding.ASCII.GetString(buf, 0, Math.Max(0, n));
            var line = req.Split('\n')[0].Trim().Split(' ');
            string status = "200 OK", type = "text/html; charset=utf-8", body;
            string path = line.Length > 1 ? line[1] : "/", token = RemoteToken(), k = "";
            var q = Regex.Match(path, @"[?&]k=([0-9a-f]+)"); if (q.Success) k = q.Groups[1].Value;
            string route = path.Split('?')[0];
            if (line[0] != "GET" || k.Length != token.Length || !string.Equals(k, token, StringComparison.Ordinal)) { status = "403 Forbidden"; body = "<h3>Code incorrect</h3>"; }
            else if (route == "/status") { type = "application/json"; body = RemoteStatusJson(); }
            else
            {
                string note = "";
                if (route == "/g") { body = RemoteGarage(k, Regex.Match(path, @"[?&]o=([a-z0-9+\-]+)").Groups[1].Value); goto send; }
                if (route == "/play") { BeginInvoke(new Action(() => { if (State() == GameState.None && !busyNow && playButton.Enabled) Play(); })); note = "Lancement demandé."; }
                else if (route == "/stop") { BeginInvoke(new Action(() => { if (LarpGameUp()) { stopNoAsk = true; StopGameCleanly(); stopNoAsk = false; } })); note = "Arrêt propre demandé."; }
                bool up = LarpGameUp();
                body = "<!doctype html><meta name=viewport content='width=device-width,initial-scale=1'><meta http-equiv=refresh content='5;url=/?k=" + k + "'><title>Leonida Nights</title>"
                    + "<body style='background:#111;color:#eee;font:18px Segoe UI,sans-serif;text-align:center;padding:24px'><h2>Leonida Nights</h2>"
                    + "<p>LARP " + WebUtility.HtmlEncode(LarpInstalledTag()) + " · " + (up ? "jeu lancé" : "jeu arrêté") + "</p>"
                    + (up ? string.Format(CultureInfo.InvariantCulture, "<p style='font-size:42px;margin:8px'>{0:0.0} FPS</p><p>carte {1} %</p>", larpFps, larpMemPct) : "")
                    + "<p>" + note + "</p>"
                    + "<p><a href='/play?k=" + k + "' style='display:block;padding:18px;margin:10px;background:#e8872b;color:#111;border-radius:12px;text-decoration:none'>Jouer</a>"
                    + "<a href='/stop?k=" + k + "' style='display:block;padding:18px;margin:10px;background:#333;color:#eee;border-radius:12px;text-decoration:none'>Arrêter proprement</a></p></body>";
            }
            send:
            var bytes = Encoding.UTF8.GetBytes(body);
            var head = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + type + "\r\nContent-Length: " + bytes.Length + "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
            ns.Write(head, 0, head.Length); ns.Write(bytes, 0, bytes.Length);
        }

        // Garage sur téléphone : le Safari de l'iPhone virtuel (Pocket-iOS) ou n'importe quel téléphone du réseau ouvre /g?k=… ;
        // chaque bouton écrit la même commande que la page Garage du lanceur (leonida-commands.txt). Liste fermée : rien d'autre n'est accepté.
        static readonly string[][] RemoteOrders = {
            new[] { "Soigner + armure", "heal\narmour" }, new[] { "Réparer le véhicule", "repair" }, new[] { "Une étoile en moins", "wanted-" },
            new[] { "Une étoile en plus", "wanted+" }, new[] { "Météo suivante", "weather" },
            new[] { "Tempesta", "car 0" }, new[] { "Itali RSX", "car 1" }, new[] { "Emerus", "car 2" }, new[] { "Furia", "car 3" },
            new[] { "Banshee", "car 4" }, new[] { "Coquette", "car 5" }, new[] { "'90 Elegy", "car 6" }, new[] { "Dominator", "car 7" } };
        string RemoteGarage(string k, string id)
        {
            string note = "";
            int n; if (int.TryParse(id, out n) && n >= 0 && n < RemoteOrders.Length) { string order = RemoteOrders[n][1]; BeginInvoke(new Action(() => GarageSend(order))); note = RemoteOrders[n][0] + " : demandé"; }
            var sb = new StringBuilder("<!doctype html><meta name=viewport content='width=device-width,initial-scale=1'><title>Garage</title><body style='background:#0b1417;color:#e8f4f2;font:17px -apple-system,Segoe UI,sans-serif;padding:14px'><h3 style='margin:4px 0'>Garage</h3><p style='color:#8fb;min-height:22px'>" + WebUtility.HtmlEncode(note) + "</p>");
            for (int i = 0; i < RemoteOrders.Length; i++)
                sb.Append("<a href='/g?k=" + k + "&o=" + i + "' style='display:block;padding:14px;margin:7px 0;background:" + (i < 5 ? "#1d3a40" : "#e8872b") + ";color:" + (i < 5 ? "#e8f4f2" : "#111") + ";border-radius:12px;text-decoration:none'>" + (i < 5 ? "" : "Faire venir : ") + WebUtility.HtmlEncode(RemoteOrders[i][0]) + "</a>");
            return sb.Append("</body>").ToString();
        }

        // ---------------------------------------------------------------- démarrage et menu
        void ExtrasStartup()
        {
            if (ReadSetting("remote") == "1") RemoteStart();
            // Premier lancement : l'assistant d'abord, puis le choix de la touche (une seule boîte à la fois).
            bool wizard = UseLarp && !LarpInstalled && ReadSetting("wizard_done") != "1", key = UseLarp && ReadSetting("menu_key2") == null;
            if (wizard || key)
                BeginInvoke(new Action(() => { if (wizard) { WriteSetting("wizard_done", "1"); LarpWizard(); } if (key) MenuKeyAsk(); }));
        }

        void ExtrasMenu(ContextMenuStrip menu, Action<ToolStripItemCollection, string, Action, bool> add)
        {
            var more = new ToolStripMenuItem(T("Assistants et nouveautés LARP", "LARP assistants and extras"));
            add(more.DropDownItems, T("Assistant de premier lancement…", "First-start assistant…"), LarpWizard, false);
            add(more.DropDownItems, T("Santé de ma partie (courbe, avant/après)…", "My game's health (curve, before/after)…"), LarpHealth, false);
            add(more.DropDownItems, T("Essais automatiques de réglages (3 à 4 parties)…", "Automatic settings trials (3 to 4 games)…"), LarpEssaiStart, essaiOn);
            add(more.DropDownItems, T("Réglages qui marchent sur des PC comme le mien (rapports)…", "Settings that work on PCs like mine (reports)…"), LarpCommunity, false);
            add(more.DropDownItems, T("Rapport pour les développeurs de LARP…", "Report for the LARP developers…"), LarpDevReport, false);
            string kept = LarpKeptTag();
            if (kept.Length > 0) add(more.DropDownItems, string.Format(T("Revenir à LARP {0}", "Go back to LARP {0}"), kept), LarpRestorePrevious, false);
            add(more.DropDownItems, T("Télécommande par téléphone (réseau local)", "Phone remote (local network)"), RemoteToggle, RemoteLan);
            menu.Items.Add(more);
        }
    }
}
