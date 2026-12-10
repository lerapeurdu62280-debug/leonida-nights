// Leonida Nights : l'univers « Veille » (maquette validée le 10/12/2026).
// Une seule surface peinte à la main couvre la fenêtre : un rail à gauche (Jouer, Santé, Essais, Rapports, Réglages),
// l'en-tête (carte, mémoire, état, heure), les pages au milieu et le bulletin en bas. Les pages ne font que montrer et
// appeler ce que le lanceur sait déjà faire (essais, santé, rapports, réglages LARP, mises à jour...).
// Les réglages sont décrits par des lignes (VOpt) : un titre, une aide, un contrôle ; ajouter une option = ajouter une ligne.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    static class Vei
    {
        public static readonly Color Bg = Color.FromArgb(9, 20, 23), Card = Color.FromArgb(14, 33, 37), CardHi = Color.FromArgb(19, 43, 48);
        public static readonly Color Foam = Color.FromArgb(233, 246, 241), Dim = Color.FromArgb(150, 182, 178), Line = Color.FromArgb(38, 66, 70);
        public static readonly Color Coral = Color.FromArgb(255, 118, 78), CoralHi = Color.FromArgb(255, 166, 104), Mint = Color.FromArgb(124, 226, 182), Sun = Color.FromArgb(240, 212, 96);
        public static readonly Color Warn = Color.FromArgb(255, 150, 90);

        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        public static Font F(float pt, bool bold = false, bool title = false, bool mono = false)
        {
            string k = pt + "|" + bold + "|" + title + "|" + mono;
            Font f;
            if (!fonts.TryGetValue(k, out f))
            {
                string fam = mono ? "Consolas" : title ? LeonidaArt.Display : LeonidaArt.Text;
                f = new Font(fam, pt, bold || title ? FontStyle.Bold : FontStyle.Regular);
                fonts[k] = f;
            }
            return f;
        }

        static Bitmap photo;
        public static Bitmap Photo()
        {
            if (photo != null) return photo;
            try { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("plage.jpg")) if (s != null) photo = new Bitmap(s); } catch (Exception) { }
            return photo;
        }
        // La photo « cover » dans r, arrondie ; focus = où recadrer (0 à 1).
        public static void DrawPhoto(Graphics g, Rectangle r, float rad, float fx, float fy)
        {
            var p = Photo(); if (p == null || r.Width < 4 || r.Height < 4) return;
            float k = Math.Max(r.Width / (float)p.Width, r.Height / (float)p.Height);
            float w = p.Width * k, h = p.Height * k;
            var st = g.Save();
            using (var path = LeonidaArt.Rounded(r, rad)) g.SetClip(path, CombineMode.Replace);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(p, new RectangleF(r.X - (w - r.Width) * fx, r.Y - (h - r.Height) * fy, w, h));
            g.Restore(st);
        }

        public static void CardBox(Graphics g, Rectangle r, float rad = 22, bool hi = false, Color? edge = null)
        {
            using (var path = LeonidaArt.Rounded(r, rad))
            {
                using (var b = new SolidBrush(Color.FromArgb(215, hi ? CardHi : Card))) g.FillPath(b, path);
                using (var pen = new Pen(edge ?? Line, 1f)) g.DrawPath(pen, path);
            }
        }
        public static void Fill(Graphics g, Rectangle r, float rad, Color c) { using (var path = LeonidaArt.Rounded(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, path); }
        public static void Outline(Graphics g, Rectangle r, float rad, Color c, float w = 1f) { using (var path = LeonidaArt.Rounded(r, rad)) using (var pen = new Pen(c, w)) g.DrawPath(pen, path); }

        public static void Coral_(Graphics g, Rectangle r, float rad, bool glow)
        {
            if (glow) for (int i = 5; i >= 1; i--) using (var gp = LeonidaArt.Rounded(new RectangleF(r.X - i * 3, r.Y - i * 3 + 7, r.Width + i * 6, r.Height + i * 6), rad + i * 3)) using (var gb = new SolidBrush(Color.FromArgb(14, Coral))) g.FillPath(gb, gp);
            using (var path = LeonidaArt.Rounded(r, rad))
            using (var b = new LinearGradientBrush(r, CoralHi, Coral, 70f)) g.FillPath(b, path);
        }

        public static void Wrap(Graphics g, string s, Font f, Color c, Rectangle r)
        {
            TextRenderer.DrawText(g, s, f, r, c, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
        public static int WrapH(Graphics g, string s, Font f, int w)
        {
            return TextRenderer.MeasureText(g, s, f, new Size(w, 1000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Height;
        }
        public static void Txt(Graphics g, string s, Font f, Color c, int x, int y) { LeonidaArt.Txt(g, s, f, c, x, y); }
        public static void Right(Graphics g, string s, Font f, Color c, int right, int y) { LeonidaArt.Txt(g, s, f, c, right - LeonidaArt.TxtW(g, s, f), y); }
        public static void In(Graphics g, string s, Font f, Color c, Rectangle r, bool center = false) { LeonidaArt.TxtIn(g, s, f, c, r, center); }
        public static int W(Graphics g, string s, Font f) { return LeonidaArt.TxtW(g, s, f); }

        public static void Icon(Graphics g, string kind, float cx, float cy, Color c, float size = 22f)
        {
            var st = g.Save();
            g.TranslateTransform(cx - size / 2, cy - size / 2);
            g.ScaleTransform(size / 24f, size / 24f);
            using (var pen = new Pen(c, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                switch (kind)
                {
                    case "play": g.DrawPolygon(pen, new[] { new PointF(7, 4.5f), new PointF(19, 12), new PointF(7, 19.5f) }); break;
                    case "sante": g.DrawLines(pen, new[] { new PointF(2.5f, 12), new PointF(7, 12), new PointF(10, 5), new PointF(14, 19), new PointF(17, 12), new PointF(21.5f, 12) }); break;
                    case "essais": g.DrawLine(pen, 6, 20, 6, 10); g.DrawLine(pen, 12, 20, 12, 4); g.DrawLine(pen, 18, 20, 18, 13); break;
                    case "rapports": g.DrawLines(pen, new[] { new PointF(6, 3.5f), new PointF(14, 3.5f), new PointF(18.5f, 8), new PointF(18.5f, 20.5f), new PointF(6, 20.5f), new PointF(6, 3.5f) }); g.DrawLine(pen, 9, 13, 15.5f, 13); g.DrawLine(pen, 9, 16.5f, 15.5f, 16.5f); break;
                    case "reglages": g.DrawLine(pen, 4, 7, 20, 7); g.DrawLine(pen, 4, 17, 20, 17); g.DrawEllipse(pen, 13, 4.5f, 5, 5); g.DrawEllipse(pen, 6, 14.5f, 5, 5); break;
                    case "chip": g.DrawRectangle(pen, 6, 6, 12, 12); g.DrawRectangle(pen, 9.5f, 9.5f, 5, 5); foreach (var v in new[] { 9f, 15f }) { g.DrawLine(pen, v, 2.5f, v, 6); g.DrawLine(pen, v, 18, v, 21.5f); g.DrawLine(pen, 2.5f, v, 6, v); g.DrawLine(pen, 18, v, 21.5f, v); } break;
                    case "screen": g.DrawRectangle(pen, 3.5f, 4.5f, 17, 11.5f); g.DrawLine(pen, 9, 20, 15, 20); g.DrawLine(pen, 12, 16, 12, 20); break;
                    case "gauge": g.DrawArc(pen, 3.5f, 6, 17, 17, 180, 180); g.DrawLine(pen, 12, 15, 16, 10); break;
                    case "warn": g.DrawPolygon(pen, new[] { new PointF(12, 3.5f), new PointF(21.5f, 20), new PointF(2.5f, 20) }); g.DrawLine(pen, 12, 10, 12, 14.5f); g.DrawLine(pen, 12, 17.3f, 12, 17.4f); break;
                    case "check": g.DrawEllipse(pen, 3, 3, 18, 18); g.DrawLines(pen, new[] { new PointF(8, 12.5f), new PointF(11, 15.5f), new PointF(16.5f, 9) }); break;
                    case "garage": g.DrawLines(pen, new[] { new PointF(2.5f, 16.5f), new PointF(2.5f, 12.5f), new PointF(6, 11.5f), new PointF(8.5f, 7), new PointF(15.5f, 7), new PointF(18.5f, 11.5f), new PointF(21.5f, 12.5f), new PointF(21.5f, 16.5f) }); g.DrawLine(pen, 10, 16.5f, 14, 16.5f); g.DrawEllipse(pen, 5, 14.5f, 4, 4); g.DrawEllipse(pen, 15, 14.5f, 4, 4); break;
                    case "chev": g.DrawLines(pen, new[] { new PointF(9, 5), new PointF(16, 12), new PointF(9, 19) }); break;
                }
            }
            g.Restore(st);
        }
    }

    sealed class VeilleSurface : Control
    {
        public Action<Graphics, Size> Draw;
        public Action<Point, MouseButtons> Tap;
        public Action<Point> Hover;
        public Action<int> Wheel;
        public VeilleSurface()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Vei.Bg;
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(Vei.Bg);
            if (Draw != null) Draw(e.Graphics, ClientSize);
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (Hover != null) Hover(e.Location); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (Hover != null) Hover(new Point(-1, -1)); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (Tap != null) Tap(e.Location, e.Button); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); if (Wheel != null) Wheel(e.Delta); }
    }

    // Une ligne de réglage : un titre, une aide et un contrôle (segments, interrupteur, liste, bouton, chemin ou jauge).
    sealed class VOpt
    {
        public string Title, Desc, Kind, BtnText;
        public string[] Labels;
        public Func<int> Cur; public Action<int> Pick; public Func<int, bool> Off;
        public Func<bool> On; public Action<bool> Set;
        public Func<string> Val; public Action Click; public bool Hot;
        public Func<float> Frac;
    }

    partial class LauncherForm
    {
        VeilleSurface vei;
        int veiPage, veiSub, veiScroll, veiMaxScroll;
        Point veiMouse = new Point(-1, -1);
        sealed class VHit { public Rectangle R; public Action<MouseButtons> Act; }
        readonly List<VHit> veiHits = new List<VHit>();
        string veiHotKey = "";
        static readonly string[] VeiPages = { "play", "sante", "essais", "rapports", "reglages", "gauge", "chip", "garage" };
        // L'ordre du rail : Jouer, Performances, Santé, Essais, Rapports, Matériel, Garage, puis Réglages en bas.
        static readonly int[] VeiRail = { 0, 5, 1, 2, 3, 6, 7, 4 };
        HardwareInfo veiHw;
        int veiFanPct = -1, veiFanRpm = -1, veiFanTemp = -1; bool veiFanOk; DateTime veiFanAt;

        // La dernière partie, lue une fois par journal (et pas plus d'une fois par 15 s pendant une partie).
        string veiRunLog; DateTime veiRunAt, veiRunParsed; LarpRun veiRunData = new LarpRun();
        List<string[]> veiTune = new List<string[]>(); string veiWhy = ""; List<string> veiHints = new List<string>();
        List<CommunityRow> veiCommunity; string veiCommunityError; bool veiCommunityBusy;
        List<HistRow> veiHist = new List<HistRow>(); DateTime veiHistAt;

        void VeilleShell()
        {
            vei = new VeilleSurface { Dock = DockStyle.Fill, Cursor = Cursors.Default };
            vei.Draw = PaintVeille;
            vei.Hover = p => { veiMouse = p; var h = veiHits.LastOrDefault(x => x.R.Contains(p)); vei.Cursor = h != null ? Cursors.Hand : Cursors.Default; string k = h == null ? "" : h.R.ToString(); if (k != veiHotKey) { veiHotKey = k; vei.Invalidate(); } };
            vei.Tap = (p, b) => { if (autoplayPending) autoplayCancel = true; var h = veiHits.LastOrDefault(x => x.R.Contains(p)); if (h != null) { try { h.Act(b); } catch (Exception ex) { Log(ex.Message); } vei.Invalidate(); } };
            vei.Wheel = d => { veiScroll = Math.Max(0, Math.Min(veiMaxScroll, veiScroll - Math.Sign(d) * 56 * 2)); vei.Invalidate(); };
            // L'ancien en-tête (onglets Jouer / Performances / Matériel) restait visible au-dessus : il est caché, tout passe par le rail.
            if (leoTop != null) leoTop.Visible = false;
            Controls.Add(vei);
            vei.BringToFront();
            // La lecture du matériel part au premier affichage (PaintVeille) : avant, la fenêtre n'existe pas et le résultat serait perdu.
            var t = new Timer { Interval = 1000 };
            t.Tick += (s, e) => { if (vei.Visible) vei.Invalidate(); };
            t.Start();
            // --veille-shot <dossier> : enregistre chaque page en PNG puis ferme (pour vérifier l'interface sans cliquer).
            var argv = Environment.GetCommandLineArgs(); int at = Array.IndexOf(argv, "--veille-shot");
            if (at > 0 && at + 1 < argv.Length)
            {
                string dir = argv[at + 1]; var shot = new Timer { Interval = 12000 }; // le matériel (WMI) et la ventilation ont le temps d'être lus
                shot.Tick += (s, e) =>
                {
                    shot.Stop();
                    try
                    {
                        Directory.CreateDirectory(dir);
                        TopMost = true; WindowState = FormWindowState.Normal; Activate();
                        // La fenêtre entière (pas seulement la surface) : un reste de l'ancienne interface se verrait.
                        foreach (var size in new[] { ClientSize, MinimumSize - (Size - ClientSize) })
                        {
                            ClientSize = size; Application.DoEvents();
                            for (int p = 0; p < VeiPages.Length; p++)
                                for (int sub = 0; sub < (p == 4 ? 13 : 1); sub++)
                                {
                                    veiPage = p; veiSub = sub; veiScroll = 0;
                                    vei.Invalidate(); vei.Update(); Application.DoEvents(); System.Threading.Thread.Sleep(120);
                                    using (var bmp = new Bitmap(ClientSize.Width, ClientSize.Height)) { using (var gg = Graphics.FromImage(bmp)) gg.CopyFromScreen(PointToScreen(Point.Empty), Point.Empty, ClientSize); bmp.Save(Path.Combine(dir, size.Width + "-veille-" + p + (p == 4 ? "-" + sub : "") + ".png"), ImageFormat.Png); }
                                }
                        }
                    }
                    catch (Exception ex) { try { File.WriteAllText(Path.Combine(dir, "erreur.txt"), ex.ToString()); } catch (Exception) { } }
                    Application.Exit();
                };
                shot.Start();
            }
        }

        // Les touches : Entrée joue, Échap revient à Jouer puis quitte, F7 l'argent, S arrête le jeu, 1 à 5 les pages.
        bool VeiKey(Keys k)
        {
            if (k == Keys.Enter && veiPage == 0) LeoKey(Keys.Enter);
            else if (k == Keys.F7 && UseLarp) MoneyMenu();
            else if (k == Keys.Escape) { if (veiPage != 0) VeiGo(0); else Close(); }
            else if (k >= Keys.D1 && k <= Keys.D8) VeiGo(VeiRail[k - Keys.D1]);
            else if (k == Keys.S && veiPage == 0) StopGameCleanly();
            else return false;
            vei.Invalidate();
            return true;
        }

        void VeiGo(int page)
        {
            veiPage = page; veiScroll = 0; veiSub = page == 4 ? veiSub : 0;
            if (page == 3) VeiLoadCommunity(false);
            if (page == 1 || page == 0) veiRunLog = null;
            vei.Invalidate();
        }

        // ------------------------------------------------------------ les données
        LarpRun VeiRun()
        {
            try
            {
                string log = LarpNewestPlayLog();
                if (log == null) { veiRunData = new LarpRun(); return veiRunData; }
                var at = File.GetLastWriteTime(log);
                bool live = (DateTime.Now - at).TotalSeconds < 30;
                if (log == veiRunLog && at == veiRunAt && !live) return veiRunData;
                if (log == veiRunLog && live && (DateTime.Now - veiRunParsed).TotalSeconds < 15) return veiRunData;
                veiRunLog = log; veiRunAt = at; veiRunParsed = DateTime.Now;
                veiRunData = ParseRun(ReadShared(log));
                string why = "";
                veiTune = veiRunData.Fps.Count >= 5 ? LarpTune(veiRunData.Avg, veiRunData.Low, veiRunData.MemAvg, out why) : new List<string[]>();
                veiWhy = why;
                veiHints.Clear();
                string ana = Path.Combine(MesuresDir, "analyse-" + Path.GetFileNameWithoutExtension(log) + ".txt");
                if (File.Exists(ana)) veiHints = File.ReadAllLines(ana).Where(l => l.StartsWith("* ")).Select(l => l.Substring(2).Trim()).ToList();
            }
            catch (Exception) { }
            return veiRunData;
        }

        List<HistRow> VeiHistory()
        {
            if ((DateTime.Now - veiHistAt).TotalSeconds > 20) { veiHist = HistoryRead(); veiHistAt = DateTime.Now; }
            return veiHist;
        }

        void VeiLoadCommunity(bool force)
        {
            if (veiCommunityBusy || (veiCommunity != null && !force)) return;
            string key = GpuKey(gpuName);
            if (key.Length == 0) { veiCommunity = new List<CommunityRow>(); return; }
            veiCommunityBusy = true;
            new System.Threading.Thread(() =>
            {
                var rows = new List<CommunityRow>(); string error = null;
                try
                {
                    System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072;
                    using (var web = new System.Net.WebClient())
                    {
                        web.Headers["User-Agent"] = "Leonida-Nights-launcher"; web.Encoding = System.Text.Encoding.UTF8;
                        var items = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(web.DownloadString("https://api.github.com/repos/lerapeurdu62280-debug/leonida-nights/issues?state=all&per_page=100&labels=mat%C3%A9riel")) as object[];
                        if (items != null)
                            foreach (Dictionary<string, object> it in items)
                            {
                                var row = ParseReport(it.ContainsKey("body") ? it["body"] as string : null);
                                if (row != null && GpuKey(row.Gpu) == key && row.Mode != null && row.Tex != null) { row.Engine = "#" + it["number"] + ", " + DateTime.Parse(it["created_at"].ToString(), CultureInfo.InvariantCulture).ToString("dd/MM"); rows.Add(row); }
                            }
                    }
                }
                catch (Exception ex) { error = ex.Message; }
                Post(() => { veiCommunity = rows; veiCommunityError = error; veiCommunityBusy = false; if (vei != null) vei.Invalidate(); });
            }) { IsBackground = true }.Start();
        }

        // ------------------------------------------------------------ outils de peinture
        void Hit(Rectangle r, Action<MouseButtons> act) { veiHits.Add(new VHit { R = r, Act = act }); }
        bool Over(Rectangle r) { return r.Contains(veiMouse); }

        void Pill(Graphics g, Rectangle r, string text, bool hot, Action act, bool enabled = true)
        {
            bool over = enabled && Over(r);
            if (hot && enabled) { Vei.Coral_(g, r, r.Height / 2f, over); LeonidaArt.TxtIn(g, text, Vei.F(9.5f, true), LeonidaArt.Encre, new Rectangle(r.X, r.Y + (r.Height - 18) / 2, r.Width, 20), true); }
            else
            {
                Vei.Fill(g, r, r.Height / 2f, over ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(14, 255, 255, 255));
                Vei.Outline(g, r, r.Height / 2f, over ? Vei.Foam : Color.FromArgb(120, Vei.Dim));
                LeonidaArt.TxtIn(g, text, Vei.F(9.5f, true), enabled ? Vei.Foam : Vei.Dim, new Rectangle(r.X, r.Y + (r.Height - 18) / 2, r.Width, 20), true);
            }
            if (enabled && act != null) Hit(r, b => act());
        }

        // Le nombre de pixels d'un texte, pour caler un bouton sur son libellé.
        int PillW(Graphics g, string text) { return Vei.W(g, text, Vei.F(9.5f, true)) + 36; }

        string VeiGpuShort() { return gpuName.Replace("AMD ", "").Replace("Radeon ", "").Replace("NVIDIA ", "").Replace("GeForce ", "").Replace("Graphics", "").Trim(); }

        bool VeiReady { get { return playButton.Enabled || (UseLarp && !LarpInstalled); } }

        // ------------------------------------------------------------ le cadre
        bool veiHwAsked;
        void PaintVeille(Graphics g, Size size)
        {
            veiHits.Clear();
            if (!veiHwAsked) { veiHwAsked = true;
            new System.Threading.Thread(() => { HardwareInfo hi = null; try { hi = ReadHardware(); } catch (Exception ex) { Log(T("Lecture du matériel impossible : ", "Could not read the hardware: ") + ex.Message); } Post(() => { veiHw = hi; if (vei != null) vei.Invalidate(); }); }) { IsBackground = true }.Start();
            }
            int w = size.Width, h = size.Height;
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(12, 30, 34), Vei.Bg, 70f)) g.FillRectangle(b, 0, 0, w, h);
            using (var gp = new GraphicsPath()) { gp.AddEllipse(w * 0.45f, -h * 0.4f, w * 0.9f, h * 0.9f); using (var pb = new PathGradientBrush(gp)) { pb.CenterColor = Color.FromArgb(46, 40, 150, 140); pb.SurroundColors = new[] { Color.FromArgb(0, 40, 150, 140) }; g.FillPath(pb, gp); } }

            int railW = 92, tickH = 46, left = railW + 14, right = w - 24;
            PaintRail(g, railW, h - tickH);
            PaintHeader(g, left, 16, right);
            PaintTicker(g, 0, h - tickH, w, tickH);
            var area = new Rectangle(left, 92, right - left, h - tickH - 92 - 12);
            if (veiPage == 0) PaintPlay(g, area);
            else if (veiPage == 1) PaintSante(g, area);
            else if (veiPage == 2) PaintEssais(g, area);
            else if (veiPage == 3) PaintRapports(g, area);
            else if (veiPage == 5) PaintPerf(g, area);
            else if (veiPage == 6) PaintMateriel(g, area);
            else if (veiPage == 7) PaintGarage(g, area);
            else PaintReglages(g, area);
        }

        void PaintRail(Graphics g, int w, int h)
        {
            using (var b = new SolidBrush(Color.FromArgb(120, 6, 14, 16))) g.FillRectangle(b, 0, 0, w, h);
            using (var pen = new Pen(Vei.Line)) g.DrawLine(pen, w, 0, w, h);
            LeonidaArt.Logo(g, new RectangleF((w - 46) / 2f, 18, 46, 46));
            string[] names = { T("Jouer", "Play"), T("Santé", "Health"), T("Essais", "Trials"), T("Rapports", "Reports"), T("Réglages", "Settings"), T("Performances", "Performance"), T("Matériel", "Hardware"), T("Garage", "Garage") };
            int step = Math.Min(68, (h - 84 - 90 - 10) / 7);
            for (int k = 0; k < VeiRail.Length; k++)
            {
                int i = VeiRail[k];
                int y = k < VeiRail.Length - 1 ? 84 + k * step : h - 84;
                var r = new Rectangle(8, y, w - 16, 62);
                bool on = veiPage == i, over = Over(r);
                if (on) { Vei.Fill(g, r, 16, Color.FromArgb(150, Vei.CardHi)); Vei.Outline(g, r, 16, Vei.Line); }
                else if (over) Vei.Fill(g, r, 16, Color.FromArgb(22, 255, 255, 255));
                Vei.Icon(g, VeiPages[i], w / 2f, y + 22, on ? Vei.CoralHi : Vei.Dim);
                Vei.In(g, names[i], Vei.F(names[i].Length > 9 ? 7.8f : 8.8f, on), on ? Vei.Foam : Vei.Dim, new Rectangle(r.X - 4, y + 38, r.Width + 8, 18), true);
                int page = i;
                Hit(r, b => VeiGo(page));
            }
        }

        void PaintHeader(Graphics g, int x, int y, int right)
        {
            Vei.Txt(g, "Leonida Nights", Vei.F(17f, title: true), Vei.Foam, x, y);
            string sub = T("Lanceur PC", "PC launcher") + " · " + LarpName + (LarpVersion().Length > 0 ? " " + LarpVersion() : "") + " · v" + Updater.Version;
            Vei.Txt(g, sub, Vei.F(8.8f, mono: true), Vei.Dim, x, y + 34);
            // La pastille de mise à jour du lanceur, sous le titre.
            bool bad; string pill = UpdatePillText(out bad);
            if (pill != null)
            {
                int pw = Vei.W(g, pill, Vei.F(8.6f, true)) + 24; var pr = new Rectangle(x + 250, y + 5, pw, 22);
                Vei.Fill(g, pr, 11, Color.FromArgb(40, bad ? Vei.Warn : Vei.Mint)); Vei.Outline(g, pr, 11, Color.FromArgb(150, bad ? Vei.Warn : Vei.Mint));
                Vei.Txt(g, pill, Vei.F(8.6f, true), bad ? Vei.Warn : Vei.Mint, pr.X + 12, pr.Y + 3);
                Hit(pr, b => UpdatePillClick());
            }
            int ok = banner != null ? banner.States.Count(s => s == 1) : 0, total = banner != null ? banner.States.Length : 0;
            bool allOk = ok == total;
            string[][] cols = {
                new[] { T("CARTE GRAPHIQUE", "GRAPHICS CARD"), VeiGpuShort() + " · " + string.Format(T("{0:0} Go", "{0:0} GB"), vramGb), "" },
                new[] { T("MÉMOIRE (RAM)", "MEMORY (RAM)"), string.Format(T("{0:0} Go", "{0:0} GB"), ramGb), "" },
                new[] { T("STATUT", "STATUS"), allOk ? T("Système prêt", "System ready") : T("À vérifier", "To check"), allOk ? "ok" : "bad" } };
            string clock = DateTime.Now.ToString("HH:mm");
            int cx = right - Vei.W(g, clock, Vei.F(17f, mono: true, bold: true)) ;
            Vei.Txt(g, clock, Vei.F(17f, true, mono: true), Vei.Foam, cx, y + 8);
            cx -= 22;
            using (var pen = new Pen(Vei.Line)) g.DrawLine(pen, cx, y + 6, cx, y + 46);
            for (int i = 2; i >= 0; i--)
            {
                int cw = Math.Max(Vei.W(g, cols[i][0], Vei.F(7.8f, mono: true)), Vei.W(g, cols[i][1], Vei.F(10.5f, true)) + (i == 2 ? 14 : 0));
                cx -= cw + 44; // 22 px de marge de chaque côté du séparateur
                Vei.Txt(g, cols[i][0], Vei.F(7.8f, mono: true), Vei.Dim, cx + 22, y + 6);
                int tx = cx + 22;
                if (i == 2) { using (var br = new SolidBrush(allOk ? Vei.Mint : Vei.Warn)) g.FillEllipse(br, tx, y + 29, 8, 8); tx += 14; }
                Vei.Txt(g, cols[i][1], Vei.F(10.5f, true), i == 2 ? (allOk ? Vei.Mint : Vei.Warn) : Vei.Foam, tx, y + 24);
                if (i > 0) using (var pen = new Pen(Vei.Line)) g.DrawLine(pen, cx, y + 6, cx, y + 46);
            }
        }

        // Le bulletin : la dernière ligne du journal si elle est récente, sinon les nouvelles du moteur et des astuces.
        string[] VeiBulletin()
        {
            var list = new List<string>();
            try
            {
                var lines = logBox.Lines.Where(l => l.Trim().Length > 0).ToArray();
                if (lines.Length > 0)
                {
                    var last = lines[lines.Length - 1]; DateTime at;
                    if (last.Length > 10 && DateTime.TryParseExact(last.Substring(0, 8), "HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out at) && (DateTime.Now - at).TotalSeconds < 120)
                        list.Add(last.Substring(8).Trim());
                }
            }
            catch (Exception) { }
            if (larpNewTag != null) list.Add(string.Format(T("La version {0} de LARP est disponible", "LARP version {0} is available"), larpNewTag));
            if (list.Count == 0 || list.Count == 1 && larpNewTag != null) { list.Add(T("Vos sauvegardes sont copiées avant chaque partie", "Your saves are copied before each game")); list.Add(T("Plus de mémoire libre sur la carte = moins de saccades", "More free card memory = fewer stutters")); }
            return list.ToArray();
        }

        void PaintTicker(Graphics g, int x, int y, int w, int h)
        {
            using (var b = new SolidBrush(Color.FromArgb(150, 5, 12, 14))) g.FillRectangle(b, x, y, w, h);
            using (var pen = new Pen(Vei.Line)) g.DrawLine(pen, x, y, x + w, y);
            var tag = new Rectangle(12, y + 8, 124, 30);
            using (var path = LeonidaArt.Rounded(tag, 4)) using (var br = new LinearGradientBrush(tag, Vei.Coral, Vei.CoralHi, 0f)) g.FillPath(br, path);
            Vei.In(g, T("BULLETIN", "BULLETIN"), Vei.F(8.6f, true, mono: true), LeonidaArt.Encre, new Rectangle(tag.X, tag.Y + 7, tag.Width, 18), true);
            // À droite : langue, aide, quitter.
            int rx = w - 20;
            var links = new[] { new[] { T("Quitter", "Quit"), "q" }, new[] { T("Aide", "Help"), "a" }, new[] { (Fr ? "Français" : "English") + " ▾", "l" } };
            foreach (var l in links)
            {
                int lw = Vei.W(g, l[0], Vei.F(9f, mono: true)); rx -= lw;
                var r = new Rectangle(rx - 6, y + 8, lw + 12, 30);
                Vei.Txt(g, l[0], Vei.F(9f, mono: true), Over(r) ? Vei.Foam : Vei.Dim, rx, y + 15);
                string k = l[1];
                Hit(r, b => { if (k == "q") Close(); else if (k == "a") VeiHelp(); else VeiLangMenu(new Point(r.X, r.Y)); });
                rx -= 22;
            }
            var items = VeiBulletin(); int tx = 152, limit = rx - 10;
            var st = g.Save(); g.SetClip(new Rectangle(tag.Right + 8, y, Math.Max(10, limit - tag.Right - 8), h));
            for (int i = 0; i < items.Length && tx < limit; i++)
            {
                Vei.Txt(g, items[i], Vei.F(10f, true), Vei.Foam, tx, y + 14);
                tx += Vei.W(g, items[i], Vei.F(10f, true)) + 16;
                if (i < items.Length - 1) Vei.Txt(g, "/", Vei.F(10f, true), Vei.Coral, tx, y + 14);
                tx += 26;
            }
            g.Restore(st);
        }

        void VeiLangMenu(Point at)
        {
            var menu = new ContextMenuStrip();
            foreach (var l in new[] { new[] { "fr", "Français" }, new[] { "en", "English" } })
            {
                var code = l[0]; var item = new ToolStripMenuItem(l[1]) { Checked = code == Lang };
                item.Click += (s, e) => { if (code == Lang) return; SetLanguage(code); SaveSettings(); RestartLauncher(); };
                menu.Items.Add(item);
            }
            menu.Show(vei, new Point(at.X, at.Y - 60));
        }

        void VeiHelp()
        {
            MessageBox.Show(this, "Leonida Nights " + Updater.Version + "\n\n" + T("Un lanceur libre (GPL-3.0) pour jouer à Leonida avec LARP : réglages automatiques, essais, santé de la partie, rapports entre joueurs.\n\nTouches : Entrée = jouer · 1 à 7 = pages · F7 = argent · S = arrêter le jeu · Échap = retour.\n\nCode et problèmes : github.com/lerapeurdu62280-debug/leonida-nights", "A free launcher (GPL-3.0) to play Leonida with LARP: automatic settings, trials, game health, reports between players.\n\nKeys: Enter = play · 1 to 7 = pages · F7 = money · S = stop the game · Esc = back.\n\nCode and issues: github.com/lerapeurdu62280-debug/leonida-nights"), "Leonida Nights");
        }

        // ------------------------------------------------------------ la page Jouer
        void PaintPlay(Graphics g, Rectangle a)
        {
            int rightW = Math.Min(330, a.Width / 3), gap = 14;
            int heroW = a.Width - rightW - gap, heroH = (int)((a.Height - gap) * 0.64);
            var hero = new Rectangle(a.X, a.Y, heroW, heroH);
            // La grande carte : la plage de nuit, un voile sombre à gauche pour le texte.
            Vei.CardBox(g, hero, 26);
            Vei.DrawPhoto(g, hero, 26, 0.7f, 0.55f);
            var stc = g.Save(); using (var path = LeonidaArt.Rounded(hero, 26)) g.SetClip(path, CombineMode.Replace);
            using (var b = new LinearGradientBrush(hero, Color.Black, Color.Black, 0f))
            {
                b.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(245, 7, 17, 20), Color.FromArgb(215, 7, 17, 20), Color.FromArgb(40, 7, 17, 20), Color.FromArgb(0, 7, 17, 20) }, Positions = new[] { 0f, 0.35f, 0.7f, 1f } };
                g.FillRectangle(b, hero);
            }
            g.Restore(stc);
            Vei.Outline(g, hero, 26, Vei.Line);
            // Petite fenêtre : sans le surtitre et plus serré, pour que les boutons Préparer / Arrêter tiennent sous Jouer.
            bool tight = hero.Height < 400; int k = tight ? 0 : 24, dg = tight ? 50 : 70;
            int tx = hero.X + 44, ty = hero.Y + Math.Max(18, (hero.Height - (k + 128 + dg + 60 + 54)) / 2);
            if (!tight) Vei.Txt(g, T("LEONIDA NIGHTS", "LEONIDA NIGHTS"), Vei.F(8.6f, mono: true), Vei.Dim, tx, ty);
            bool ready = playButton.Enabled, larpMissing = UseLarp && !LarpInstalled;
            string t1 = ready ? T("Prêt pour", "Ready for") : T("Pas encore", "Not yet"), t2 = ready ? T("Leonida ?", "Leonida?") : T("prêt", "ready");
            Vei.Txt(g, t1, Vei.F(38f, title: true), Vei.Foam, tx, ty + k);
            Vei.Txt(g, t2, Vei.F(38f, title: true), Vei.Foam, tx, ty + k + 58);
            string desc = ready ? T("Lancez le jeu et retrouvez les rues, la côte et l'ambiance de Leonida.", "Start the game and find the streets, the coast and the mood of Leonida.") : (VeiWarn() ?? T("Une vérification attend : voyez l'état à droite.", "A check is waiting: see the state on the right."));
            Vei.Wrap(g, desc, Vei.F(11.5f), Vei.Foam, new Rectangle(tx, ty + k + 128, Math.Min(440, hero.Width - 88), dg - 14));
            // JOUER
            string label = larpMissing ? T("INSTALLER", "INSTALL") : (playButton.Text ?? "").Replace("→", "").Trim().ToUpperInvariant();
            if (label.Length == 0) label = T("JOUER", "PLAY");
            var pr = new Rectangle(tx, ty + k + 128 + dg, Math.Max(190, Vei.W(g, label, Vei.F(17f, title: true)) + 90), 60);
            bool ok = VeiReady;
            if (ok) Vei.Coral_(g, pr, 18, Over(pr)); else Vei.Fill(g, pr, 18, Color.FromArgb(70, 70, 70));
            Vei.Icon(g, "play", pr.X + 36, pr.Y + 30, ok ? LeonidaArt.Encre : Vei.Dim, 24);
            Vei.In(g, label, Vei.F(17f, title: true), ok ? LeonidaArt.Encre : Vei.Dim, new Rectangle(pr.X + 54, pr.Y + 15, pr.Width - 64, 32), true);
            Hit(pr, b => LeoKey(Keys.Enter));
            string prep = T("Préparer les pipelines", "Prepare the pipelines");
            var pp = new Rectangle(tx, pr.Bottom + 16, Vei.W(g, prep, Vei.F(9.5f, true)) + 44, 38);
            string stopTxt = T("Arrêter le jeu", "Stop the game");
            var ps = new Rectangle(pp.Right + 10, pp.Y, Vei.W(g, stopTxt, Vei.F(9.5f, true)) + 44, 38);
            if (pp.Bottom < hero.Bottom - 12) { Pill(g, pp, prep, false, PipelinePrepStart, ok); Pill(g, ps, stopTxt, false, StopGameCleanly, State() != GameState.None); }
            // L'état à droite du bouton.
            int sx = pr.Right + 24;
            using (var pen = new Pen(Vei.Line)) g.DrawLine(pen, sx - 12, pr.Y + 8, sx - 12, pr.Bottom - 8);
            if (sx + 160 < hero.Right)
            {
                Vei.Icon(g, ready ? "check" : "warn", sx + 20, pr.Y + 30, ready ? Vei.Mint : Vei.Warn, 36);
                Vei.Txt(g, ready ? T("Jeu prêt", "Game ready") : T("À régler", "To fix"), Vei.F(12f, true), ready ? Vei.Mint : Vei.Warn, sx + 50, pr.Y + 8);
                string st2 = larpLive ?? (LarpName + (LarpVersion().Length > 0 ? " " + LarpVersion() : "") + (larpNewTag != null ? " · " + larpNewTag + T(" dispo", " out") : ""));
                Vei.In(g, st2, Vei.F(9.2f), Vei.Dim, new Rectangle(sx + 50, pr.Y + 32, hero.Right - sx - 60, 20));
            }

            // La colonne de droite : dernière partie, essais, réglages recommandés.
            int rx = a.Right - rightW, cardH = (heroH - 2 * gap) / 3;
            var run = VeiRun(); var hist = VeiHistory();
            // 1. Dernière partie
            var c1 = new Rectangle(rx, a.Y, rightW, cardH);
            Vei.CardBox(g, c1, 20, Over(c1));
            Vei.DrawPhoto(g, new Rectangle(c1.X + 16, c1.Y + 16, cardH - 32, cardH - 32), 14, 0.55f, 0.6f);
            var lastLog = LarpNewestPlayLog(); string when = lastLog != null ? File.GetLastWriteTime(lastLog).ToString("HH'h'mm") : "—";
            Vei.Txt(g, T("DERNIÈRE PARTIE", "LAST GAME"), Vei.F(7.8f, mono: true), Vei.Dim, c1.X + cardH, c1.Y + 20);
            Vei.Txt(g, "Leonida, " + when, Vei.F(13f, true), Vei.Foam, c1.X + cardH, c1.Y + 38);
            string line = hist.Count > 0 ? string.Format(CultureInfo.CurrentCulture, T("Partie du {0} · {1:0.0} FPS", "Game of {0} · {1:0.0} FPS"), VeiDay(hist[hist.Count - 1].At), hist[hist.Count - 1].Avg)
                : run.Fps.Count >= 5 && lastLog != null ? string.Format(CultureInfo.CurrentCulture, T("Partie du {0:dd/MM} · {1:0.0} FPS", "Game of {0:dd/MM} · {1:0.0} FPS"), File.GetLastWriteTime(lastLog), run.Avg) : T("Pas encore de mesure", "No measure yet");
            Vei.In(g, line, Vei.F(9f), Vei.Dim, new Rectangle(c1.X + cardH, c1.Y + 64, rightW - cardH - 34, 18));
            Vei.Icon(g, "chev", c1.Right - 22, c1.Y + cardH / 2f, Vei.Dim, 16);
            Hit(c1, b => VeiGo(1));
            // 2. Essais automatiques
            var c2 = new Rectangle(rx, c1.Bottom + gap, rightW, cardH);
            Vei.CardBox(g, c2, 20);
            Vei.Icon(g, "essais", c2.X + 32, c2.Y + cardH / 2f, Vei.Dim, 24);
            Vei.Txt(g, T("Essais automatiques", "Automatic trials"), Vei.F(11.5f, true), Vei.Foam, c2.X + 62, c2.Y + 16);
            Vei.Wrap(g, T("3 parties de 3 minutes, le meilleur réglage est gardé", "3 games of 3 minutes, the best setting is kept"), Vei.F(9f), Vei.Dim, new Rectangle(c2.X + 62, c2.Y + 40, rightW - 62 - 118, 44));
            Pill(g, new Rectangle(c2.Right - 100, c2.Y + cardH / 2 - 17, 84, 34), T("Lancer", "Start"), false, LarpEssaiStart);
            // 3. Réglages recommandés
            var c3 = new Rectangle(rx, c2.Bottom + gap, rightW, heroH - 2 * cardH - 2 * gap);
            Vei.CardBox(g, c3, 20);
            Vei.Icon(g, "reglages", c3.X + 32, c3.Y + c3.Height / 2f, Vei.Dim, 24);
            Vei.Txt(g, T("Réglages recommandés", "Recommended settings"), Vei.F(11.5f, true), Vei.Foam, c3.X + 62, c3.Y + 16);
            int n = veiCommunity == null ? 0 : veiCommunity.Count;
            Vei.Wrap(g, n > 0 ? string.Format(T("{0} rapport(s) pour votre {1}", "{0} report(s) for your {1}"), n, GpuKey(gpuName).Length > 0 ? GpuKey(gpuName) : VeiGpuShort()) : T("Ce qui marche chez les joueurs qui ont la même carte", "What works for players with the same card"), Vei.F(9f), Vei.Dim, new Rectangle(c3.X + 62, c3.Y + 40, rightW - 62 - 90, 44));
            Pill(g, new Rectangle(c3.Right - 78, c3.Y + c3.Height / 2 - 17, 62, 34), T("Voir", "See"), false, () => VeiGo(3));

            // La rangée du bas : performance, mémoire de la carte, système.
            int by = hero.Bottom + gap, bh = a.Bottom - by;
            int sysW = rightW, perfW = (int)((heroW - gap) * 0.46), memW = heroW - gap - perfW;
            bool up = LarpGameUp();
            // Performance
            var cp = new Rectangle(a.X, by, perfW, bh); Vei.CardBox(g, cp, 20);
            Vei.Icon(g, "gauge", cp.X + 30, cp.Y + 28, Vei.Dim, 20);
            Vei.Txt(g, T("Performance", "Performance"), Vei.F(11.5f, true), Vei.Foam, cp.X + 50, cp.Y + 17);
            double fps = up && larpFps > 0 ? larpFps : run.Fps.Count > 0 ? run.Avg : 0;
            Vei.Txt(g, fps > 0 ? fps.ToString("0.0", CultureInfo.CurrentCulture) : "—", Vei.F(Math.Min(34f, Math.Max(20f, bh / 4f)), title: true), Vei.Foam, cp.X + 22, cp.Bottom - 92);
            Vei.Txt(g, "FPS", Vei.F(10f, true), Vei.Dim, cp.X + 24 + Vei.W(g, fps > 0 ? fps.ToString("0.0", CultureInfo.CurrentCulture) : "—", Vei.F(Math.Min(34f, Math.Max(20f, bh / 4f)), title: true)) + 6, cp.Bottom - 62);
            Vei.In(g, up ? T("En direct", "Live") : T("Moyenne, dernière partie", "Average, last game"), Vei.F(9f), Vei.Dim, new Rectangle(cp.X + 22, cp.Bottom - 32, 200, 18));
            VeiSpark(g, new Rectangle(cp.X + 210, cp.Y + 56, cp.Width - 230, cp.Height - 76), run.Fps, Vei.Mint);
            // Mémoire graphique
            var cm = new Rectangle(cp.Right + gap, by, memW, bh);
            double mem = up && larpMemPct > 0 ? larpMemPct : run.Mem.Count > 0 ? run.MemAvg : 0;
            bool full = mem >= 90;
            Vei.CardBox(g, cm, 20, full, full ? Color.FromArgb(150, Vei.Warn) : (Color?)null);
            Vei.Icon(g, "chip", cm.X + 30, cm.Y + 28, Vei.Dim, 20);
            Vei.Txt(g, T("Mémoire graphique", "Graphics memory"), Vei.F(11.5f, true), Vei.Foam, cm.X + 50, cm.Y + 17);
            string memT = mem > 0 ? mem.ToString("0") + " %" : "—";
            Vei.Txt(g, memT, Vei.F(Math.Min(34f, Math.Max(20f, bh / 4.2f)), title: true), full ? Vei.Warn : Vei.Mint, cm.X + 22, cm.Y + 50);
            int barX = cm.X + 22 + Vei.W(g, memT, Vei.F(Math.Min(34f, Math.Max(20f, bh / 4.2f)), title: true)) + 20, barW = cm.Right - barX - 24;
            if (barW > 60)
            {
                var br = new Rectangle(barX, cm.Y + 62, barW, 10); Vei.Fill(g, br, 5, Color.FromArgb(60, 255, 255, 255));
                if (mem > 0) Vei.Fill(g, new Rectangle(br.X, br.Y, (int)(br.Width * Math.Min(1, mem / 100)), br.Height), 5, full ? Vei.Warn : Vei.Mint);
                Vei.In(g, string.Format(T("Utilisation, {0:0.0} Go sur {1:0} Go", "Use, {0:0.0} GB of {1:0} GB"), mem / 100 * vramGb, vramGb), Vei.F(9f), Vei.Dim, new Rectangle(barX, cm.Y + 78, barW, 18));
            }
            if (bh > 130)
            {
                var tip = new Rectangle(cm.X + 18, cm.Bottom - 74, cm.Width - 36, 56);
                Vei.Fill(g, tip, 14, Color.FromArgb(70, 8, 16, 18)); Vei.Outline(g, tip, 14, Vei.Line);
                bool act = veiTune.Count > 0;
                Vei.Icon(g, act ? "warn" : "check", tip.X + 26, tip.Y + 28, act ? Vei.Warn : Vei.Mint, 24);
                string head = act ? VeiTuneTitle() : T("La mémoire de la carte est à l'aise", "The card memory is comfortable"), sub2 = act ? T("Un réglage conseillé, un clic.", "One suggested setting, one click.") : T("Rien à changer.", "Nothing to change.");
                Vei.Txt(g, head, Vei.F(10.2f, true), act ? Vei.Warn : Vei.Mint, tip.X + 52, tip.Y + 9);
                Vei.In(g, sub2, Vei.F(8.8f), Vei.Dim, new Rectangle(tip.X + 52, tip.Y + 30, tip.Width - 52 - 112, 18));
                if (act) Pill(g, new Rectangle(tip.Right - 102, tip.Y + 11, 90, 34), T("Appliquer", "Apply"), true, () => LarpApplyChanges(veiTune));
            }
            // Système
            var cs = new Rectangle(a.Right - sysW, by, sysW, bh); Vei.CardBox(g, cs, 20);
            Vei.Icon(g, "screen", cs.X + 30, cs.Y + 28, Vei.Dim, 20);
            Vei.Txt(g, T("Système", "System"), Vei.F(11.5f, true), Vei.Foam, cs.X + 50, cs.Y + 17);
            var rowsS = new[] { new[] { T("Carte graphique", "Graphics card"), VeiGpuShort() + " · " + vramGb.ToString("0") + " " + T("Go", "GB") }, new[] { T("Mémoire (RAM)", "Memory (RAM)"), ramGb.ToString("0") + " " + T("Go", "GB") }, new[] { "ReBAR", RebarText().Replace("ReBAR ", "") } };
            int ry = cs.Y + 52, rh = Math.Max(22, (cs.Bottom - ry - 14) / 4);
            for (int i = 0; i < 3; i++) { using (var pen = new Pen(Vei.Line)) g.DrawLine(pen, cs.X + 18, ry, cs.Right - 18, ry); Vei.Txt(g, rowsS[i][0], Vei.F(9.2f), Vei.Dim, cs.X + 18, ry + (rh - 16) / 2); Vei.Right(g, rowsS[i][1], Vei.F(9.4f, true), Vei.Foam, cs.Right - 18, ry + (rh - 16) / 2); ry += rh; }
            using (var pen = new Pen(Vei.Line)) g.DrawLine(pen, cs.X + 18, ry, cs.Right - 18, ry);
            Vei.Txt(g, T("Moteur " + LarpName, "Engine " + LarpName), Vei.F(9.2f), Vei.Dim, cs.X + 18, ry + (rh - 16) / 2);
            string eng = LarpInstalledTag().Length > 0 ? LarpInstalledTag() : "—";
            if (larpNewTag != null) { string nt = " · " + larpNewTag + T(" dispo", " out"); Vei.Right(g, nt, Vei.F(9.4f, true), Vei.Sun, cs.Right - 18, ry + (rh - 16) / 2); Vei.Right(g, eng, Vei.F(9.4f, true), Vei.Foam, cs.Right - 18 - Vei.W(g, nt, Vei.F(9.4f, true)), ry + (rh - 16) / 2); }
            else Vei.Right(g, eng, Vei.F(9.4f, true), Vei.Foam, cs.Right - 18, ry + (rh - 16) / 2);
        }

        // Les valeurs de LARP en clair (« 2 levels down » devient « 2 crans en moins »).
        string VeiValue(string key, string v)
        {
            switch (v)
            {
                case "1 level down": return T("1 cran en moins", "1 notch down");
                case "2 levels down": return T("2 crans en moins", "2 notches down");
                case "full": return T("complet", "full");
                case "quality": return T("qualité", "quality");
                case "balanced": return T("équilibré", "balanced");
                case "ultra performance": return T("ultra performance", "ultra performance");
                case "default": return T("défaut", "default");
            }
            return v;
        }
        string VeiChange(string[] c) { return LarpFields.First(f => f[0] == c[0])[1] + " " + VeiValue(c[0], c[1]); }
        string VeiTrialName(string[][] c) { return c.Length == 0 ? T("Réglages actuels", "Current settings") : string.Join(" + ", c.Select(VeiChange).ToArray()); }

        string VeiDay(string at) { DateTime d; return DateTime.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d.ToString("dd/MM") : at; }

        string VeiWarn()
        {
            string w2 = LeoWarning();
            return w2;
        }

        string VeiTuneTitle()
        {
            if (veiTune.Count == 0) return "";
            var c = veiTune[0];
            if (c[0] == "texture_detail") return T("Réduire les textures", "Lower the textures");
            if (c[0] == "upscaler_mode") return T("Alléger l'upscaler", "Lighten the upscaler");
            return T("Un réglage à changer", "One setting to change");
        }

        void VeiSpark(Graphics g, Rectangle r, List<double> v, Color c)
        {
            if (r.Width < 40 || r.Height < 20) return;
            using (var pen = new Pen(Color.FromArgb(40, 255, 255, 255))) { g.DrawLine(pen, r.X, r.Y, r.Right, r.Y); g.DrawLine(pen, r.X, r.Y + r.Height / 2, r.Right, r.Y + r.Height / 2); g.DrawLine(pen, r.X, r.Bottom, r.Right, r.Bottom); }
            if (v.Count < 2) { Vei.In(g, T("Pas de courbe : lancez une partie.", "No curve: play a game."), Vei.F(9f), Vei.Dim, new Rectangle(r.X + 10, r.Y + r.Height / 2 - 8, r.Width - 20, 18)); return; }
            int n = Math.Min(v.Count, 60); var pts = new List<PointF>();
            double max = Math.Max(30, Math.Ceiling(v.Max() / 10) * 10);
            for (int i = 0; i < n; i++) { double val = v[(int)((long)i * (v.Count - 1) / Math.Max(1, n - 1))]; pts.Add(new PointF(r.X + r.Width * i / (float)(n - 1), r.Bottom - (float)(r.Height * Math.Min(1.0, val / max)))); }
            var area = new List<PointF>(pts) { new PointF(r.Right, r.Bottom), new PointF(r.X, r.Bottom) };
            using (var b = new SolidBrush(Color.FromArgb(40, c))) g.FillPolygon(b, area.ToArray());
            using (var pen = new Pen(c, 2.2f) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts.ToArray());
            using (var b = new SolidBrush(c)) g.FillEllipse(b, pts[pts.Count - 1].X - 4, pts[pts.Count - 1].Y - 4, 8, 8);
        }

        // ------------------------------------------------------------ l'en-tête d'une page
        int PageHead(Graphics g, Rectangle a, string eyebrow, string title, string btn, Action act, bool hot = false)
        {
            Vei.Txt(g, eyebrow, Vei.F(8.2f, mono: true), Vei.Dim, a.X + 4, a.Y - 2);
            Vei.Txt(g, title, Vei.F(21f, title: true), Vei.Foam, a.X + 4, a.Y + 16);
            if (btn != null) { int bw = PillW(g, btn) + 12; Pill(g, new Rectangle(a.Right - bw, a.Y + 12, bw, 40), btn, hot, act); }
            return a.Y + 66;
        }

        void Para(Graphics g, string head, string text, Rectangle r, Color? col = null)
        {
            Vei.Txt(g, head, Vei.F(11f, true), col ?? Vei.Foam, r.X, r.Y);
            Vei.Wrap(g, text, Vei.F(9.4f), Vei.Dim, new Rectangle(r.X, r.Y + 22, r.Width, r.Height - 22));
        }

        // ------------------------------------------------------------ la page Santé
        void PaintSante(Graphics g, Rectangle a)
        {
            var run = VeiRun(); var hist = VeiHistory();
            int y = PageHead(g, a, T("SANTÉ", "HEALTH"), T("Santé de ma partie", "My game's health"), T("Test de 2 minutes", "2-minute test"), LarpTestStart);
            int gap = 14, rightW = Math.Min(380, a.Width / 3), leftW = a.Width - rightW - gap;
            var big = new Rectangle(a.X, y, leftW, a.Bottom - y);
            Vei.CardBox(g, big, 22);
            bool has = run.Fps.Count >= 5;
            bool memFull = has && run.MemAvg >= 90;
            string verdict = !has ? T("Pas assez de mesures", "Not enough measures") : memFull ? T("La mémoire de la carte est pleine", "The card memory is full") : run.Avg >= 30 ? T("La partie tourne bien", "The game runs well") : T("La partie manque de FPS", "The game lacks FPS");
            Vei.Txt(g, verdict, Vei.F(16f, true), memFull ? Vei.Warn : has ? Vei.Mint : Vei.Foam, big.X + 28, big.Y + 24);
            string sub = !has ? T("Lancez une partie en jeu (pas au menu) : la courbe se remplit toute seule.", "Play a game in-game (not at the menu): the curve fills by itself.") : veiTune.Count > 0 ? T("Réglage conseillé : ", "Suggested setting: ") + string.Join(", ", veiTune.Select(VeiChange).ToArray()) : T("Rien à changer pour l'instant.", "Nothing to change for now.");
            Vei.In(g, sub, Vei.F(10f), Vei.Dim, new Rectangle(big.X + 28, big.Y + 52, big.Width - 56 - (veiTune.Count > 0 ? 200 : 0), 20));
            if (veiTune.Count > 0) Pill(g, new Rectangle(big.Right - 190, big.Y + 24, 162, 40), T("Appliquer", "Apply"), true, () => LarpApplyChanges(veiTune));
            var last = LarpNewestPlayLog();
            string head = last != null ? string.Format(T("Partie du {0:dd/MM} à {0:HH:mm}, {1} relevés en jeu", "Game of {0:dd/MM} at {0:HH:mm}, {1} readings in game"), File.GetLastWriteTime(last), run.Fps.Count) : T("Aucune partie mesurée", "No game measured");
            Vei.Txt(g, head, Vei.F(9f, mono: true), Vei.Dim, big.X + 28, big.Y + 90);
            var graph = new Rectangle(big.X + 28, big.Y + 118, big.Width - 56, Math.Max(100, big.Height / 3));
            VeiSpark(g, graph, run.Fps, Vei.Coral);
            if (run.Mem.Count > 1) { var m2 = graph; VeiSparkLine(g, m2, run.Mem, 100, Color.FromArgb(120, 190, 255)); }
            int ly = graph.Bottom + 12;
            Vei.Txt(g, "●", Vei.F(9f), Vei.Coral, graph.X, ly); Vei.Txt(g, string.Format(CultureInfo.CurrentCulture, T("FPS · moyenne {0:0.0} · creux {1:0.0}", "FPS · average {0:0.0} · low {1:0.0}"), run.Avg, run.Low), Vei.F(9.4f), Vei.Foam, graph.X + 16, ly);
            Vei.Txt(g, "●", Vei.F(9f), Color.FromArgb(120, 190, 255), graph.X + 300, ly); Vei.Txt(g, string.Format(CultureInfo.InvariantCulture, T("Mémoire de la carte · {0:0} %, jusqu'à {1:0} %", "Card memory · {0:0}%, up to {1:0}%"), run.MemAvg, run.MemMax), Vei.F(9.4f), Vei.Foam, graph.X + 316, ly);
            int hy = ly + 34;
            Vei.Txt(g, T("Indices du moteur", "Engine hints"), Vei.F(11f, true), Vei.Foam, big.X + 28, hy);
            hy += 26;
            var hints = new List<string>(veiHints); if (veiWhy.Length > 0) hints.Insert(0, veiWhy);
            if (hints.Count == 0) hints.Add(T("Aucun indice : le moteur n'a rien relevé de gênant.", "No hint: the engine found nothing wrong."));
            foreach (var hnt in hints.Take(4))
            {
                int hh = Vei.WrapH(g, hnt, Vei.F(9.6f), big.Width - 80);
                if (hy + hh > big.Bottom - 12) break;
                using (var br = new SolidBrush(Vei.Coral)) g.FillEllipse(br, big.X + 30, hy + 6, 6, 6);
                Vei.Wrap(g, hnt, Vei.F(9.6f), Vei.Dim, new Rectangle(big.X + 48, hy, big.Width - 80, hh + 2));
                hy += hh + 8;
            }
            // Avant et après
            var hc = new Rectangle(a.Right - rightW, y, rightW, a.Bottom - y); Vei.CardBox(g, hc, 22);
            Vei.Txt(g, T("Avant et après", "Before and after"), Vei.F(12f, true), Vei.Foam, hc.X + 22, hc.Y + 20);
            Vei.Txt(g, T("DATE", "DATE"), Vei.F(7.8f, mono: true), Vei.Dim, hc.X + 22, hc.Y + 56); Vei.Right(g, "FPS", Vei.F(7.8f, mono: true), Vei.Dim, hc.Right - 100, hc.Y + 56);
            int row = hc.Y + 78;
            for (int i = Math.Max(0, hist.Count - 8); i < hist.Count && row + 40 < hc.Bottom; i++)
            {
                var hr = hist[i]; using (var pen = new Pen(Vei.Line)) g.DrawLine(pen, hc.X + 18, row, hc.Right - 18, row);
                Vei.Txt(g, VeiDay(hr.At) + " " + (hr.At.Length >= 16 ? hr.At.Substring(11, 5) : ""), Vei.F(9.4f), Vei.Foam, hc.X + 22, row + 11);
                Vei.Right(g, hr.Avg.ToString("0.0", CultureInfo.CurrentCulture), Vei.F(9.6f, true), Vei.Foam, hc.Right - 100, row + 11);
                if (i > 0 && hist[i - 1].Avg > 0) { double pc = (hr.Avg - hist[i - 1].Avg) * 100 / hist[i - 1].Avg; Vei.Right(g, (pc >= 0 ? "+" : "") + pc.ToString("0") + " %", Vei.F(9.4f, true), pc >= 0 ? Vei.Mint : Vei.Warn, hc.Right - 24, row + 11); }
                else Vei.Right(g, T("avant", "before"), Vei.F(9f), Vei.Dim, hc.Right - 24, row + 11);
                row += 38;
            }
            if (hist.Count == 0) Vei.Wrap(g, T("L'historique se remplit après chaque partie mesurée.", "The history fills after each measured game."), Vei.F(9.4f), Vei.Dim, new Rectangle(hc.X + 22, hc.Y + 84, hc.Width - 44, 60));
        }

        void VeiSparkLine(Graphics g, Rectangle r, List<double> v, double max, Color c)
        {
            if (v.Count < 2) return;
            int n = Math.Min(v.Count, 60); var pts = new List<PointF>();
            for (int i = 0; i < n; i++) { double val = v[(int)((long)i * (v.Count - 1) / Math.Max(1, n - 1))]; pts.Add(new PointF(r.X + r.Width * i / (float)(n - 1), r.Bottom - (float)(r.Height * Math.Min(1.0, val / max)))); }
            using (var pen = new Pen(c, 1.8f) { DashStyle = DashStyle.Dash }) g.DrawLines(pen, pts.ToArray());
        }

        // ------------------------------------------------------------ la page Essais
        void PaintEssais(Graphics g, Rectangle a)
        {
            string btn = essaiOn ? T("Essais en cours…", "Trials running…") : T("Lancer les essais", "Start the trials");
            int y = PageHead(g, a, T("ESSAIS", "TRIALS"), T("Quel réglage donne le plus de FPS ?", "Which setting gives the most FPS?"), btn, essaiOn ? (Action)null : LarpEssaiStart, true);
            int gap = 14, rightW = Math.Min(360, a.Width / 3), leftW = a.Width - rightW - gap;
            var left = new Rectangle(a.X, y, leftW, a.Bottom - y); Vei.CardBox(g, left, 22);
            Vei.Txt(g, T("Résultats de la dernière série", "Results of the last series"), Vei.F(12f, true), Vei.Foam, left.X + 24, left.Y + 20);
            // Les essais prévus ou faits : un mini-bloc par essai.
            var names = new List<string>(); var res = new List<double[]>();
            if (essaiList.Count > 0) { for (int i = 0; i < essaiList.Count; i++) { names.Add(VeiTrialName(essaiList[i])); res.Add(i < essaiResults.Count ? essaiResults[i] : null); } }
            else
            {
                string[] tex = { "full", "1 level down", "2 levels down" }, mode = { "quality", "balanced", "performance", "ultra performance" };
                int ti = EssaiStep(tex, LarpGet("texture_detail")), mi = EssaiStep(mode, LarpGet("upscaler_mode"));
                names.Add(T("Réglages actuels", "Current settings")); res.Add(null);
                if (ti < 2) { names.Add(VeiChange(new[] { "texture_detail", tex[ti + 1] })); res.Add(null); }
                if (mi < 3 && LarpGet("upscaler") != "default" && LarpGet("upscaler") != "off") { names.Add(VeiChange(new[] { "upscaler_mode", mode[mi + 1] })); res.Add(null); }
            }
            double bestScore = -1; int best = -1;
            for (int i = 0; i < res.Count; i++) if (res[i] != null) { double sc = 0.5 * res[i][0] + 0.5 * res[i][1]; if (sc > bestScore) { bestScore = sc; best = i; } }
            int cols = Math.Min(2, Math.Max(1, res.Count)), cw = (left.Width - 48 - 12 * (cols - 1)) / cols, rowsN = (res.Count + cols - 1) / cols, ch = Math.Max(100, Math.Min(170, (left.Height - 56 - 70) / rowsN - 12)), cy = left.Y + 56;
            for (int i = 0; i < res.Count; i++)
            {
                var cr = new Rectangle(left.X + 24 + (i % cols) * (cw + 12), cy + (i / cols) * (ch + 12), cw, ch);
                bool isBest = i == best && res.Count(x => x != null) > 1, running = essaiOn && i == essaiIdx;
                Vei.CardBox(g, cr, 16, isBest || running, isBest ? Vei.Mint : running ? Vei.CoralHi : (Color?)null);
                Vei.Txt(g, ((char)('A' + i)).ToString() + (isBest ? " ★" : ""), Vei.F(12f, true, title: true), isBest ? Vei.Mint : Vei.Dim, cr.X + 16, cr.Y + 12);
                Vei.In(g, names[i], Vei.F(9.6f, true), Vei.Foam, new Rectangle(cr.X + 52, cr.Y + 14, cr.Width - 68, 18));
                if (res[i] != null)
                {
                    Vei.Txt(g, res[i][0].ToString("0.0", CultureInfo.CurrentCulture), Vei.F(20f, title: true), Vei.Foam, cr.X + 16, cr.Y + 44);
                    Vei.Right(g, string.Format(T("carte {0:0} %", "card {0:0}%"), res[i][2]), Vei.F(9.4f, true), res[i][2] >= 95 ? Vei.Warn : Vei.Dim, cr.Right - 16, cr.Y + 52);
                    Vei.Txt(g, T("FPS · creux ", "FPS · low ") + res[i][1].ToString("0.0", CultureInfo.CurrentCulture), Vei.F(8.6f), Vei.Dim, cr.X + 16, cr.Y + 78);
                }
                else Vei.Txt(g, running ? T("en cours…", "running…") : T("à mesurer", "to measure"), Vei.F(10f), running ? Vei.CoralHi : Vei.Dim, cr.X + 16, cr.Y + 56);
            }
            int by = cy + ((res.Count + cols - 1) / cols) * (ch + 12) + 8;
            if (essaiResults.Count > 0 && !essaiOn && best > 0 && by + 44 < left.Bottom)
            {
                var keep = new Rectangle(left.X + 24, by, 200, 40); var ap = new Rectangle(keep.Right + 12, by, 220, 40);
                Pill(g, keep, T("Garder mes réglages", "Keep my settings"), false, () => { });
                int bb = best; Pill(g, ap, T("Appliquer ", "Apply ") + (char)('A' + bb), true, () => { if (essaiList.Count > bb) LarpApplyChanges(essaiList[bb].ToList()); });
            }
            // À droite : comment ça marche, avec l'avancement.
            var rc = new Rectangle(a.Right - rightW, y, rightW, a.Bottom - y); Vei.CardBox(g, rc, 22);
            Vei.Txt(g, T("Comment ça marche", "How it works"), Vei.F(12f, true), Vei.Foam, rc.X + 22, rc.Y + 20);
            int sy = rc.Y + 58;
            for (int i = 0; i < Math.Max(res.Count, 3); i++)
            {
                bool done = i < essaiResults.Count, now = essaiOn && i == essaiIdx;
                var dot = new Rectangle(rc.X + 22, sy, 26, 26);
                Vei.Fill(g, dot, 13, done ? Color.FromArgb(60, Vei.Mint) : now ? Color.FromArgb(70, Vei.CoralHi) : Color.FromArgb(30, 255, 255, 255));
                Vei.In(g, done ? "✓" : (i + 1).ToString(), Vei.F(9.4f, true), done ? Vei.Mint : now ? Vei.CoralHi : Vei.Dim, new Rectangle(dot.X, dot.Y + 4, dot.Width, 18), true);
                string st = done ? string.Format(T("Essai {0} terminé : {1:0.0} FPS", "Trial {0} done: {1:0.0} FPS"), (char)('A' + i), essaiResults[i][0]) : now ? string.Format(T("Essai {0} en cours : rechargez votre partie et jouez au même endroit", "Trial {0} running: load your game and play at the same place"), (char)('A' + i)) : string.Format(T("Essai {0} : 3 minutes (1 de chauffe, 2 mesurées)", "Trial {0}: 3 minutes (1 warm-up, 2 measured)"), (char)('A' + i));
                int th = Vei.WrapH(g, st, Vei.F(9.4f), rc.Width - 90);
                Vei.Wrap(g, st, Vei.F(9.4f), done || now ? Vei.Foam : Vei.Dim, new Rectangle(rc.X + 62, sy + 3, rc.Width - 90, th + 2));
                sy += Math.Max(36, th + 12);
            }
            Vei.Wrap(g, T("Le jeu se relance à chaque essai. Vos réglages d'avant sont remis si vous refusez ou si le jeu se ferme avant la fin.", "The game restarts for each trial. Your previous settings are put back if you refuse or if the game closes early."), Vei.F(9.2f), Vei.Dim, new Rectangle(rc.X + 22, Math.Min(sy + 10, rc.Bottom - 80), rc.Width - 44, 70));
            if (essaiOn) Pill(g, new Rectangle(rc.X + 22, rc.Bottom - 56, rc.Width - 44, 38), T("Arrêter les essais", "Stop the trials"), false, EssaiAbort);
        }

        // ------------------------------------------------------------ la page Rapports
        void PaintRapports(Graphics g, Rectangle a)
        {
            int y = PageHead(g, a, T("RAPPORTS", "REPORTS"), T("Aider les autres, et vous aider", "Help others, and yourself"), null, null);
            int rx = a.Right - 270;
            Vei.Fill(g, new Rectangle(rx, a.Y + 18, 270, 30), 15, Color.FromArgb(40, Vei.Mint)); Vei.Outline(g, new Rectangle(rx, a.Y + 18, 270, 30), 15, Color.FromArgb(120, Vei.Mint));
            Vei.In(g, T("Rien n'est envoyé sans vous", "Nothing is sent without you"), Vei.F(9.4f, true), Vei.Mint, new Rectangle(rx, a.Y + 24, 270, 20), true);
            int gap = 14, colW = (a.Width - gap) / 2;
            // Colonne gauche : les réglages des autres joueurs.
            var c1 = new Rectangle(a.X, y, colW, (int)((a.Bottom - y) * 0.56)); Vei.CardBox(g, c1, 22);
            Vei.Txt(g, T("Réglages des autres joueurs", "Other players' settings"), Vei.F(12f, true), Vei.Foam, c1.X + 22, c1.Y + 18);
            string key = GpuKey(gpuName);
            Vei.Txt(g, string.Format(T("Rapports publics pour une carte comme la vôtre ({0}).", "Public reports for a card like yours ({0})."), key.Length > 0 ? key : "?"), Vei.F(9.2f), Vei.Dim, c1.X + 22, c1.Y + 42);
            int ty = c1.Y + 72;
            string[] heads = { T("RAPPORT", "REPORT"), "FPS", T("CARTE", "CARD"), T("TEXTURES", "TEXTURES"), "UPSCALER" };
            int[] xs = { 22, 130, 190, 262, 385 };
            for (int i = 0; i < 5; i++) Vei.Txt(g, heads[i], Vei.F(7.6f, mono: true), Vei.Dim, c1.X + xs[i], ty);
            ty += 22;
            if (veiCommunity == null) { Vei.Txt(g, T("Lecture des rapports…", "Reading the reports…"), Vei.F(9.6f), Vei.Dim, c1.X + 22, ty + 6); VeiLoadCommunity(false); }
            else if (veiCommunityError != null) Vei.Wrap(g, T("Lecture impossible : ", "Could not read: ") + veiCommunityError, Vei.F(9.4f), Vei.Warn, new Rectangle(c1.X + 22, ty + 6, c1.Width - 44, 40));
            else if (veiCommunity.Count == 0) Vei.Wrap(g, T("Aucun rapport utilisable pour votre carte pour l'instant. Plus il y en a, meilleur sera le conseil : acceptez l'envoi automatique ci-dessous.", "No usable report for your card yet. The more there are, the better the advice: accept automatic sending below."), Vei.F(9.4f), Vei.Dim, new Rectangle(c1.X + 22, ty + 6, c1.Width - 44, 60));
            else
                foreach (var r in veiCommunity.OrderByDescending(x => x.Fps).Take(Math.Max(1, (c1.Bottom - ty - 110) / 34)))
                {
                    using (var pen = new Pen(Vei.Line)) g.DrawLine(pen, c1.X + 18, ty, c1.Right - 18, ty);
                    Vei.Txt(g, r.Engine, Vei.F(9.2f), Vei.Foam, c1.X + xs[0], ty + 8); Vei.Txt(g, r.Fps.ToString("0.0", CultureInfo.CurrentCulture), Vei.F(9.4f, true), Vei.Foam, c1.X + xs[1], ty + 8);
                    Vei.Txt(g, r.Mem.ToString("0") + " %", Vei.F(9.2f), r.Mem >= 95 ? Vei.Warn : Vei.Foam, c1.X + xs[2], ty + 8);
                    Vei.In(g, r.Tex, Vei.F(9f), Vei.Foam, new Rectangle(c1.X + xs[3], ty + 8, xs[4] - xs[3] - 6, 18)); Vei.In(g, r.Mode, Vei.F(9f), Vei.Foam, new Rectangle(c1.X + xs[4], ty + 8, c1.Width - xs[4] - 16, 18));
                    ty += 34;
                }
            if (veiCommunity != null && veiCommunity.Count > 0 && veiCommunity.Count < 3) Vei.Txt(g, T("Peu de rapports : une piste, pas une preuve.", "Few reports: a lead, not proof."), Vei.F(9f), Vei.Sun, c1.X + 22, c1.Bottom - 84);
            Pill(g, new Rectangle(c1.X + 22, c1.Bottom - 56, 190, 38), T("Appliquer le meilleur", "Apply the best"), true, LarpCommunity);
            Pill(g, new Rectangle(c1.X + 224, c1.Bottom - 56, 120, 38), T("Actualiser", "Refresh"), false, () => { veiCommunity = null; VeiLoadCommunity(true); });
            // Colonne gauche, bas : rapport pour les développeurs de LARP.
            var c2 = new Rectangle(a.X, c1.Bottom + gap, colW, a.Bottom - c1.Bottom - gap); Vei.CardBox(g, c2, 22);
            Vei.Txt(g, T("Rapport pour les développeurs de LARP", "Report for the LARP developers"), Vei.F(12f, true), Vei.Foam, c2.X + 22, c2.Y + 16);
            int sw = (c2.Width - 44 - 24) / 3;
            string[][] steps = { new[] { T("1. Le zip", "1. The zip"), T("Journaux et réglages, posés sur le Bureau.", "Logs and settings, put on the Desktop.") }, new[] { T("2. Vous relisez", "2. You read it"), T("Il peut contenir votre nom Windows.", "It may contain your Windows name.") }, new[] { T("3. Vous publiez", "3. You publish"), T("Page GitHub préremplie.", "Pre-filled GitHub page.") } };
            for (int i = 0; i < 3; i++) Para(g, steps[i][0], steps[i][1], new Rectangle(c2.X + 22 + i * (sw + 12), c2.Y + 48, sw, 64));
            Pill(g, new Rectangle(c2.X + 22, c2.Bottom - 56, 190, 38), T("Préparer le rapport", "Prepare the report"), false, LarpDevReport);
            Vei.Txt(g, "github.com/larpcity/larp", Vei.F(8.8f, mono: true), Vei.Dim, c2.X + 226, c2.Bottom - 46);
            // Colonne droite : ce qui est envoyé, avec les interrupteurs.
            var c3 = new Rectangle(a.X + colW + gap, y, colW, a.Bottom - y); Vei.CardBox(g, c3, 22);
            Vei.Txt(g, T("Ce qui est envoyé", "What is sent"), Vei.F(12f, true), Vei.Foam, c3.X + 22, c3.Y + 18);
            var opts = VeiPrivacyOpts();
            int oy = c3.Y + 54;
            foreach (var o in opts) { oy = DrawOpt(g, o, new Rectangle(c3.X + 22, oy, c3.Width - 44, 58)); }
            string how = T("Sur le dépôt public du lanceur, jamais ailleurs. Les rapports déjà publiés restent sur GitHub.", "On the launcher's public repository, nowhere else. Reports already published stay on GitHub.");
            Vei.Wrap(g, how, Vei.F(9f), Vei.Dim, new Rectangle(c3.X + 22, Math.Min(oy + 8, c3.Bottom - 50), c3.Width - 44, 44));
        }

        // ------------------------------------------------------------ la page Réglages
        string[] VeiSubNames { get { return new[] { T("Image", "Picture"), T("Jeu et commandes", "Game and controls"), T("Moteur LARP", "LARP engine"), T("Sauvegardes et espace", "Saves and space"), T("Lanceur", "Launcher"), T("Rapports et vie privée", "Reports and privacy"), T("Profils et partage", "Profiles and sharing"),
            T("Qualité du jeu", "Game quality"), T("Ombres et lumière", "Shadows and light"), T("Textures et distances", "Textures and distances"), T("Eau, nature et effets", "Water, nature, effects"), T("Moteur avancé", "Advanced engine"), T("Clavier et souris", "Keyboard and mouse") }; } }
        // L'ordre du menu : d'abord l'image, puis la qualité fine, puis le jeu, le moteur et le lanceur.
        static readonly int[] VeiSubOrder = { 0, 7, 8, 9, 10, 11, 1, 12, 2, 3, 4, 5, 6 };

        void PaintReglages(Graphics g, Rectangle a)
        {
            int y = PageHead(g, a, T("RÉGLAGES", "SETTINGS"), T("Tout régler, sans fouiller", "Everything set, no digging"), T("Réglages auto pour ce PC", "Auto settings for this PC"), LarpAutoConfigure);
            int menuW = 210, gap = 14;
            string[] names = VeiSubNames;
            int itemH = Math.Max(30, Math.Min(46, (a.Bottom - y) / VeiSubOrder.Length));
            for (int k = 0; k < VeiSubOrder.Length; k++)
            {
                int i = VeiSubOrder[k];
                var r = new Rectangle(a.X, y + k * itemH, menuW, itemH - 4); bool on = i == veiSub;
                if (on) { Vei.Fill(g, r, 14, Color.FromArgb(150, Vei.CardHi)); Vei.Outline(g, r, 14, Vei.Line); } else if (Over(r)) Vei.Fill(g, r, 14, Color.FromArgb(18, 255, 255, 255));
                Vei.In(g, names[i], Vei.F(itemH < 38 ? 9.6f : 10.4f, on), on ? Vei.Foam : Vei.Dim, new Rectangle(r.X + 16, r.Y + (r.Height - 18) / 2, r.Width - 24, 22));
                int si = i; Hit(r, b => { veiSub = si; veiScroll = 0; });
            }
            var card = new Rectangle(a.X + menuW + gap, y, a.Width - menuW - gap, a.Bottom - y);
            Vei.CardBox(g, card, 22);
            var opts = VeiOpts(veiSub).ToList();
            int rowH = 56, total = opts.Count * rowH + 16;
            veiMaxScroll = Math.Max(0, (total - card.Height + rowH - 1) / rowH * rowH);
            veiScroll = Math.Min(veiScroll, veiMaxScroll);
            var st = g.Save(); g.SetClip(new Rectangle(card.X + 1, card.Y + 1, card.Width - 2, card.Height - 2));
            int oy = card.Y + 8 - veiScroll;
            for (int i = 0; i < opts.Count; i++)
            {
                if (oy >= card.Y && oy + rowH <= card.Bottom - 4) // le texte GDI ignore le découpage : seulement les lignes entières
                {
                    if (i > 0) using (var pen = new Pen(Color.FromArgb(60, Vei.Line))) g.DrawLine(pen, card.X + 20, oy, card.Right - 20, oy);
                    DrawOpt(g, opts[i], new Rectangle(card.X + 20, oy, card.Width - 40, rowH));
                }
                oy += rowH;
            }
            g.Restore(st);
            if (veiMaxScroll > 0)
            {
                int th = Math.Max(30, card.Height * card.Height / total), ty = card.Y + (int)((card.Height - th) * (veiScroll / (float)veiMaxScroll));
                Vei.Fill(g, new Rectangle(card.Right - 8, ty, 4, th), 2, Color.FromArgb(90, Vei.Dim));
            }
        }

        // Dessine une ligne de réglage dans r (titre et aide à gauche, contrôle à droite) ; renvoie le y de la ligne suivante.
        int DrawOpt(Graphics g, VOpt o, Rectangle r)
        {
            int right = r.Right, cy = r.Y + r.Height / 2;
            int ctlW = 0;
            switch (o.Kind)
            {
                case "seg":
                    {
                        var f = Vei.F(9.2f, true); int x = right; var rects = new Rectangle[o.Labels.Length];
                        int total = 6; foreach (var l in o.Labels) total += Vei.W(g, l, f) + 26;
                        if (total > r.Width * 0.62) goto case "sel";
                        var box = new Rectangle(right - total, cy - 17, total, 34); ctlW = total;
                        Vei.Fill(g, box, 17, Color.FromArgb(70, 4, 10, 12)); Vei.Outline(g, box, 17, Vei.Line);
                        x = box.X + 3;
                        for (int i = 0; i < o.Labels.Length; i++)
                        {
                            int sw = Vei.W(g, o.Labels[i], f) + 26; var sr = new Rectangle(x, box.Y + 3, sw, 28);
                            bool on = i == o.Cur(), off = o.Off != null && o.Off(i);
                            if (on) Vei.Fill(g, sr, 14, Vei.Foam);
                            else if (!off && Over(sr)) Vei.Fill(g, sr, 14, Color.FromArgb(26, 255, 255, 255));
                            Vei.In(g, o.Labels[i], f, on ? LeonidaArt.Encre : off ? Color.FromArgb(90, Vei.Dim) : Vei.Dim, new Rectangle(sr.X, sr.Y + 5, sr.Width, 20), true);
                            if (off) using (var pen = new Pen(Color.FromArgb(90, Vei.Dim))) g.DrawLine(pen, sr.X + 13, sr.Y + 14, sr.Right - 13, sr.Y + 14);
                            else { int pi = i; Hit(sr, b => o.Pick(pi)); }
                            x += sw;
                        }
                        break;
                    }
                case "sel":
                    {
                        var f = Vei.F(9.4f, true); string cur = o.Labels != null && o.Cur != null ? o.Labels[Math.Max(0, Math.Min(o.Labels.Length - 1, o.Cur()))] : o.Val != null ? o.Val() : "";
                        int w2 = Math.Min((int)(r.Width * 0.5), Vei.W(g, cur, f) + 56); var box = new Rectangle(right - w2, cy - 18, w2, 36); ctlW = w2;
                        Vei.Fill(g, box, 18, Over(box) ? Color.FromArgb(40, 255, 255, 255) : Color.FromArgb(70, 4, 10, 12)); Vei.Outline(g, box, 18, Vei.Line);
                        Vei.In(g, cur, f, Vei.Foam, new Rectangle(box.X + 16, box.Y + 8, box.Width - 40, 20));
                        Vei.Txt(g, "⌄", Vei.F(10f, true), Vei.Dim, box.Right - 24, box.Y + 6);
                        var o2 = o; Hit(box, b => VeiPickMenu(o2, new Point(box.X, box.Bottom)));
                        break;
                    }
                case "sw":
                    {
                        var box = new Rectangle(right - 48, cy - 13, 48, 26); bool on = o.On(); ctlW = 48;
                        Vei.Fill(g, box, 13, on ? Vei.Mint : Color.FromArgb(70, 255, 255, 255));
                        using (var br = new SolidBrush(on ? LeonidaArt.Encre : Vei.Foam)) g.FillEllipse(br, on ? box.Right - 23 : box.X + 3, box.Y + 3, 20, 20);
                        Hit(box, b => o.Set(!o.On()));
                        break;
                    }
                case "btn":
                    {
                        int bw = Vei.W(g, o.BtnText, Vei.F(9.5f, true)) + 36; ctlW = bw;
                        Pill(g, new Rectangle(right - bw, cy - 18, bw, 36), o.BtnText, o.Hot, o.Click);
                        break;
                    }
                case "path":
                    {
                        int bw = Vei.W(g, o.BtnText, Vei.F(9.5f, true)) + 36; string p = o.Val();
                        int cw = Math.Min((int)(r.Width * 0.36), Vei.W(g, p, Vei.F(8.8f, mono: true)) + 12); ctlW = bw + 12 + cw;
                        Pill(g, new Rectangle(right - bw, cy - 18, bw, 36), o.BtnText, false, o.Click);
                        Vei.In(g, p, Vei.F(8.8f, mono: true), Vei.Dim, new Rectangle(right - bw - 12 - cw, cy - 8, cw, 18));
                        break;
                    }
                case "gauge":
                    {
                        var bar = new Rectangle(right - 260, cy - 5, 220, 10); ctlW = 260;
                        Vei.Fill(g, bar, 5, Color.FromArgb(60, 255, 255, 255)); float fr = Math.Max(0, Math.Min(1, o.Frac()));
                        if (fr > 0) Vei.Fill(g, new Rectangle(bar.X, bar.Y, Math.Max(10, (int)(bar.Width * fr)), bar.Height), 5, fr > 0.9f ? Vei.Warn : Vei.Coral);
                        Vei.Right(g, ((int)Math.Round(fr * 100)) + " %", Vei.F(9.4f, true, mono: true), Vei.Foam, right, cy - 8);
                        break;
                    }
            }
            Vei.Txt(g, o.Title, Vei.F(10.6f, true), Vei.Foam, r.X, r.Y + 8);
            string desc = o.Desc == null ? "" : o.Desc;
            if (desc.Length > 0) Vei.In(g, desc, Vei.F(8.8f), Vei.Dim, new Rectangle(r.X, r.Y + 30, Math.Max(80, r.Width - ctlW - 24), 18));
            return r.Y + r.Height;
        }

        void VeiPickMenu(VOpt o, Point at)
        {
            if (o.Labels == null) { if (o.Click != null) o.Click(); return; }
            var menu = new ContextMenuStrip();
            for (int i = 0; i < o.Labels.Length; i++)
            {
                int idx = i; var it = new ToolStripMenuItem(o.Labels[i]) { Checked = o.Cur != null && o.Cur() == i, Enabled = o.Off == null || !o.Off(i) };
                it.Click += (s, e) => { o.Pick(idx); vei.Invalidate(); };
                menu.Items.Add(it);
            }
            menu.Show(vei, at);
        }

        // ------------------------------------------------------------ les options
        bool VeiOkToChange()
        {
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de modifier les réglages.", "Close the game before changing the settings.")); return false; }
            return true;
        }

        void VeiSetLarp(string key, string value)
        {
            if (!VeiOkToChange()) return;
            try { LarpSet(key, value); } catch (Exception ex) { Log("LARP " + key + " : " + ex.Message); }
            Refresh2();
        }

        VOpt LSeg(string title, string desc, string key, string[] values, string[] labels, bool dlssNeedsNvidia = false)
        {
            return new VOpt
            {
                Kind = "seg", Title = title, Desc = desc, Labels = labels,
                Cur = () => Math.Max(0, Array.IndexOf(values, LarpGet(key))),
                Pick = i => VeiSetLarp(key, values[i]),
                Off = i => dlssNeedsNvidia && values[i] == "dlss" && !hasNvidia
            };
        }
        VOpt LSel(string title, string desc, string key, string[] values, string[] labels)
        {
            var o = LSeg(title, desc, key, values, labels); o.Kind = "sel"; return o;
        }
        VOpt Switch(string title, string desc, Func<bool> get, Action<bool> set) { return new VOpt { Kind = "sw", Title = title, Desc = desc, On = get, Set = set }; }
        VOpt Button(string title, string desc, string text, Action act, bool hot = false) { return new VOpt { Kind = "btn", Title = title, Desc = desc, BtnText = text, Click = act, Hot = hot }; }
        VOpt PathOpt(string title, string desc, Func<string> val, string text, Action act) { return new VOpt { Kind = "path", Title = title, Desc = desc, Val = val, BtnText = text, Click = act }; }
        VOpt SettingSw(string title, string desc, string key, bool defaultOn)
        {
            return Switch(title, desc, () => { var v = ReadSetting(key); return v == null ? defaultOn : v == "1"; }, on => { WriteSetting(key, on ? "1" : "0"); SaveSettings(); });
        }
        void OpenFolder(string dir) { try { Directory.CreateDirectory(dir); Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true }); } catch (Exception ex) { Log(ex.Message); } }

        List<VOpt> VeiPrivacyOpts()
        {
            return new List<VOpt> {
                Switch(T("Envoi automatique après chaque partie", "Automatic sending after each game"), T("Matériel, réglages et FPS. Jamais vos chemins ni votre nom", "Hardware, settings and FPS. Never your paths or name"), () => AutoReportOk, on => { WriteSetting("report_auto2", on ? "1" : "0"); SaveSettings(); if (on) SendReport("hardware", "", true, false); }),
                Switch(T("Joindre les journaux complets", "Attach the full logs"), T("Plus lourd, utile aux développeurs", "Heavier, useful to developers"), () => SessionLogsOn, on => { WriteSetting("share_logs", on ? "1" : "0"); WriteSetting("share_logs_v", "3"); SaveSettings(); }),
                Button(T("Voir ce qui part", "See what is sent"), T("Le menu des rapports : envoi, signalement, dossier", "The reports menu: send, report, folder"), T("Voir", "See"), ReportMenu),
                Button(T("Ne plus rien envoyer", "Send nothing any more"), T("Les rapports déjà publiés restent sur GitHub", "Reports already published stay on GitHub"), T("Couper", "Turn off"), () => { WriteSetting("report_auto2", "0"); WriteSetting("share_logs", "0"); WriteSetting("share_logs_v", "3"); SaveSettings(); Log(T("Plus aucun envoi automatique.", "No more automatic sending.")); }) };
        }

        List<VOpt> VeiOpts(int sub)
        {
            var l = new List<VOpt>();
            string d = T("Défaut", "Default");
            if (sub == 0)
            {
                l.Add(LSeg("Upscaler", T("Agrandit l'image calculée en interne", "Enlarges the internally rendered image"), "upscaler", new[] { "default", "off", "fsr", "dlss" }, new[] { d, "Off", "FSR", "DLSS" }, true));
                l.Add(LSeg(T("Mode", "Mode"), T("Plus bas = plus de FPS, image moins fine", "Lower = more FPS, softer picture"), "upscaler_mode", new[] { "default", "quality", "balanced", "performance", "ultra performance" }, new[] { d, T("Qualité", "Quality"), T("Équilibré", "Balanced"), "Performance", T("Ultra perf.", "Ultra perf.") }));
                l.Add(LSeg(T("Netteté", "Sharpness"), T("Renforce les détails après l'upscaler", "Strengthens detail after the upscaler"), "upscaler_sharpening", new[] { "default", "off", "0.2", "0.4", "0.6", "0.8", "1" }, new[] { d, "Off", "0,2", "0,4", "0,6", "0,8", "1" }));
                l.Add(LSeg(T("Génération d'images", "Frame generation"), T("Double les images affichées", "Doubles the pictures shown"), "frame_generation", new[] { "off", "2x" }, new[] { "Off", "×2" }));
                l.Add(LSeg(T("Générateur", "Generator"), T("DLSS demande une carte GeForce RTX", "DLSS needs a GeForce RTX card"), "frame_generator", new[] { "fsr", "dlss" }, new[] { "FSR", "DLSS" }, true));
                l.Add(LSeg(T("Limite de FPS", "FPS limit"), T("Le jeu vise cette cadence", "The game aims for this rate"), "frame_rate", new[] { "30", "40", "60" }, new[] { "30", "40", "60" }));
                l.Add(LSeg(T("Détail des textures", "Texture detail"), T("Un cran de moins libère la mémoire de la carte", "One notch lower frees card memory"), "texture_detail", new[] { "default", "full", "1 level down", "2 levels down" }, new[] { d, T("Complet", "Full"), T("1 cran en moins", "1 notch down"), T("2 crans en moins", "2 notches down") }));
                l.Add(LSel(T("Budget de streaming", "Streaming budget"), T("Défaut conseillé sous 10 Go de mémoire carte", "Default advised under 10 GB of card memory"), "stream_budget", new[] { "default", "2000", "2500", "3000" }, new[] { T("Automatique", "Automatic"), "2000 Mo", "2500 Mo", "3000 Mo" }));
                string scr = LarpScreenSize();
                var sizes = new List<string> { "" }; var sl = new List<string> { T("Celle du jeu", "The game's own") };
                if (scr.Length > 0) { sizes.Add(scr); sl.Add(T("Taille de mon écran, ", "My screen size, ") + scr); }
                foreach (var s in new[] { "1280x720", "1920x1080", "2560x1440", "3840x2160" }) if (!sizes.Contains(s)) { sizes.Add(s); sl.Add(s); }
                l.Add(new VOpt { Kind = "sel", Title = T("Taille de sortie", "Output size"), Desc = T("Évite de calculer des pixels inutiles", "Avoids rendering needless pixels"), Labels = sl.ToArray(), Cur = () => Math.Max(0, sizes.IndexOf(ReadSetting("larp_resolution") ?? "")), Pick = i => { WriteSetting("larp_resolution", sizes[i]); SaveSettings(); } });
                l.Add(Button(T("Taille de sortie : tout recalculer", "Output size: recompute"), T("Remet la taille de mon écran et prévient si le jeu la dépasse", "Sets my screen size and warns if the game goes beyond"), T("Mon écran", "My screen"), () => { if (scr.Length > 0) { WriteSetting("larp_resolution", scr); SaveSettings(); } }));
            }
            else if (sub == 1)
            {
                l.Add(new VOpt { Kind = "seg", Title = T("Console émulée", "Emulated console"), Desc = T("Series X demande 12 Go de carte et 16 Go de RAM", "Series X needs 12 GB of card and 16 GB of RAM"), Labels = new[] { "Series S", "Series X" }, Cur = () => LarpGet("console") == "x" ? 1 : 0, Pick = i => VeiSetLarp("console", i == 1 ? "x" : "s") });
                l.Add(LSeg(T("Mode de contrôle", "Control mode"), T("Manette ou clavier-souris", "Controller or keyboard-mouse"), "controls", new[] { "auto", "pad", "mnk" }, new[] { "Auto", T("Manette", "Controller"), T("Clavier-souris", "Keyboard-mouse") }));
                l.Add(LSeg(T("Boutons affichés", "Buttons shown"), T("Les icônes montrées dans les menus du jeu", "The icons shown in the game's menus"), "prompts", new[] { "auto", "playstation", "xbox", "keys" }, new[] { "Auto", "PlayStation", "Xbox", T("Clavier", "Keyboard") }));
                l.Add(LSeg(T("Gâchettes DualSense", "DualSense triggers"), T("Retour de force des gâchettes de la manette PlayStation", "Force feedback of the PlayStation controller triggers"), "ds_triggers", new[] { "auto", "1", "0" }, new[] { "Auto", T("Oui", "On"), T("Non", "Off") }));
                l.Add(PathOpt(T("Dossier du jeu", "Game folder"), T("Là où se trouve game_scarlett_master.exe", "Where game_scarlett_master.exe is"), () => gameBox.Text.Trim().Length > 0 ? gameBox.Text.Trim() : T("à choisir", "choose it"), T("Changer", "Change"), () => { using (var dlg = new FolderBrowserDialog { Description = T("Choisis le dossier qui contient game_scarlett_master.exe", "Choose the folder that holds game_scarlett_master.exe") }) if (dlg.ShowDialog(this) == DialogResult.OK) { gameBox.Text = dlg.SelectedPath; SaveSettings(); Refresh2(); } }));
                l.Add(Switch(T("Lancer le jeu à l'ouverture du lanceur", "Start the game when the launcher opens"), T("Compte à rebours de 6 secondes, une touche l'annule", "6-second countdown, any key cancels it"), () => ReadSetting("larp_autoplay") == "1", on => { WriteSetting("larp_autoplay", on ? "1" : "0"); SaveSettings(); }));
                l.Add(Switch(T("Jauges dans le jeu", "In-game gauges"), T("FPS, mémoire carte et processeur en surimpression", "FPS, card memory and CPU as an overlay"), OverlayOn, on => { if (on != OverlayOn()) OverlayToggle(); }));
                l.Add(Button(T("Garage (F7)", "Garage (F7)"), T("Faire apparaître un véhicule, se soigner, la police, la météo", "Spawn a vehicle, heal, the police, the weather"), T("Ouvrir", "Open"), MoneyMenu));
                l.Add(Button(T("Assistant de premier lancement", "First-start assistant"), T("Propose les réglages de cette machine étape par étape", "Offers this machine's settings step by step"), T("Lancer", "Start"), LarpWizard));
                l.Add(Button(T("Réglages auto pour ce PC", "Auto settings for this PC"), T("Les meilleurs réglages selon la carte, la mémoire et la RAM", "The best settings for the card, memory and RAM"), T("Régler", "Set"), LarpAutoConfigure, true));
            }
            else if (sub == 2)
            {
                l.Add(Button(T("Version de LARP", "LARP version"), (LarpInstalledTag().Length > 0 ? T("Installée : ", "Installed: ") + LarpInstalledTag() : T("Pas installé", "Not installed")) + (larpNewTag != null ? T(" · disponible : ", " · available: ") + larpNewTag : ""), larpNewTag != null || !LarpInstalled ? T("Mettre à jour", "Update") : T("Réinstaller", "Reinstall"), LarpInstall, larpNewTag != null || !LarpInstalled));
                l.Add(new VOpt { Kind = "seg", Title = T("Canal de mise à jour", "Update channel"), Desc = T("Les candidates sont des préversions à tester", "Release candidates are previews to test"), Labels = new[] { T("La plus récente", "Newest"), T("Stable seulement", "Stable only") }, Cur = () => LarpChannel == "stable" ? 1 : 0, Pick = i => { WriteSetting("larp_channel", i == 1 ? "stable" : "recent"); larpNewAt = DateTime.MinValue; larpNewTag = null; SaveSettings(); } });
                l.Add(Button(T("Revenir à la version précédente", "Go back to the previous version"), LarpKeptTag().Length > 0 ? string.Format(T("La {0} est gardée de côté à chaque mise à jour", "{0} is kept aside at each update"), LarpKeptTag()) : T("Une copie est gardée à chaque mise à jour", "A copy is kept at each update"), T("Revenir", "Go back"), LarpRestorePrevious));
                l.Add(Button(T("Vérifier l'installation", "Check the install"), T("Fichiers du moteur, dossier du jeu, cache des shaders", "Engine files, game folder, shader cache"), T("Vérifier", "Check"), LarpVerify));
                l.Add(Button(T("Vérifier les DLL nécessaires", "Check the required DLLs"), T("Visual C++, Agility, DLSS sur GeForce", "Visual C++, Agility, DLSS on GeForce"), T("Vérifier", "Check"), LarpDllCheck));
                l.Add(Button(T("Préparer les pipelines", "Prepare the pipelines"), T("Lance le jeu et prévient quand tout est construit", "Starts the game and warns when everything is built"), T("Préparer", "Prepare"), LarpPrepareShadersAsk));
                l.Add(Button(T("Test de 2 minutes", "2-minute test"), T("Mesure la partie et propose des réglages", "Measures the game and suggests settings"), T("Mesurer", "Measure"), LarpTestStart));
                l.Add(Button(T("Chercher la cause des FPS bas", "Find why FPS are low"), T("Deux mesures, un verdict : carte ou processeur", "Two measures, one verdict: card or CPU"), T("Chercher", "Find"), LarpCauseStart));
                l.Add(Switch(T("Diagnostic GPU (DRED)", "GPU diagnostics (DRED)"), T("Aide les développeurs si la carte plante, un peu plus lent", "Helps developers if the card crashes, a bit slower"), () => LarpGet("dred") == "1", on => VeiSetLarp("dred", on ? "1" : "0")));
                l.Add(PathOpt(T("Dossier du moteur", "Engine folder"), T("Cache et journaux inclus", "Cache and logs included"), () => LarpDir, T("Ouvrir", "Open"), () => OpenFolder(LarpDir)));
                l.Add(Button(T("Journaux du moteur", "Engine logs"), T("Les play-*.log de chaque partie", "The play-*.log of each game"), T("Ouvrir", "Open"), () => OpenFolder(LarpLogs)));
                l.Add(Button(T("Compilateur de shaders", "Shader compiler"), T("Vulkan SDK : glslc et DXC", "Vulkan SDK: glslc and DXC"), T("Installer", "Install"), ShaderInstall));
            }
            else if (sub == 3)
            {
                l.Add(Button(T("Restaurer une copie", "Restore a backup"), T("Choisir une sauvegarde datée", "Pick a dated save"), T("Restaurer", "Restore"), RestoreBackup));
                l.Add(Button(T("Exporter en zip", "Export as zip"), T("Un fichier sur le Bureau", "A file on the Desktop"), T("Exporter", "Export"), ExportSave));
                l.Add(Button(T("Importer un zip", "Import a zip"), T("Remplace la sauvegarde actuelle après copie de sécurité", "Replaces the current save after a safety copy"), T("Importer", "Import"), ImportSave));
                l.Add(PathOpt(T("Dossier des copies", "Backups folder"), T("Une copie datée à chaque partie, jamais écrasée", "A dated copy for each game, never overwritten"), () => SaveBackups, T("Ouvrir", "Open"), () => OpenFolder(SaveBackups)));
                l.Add(PathOpt(T("Dossier des sauvegardes", "Saves folder"), T("Les sauvegardes du jeu, côté LARP", "The game's saves, LARP side"), () => SavesDir, T("Ouvrir", "Open"), () => OpenFolder(SavesDir)));
                l.Add(new VOpt { Kind = "gauge", Title = T("Jeu", "Game"), Desc = VeiDiskText(gameBox.Text), Frac = () => VeiDiskUsed(gameBox.Text) });
                l.Add(new VOpt { Kind = "gauge", Title = T("Moteur et caches", "Engine and caches"), Desc = VeiDiskText(LarpDir), Frac = () => VeiDiskUsed(LarpDir) });
                l.Add(Button(T("Ouvrir le cache des shaders", "Open the shader cache"), T("Reconstruit tout seul au prochain lancement si vous le videz", "Rebuilds by itself at the next start if you empty it"), T("Ouvrir", "Open"), () => OpenFolder(Path.Combine(LarpDir, "cache"))));
            }
            else if (sub == 4)
            {
                l.Add(new VOpt { Kind = "seg", Title = T("Langue du lanceur", "Launcher language"), Desc = "", Labels = new[] { "Français", "English" }, Cur = () => Lang == "fr" ? 0 : 1, Pick = i => { string code = i == 0 ? "fr" : "en"; if (code == Lang) return; SetLanguage(code); SaveSettings(); RestartLauncher(); } });
                l.Add(Switch(T("Mises à jour automatiques du lanceur", "Automatic launcher updates"), T("Signées, vérifiées avant installation", "Signed, checked before install"), () => ReadSetting("autoupdate") != "0", on => { WriteSetting("autoupdate", on ? "1" : "0"); SaveSettings(); }));
                l.Add(Button(T("Chercher une mise à jour maintenant", "Check for an update now"), T("Version actuelle : ", "Current version: ") + Updater.Version, T("Chercher", "Check"), () => new System.Threading.Thread(() => CheckForUpdate(true)) { IsBackground = true }.Start()));
                if (File.Exists(PrevExe)) l.Add(Button(string.Format(T("Revenir à la version {0} du lanceur", "Go back to launcher version {0}"), ReadSetting("prev_version") ?? "?"), T("La précédente est gardée", "The previous one is kept"), T("Revenir", "Go back"), RollbackLauncher));
                l.Add(Switch(T("Télécommande par téléphone", "Phone remote"), T("Réseau local seulement, code secret dans l'adresse", "Local network only, secret code in the address"), () => remoteListener != null, on => { if (on != (remoteListener != null)) RemoteToggle(); }));
                l.Add(Button(T("Adresse de la télécommande", "Remote address"), T("Copie l'adresse à ouvrir sur le téléphone", "Copies the address to open on the phone"), T("Copier", "Copy"), () => { if (remoteListener != null) { try { Clipboard.SetText(RemoteAddress()); Log(T("Adresse copiée.", "Address copied.")); } catch (Exception) { } } else Log(T("Activez d'abord la télécommande.", "Turn the remote on first.")); }));
                l.Add(new VOpt { Kind = "seg", Title = T("Ventilation de la carte", "Card fan"), Desc = T("Courbe écrite dans la carte pendant la partie", "Curve written to the card during the game"), Labels = new[] { "Auto", T("Silencieux", "Quiet"), T("Équilibré", "Balanced"), "Perf.", "Max" }, Cur = () => Math.Max(0, Array.IndexOf(FanModes, fanMode)), Pick = i => FanSetMode(FanModes[i]) });
                l.Add(Button(T("Fenêtre de ventilation", "Fan window"), T("Réglage fin et mesures", "Fine tuning and readings"), T("Ouvrir", "Open"), FanWindow));
                l.Add(Button(T("Logiciels utiles (winget)", "Useful software (winget)"), T("Installe ce qui manque en un clic", "Installs what is missing in one click"), T("Ouvrir", "Open"), WingetWindow));
                l.Add(Button(T("Résumé de la nouveauté", "What's new"), T("Ce qui a changé dans cette version", "What changed in this version"), T("Voir", "See"), () => VeiHelp()));
                l.Add(Button(T("Aide et à propos", "Help and about"), "Version " + Updater.Version + " · GPL-3.0", T("Ouvrir", "Open"), VeiHelp));
            }
            else if (sub == 6) l.AddRange(VeiProfileOpts());
            else if (sub >= 7 && sub <= 11) l.AddRange(CatalogOpts(new[] { "jeu", "ombres", "textures", "monde", "avance" }[sub - 7]));
            else if (sub == 12) l.AddRange(ControlOpts());
            else
            {
                l.AddRange(VeiPrivacyOpts());
                l.Add(Button(T("Signaler un problème", "Report a problem"), T("Une phrase, vos journaux partent avec, sans votre nom", "One sentence, your logs go with it, without your name"), T("Signaler", "Report"), ReportMenu));
                l.Add(Button(T("Rapport pour les développeurs de LARP", "Report for the LARP developers"), T("Zip des journaux et page GitHub préremplie", "Zip of logs and pre-filled GitHub page"), T("Préparer", "Prepare"), LarpDevReport));
                l.Add(Button(T("Réglages des autres joueurs", "Other players' settings"), T("Ce qui marche sur une carte comme la vôtre", "What works on a card like yours"), T("Voir", "See"), LarpCommunity));
            }
            return l;
        }

        string VeiDiskRoot(string path) { try { return Path.GetPathRoot(Path.GetFullPath(string.IsNullOrEmpty(path) ? root : path)); } catch (Exception) { return Path.GetPathRoot(root); } }
        string VeiDiskText(string path)
        {
            try { var d = new DriveInfo(VeiDiskRoot(path)); return string.Format(CultureInfo.CurrentCulture, T("{0} · {1:0.0} Go libres sur {2:0}", "{0} · {1:0.0} GB free of {2:0}"), d.Name, d.AvailableFreeSpace / 1073741824.0, d.TotalSize / 1073741824.0) + " " + T("Go", "GB"); }
            catch (Exception) { return ""; }
        }
        float VeiDiskUsed(string path)
        {
            try { var d = new DriveInfo(VeiDiskRoot(path)); return 1f - (float)d.AvailableFreeSpace / d.TotalSize; } catch (Exception) { return 0; }
        }
    }

    partial class LauncherForm
    {
        // ------------------------------------------------------------ profils, partage, résumé, raccourci
        static readonly string[] ProfileKeys = { "console", "upscaler", "upscaler_mode", "upscaler_sharpening", "frame_generation", "frame_generator", "frame_rate", "stream_budget", "texture_detail" };
        string ProfilesFile { get { return Path.Combine(root, "profils-larp.txt"); } }

        List<string[]> ProfilesRead()
        {
            var list = new List<string[]>(); // { nom, "k=v;k=v" }
            try { if (File.Exists(ProfilesFile)) foreach (var line in File.ReadAllLines(ProfilesFile)) { int i = line.IndexOf('|'); if (i > 0) list.Add(new[] { line.Substring(0, i), line.Substring(i + 1) }); } } catch (Exception) { }
            return list;
        }
        void ProfilesWrite(List<string[]> list) { try { File.WriteAllLines(ProfilesFile, list.Select(p => p[0] + "|" + p[1]).ToArray()); } catch (Exception ex) { Log(ex.Message); } }

        string CurrentSettingsText()
        {
            var parts = ProfileKeys.Select(k => k + "=" + LarpGet(k)).ToList();
            foreach (var o in LarpCatalog()) { string v = CatalogGet(o); if (v != "default") parts.Add(o.Key + "=" + v); }
            return string.Join(";", parts.ToArray());
        }

        // Lit « k=v;k=v » : seulement les clés et valeurs que LARP connaît (un code collé est une entrée non fiable).
        List<string[]> ParseSettingsText(string text)
        {
            var list = new List<string[]>();
            foreach (var part in (text ?? "").Split(';'))
            {
                int i = part.IndexOf('='); if (i <= 0) continue;
                string k = part.Substring(0, i).Trim(), v = part.Substring(i + 1).Trim();
                if (Array.IndexOf(ProfileKeys, k) >= 0) { if (!LarpFields.First(f => f[0] == k).Skip(3).Contains(v)) continue; }
                else { var o = LarpCatalog().FirstOrDefault(x => x.Key == k); if (o == null || !o.Values.Contains(v)) continue; }
                if (v == "dlss" && !hasNvidia) continue;
                list.Add(new[] { k, v });
            }
            return list;
        }

        void ProfileSave()
        {
            string name = Microsoft.VisualBasic.Interaction.InputBox(T("Nom du profil (par exemple : Économe, Qualité, Portable) :", "Profile name (for example: Light, Quality, Laptop):"), "Leonida Nights", "").Trim().Replace("|", "");
            if (name.Length == 0) return;
            var list = ProfilesRead(); list.RemoveAll(p => p[0] == name); list.Add(new[] { name, CurrentSettingsText() });
            ProfilesWrite(list); Log(string.Format(T("Profil « {0} » enregistré.", "Profile \"{0}\" saved."), name));
        }

        void ProfileMenu(bool delete)
        {
            var list = ProfilesRead();
            if (list.Count == 0) { Log(T("Aucun profil : enregistrez-en un d'abord.", "No profile yet: save one first.")); return; }
            var menu = new ContextMenuStrip();
            foreach (var p in list)
            {
                var prof = p; var item = new ToolStripMenuItem(prof[0]);
                item.Click += (s, e) =>
                {
                    if (delete) { var all = ProfilesRead(); all.RemoveAll(x => x[0] == prof[0]); ProfilesWrite(all); Log(T("Profil supprimé.", "Profile deleted.")); }
                    else ApplyAskSettings(ParseSettingsText(prof[1]), T("Profil « ", "Profile \"") + prof[0] + T(" »", "\""));
                };
                menu.Items.Add(item);
            }
            menu.Show(vei, vei.PointToClient(Cursor.Position));
        }

        // Montre ce qui va changer, applique après accord.
        void ApplyAskSettings(List<string[]> plan, string what)
        {
            if (plan.Count == 0) { Log(T("Rien d'utilisable dans ces réglages.", "Nothing usable in these settings.")); return; }
            var diff = plan.Where(c => VeiRead(c[0]) != c[1]).ToList();
            if (diff.Count == 0) { Log(T("Ce sont déjà vos réglages.", "These are already your settings.")); return; }
            string msg = what + " :\n\n" + string.Join("\n", diff.Select(c => " · " + VeiTitleOf(c[0]) + " : " + VeiValue(c[0], VeiRead(c[0])) + "  →  " + VeiValue(c[0], c[1])).Take(30).ToArray()) + (diff.Count > 30 ? "\n · … +" + (diff.Count - 30) : "") + "\n\n" + T("Appliquer ?", "Apply?");
            if (MessageBox.Show(this, msg, "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes || !VeiOkToChange()) return;
            foreach (var c in diff) { try { VeiWrite(c[0], c[1]); } catch (Exception ex) { Log("LARP " + c[0] + " : " + ex.Message); } }
            catalogAt = DateTime.MinValue; Log(T("Réglages appliqués.", "Settings applied.")); Refresh2();
        }

        void ShareCodeCopy()
        {
            string code = "LN1:" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(CurrentSettingsText()));
            try { Clipboard.SetText(code); Log(T("Code de réglages copié : collez-le à un ami (Réglages > Profils et partage > Coller).", "Settings code copied: paste it to a friend (Settings > Profiles and sharing > Paste).")); } catch (Exception ex) { Log(ex.Message); }
        }

        void ShareCodePaste()
        {
            string code = "";
            try { code = (Clipboard.GetText() ?? "").Trim(); } catch (Exception) { }
            if (!code.StartsWith("LN1:") || code.Length > 12000) { Log(T("Le presse-papiers ne contient pas de code de réglages (il commence par LN1:).", "The clipboard holds no settings code (it starts with LN1:).")); return; }
            try { ApplyAskSettings(ParseSettingsText(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(code.Substring(4)))), T("Réglages reçus", "Received settings")); }
            catch (FormatException) { Log(T("Code de réglages illisible.", "Unreadable settings code.")); }
        }

        // Une fiche de la machine à coller dans un message d'aide (Discord, GitHub) : rien de personnel.
        void MachineSummaryCopy()
        {
            var run = VeiRun();
            string text = string.Format(CultureInfo.InvariantCulture, "Leonida Nights {0} · LARP {1}\nCarte : {2} ({3:0} Go) · RAM {4:0} Go · ReBAR : {5}\nWindows : {6}\nRéglages : {7}\nDernière partie : {8}",
                Updater.Version, LarpInstalledTag(), gpuName, vramGb, ramGb, RebarText(), Environment.OSVersion.Version, LarpSettingsSignature(),
                run.Fps.Count >= 5 ? string.Format(CultureInfo.InvariantCulture, "{0:0.0} FPS en moyenne, creux {1:0.0}, mémoire carte {2:0} %", run.Avg, run.Low, run.MemAvg) : "aucune mesure");
            try { Clipboard.SetText(text); Log(T("Résumé de la machine copié : collez-le dans votre demande d'aide.", "Machine summary copied: paste it into your help request.")); } catch (Exception ex) { Log(ex.Message); }
        }

        void DesktopShortcut()
        {
            try
            {
                string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Leonida Nights.lnk");
                var shell = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(shell);
                object sc = shell.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
                var t = sc.GetType();
                t.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { Application.ExecutablePath });
                t.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { root });
                t.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, sc, null);
                Log(T("Raccourci créé sur le Bureau.", "Shortcut created on the Desktop."));
            }
            catch (Exception ex) { Log(T("Raccourci impossible : ", "Could not make the shortcut: ") + ex.Message); }
        }

        // Les programmes qui pèsent le plus en mémoire (lecture seule : rien n'est fermé), pour savoir quoi quitter avant de jouer.
        void HeavyProgramsShow()
        {
            var rows = new List<string>();
            try
            {
                foreach (var g in Process.GetProcesses().Where(p => { try { return p.Id != Process.GetCurrentProcess().Id; } catch (Exception) { return false; } }).GroupBy(p => p.ProcessName).Select(g2 => new { Name = g2.Key, Mb = g2.Sum(p => { try { return p.WorkingSet64; } catch (Exception) { return 0L; } }) / 1048576 }).OrderByDescending(x => x.Mb).Take(10))
                    rows.Add(string.Format(" · {0} : {1} Mo", g.Name, g.Mb));
            }
            catch (Exception ex) { rows.Add(ex.Message); }
            MessageBox.Show(this, T("Les programmes qui prennent le plus de mémoire (rien n'est fermé). Navigateurs, Discord et Wallpaper Engine peuvent être quittés pendant la partie :", "The programs using the most memory (nothing is closed). Browsers, Discord and Wallpaper Engine can be quit while you play:") + "\n\n" + string.Join("\n", rows.ToArray()), "Leonida Nights");
        }

        List<VOpt> VeiProfileOpts()
        {
            var l = new List<VOpt>();
            l.Add(Button(T("Enregistrer mes réglages comme profil", "Save my settings as a profile"), T("Image, upscaler, textures, FPS : retrouvez-les en un clic", "Picture, upscaler, textures, FPS: bring them back in one click"), T("Enregistrer", "Save"), ProfileSave, true));
            l.Add(Button(T("Charger un profil", "Load a profile"), string.Format(T("{0} profil(s) enregistré(s)", "{0} profile(s) saved"), ProfilesRead().Count), T("Choisir", "Pick"), () => ProfileMenu(false)));
            l.Add(Button(T("Supprimer un profil", "Delete a profile"), T("Les réglages du jeu ne bougent pas", "The game's settings do not change"), T("Choisir", "Pick"), () => ProfileMenu(true)));
            l.Add(Button(T("Copier mes réglages en code", "Copy my settings as a code"), T("Une ligne à envoyer à un ami qui a la même carte", "One line to send to a friend with the same card"), T("Copier", "Copy"), ShareCodeCopy));
            l.Add(Button(T("Coller le code d'un ami", "Paste a friend's code"), T("Montre ce qui change et demande avant d'appliquer", "Shows what changes and asks before applying"), T("Coller", "Paste"), ShareCodePaste));
            l.Add(Button(T("Copier le résumé de ma machine", "Copy my machine summary"), T("Carte, mémoire, version, réglages : pour demander de l'aide", "Card, memory, version, settings: to ask for help"), T("Copier", "Copy"), MachineSummaryCopy));
            l.Add(Button(T("Programmes qui pèsent en mémoire", "Programs weighing on memory"), T("Les 10 plus gros, pour savoir quoi quitter avant de jouer", "The 10 biggest, to know what to quit before playing"), T("Voir", "See"), HeavyProgramsShow));
            l.Add(Button(T("Raccourci sur le Bureau", "Desktop shortcut"), T("Ouvre le lanceur sans chercher le fichier", "Opens the launcher without hunting for the file"), T("Créer", "Create"), DesktopShortcut));
            return l;
        }
    }

    partial class LauncherForm
    {
        // ------------------------------------------------------------ la page Performances : la machine en direct
        void PaintPerf(Graphics g, Rectangle a)
        {
            int y = PageHead(g, a, T("PERFORMANCES", "PERFORMANCE"), T("La machine, en direct", "The machine, live"), T("Test de 2 minutes", "2-minute test"), LarpTestStart, true);
            var tiles = new[] { tGpu, tVram, tCpu, tRam, tFps, tPipe };
            string[] icons = { "screen", "chip", "gauge", "chip", "play", "essais" };
            int gap = 14, cols = 3, tw = (a.Width - gap * (cols - 1)) / cols, th = Math.Max(110, (a.Bottom - y - 150 - 2 * gap) / 2);
            for (int i = 0; i < 6; i++)
            {
                var t = tiles[i];
                var r = new Rectangle(a.X + (i % cols) * (tw + gap), y + (i / cols) * (th + gap), tw, th);
                Vei.CardBox(g, r, 20);
                Vei.Icon(g, icons[i], r.X + 28, r.Y + 26, Vei.Dim, 18);
                Vei.Txt(g, t == null ? "" : t.Title, Vei.F(10.6f, true), Vei.Foam, r.X + 46, r.Y + 16);
                bool hot = t != null && t.Fraction > 0.9f && i != 4;
                Vei.Txt(g, t == null ? "—" : t.Value, Vei.F(th > 160 ? 30f : 24f, title: true), hot ? Vei.Warn : Vei.Foam, r.X + 20, r.Y + 44);
                Vei.In(g, t == null ? T("mesure en cours…", "measuring…") : t.Sub, Vei.F(8.8f), Vei.Dim, new Rectangle(r.X + 20, r.Bottom - 28, r.Width / 2 - 10, 18));
                if (t != null && t.History.Count > 1) VeiSpark(g, new Rectangle(r.X + r.Width / 2, r.Y + 50, r.Width / 2 - 20, r.Height - 70), t.History.Select(v => (double)v * 100).ToList(), hot ? Vei.Warn : Vei.Mint);
            }
            int by = y + 2 * (th + gap);
            var last = new Rectangle(a.X, by, a.Width, a.Bottom - by);
            if (last.Height < 90) return;
            Vei.CardBox(g, last, 20);
            Vei.Txt(g, T("Dernière partie", "Last game"), Vei.F(11.5f, true), Vei.Foam, last.X + 22, last.Y + 16);
            string sess = LarpLastSession() ?? T("Pas encore de mesure : lancez le jeu, ou faites le test de 2 minutes.", "No measure yet: start the game, or run the 2-minute test.");
            Vei.Wrap(g, sess, Vei.F(9.6f), Vei.Dim, new Rectangle(last.X + 22, last.Y + 42, last.Width - 44, 40));
            var acts = new[] {
                new KeyValuePair<string, Action>(T("Chercher la cause des FPS bas", "Find why FPS are low"), LarpCauseStart),
                new KeyValuePair<string, Action>(T("Comparer deux réglages (A/B)", "Compare two settings (A/B)"), AbTestStart),
                new KeyValuePair<string, Action>(T("Préparer les pipelines", "Prepare the pipelines"), PipelinePrepStart),
                new KeyValuePair<string, Action>(T("Réglages auto pour ce PC", "Auto settings for this PC"), LarpAutoConfigure) };
            int bx = last.X + 22, byy = last.Bottom - 54;
            foreach (var act in acts) { int bw = PillW(g, act.Key); if (bx + bw > last.Right - 22) break; Pill(g, new Rectangle(bx, byy, bw, 38), act.Key, false, act.Value); bx += bw + 10; }
        }

        // ------------------------------------------------------------ la page Matériel : la machine et la ventilation
        void VeiFanRead()
        {
            if ((DateTime.Now - veiFanAt).TotalSeconds < 2) return;
            veiFanAt = DateTime.Now;
            try { int p = -1, r = -1, t = -1; veiFanOk = FanInit() && fan.Read(out p, out r, out t); if (veiFanOk) { veiFanPct = p; veiFanRpm = r; veiFanTemp = t; } } catch (Exception) { }
        }

        // ------------------------------------------------------------ la page Garage (mod Leonida Menu en mode caché)
        string GarageDir { get { return Path.Combine(LarpDir, "mods"); } }
        // Ligne 1 du fichier d'état du mod : pret=1 quand il est accroché au jeu ; ligne 2 : son dernier message.
        string[] GarageStatus()
        {
            try
            {
                if (gameProc == null || gameProc.HasExited) return null;
                using (var s = new FileStream(Path.Combine(GarageDir, "leonida-status.txt"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(s, System.Text.Encoding.UTF8)) return r.ReadToEnd().Split('\n');
            }
            catch (Exception) { return new string[0]; }
        }
        void GarageSend(string order)
        {
            var st = GarageStatus();
            if (st == null) { Log(T("Lancez le jeu depuis le lanceur et chargez une partie.", "Start the game from the launcher and load a save.")); return; }
            if (st.Length == 0 || st[0].Trim() != "pret=1") { Log(T("Le mod n'est pas encore prêt : chargez votre partie.", "The mod is not ready yet: load your save.")); return; }
            try { File.AppendAllText(Path.Combine(GarageDir, "leonida-commands.txt"), order + "\n"); Log(T("Demandé au jeu : revenez en jeu.", "Asked the game: go back in game.")); }
            catch (Exception ex) { Log(ex.Message); }
        }
        void PaintGarage(Graphics g, Rectangle a)
        {
            var st = GarageStatus(); bool ready = st != null && st.Length > 0 && st[0].Trim() == "pret=1";
            int y = PageHead(g, a, T("GARAGE", "GARAGE"), T("Véhicules et coups de pouce", "Vehicles and boosts"), null, null);
            // L'état du mod, en haut à droite.
            string state = st == null ? T("Jeu fermé", "Game closed") : ready ? T("Mod prêt", "Mod ready") : T("En attente de votre partie", "Waiting for your save");
            Color sc = ready ? Vei.Mint : st == null ? Vei.Dim : Vei.Warn;
            int sw = Vei.W(g, state, Vei.F(10f, true)) + 44; var sr = new Rectangle(a.Right - sw, a.Y + 14, sw, 36);
            Vei.Fill(g, sr, 18, Color.FromArgb(22, sc)); Vei.Outline(g, sr, 18, Color.FromArgb(120, sc));
            Vei.Txt(g, "●", Vei.F(9f), sc, sr.X + 14, sr.Y + 9); Vei.Txt(g, state, Vei.F(10f, true), sc, sr.X + 30, sr.Y + 8);

            int gap = 14, sideW = Math.Min(330, a.Width / 3), gridW = a.Width - sideW - gap;
            int cols = 4, rows = 2, cw = (gridW - (cols - 1) * gap) / cols, ch = (a.Bottom - y - gap) / rows;
            for (int i = 0; i < 8; i++)
            {
                var c = new Rectangle(a.X + (i % cols) * (cw + gap), y + (i / cols) * (ch + gap), cw, ch);
                bool over = Over(c);
                Vei.CardBox(g, c, 20, over, over && ready ? Vei.Coral : (Color?)null);
                // Chaque carte cadre la plage autrement : 8 vues de la même nuit.
                var ph = new Rectangle(c.X + 10, c.Y + 10, c.Width - 20, Math.Max(40, c.Height - 104));
                Vei.DrawPhoto(g, ph, 14, (i % 4) / 3f, i < 4 ? 0.35f : 0.75f);
                using (var b = new LinearGradientBrush(ph, Color.FromArgb(0, 7, 17, 20), Color.FromArgb(200, 7, 17, 20), 90f)) using (var path = LeonidaArt.Rounded(ph, 14)) g.FillPath(b, path);
                Vei.Txt(g, (i + 1).ToString("00"), Vei.F(22f, title: true), Vei.Foam, ph.X + 12, ph.Bottom - 44);
                Vei.Txt(g, T("Véhicule ", "Vehicle ") + (i + 1), Vei.F(11f, true), Vei.Foam, c.X + 16, ph.Bottom + 12);
                var br = new Rectangle(c.X + 12, c.Bottom - 50, c.Width - 24, 38);
                int car = i;
                Pill(g, br, T("Faire apparaître", "Spawn"), over, () => GarageSend("car " + car), ready);
            }

            // La colonne des coups de pouce.
            var side = new Rectangle(a.Right - sideW, y, sideW, a.Bottom - y);
            Vei.CardBox(g, side, 22);
            Vei.Txt(g, T("Coups de pouce", "Boosts"), Vei.F(13f, true), Vei.Foam, side.X + 22, side.Y + 20);
            Vei.Txt(g, T("Sur votre personnage, en direct", "On your character, live"), Vei.F(9f), Vei.Dim, side.X + 22, side.Y + 46);
            var acts = new[] {
                new[] { T("Soigner", "Heal"), T("Santé, armure et véhicule", "Health, armour and vehicle"), "heal", "sante" },
                new[] { T("Réparer le véhicule", "Repair the vehicle"), T("Celui où vous êtes", "The one you are in"), "repair", "check" },
                new[] { T("Une étoile en moins", "One star less"), T("Recherche de police", "Police search"), "wanted-", "chev" },
                new[] { T("Une étoile en plus", "One star more"), T("Recherche de police", "Police search"), "wanted+", "warn" },
                new[] { T("Météo suivante", "Next weather"), T("Change le temps qu'il fait", "Changes the weather"), "weather", "gauge" } };
            int ay = side.Y + 82, ah = Math.Min(64, (side.Bottom - 80 - ay) / acts.Length);
            foreach (var act in acts)
            {
                var r = new Rectangle(side.X + 12, ay, side.Width - 24, ah - 6); bool over = ready && Over(r);
                if (over) Vei.Fill(g, r, 14, Color.FromArgb(30, 255, 255, 255));
                Vei.Icon(g, act[3], r.X + 24, r.Y + r.Height / 2, ready ? Vei.CoralHi : Vei.Dim, 20);
                Vei.Txt(g, act[0], Vei.F(10.4f, true), ready ? Vei.Foam : Vei.Dim, r.X + 48, r.Y + r.Height / 2 - 19);
                Vei.Txt(g, act[1], Vei.F(8.6f), Vei.Dim, r.X + 48, r.Y + r.Height / 2 + 1);
                string order = act[2];
                if (ready) Hit(r, b => GarageSend(order));
                ay += ah;
            }
            // Le dernier message du mod, en bas de la colonne.
            string msg = st == null ? T("Lancez le jeu depuis le lanceur, chargez votre partie, puis revenez ici avec Alt+Tab.", "Start the game from the launcher, load your save, then come back with Alt+Tab.")
                : st.Length > 1 && st[1].Trim().Length > 0 ? st[1].Trim() : T("Le mod s'accroche au jeu dès que votre partie est chargée.", "The mod hooks the game once your save is loaded.");
            Vei.Wrap(g, msg, Vei.F(9f), ready ? Vei.Foam : Vei.Dim, new Rectangle(side.X + 22, side.Bottom - 70, side.Width - 44, 56));
        }

        void PaintMateriel(Graphics g, Rectangle a)
        {
            int y = PageHead(g, a, T("MATÉRIEL", "HARDWARE"), T("Ma machine", "My machine"), T("Copier le résumé", "Copy the summary"), MachineSummaryCopy);
            int gap = 14, rightW = Math.Min(420, (a.Width - gap) / 2), leftW = a.Width - rightW - gap;
            var c = new Rectangle(a.X, y, leftW, a.Bottom - y); Vei.CardBox(g, c, 22);
            var h = veiHw;
            string go = " " + T("Go", "GB");
            var rows = new List<string[]>();
            if (h == null)
            {
                rows.Add(new[] { T("Carte graphique", "Graphics card"), gpuName });
                rows.Add(new[] { T("Mémoire de la carte", "Card memory"), vramGb.ToString("0") + go });
                rows.Add(new[] { "Resizable BAR", RebarText().Replace("ReBAR ", "") });
                rows.Add(new[] { T("Mémoire (RAM)", "Memory (RAM)"), ramGb.ToString("0") + go });
                rows.Add(new[] { T("Moteur", "Engine"), EngineName + (LarpInstalledTag().Length > 0 ? " · " + LarpInstalledTag() : "") });
                rows.Add(new[] { T("Processeur, carte mère, Windows…", "CPU, motherboard, Windows…"), T("lecture en cours", "reading") });
            }
            else
            {
                rows.Add(new[] { T("Carte graphique", "Graphics card"), h.Gpu });
                rows.Add(new[] { T("Pilote", "Driver"), h.Driver.Length > 0 ? h.Driver : "—" });
                rows.Add(new[] { T("Mémoire de la carte", "Card memory"), vramGb.ToString("0") + go });
                rows.Add(new[] { "Resizable BAR", RebarText().Replace("ReBAR ", "") });
                rows.Add(new[] { T("Processeur", "Processor"), h.Cpu });
                rows.Add(new[] { T("Cœurs", "Cores"), h.Cores + T(" cœurs, ", " cores, ") + h.Threads + T(" fils", " threads") });
                rows.Add(new[] { T("Mémoire (RAM)", "Memory (RAM)"), h.RamGb + go });
                rows.Add(new[] { T("Carte mère", "Motherboard"), (h.BoardMaker + " " + h.Board).Trim() });
                rows.Add(new[] { "Windows", h.Os });
                rows.Add(new[] { T("Disque système", "System disk"), h.Disk + (h.Laptop ? T(" · portable", " · laptop") : "") });
                rows.Add(new[] { T("Moteur", "Engine"), EngineName + (LarpInstalledTag().Length > 0 ? " · " + LarpInstalledTag() : "") });
            }
            int ry = c.Y + 14, rh = Math.Max(30, Math.Min(44, (c.Height - 80) / Math.Max(1, rows.Count)));
            for (int i = 0; i < rows.Count; i++)
            {
                if (i > 0) using (var pen = new Pen(Color.FromArgb(60, Vei.Line))) g.DrawLine(pen, c.X + 20, ry, c.Right - 20, ry);
                Vei.Txt(g, rows[i][0], Vei.F(9.4f), Vei.Dim, c.X + 22, ry + (rh - 16) / 2);
                bool rebarRow = rows[i][0] == "Resizable BAR";
                Color col = rebarRow ? (rebar || rebarBios ? Vei.Mint : RebarMissing() ? Vei.Warn : Vei.Foam) : Vei.Foam;
                int lw = 170; var vr = new Rectangle(c.X + 22 + lw, ry + (rh - 16) / 2, c.Width - 44 - lw, 18);
                TextRenderer.DrawText(g, rows[i][1], Vei.F(9.6f, true), vr, col, TextFormatFlags.Right | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                ry += rh;
            }
            int bx = c.X + 22, by = c.Bottom - 56;
            foreach (var act in new[] {
                new KeyValuePair<string, Action>(T("Guide ReBAR", "ReBAR guide"), ShowRebarGuide),
                new KeyValuePair<string, Action>(T("Vérifier les DLL", "Check the DLLs"), LarpDllCheck),
                new KeyValuePair<string, Action>(T("Logiciels utiles", "Useful software"), WingetWindow),
                new KeyValuePair<string, Action>(T("Programmes lourds", "Heavy programs"), HeavyProgramsShow) })
            { int bw = PillW(g, act.Key); if (bx + bw > c.Right - 22) break; Pill(g, new Rectangle(bx, by, bw, 38), act.Key, false, act.Value); bx += bw + 10; }

            // La ventilation : mesure en direct et les cinq modes.
            var f = new Rectangle(a.Right - rightW, y, rightW, a.Bottom - y); Vei.CardBox(g, f, 22);
            Vei.Txt(g, T("Ventilation de la carte", "Card fan"), Vei.F(12f, true), Vei.Foam, f.X + 22, f.Y + 18);
            VeiFanRead();
            bool ok = fan != null;
            if (!ok) Vei.Wrap(g, T("Ventilation non pilotable sur cette carte : ", "Fan not controllable on this card: ") + fanWhy, Vei.F(9.4f), Vei.Warn, new Rectangle(f.X + 22, f.Y + 50, f.Width - 44, 60));
            else
            {
                Vei.Txt(g, fan.Name + (veiFanOk ? "" : T(" · lecture impossible pour l'instant", " · cannot read for now")), Vei.F(8.8f, mono: true), Vei.Dim, f.X + 22, f.Y + 44);
                string[][] gauges = { new[] { T("VITESSE", "SPEED"), veiFanPct >= 0 ? veiFanPct + " %" : veiFanOk ? T("courbe", "curve") : "—" }, new[] { T("TOURS/MIN", "RPM"), veiFanRpm > 0 ? veiFanRpm.ToString() : "—" }, new[] { T("TEMPÉRATURE", "TEMPERATURE"), veiFanTemp >= 0 ? veiFanTemp + " °C" : "—" } };
                int gw = (f.Width - 44) / 3;
                for (int i = 0; i < 3; i++)
                {
                    Vei.Txt(g, gauges[i][0], Vei.F(7.8f, mono: true), Vei.Dim, f.X + 22 + i * gw, f.Y + 76);
                    Vei.Txt(g, gauges[i][1], Vei.F(20f, title: true), i == 2 && veiFanTemp >= 80 ? Vei.Warn : Vei.Foam, f.X + 22 + i * gw, f.Y + 94);
                }
            }
            string[] modes = { T("Automatique", "Automatic"), T("Silencieux", "Quiet"), T("Équilibré", "Balanced"), "Performance", "Maximum" };
            string[] notes = { T("Le pilote décide", "The driver decides"), T("30 % à 40 °C, 100 % à 80 °C", "30% at 40 °C, 100% at 80 °C"), T("35 % à 40 °C, 100 % à 78 °C", "35% at 40 °C, 100% at 78 °C"), T("50 % à 40 °C, 100 % à 78 °C", "50% at 40 °C, 100% at 78 °C"), T("100 % tout le temps", "100% all the time") };
            int my = f.Y + 146, mh = Math.Max(40, Math.Min(52, (f.Bottom - my - 70) / 5));
            for (int i = 0; i < 5; i++)
            {
                var r = new Rectangle(f.X + 16, my + i * (mh + 4), f.Width - 32, mh);
                bool on = (fanMode ?? "auto") == FanModes[i];
                if (on) { Vei.Fill(g, r, 14, Color.FromArgb(40, Vei.Mint)); Vei.Outline(g, r, 14, Color.FromArgb(150, Vei.Mint)); }
                else if (ok && Over(r)) Vei.Fill(g, r, 14, Color.FromArgb(18, 255, 255, 255));
                using (var pen = new Pen(on ? Vei.Mint : Vei.Dim, 1.6f)) g.DrawEllipse(pen, r.X + 14, r.Y + mh / 2 - 8, 16, 16);
                if (on) using (var b = new SolidBrush(Vei.Mint)) g.FillEllipse(b, r.X + 18, r.Y + mh / 2 - 4, 8, 8);
                Vei.Txt(g, modes[i], Vei.F(10.2f, true), ok ? Vei.Foam : Vei.Dim, r.X + 42, r.Y + mh / 2 - 9);
                Vei.Right(g, notes[i], Vei.F(8.8f), Vei.Dim, r.Right - 14, r.Y + mh / 2 - 8);
                string m = FanModes[i];
                if (ok) Hit(r, b => FanSetMode(m));
            }
            Pill(g, new Rectangle(f.X + 22, f.Bottom - 56, f.Width - 44, 38), T("Réglage fin de la ventilation", "Fine fan tuning"), false, FanWindow);
        }
    }
}
