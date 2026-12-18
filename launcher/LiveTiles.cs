// Leonida Nights : les widgets de la page Performances : cinq petites tuiles qui s'allument avec des mesures réelles
// de la machine (carte, mémoire de la carte, processeur, mémoire du PC, FPS du jeu), mises à jour toutes les 2 secondes
// tant que la page est visible. Les mesures viennent des compteurs de performance de Windows (toutes marques de carte) ;
// la température de la carte vient de nvidia-smi quand il est là.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    // Une tuile : un titre, une grande valeur, une ligne en dessous, la part remplie (0..1, ou -1 sans mesure) et l'historique.
    class LiveTile
    {
        public string Title = "", Value = "—", Sub = "";
        public float Fraction = -1;
        public readonly List<float> History = new List<float>();
        public void Push(float fraction, string value, string sub)
        {
            Fraction = fraction; Value = value; Sub = sub;
            if (fraction >= 0) { History.Add(fraction); if (History.Count > 40) History.RemoveAt(0); }
        }
    }

    // Les mesures, lues sans fenêtre (sauf nvidia-smi toutes les 4 lectures, pour la température).
    static class LiveStats
    {
        static PerformanceCounter cpu;
        static readonly Dictionary<string, CounterSample> before = new Dictionary<string, CounterSample>();
        static int tick; static string nvidia = "";

        public static float Cpu()
        {
            try { if (cpu == null) { cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total"); cpu.NextValue(); return -1; } return Math.Min(1f, cpu.NextValue() / 100f); }
            catch (Exception) { return -1; }
        }

        static List<InstanceData> Instances(string category, string counter)
        {
            if (!PerformanceCounterCategory.Exists(category)) return new List<InstanceData>();
            var coll = new PerformanceCounterCategory(category).ReadCategory();
            return coll.Contains(counter) ? coll[counter].Values.Cast<InstanceData>().ToList() : new List<InstanceData>();
        }

        // La charge 3D de la carte : la plus occupée des cartes vues par Windows (les écrans virtuels restent à 0).
        public static float GpuLoad()
        {
            try
            {
                var sums = new Dictionary<string, double>(); bool any = false;
                foreach (var inst in Instances("GPU Engine", "Utilization Percentage"))
                {
                    string n = inst.InstanceName;
                    if (n.IndexOf("engtype_3D", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    any = true;
                    CounterSample prev; double v = 0;
                    if (before.TryGetValue(n, out prev)) v = CounterSample.Calculate(prev, inst.Sample);
                    before[n] = inst.Sample;
                    int l = n.IndexOf("luid_", StringComparison.Ordinal), p = n.IndexOf("_phys", StringComparison.Ordinal);
                    string luid = l >= 0 && p > l ? n.Substring(l, p - l) : "?";
                    double cur; sums.TryGetValue(luid, out cur); sums[luid] = cur + v;
                }
                return !any ? -1f : (float)Math.Min(100, sums.Values.Max()) / 100f;
            }
            catch (Exception) { return -1; }
        }

        // La mémoire propre de la carte en usage, en Mo : la plus grande des cartes.
        public static double VramMb()
        {
            try { var all = Instances("GPU Adapter Memory", "Dedicated Usage").Select(i => i.Sample.RawValue / 1048576.0).ToList(); return all.Count == 0 ? -1 : all.Max(); }
            catch (Exception) { return -1; }
        }

        public static void Ram(out double usedGb, out double totalGb)
        {
            var ci = new Microsoft.VisualBasic.Devices.ComputerInfo();
            totalGb = ci.TotalPhysicalMemory / 1073741824.0; usedGb = totalGb - ci.AvailablePhysicalMemory / 1073741824.0;
        }

        // « 61 °C · 74 W » ; vide sans carte NVIDIA.
        public static string Nvidia()
        {
            if (tick++ % 4 != 0) return nvidia;
            try
            {
                var psi = new ProcessStartInfo("nvidia-smi", "--query-gpu=temperature.gpu,power.draw --format=csv,noheader,nounits") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                using (var p = Process.Start(psi))
                {
                    string line = (p.StandardOutput.ReadLine() ?? "").Trim();
                    if (!p.WaitForExit(2000)) { p.Kill(); return nvidia; }
                    var parts = line.Split(','); double w;
                    nvidia = parts.Length == 2 && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out w) ? parts[0].Trim() + " °C · " + w.ToString("0", CultureInfo.InvariantCulture) + " W" : "";
                }
            }
            catch (Exception) { nvidia = ""; }
            return nvidia;
        }
    }

    partial class LauncherForm
    {
        Timer tilesTimer; LiveTile tGpu, tVram, tCpu, tRam, tFps, tPipe;
        volatile int larpPipeMaking, larpPipeMissing; bool pipePrep; DateTime pipePrepAt, pipeQuietSince; long pipeLastSize;

        // Lancé une fois avec la surveillance du jeu : les mesures tournent tant que l'accueil est visible.
        void StartLiveTiles()
        {
            var names = new[] { T("Carte", "GPU"), T("Mémoire carte", "Card memory"), T("Processeur", "CPU"), T("Mémoire PC", "PC memory"), "FPS", "Pipelines" };
            var tiles = new LiveTile[6];
            for (int i = 0; i < 6; i++) tiles[i] = new LiveTile { Title = names[i] };
            tGpu = tiles[0]; tVram = tiles[1]; tCpu = tiles[2]; tRam = tiles[3]; tFps = tiles[4]; tPipe = tiles[5];
            tilesTimer = new Timer { Interval = 2000 };
            tilesTimer.Tick += (s, e) => { LarpLowDrawsUndoOnce(); LarpFgDefaultOnce(); LarpStreamDefaultOnce(); VodkaAutoUpdate(); LarpRemoveOld(); OverlayTick(); if ((leoPlay != null && leoPlay.Visible) || (vei != null && vei.Visible) || (hud != null && hud.Visible) || (webView is Control && ((Control)webView).Visible)) LiveTilesSampleOnce(); };
            tilesTimer.Start();
        }

        // Les widgets de l'accueil : une rangée de verre en haut à gauche, une jauge en anneau par mesure.
        Rectangle liveArea;
        void PaintLiveTiles(Graphics g, int x, int y, int width)
        {
            var all = new[] { tGpu, tVram, tCpu, tRam, tFps, tPipe };
            if (tGpu == null || width < 360) { liveArea = Rectangle.Empty; return; }
            int gap = 10, w = Math.Min(150, (width - gap * 5) / 6), h = 112;
            liveArea = new Rectangle(x, y, (w + gap) * 6 - gap, h);
            using (var small = LeonidaArt.Ui(8.2f)) using (var val = LeonidaArt.Titre(10.5f))
                for (int i = 0; i < 6; i++)
                {
                    var t = all[i]; var r = new Rectangle(x + i * (w + gap), y, w, h);
                    Color glow = t.Fraction < 0 ? LeonidaArt.Gris : t.Fraction < 0.7f ? LeonidaArt.Ambre : t.Fraction < 0.9f ? LeonidaArt.Orange : LeonidaArt.Alerte;
                    LeonidaArt.Glass(leoPlay, g, r, 18, 104);
                    LeonidaArt.TxtIn(g, t.Title.ToUpperInvariant(), small, LeonidaArt.Gris, new Rectangle(r.X, r.Y + 8, r.Width, 14), true);
                    var ring = new Rectangle(r.X + (w - 58) / 2, r.Y + 26, 58, 58);
                    using (var pen = new Pen(Color.FromArgb(40, 255, 255, 255), 4f)) g.DrawArc(pen, ring, 135, 270);
                    if (t.Fraction >= 0)
                    {
                        using (var halo = new Pen(Color.FromArgb(46, glow), 9f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round }) g.DrawArc(halo, ring, 135, Math.Max(2f, 270f * Math.Min(1f, t.Fraction)));
                        using (var pen = new Pen(glow, 4f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round }) g.DrawArc(pen, ring, 135, Math.Max(2f, 270f * Math.Min(1f, t.Fraction)));
                    }
                    LeonidaArt.TxtIn(g, t.Value, val, t.Fraction < 0 ? LeonidaArt.Gris : LeonidaArt.Texte, new Rectangle(ring.X - 6, ring.Y + 19, ring.Width + 12, 20), true);
                    LeonidaArt.TxtIn(g, t.Sub, small, LeonidaArt.Doux, new Rectangle(r.X + 4, r.Y + 88, r.Width - 8, 16), true);
                }
        }

        int tilesBusy;
        // Un échantillon à la fois : nvidia-smi peut prendre 2 s, deux échantillons ne doivent pas se chevaucher.
        void LiveTilesSampleOnce()
        {
            if (System.Threading.Interlocked.Exchange(ref tilesBusy, 1) == 1) return;
            System.Threading.ThreadPool.QueueUserWorkItem(_ => { try { LiveTilesSample(); } finally { tilesBusy = 0; } });
        }
        void LiveTilesSample()
        {
            try { LiveTilesSampleCore(); } catch (Exception e) { Log("widgets : " + e.GetType().Name + " " + e.Message); }
        }

        void LiveTilesSampleCore()
        {
            double used, total; LiveStats.Ram(out used, out total);
            float gpu = LiveStats.GpuLoad(), cpu = LiveStats.Cpu(); double vram = LiveStats.VramMb(); string nv = LiveStats.Nvidia();
            double fps = larpFps, vt = vramGb * 1024; int making = larpPipeMaking, missing = larpPipeMissing; bool up = LarpGameUp(); double cacheMb = PipelineCacheBytes() / 1048576.0;
            Post(() =>
            {
              try {
                veiGpu = gpu; veiCpu = cpu; veiVramMb = vram; veiRamUsed = used;
                var ci = CultureInfo.CurrentCulture; string go = T(" Go", " GB"), of = T("sur ", "of ");
                tGpu.Push(gpu, gpu < 0 ? "—" : (gpu * 100).ToString("0", ci) + " %", nv.Length > 0 ? nv : (gpuName ?? ""));
                tVram.Push(vram < 0 || vt <= 0 ? -1 : (float)(vram / vt), vram < 0 ? "—" : (vram / 1024).ToString("0.0", ci) + go, vt > 0 ? of + (vt / 1024).ToString("0.#", ci) + go : "");
                tCpu.Push(cpu, cpu < 0 ? "—" : (cpu * 100).ToString("0", ci) + " %", Environment.ProcessorCount + T(" fils", " threads"));
                tRam.Push((float)(used / total), used.ToString("0.0", ci) + go, of + total.ToString("0", ci) + go);
                tFps.Push(fps > 0 ? (float)Math.Min(1.0, fps / 60.0) : -1, fps > 0 ? fps.ToString("0", ci) : "—", fps > 0 ? T("le jeu tourne", "game running") : T("jeu fermé", "game closed"));
                tPipe.Push(!up ? -1 : making > 0 ? (float)Math.Min(1.0, 0.3 + making / 200.0) : 0f, !up ? "—" : making > 0 ? making + T(" en cours", " building") : T("au repos", "idle"), cacheMb.ToString("0", ci) + T(" Mo de cache", " MB cache") + (up && missing > 0 ? " · " + missing + T(" manquent", " missing") : ""));
                if (leoPlay != null && !liveArea.IsEmpty) leoPlay.Invalidate();
              } catch (Exception e) { Log("widgets : " + e.GetType().Name + " " + e.Message); }
            });
        }

        long PipelineCacheBytes()
        {
            try { var f = new System.IO.FileInfo(System.IO.Path.Combine(LarpDir, "cache", "pipelines", "created-pipelines.bin")); return f.Exists ? f.Length : 0; }
            catch (Exception) { return 0; }
        }

        // Le moteur construit les pipelines pendant la partie, il n'a pas de commande pour le faire sans le jeu : on lance le jeu
        // et le lanceur avertit quand plus rien ne se construit et que le cache ne grossit plus depuis 2 minutes.
        void PipelinePrepStart()
        {
            if (!playButton.Enabled) { Log(T("Choisis d'abord le dossier du jeu : le bouton Jouer doit être prêt.", "Choose the game folder first: the Play button must be ready.")); return; }
            if (MessageBox.Show(this, T("Le jeu va se lancer et construire ses pipelines de shaders (parcours-le un moment : menus, ville, route). Le lanceur te préviendra quand plus rien ne se construit depuis 2 minutes. Lancer ?", "The game will start and build its shader pipelines (play for a while: menus, city, road). The launcher will tell you when nothing has been built for 2 minutes. Start?"), T("Pipelines de shaders", "Shader pipelines"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            pipePrep = true; pipePrepAt = DateTime.Now; pipeQuietSince = DateTime.MaxValue; pipeLastSize = PipelineCacheBytes();
            if (!LarpGameUp()) Play();
        }

        // Préparation des pipelines : l'anneau se remplit quand plus rien ne se fabrique (2 minutes de calme, 3 minutes au moins depuis le départ) ;
        // tant que le jeu fabrique, un arc tourne. « Annuler » arrête la préparation et ferme le jeu proprement.
        Rectangle veiPrepRect;
        float PipelinePrepFraction(out bool busy, out string detail)
        {
            busy = larpPipeMaking > 0 || pipeQuietSince == DateTime.MaxValue;
            double elapsed = (DateTime.Now - pipePrepAt).TotalSeconds, quiet = pipeQuietSince == DateTime.MaxValue ? 0 : (DateTime.Now - pipeQuietSince).TotalSeconds;
            float f = (float)Math.Max(0.0, Math.Min(1.0, Math.Min(quiet / 120.0, elapsed / 180.0)));
            var ci = CultureInfo.CurrentCulture;
            string time = ((int)elapsed / 60).ToString("0") + ":" + ((int)elapsed % 60).ToString("00");
            string cache = (PipelineCacheBytes() / 1048576.0).ToString("0", ci) + T(" Mo de cache", " MB of cache");
            detail = (busy ? (larpPipeMaking > 0 ? larpPipeMaking + T(" en fabrication", " being made") : T("en cours", "running")) : ((int)(f * 100)).ToString("0", ci) + " %") + " · " + time + " · " + cache;
            return f;
        }
        void PaintPrepStrip(Graphics g, Rectangle r)
        {
            veiPrepRect = r;
            bool busy; string detail; float f = PipelinePrepFraction(out busy, out detail);
            Vei.Fill(g, r, 6, Color.FromArgb(150, Vei.Card)); Vei.Outline(g, r, 6, Color.FromArgb(70, Vei.Ion));
            var ring = new Rectangle(r.X + 9, r.Y + 5, 20, 20);
            using (var pen = new Pen(Color.FromArgb(60, Vei.Ion), 3f)) g.DrawEllipse(pen, ring);
            using (var pen = new Pen(busy ? Vei.Ion : Vei.Coral, 3f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                g.DrawArc(pen, ring, busy ? (Environment.TickCount / 4) % 360 : -90, busy ? 100 : Math.Max(6f, 360f * f));
            var cancel = new Rectangle(r.Right - 94, r.Y + 3, 88, 24);
            Vei.Fill(g, cancel, 5, Color.FromArgb(70, Vei.Pink)); Vei.Outline(g, cancel, 5, Color.FromArgb(150, Vei.Pink));
            Vei.In(g, T("Annuler", "Cancel"), Vei.F(8.8f, true), Vei.Foam, cancel, true);
            Hit(cancel, b => PipelinePrepCancel());
            Vei.Txt(g, T("Shaders : ", "Shaders: ") + detail, Vei.F(8.2f, mono: true), Vei.Foam, r.X + 38, r.Y + 8);
        }
        void PipelinePrepCancel()
        {
            if (!pipePrep) return;
            pipePrep = false; veiPrepRect = Rectangle.Empty;
            Log(T("Préparation des shaders annulée : le cache déjà construit est gardé, tu peux la relancer plus tard.", "Shader preparation cancelled: the cache already built is kept, you can start it again later."));
            if (LarpGameUp()) { stopNoAsk = true; StopGameCleanly(); stopNoAsk = false; }
            if (vei != null) vei.Invalidate();
        }
        // --prep-demo (capture seulement) : une préparation à 33 %.
        void PipelinePrepDemo() { pipePrep = true; pipePrepAt = DateTime.Now.AddSeconds(-200); pipeQuietSince = DateTime.Now.AddSeconds(-40); }

        void PipelineWatch()
        {
            if (!pipePrep) return;
            long size = PipelineCacheBytes();
            bool busy = larpPipeMaking > 0 || size != pipeLastSize;
            pipeLastSize = size;
            if (busy) { pipeQuietSince = DateTime.MaxValue; return; }
            if (pipeQuietSince == DateTime.MaxValue) pipeQuietSince = DateTime.Now;
            if ((DateTime.Now - pipeQuietSince).TotalMinutes >= 2 && (DateTime.Now - pipePrepAt).TotalMinutes >= 3)
            {
                pipePrep = false;
                Log(T("Pipelines de shaders prêts : le cache ne bouge plus.", "Shader pipelines ready: the cache is no longer changing."));
                // Le jeu se ferme proprement tout seul : la préparation est finie (sauvegardes copiées d'abord).
                stopNoAsk = true; StopGameCleanly(); stopNoAsk = false;
                MessageBox.Show(this, T("Les pipelines sont construits : plus rien ne se fabrique depuis 2 minutes et le cache est stable (", "The pipelines are built: nothing has been made for 2 minutes and the cache is stable (") + (size / 1048576) + T(" Mo). Le jeu a été fermé proprement.", " MB). The game was closed cleanly."), T("Pipelines de shaders", "Shader pipelines"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    
        // Les pipelines encore en fabrication à la fin du dernier journal « play-*.log » (0 = tout était prêt ou aucun journal).
        internal static int PipelinesPendingIn(string text)
        {
            int n = 0;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text ?? "", @"\((\d+) being made\)")) n = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            return n;
        }

        // Avant de jouer : si la dernière partie s'est arrêtée avec des pipelines à fabriquer, on prévient (saccades en jeu).
        bool PipelinePendingCheck()
        {
            if (!UseLarp) return true;
            int pending = 0;
            try
            {
                foreach (var f in new DirectoryInfo(LarpLogs).GetFiles("play-*.log").OrderByDescending(x => x.LastWriteTime).Take(1))
                    using (var fs = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        long take = Math.Min(fs.Length, 400000);
                        fs.Seek(-take, SeekOrigin.End);
                        var buf = new byte[take]; int got = fs.Read(buf, 0, buf.Length);
                        pending = PipelinesPendingIn(System.Text.Encoding.UTF8.GetString(buf, 0, got));
                    }
            }
            catch (Exception) { return true; }
            if (pending < 50) return true;
            return MessageBox.Show(this, T("Les pipelines de shaders ne sont pas tous prêts : la dernière partie s'est arrêtée avec " + pending + " encore en fabrication. Jouer maintenant donne des saccades et des FPS faussés (ils occupent le processeur)." + Environment.NewLine + Environment.NewLine + "Oui : jouer quand même.   Non : annuler (Outils > « Préparer les pipelines de shaders » les termine et prévient quand c'est prêt).",
                "Not all the shader pipelines are ready: the last session stopped with " + pending + " still being made. Playing now means stutter and skewed FPS (they use the CPU)." + Environment.NewLine + Environment.NewLine + "Yes: play anyway.   No: cancel (Tools > \"Prepare the shader pipelines\" finishes them and tells you when ready)."),
                "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }
}
}
