// Leonida Nights : les widgets de la page Performances : cinq petites tuiles qui s'allument avec des mesures réelles
// de la machine (carte, mémoire de la carte, processeur, mémoire du PC, FPS du jeu), mises à jour toutes les 2 secondes
// tant que la page est visible. Les mesures viennent des compteurs de performance de Windows (toutes marques de carte) ;
// la température de la carte vient de nvidia-smi quand il est là.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    // Une tuile : un titre, une grande valeur, une ligne en dessous, une barre qui se remplit et la courbe des dernières mesures.
    class LiveTile : Control
    {
        public string Title = "", Value = "—", Sub = "";
        public float Fraction = -1;                     // 0..1, ou -1 : pas de mesure
        public readonly List<float> History = new List<float>();
        public LiveTile() { DoubleBuffered = true; SetStyle(ControlStyles.ResizeRedraw, true); }
        public void Push(float fraction, string value, string sub)
        {
            Fraction = fraction; Value = value; Sub = sub;
            if (fraction >= 0) { History.Add(fraction); if (History.Count > 60) History.RemoveAt(0); }
            Invalidate();
        }
        // La couleur suit la charge : l'accent en dessous de 70 %, orangé jusqu'à 90 %, rouge au-delà.
        Color Glow() { return Fraction < 0 ? Theme.Line : Fraction < 0.7f ? Theme.Pink : Fraction < 0.9f ? Theme.Warn : Theme.Bad; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Parent != null ? Parent.BackColor : Theme.Back); Theme.Smooth(g);
            Theme.Panel(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Card, Glow(), 14);
            using (var f = Theme.Ui(8.5f)) using (var b = new SolidBrush(Theme.Dim)) g.DrawString(Title, f, b, 12, 9);
            using (var f = Theme.UiBold(20f)) using (var b = new SolidBrush(Fraction < 0 ? Theme.Dim : Glow())) g.DrawString(Value, f, b, 10, 26);
            using (var f = Theme.Ui(8f)) using (var b = new SolidBrush(Theme.Dim)) g.DrawString(Sub, f, b, 12, 64);
            int bx = 12, bw = Width - 24, by = Height - 12;
            using (var b = new SolidBrush(Theme.Line)) g.FillRectangle(b, bx, by, bw, 4);
            if (Fraction >= 0) using (var b = new SolidBrush(Glow())) g.FillRectangle(b, bx, by, Math.Max(2, (int)(bw * Math.Min(1f, Fraction))), 4);
            if (History.Count > 1)
            {
                var pts = new List<PointF>();
                for (int i = 0; i < History.Count; i++)
                    pts.Add(new PointF(Width - 12 - (History.Count - 1 - i) * ((Width - 24f) / 59f), 58 - Math.Min(1f, History[i]) * 18));
                using (var pen = new Pen(Color.FromArgb(150, Glow()), 1.5f)) g.DrawLines(pen, pts.ToArray());
            }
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

        int LiveTilesBlock(Panel page, int X, int y, int W)
        {
            page.Controls.Add(new Heading(T("En direct", "Live")) { Location = new Point(X, y), Width = W });
            y += 34;
            int gap = 10, w = (W - gap * 5) / 6;
            var names = new[] { T("Carte graphique", "Graphics card"), T("Mémoire carte", "Card memory"), T("Processeur", "Processor"), T("Mémoire du PC", "PC memory"), "FPS", "Pipelines" };
            var tiles = new LiveTile[6];
            for (int i = 0; i < 6; i++) { tiles[i] = new LiveTile { Title = names[i], Location = new Point(X + i * (w + gap), y), Size = new Size(w, 96) }; page.Controls.Add(tiles[i]); }
            tGpu = tiles[0]; tVram = tiles[1]; tCpu = tiles[2]; tRam = tiles[3]; tFps = tiles[4]; tPipe = tiles[5];
            if (tilesTimer == null)
            {
                tilesTimer = new Timer { Interval = 2000 };
                tilesTimer.Tick += (s, e) => { if (tGpu != null && tGpu.Visible && tGpu.Parent != null && tGpu.Parent.Visible) System.Threading.ThreadPool.QueueUserWorkItem(_ => LiveTilesSample()); };
                tilesTimer.Start();
            }
            return y + 96 + 18;
        }

        void LiveTilesSample()
        {
            double used, total; LiveStats.Ram(out used, out total);
            float gpu = LiveStats.GpuLoad(), cpu = LiveStats.Cpu(); double vram = LiveStats.VramMb(); string nv = LiveStats.Nvidia();
            double fps = larpFps, vt = vramGb * 1024; int making = larpPipeMaking, missing = larpPipeMissing; bool up = LarpGameUp(); double cacheMb = PipelineCacheBytes() / 1048576.0;
            Post(() =>
            {
                var ci = CultureInfo.InvariantCulture; string go = T(" Go", " GB"), of = T("sur ", "of ");
                tGpu.Push(gpu, gpu < 0 ? "—" : (gpu * 100).ToString("0", ci) + " %", nv.Length > 0 ? nv : (gpuName ?? ""));
                tVram.Push(vram < 0 || vt <= 0 ? -1 : (float)(vram / vt), vram < 0 ? "—" : (vram / 1024).ToString("0.0", ci) + go, vt > 0 ? of + (vt / 1024).ToString("0.#", ci) + go : "");
                tCpu.Push(cpu, cpu < 0 ? "—" : (cpu * 100).ToString("0", ci) + " %", Environment.ProcessorCount + T(" fils", " threads"));
                tRam.Push((float)(used / total), used.ToString("0.0", ci) + go, of + total.ToString("0", ci) + go);
                tFps.Push(fps > 0 ? (float)Math.Min(1.0, fps / 60.0) : -1, fps > 0 ? fps.ToString("0", ci) : "—", fps > 0 ? T("le jeu tourne", "game running") : T("jeu fermé", "game closed"));
                tPipe.Push(!up ? -1 : making > 0 ? (float)Math.Min(1.0, 0.3 + making / 200.0) : 0f, !up ? "—" : making > 0 ? making + T(" en cours", " building") : T("au repos", "idle"), cacheMb.ToString("0", ci) + T(" Mo de cache", " MB cache") + (up && missing > 0 ? " · " + missing + T(" manquent", " missing") : ""));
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
                MessageBox.Show(this, T("Les pipelines sont construits : plus rien ne se fabrique depuis 2 minutes et le cache est stable (", "The pipelines are built: nothing has been made for 2 minutes and the cache is stable (") + (size / 1048576) + T(" Mo). Tu peux fermer le jeu.", " MB). You can close the game."), T("Pipelines de shaders", "Shader pipelines"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
    }
}
