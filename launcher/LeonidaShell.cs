// Notre lanceur, thème « Leonida » : la fenêtre façon menu du jeu (maquette validée le 01/12/2026).
// En haut le logo, le nom et l'affichage tête haute ; une barre d'onglets comme le menu pause ; la page
// Jouer en liste de réglages ‹ valeur › et en fiche de mission ; les aides de touches en bas. Le fond est
// une capture de la partie (fond.png à côté des sources du lanceur). L'ancienne page Jouer reste dessous,
// cachée : sa logique (état de Jouer, vérifications, préréglages) sert toujours.
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    static class LeonidaArt
    {
        public static readonly Color Rose = Color.FromArgb(255, 79, 163), Orange = Color.FromArgb(255, 138, 61), Violet = Color.FromArgb(91, 45, 255);
        public static readonly Color Vert = Color.FromArgb(79, 224, 166), Texte = Color.FromArgb(244, 244, 246), Gris = Color.FromArgb(185, 185, 195);
        public static readonly Color Panneau = Color.FromArgb(214, 10, 10, 14), PanneauFort = Color.FromArgb(230, 10, 10, 14), Ligne = Color.FromArgb(36, 255, 255, 255);
        static readonly Color Nuit = Color.FromArgb(26, 11, 46);

        // Le fond de toute la fenêtre, à sa taille : la capture éclaircie, puis assombrie là où il y a du texte.
        static Bitmap backdrop;
        static Size backdropSize;
        public static string PhotoPath;
        public static Bitmap Backdrop(Size size)
        {
            if (size.Width <= 0 || size.Height <= 0) return null;
            if (backdrop != null && backdropSize == size) return backdrop;
            if (backdrop != null) backdrop.Dispose();
            backdrop = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            backdropSize = size;
            using (var g = Graphics.FromImage(backdrop))
            {
                g.Clear(Color.Black);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                Image photo = null;
                try { if (PhotoPath != null && File.Exists(PhotoPath)) using (var s = File.OpenRead(PhotoPath)) photo = Image.FromStream(s); } catch (Exception) { }
                if (photo != null)
                {
                    // « cover » : la photo remplit la fenêtre, centrée, sans être déformée.
                    float k = Math.Max(size.Width / (float)photo.Width, size.Height / (float)photo.Height);
                    float w = photo.Width * k, h = photo.Height * k;
                    // Les nuits du jeu sont sombres : la photo est éclaircie (×1,7) et un peu plus saturée.
                    var m = new ColorMatrix(new[] {
                        new[] { 1.85f, -0.08f, -0.08f, 0f, 0f }, new[] { -0.08f, 1.85f, -0.08f, 0f, 0f }, new[] { -0.08f, -0.08f, 1.85f, 0f, 0f },
                        new[] { 0f, 0f, 0f, 1f, 0f }, new[] { 0f, 0f, 0f, 0f, 1f } });
                    using (var ia = new ImageAttributes())
                    {
                        ia.SetColorMatrix(m);
                        g.DrawImage(photo, new Rectangle((int)((size.Width - w) / 2), (int)((size.Height - h) / 2), (int)w, (int)h), 0, 0, photo.Width, photo.Height, GraphicsUnit.Pixel, ia);
                    }
                    photo.Dispose();
                }
                else using (var b = new LinearGradientBrush(new Rectangle(0, 0, size.Width, size.Height), Nuit, Color.Black, 90f)) g.FillRectangle(b, 0, 0, size.Width, size.Height);
                using (var b = new LinearGradientBrush(new Rectangle(0, 0, size.Width, size.Height), Color.Black, Color.Black, 90f))
                {
                    b.InterpolationColors = new ColorBlend {
                        Colors = new[] { Color.FromArgb(184, 0, 0, 0), Color.FromArgb(26, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(140, 0, 0, 0), Color.FromArgb(230, 0, 0, 0) },
                        Positions = new[] { 0f, 0.24f, 0.40f, 0.62f, 1f } };
                    g.FillRectangle(b, 0, 0, size.Width, size.Height);
                }
            }
            return backdrop;
        }

        // Peint la part du fond qui se trouve sous `c` (le fond est à la taille de la fenêtre).
        public static void PaintBehind(Control c, Graphics g)
        {
            var form = c.FindForm();
            if (form == null) { g.Clear(Color.Black); return; }
            var bd = Backdrop(form.ClientSize);
            if (bd == null) { g.Clear(Color.Black); return; }
            var at = form.PointToClient(c.PointToScreen(Point.Empty));
            g.DrawImage(bd, new Rectangle(0, 0, c.Width, c.Height), new Rectangle(at.X, at.Y, c.Width, c.Height), GraphicsUnit.Pixel);
        }

        // Le logo : une tuile au dégradé de coucher de soleil, le soleil sur l'horizon, son reflet, un palmier.
        public static void Logo(Graphics g, RectangleF r)
        {
            var st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 120f, r.Height / 120f);
            using (var tile = Rounded(new RectangleF(4, 4, 112, 112), 26))
            {
                using (var b = new LinearGradientBrush(new PointF(0, 0), new PointF(120, 120), Color.White, Color.White))
                {
                    b.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(255, 179, 71), Rose, Violet }, Positions = new[] { 0f, 0.45f, 1f } };
                    g.FillPath(b, tile);
                }
                g.SetClip(tile);
                using (var b = new SolidBrush(Color.FromArgb(242, 255, 246, 216))) g.FillEllipse(b, 48, 52, 52, 52);
                using (var b = new SolidBrush(Nuit)) g.FillRectangle(b, 0, 86, 120, 34);
                int[][] reflets = { new[] { 44, 92, 60, 204 }, new[] { 52, 100, 44, 140 }, new[] { 60, 108, 28, 90 } };
                foreach (var l in reflets) using (var b = new SolidBrush(Color.FromArgb(l[3], 255, 179, 122))) g.FillRectangle(b, l[0], l[1], l[2], 3);
                using (var b = new SolidBrush(Nuit))
                {
                    using (var p = new GraphicsPath())
                    {
                        p.AddBezier(36, 92, 38, 70, 40, 52, 46, 36); p.AddLine(46, 36, 49, 37); p.AddBezier(49, 37, 44, 54, 42, 72, 42, 92); p.CloseFigure();
                        g.FillPath(b, p);
                    }
                    float[][] palmes = {
                        new float[] { 36, 28, 22, 30, 12, 40, 24, 34, 36, 35, 46, 40 }, new float[] { 42, 22, 30, 16, 18, 18, 30, 22, 40, 28, 45, 39 },
                        new float[] { 54, 22, 68, 18, 80, 22, 68, 24, 56, 30, 49, 39 }, new float[] { 60, 30, 76, 34, 86, 46, 74, 40, 60, 38, 49, 40 },
                        new float[] { 50, 26, 50, 14, 44, 6, 52, 14, 54, 26, 49, 38 } };
                    foreach (var f in palmes)
                        using (var p = new GraphicsPath())
                        {
                            p.AddBezier(47, 36, f[0], f[1], f[2], f[3], f[4], f[5]); p.AddBezier(f[4], f[5], f[6], f[7], f[8], f[9], f[10], f[11]); p.CloseFigure();
                            g.FillPath(b, p);
                        }
                }
                g.ResetClip();
                using (var pen = new Pen(Color.FromArgb(90, 255, 255, 255), 2f)) g.DrawPath(pen, tile);
            }
            g.Restore(st);
        }

        public static GraphicsPath Rounded(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
            return p;
        }

        // Le texte passe par GDI (TextRenderer) : ClearType, net, sur un fond déjà opaque.
        public static void Txt(Graphics g, string s, Font f, Color c, int x, int y, int w = 0, bool right = false)
        {
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            if (right) { var sz = TextRenderer.MeasureText(g, s, f, Size.Empty, flags); x = x + w - sz.Width; }
            TextRenderer.DrawText(g, s, f, new Point(x, y), c, flags);
        }
        public static int TxtW(Graphics g, string s, Font f) { return TextRenderer.MeasureText(g, s, f, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width; }

        // Bahnschrift (Windows 10 et 11) : condensée pour les grands titres, normale pour le reste.
        static string Family(params string[] names) { return names.FirstOrDefault(n => FontFamily.Families.Any(f => f.Name == n)) ?? "Segoe UI"; }
        public static readonly string Condensed = Family("Bahnschrift SemiBold Condensed", "Bahnschrift Condensed", "Bahnschrift");
        public static readonly string Regular = Family("Bahnschrift SemiBold", "Bahnschrift");
        public static Font Titre(float pt) { return new Font(Condensed, pt, FontStyle.Bold | FontStyle.Italic); }
        public static Font Ui(float pt, bool bold = false) { return new Font(Regular, pt, bold ? FontStyle.Bold : FontStyle.Regular); }
    }

    // Une surface peinte à la main sur le fond commun.
    class LeonidaSurface : Control
    {
        public LeonidaSurface()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Default;
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
    }

    partial class LauncherForm
    {
        LeonidaSurface leoTop, leoPlay;
        readonly int[] leoTabPages = { PagePlay, PagePerf, PageShaders, PageControls, PageSetup, PageHardware, PageHelp };
        Rectangle[] leoTabs = new Rectangle[0], leoRows = new Rectangle[0];
        int[] leoTabShown = { 0, 1, 2, 3, 4, 5, 6 };
        Rectangle leoPlayRect, leoThemeRect, leoRebarRect;
        Rectangle[] leoHints = new Rectangle[0];
        int leoHot = -1, leoRowSel;

        // Les réglages du moteur mandy (launcher.ini), lus par PlayMandy.
        // Upscaler de mandy : "dlss" (cartes RTX, par défaut chez elles), "3.1" (FSR, toutes les cartes) ou "off".
        // DLSS a quatre modes (-Dlss de mandy) : « dlss » = qualité (Series S rend déjà aux 2/3), puis équilibré (0,6),
        // performance (la moitié des lignes) et ultra performance (le tiers) quand c'est la carte qui freine (RTX 3050, 12 fps).
        static readonly string[] DlssModes = { "dlss", "dlss-balanced", "dlss-performance", "dlss-ultra" };
        bool MandyDlss { get { return MandyFsr.StartsWith("dlss"); } }
        // En Series S, le jeu n'accepte que 1280x720 (DLSS qualité) ou 1920x1080 de rendu : à 960x540 (performance) son FSR
        // refuse la taille (« maxRenderSize must be 1280x720 ... received 960x540 ») et le jeu plante au chargement de la
        // scène (rapports #7 et #8, RTX 3050, 02/12/2026). Les autres modes DLSS seulement en Series X (performance = 1080p de 4K).
        string MandyFsr
        {
            get
            {
                var v = ReadSetting("mandy_fsr");
                if (v != null && v.StartsWith("dlss-") && MandySeriesS) v = "dlss";
                return v == "off" || v == "3.1" || (Array.IndexOf(DlssModes, v) >= 0 && anyRtx) ? v : anyRtx ? "dlss" : "3.1";
            }
        }
        string[] MandyUpscalers { get { return !anyRtx ? new[] { "3.1", "off" } : MandySeriesS ? new[] { "dlss", "3.1", "off" } : new[] { "dlss", "dlss-balanced", "dlss-performance", "dlss-ultra", "3.1", "off" }; } }
        string MandyUpscalerLabel
        {
            get
            {
                if (MandyFsr == "off") return T("Aucun", "Off");
                if (!MandyDlss) return "FSR 3.1";
                if (!DlssFilesThere) return T("DLSS · fichiers manquants", "DLSS · files missing");
                return MandyFsr == "dlss-balanced" ? T("DLSS · équilibré", "DLSS · balanced") : MandyFsr == "dlss-performance" ? T("DLSS · performance", "DLSS · performance")
                     : MandyFsr == "dlss-ultra" ? T("DLSS · ultra perf.", "DLSS · ultra perf.") : T("DLSS · qualité", "DLSS · quality");
            }
        }
        // Génération d'images de mandy : "fsr" (FSR 3, toutes les cartes), "dlss" (RTX 40 et 50 seulement) ou "off".
        bool DlssFrameGenOk { get { return anyRtx && !olderRtx; } }
        string MandyFg { get { var v = ReadSetting("mandy_fg"); return v == "fsr" || (v == "dlss" && DlssFrameGenOk) ? v : "off"; } }
        string[] MandyFgs { get { return DlssFrameGenOk ? new[] { "off", "fsr", "dlss" } : new[] { "off", "fsr" }; } }
        // Les textes de Leonida Nights : français, ou anglais pour toutes les autres langues du lanceur.
        static string T(string fr, string en) { return Fr ? fr : en; }
        static string NextOf(string[] list, string cur, int dir) { return list[(Array.IndexOf(list, cur) + dir + list.Length * 2) % list.Length]; }
        bool DlssFilesThere { get { return File.Exists(Path.Combine(MandyDir, @"d3d12\nvidia-sdk\DLSS\lib\Windows_x86_64\rel\nvngx_dlss.dll")); } }
        bool MandySeriesS { get { return ReadSetting("mandy_console") != "x"; } }
        string MandyFrames { get { var v = ReadSetting("mandy_frames"); return v == "1" || v == "2" ? v : "0"; } }

        // Monte la fenêtre façon Leonida : à la place de la barre du haut et de celle de gauche (gardées, cachées,
        // pour le code qui s'en sert encore), et par-dessus l'ancienne page Jouer.
        void LeonidaShell(Panel main)
        {
            LeonidaArt.PhotoPath = Path.Combine(root, "Notre lanceur", "fond.png");
            var side = SideBar(); side.Visible = false;
            var bar = TopBar(); bar.Visible = false;
            Controls.Add(side); Controls.Add(bar);

            leoTop = new LeonidaSurface { Dock = DockStyle.Top, Height = 196 };
            leoTop.Paint += (s, e) => PaintLeoTop(e.Graphics);
            leoTop.MouseMove += (s, e) => { int h = Array.FindIndex(leoTabs, r => r.Contains(e.Location)); leoTop.Cursor = h >= 0 || leoRebarRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default; };
            leoTop.MouseClick += (s, e) => {
                if (leoRebarRect.Contains(e.Location)) { ShowRebarGuide(); return; }
                int h = Array.FindIndex(leoTabs, r => r.Contains(e.Location)); if (h >= 0) Show(leoTabPages[leoTabShown[h]]);
            };
            Controls.Add(leoTop);
            var clock = new Timer { Interval = 1000 };
            clock.Tick += (s, e) => { leoTop.Invalidate(); if (leoPlay != null && leoPlay.Visible) leoPlay.Invalidate(); };
            clock.Start();
            Resize += (s, e) => { leoTop.Invalidate(); if (leoPlay != null) leoPlay.Invalidate(); };

            var play = pages[PagePlay];
            play.AutoScroll = false; play.Padding = Padding.Empty;
            leoPlay = new LeonidaSurface { Dock = DockStyle.Fill };
            leoPlay.Paint += (s, e) => PaintLeoPlay(e.Graphics);
            leoPlay.MouseMove += (s, e) => {
                int h = Array.FindIndex(leoRows, r => r.Contains(e.Location));
                int hot = h >= 0 ? h : leoPlayRect.Contains(e.Location) ? 100 : leoThemeRect.Contains(e.Location) ? 101 : -1;
                if (hot < 0) { int k = Array.FindIndex(leoHints, r => r.Contains(e.Location)); if (k >= 0) hot = 200 + k; }
                leoPlay.Cursor = hot >= 0 ? Cursors.Hand : Cursors.Default;
                if (hot != leoHot) { leoHot = hot; leoPlay.Invalidate(); }
            };
            leoPlay.MouseLeave += (s, e) => { leoHot = -1; leoPlay.Invalidate(); };
            leoPlay.MouseClick += (s, e) => LeoClick(e.Location, e.Button);
            play.Controls.Add(leoPlay);
            leoPlay.BringToFront();

        }

        // Les touches de la page Jouer. Dans ProcessCmdKey et pas KeyDown : Entrée, Échap et les flèches sont
        // pris par la navigation des contrôles (bouton qui a le focus) avant d'arriver à KeyDown.
        // Les cases de texte cachées de Julia (dossier du jeu) ne prennent jamais les touches : un « p » y remplaçait le dossier (01/12/2026).
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (leoPlay != null && shownPage == PagePlay && !(ActiveControl is TextBoxBase && leoPlay.Contains(ActiveControl)) && LeoKey(keyData)) { leoPlay.Invalidate(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        bool LeoKey(Keys k)
        {
            // Jouer grisé (une préparation victory.exe warm compte comme un jeu en cours) : on dit pourquoi au lieu de rien.
            if (k == Keys.Enter)
            {
                if (UseMandy && EngineExe == null) InstallMandy();
                else if (UseVamd && EngineExe == null) InstallJaxe();
                else if (playButton.Enabled) Play();
                else Log(T("Jouer pas disponible : ", "Play not available: ") + (playButton.Text ?? "").Replace("→", "").Trim());
            }
            else if (k == Keys.F7 && UseLarp) MoneyMenu();
            else if (k == Keys.P) { if (UseLarp) LarpOptions(); else PrepareEngine(); }
            else if (k == Keys.M && UseMandy) LeoUpdateMandy();
            else if (k == Keys.M && UseVamd) InstallJaxe();
            else if (k == Keys.C) CleanCaches();
            else if (k == Keys.S) StopGameCleanly();
            else if (k == Keys.R) ReportMenu();
            else if (k == Keys.Escape) Close();
            else if (k == Keys.Up) leoRowSel = Math.Max(0, leoRowSel - 1);
            else if (k == Keys.Down) leoRowSel = Math.Min(leoRows.Length - 1, leoRowSel + 1);
            else if (k == Keys.Left || k == Keys.Right) LeoCycle(leoRowSel, k == Keys.Right ? 1 : -1);
            else return false;
            return true;
        }

        // Après Show : la barre du bas n'a rien à faire sur la page Jouer façon Leonida (ses aides y sont déjà).
        void LeonidaShown(int page)
        {
            if (leoTop == null) return;
            if (footPanel != null) footPanel.Visible = page != PagePlay;
            leoTop.Invalidate();
            if (page == PagePlay && leoPlay != null) { leoPlay.Invalidate(); leoPlay.Focus(); }
        }

        void PaintLeoTop(Graphics g)
        {
            LeonidaArt.PaintBehind(leoTop, g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = leoTop.Width;
            LeonidaArt.Logo(g, new RectangleF(40, 24, 92, 92));
            using (var f = LeonidaArt.Titre(40f))
            {
                LeonidaArt.Txt(g, "LEONIDA", f, Color.White, 150, 28);
                int x = 150 + LeonidaArt.TxtW(g, "LEONIDA ", f);
                LeonidaArt.Txt(g, "NIGHTS", f, LeonidaArt.Rose, x, 28);
            }
            using (var f = LeonidaArt.Ui(9.75f, true)) LeonidaArt.Txt(g, T("NOTRE LANCEUR  ·  MOTEUR ", "OUR LAUNCHER  ·  ENGINE ") + (UseLarp ? "LARP AMD" : UseMandy ? "MANDY" : UseVamd ? VamdLabel.ToUpperInvariant() : "EDUPODE"), f, Color.FromArgb(230, 230, 236), 152, 92);
            // L'affichage tête haute, à droite, comme l'argent et l'heure en jeu.
            using (var big = LeonidaArt.Ui(21f, true)) LeonidaArt.Txt(g, DateTime.Now.ToString("HH:mm"), big, Color.White, w - 340, 24, 300, true);
            using (var f = LeonidaArt.Ui(13f, true))
            {
                LeonidaArt.Txt(g, string.Format(T("{0:0} Go", "{0:0} GB"), vramGb), f, LeonidaArt.Vert, w - 340, 64, 300, true);
                LeonidaArt.Txt(g, gpuName.Replace("Radeon ", "") + " · ", f, Color.White, w - 340 - LeonidaArt.TxtW(g, string.Format(T("{0:0} Go", "{0:0} GB"), vramGb), f), 64, 300, true);
                LeonidaArt.Txt(g, string.Format(T("{0:0} Go", "{0:0} GB"), ramGb), f, LeonidaArt.Vert, w - 340, 88, 300, true);
                LeonidaArt.Txt(g, "RAM · ", f, Color.White, w - 340 - LeonidaArt.TxtW(g, string.Format(T("{0:0} Go", "{0:0} GB"), ramGb), f), 88, 300, true);
                // Resizable BAR : vert s'il est actif, orange s'il manque et peut s'activer ; un clic ouvre le guide.
                var rb = RebarText();
                rb = rb.StartsWith("ReBAR ") ? rb.Substring(6) : rb;
                var rbColor = rebar || rebarBios ? LeonidaArt.Vert : RebarMissing() ? Color.FromArgb(255, 198, 92) : LeonidaArt.Gris;
                int rbW = LeonidaArt.TxtW(g, rb, f), lblW = LeonidaArt.TxtW(g, "ReBAR · ", f);
                LeonidaArt.Txt(g, rb, f, rbColor, w - 340, 112, 300, true);
                LeonidaArt.Txt(g, "ReBAR · ", f, Color.White, w - 340 - rbW, 112, 300, true);
                leoRebarRect = new Rectangle(w - 40 - rbW - lblW, 110, rbW + lblW, 26);
            }
            // La barre d'onglets du menu pause.
            // Seulement les onglets du moteur choisi : SHADERS, COMMANDES, INSTALLATION et AIDE sont ceux d'edupode.
            string[] all = { T("JOUER", "PLAY"), T("PERFORMANCES", "PERFORMANCE"), "SHADERS", T("COMMANDES", "CONTROLS"), T("INSTALLATION", "SETUP"), T("MATÉRIEL", "HARDWARE"), T("AIDE", "HELP") };
            leoTabShown = UseLarp || UseMandy || UseVamd ? new[] { 0, 1, 5 } : new[] { 0, 1, 2, 3, 4, 5, 6 };
            string[] names = leoTabShown.Select(t => all[t]).ToArray();
            int gap = 4, tw = (w - 80 - gap * (names.Length - 1)) / names.Length;
            leoTabs = new Rectangle[names.Length];
            using (var f = LeonidaArt.Ui(11f, true))
            using (var back = new SolidBrush(LeonidaArt.Panneau))
            using (var white = new SolidBrush(Color.White))
            using (var rose = new SolidBrush(LeonidaArt.Rose))
                for (int i = 0; i < names.Length; i++)
                {
                    var r = new Rectangle(40 + i * (tw + gap), 142, tw, 42);
                    leoTabs[i] = r;
                    int t = leoTabShown[i];
                    bool on = shownPage == leoTabPages[t] || (shownPage == PageCustom && t == 0) || (shownPage == PageUpdates && t == 6);
                    g.FillRectangle(on ? white : back, r);
                    if (on) g.FillRectangle(rose, r.X, r.Y, r.Width, 3);
                    int tx = r.X + (r.Width - LeonidaArt.TxtW(g, names[i], f)) / 2;
                    LeonidaArt.Txt(g, names[i], f, on ? Color.Black : LeonidaArt.Texte, tx, r.Y + 13);
                }
        }

        // Les lignes de la liste : nom, valeur, et si la ligne vaut pour le moteur choisi.
        string[][] LeoRows()
        {
            string engine = UseLarp ? "LARP AMD · 1.2.0" : UseMandy ? T("mandy · notre version", "mandy · our build") + (EngineExe == null ? T(" · à installer", " · to install") : "")
                : UseVamd ? VamdLabel + " · eikkapine" : "Standard · edupode";
            var folder = new[] { T("Dossier du jeu", "Game folder"), gameBox.Text.Trim().Length > 0 ? gameBox.Text.Trim() : T("à choisir", "choose it"), "1", "folder" };
            var eng = new[] { T("Moteur", "Engine"), engine, "1", "engine" };
            if (UseLarp) return new[] { eng,
                new[] { "Console", LarpGet("console") == "s" ? "Series S" : "Series X", "1", "larp_console" },
                new[] { "Upscaler", LarpGet("upscaler") == "default" ? T("Jeu", "Game") : LarpGet("upscaler"), "1", "larp_upscaler" },
                new[] { T("Génération d'images", "Frame generation"), LarpGet("frame_generation"), "1", "larp_fg" },
                new[] { "Options LARP", T("Image · mémoire · manette", "Picture · memory · controller"), "1", "larp_options" }, folder };
            if (UseVamd)
                return new[] {
                    eng,
                    new[] { T("Qualité", "Quality"), VamdGet("Quality"), "1", "quality" },
                    new[] { "Upscaler", VamdGet("Upscaler"), "1", "upscaler" },
                    new[] { T("Console simulée", "Console profile"), VamdGet("Console").Replace(" (heavier)", ""), "1", "console" },
                    new[] { T("Génération d'images", "Frame generation"), VamdGet("FrameGen").Replace(" (newest for this card)", T(" · la plus récente", " · newest")), "1", "framegen" },
                    folder,
                };
            // edupode : seulement ses propres réglages (ses préréglages) ; plus de lignes de mandy grisées.
            if (!UseMandy)
                return new[] { eng, new[] { T("Préréglage", "Preset"), Selected.Name + " · " + Selected.Short, "1", "preset" }, folder };
            return new[] {
                eng,
                new[] { T("Génération d'images", "Frame generation"), MandyFg == "fsr" ? "FSR 3 · x2" : MandyFg == "dlss" ? "DLSS · x2" : T("Aucune", "Off"), "1", "framegen" },
                new[] { "Upscaler", MandyUpscalerLabel, "1", "upscaler" },
                new[] { T("Console simulée", "Console profile"), MandySeriesS ? "Series S" : "Series X", "1", "console" },
                new[] { T("Images d'avance", "Frames ahead"), MandyFrames == "0" ? T("0 · moins de latence", "0 · lowest latency") : MandyFrames, "1", "frames" },
                folder,
            };
        }

        // Les raccourcis du bas, selon le moteur : M (mise à jour) n'existe que pour mandy.
        string[][] LeoHintList()
        {
            var list = new List<string[]> { new[] { T("ENTRÉE", "ENTER"), T("JOUER", "PLAY") }, new[] { "P", UseLarp ? T("OPTIONS LARP", "LARP OPTIONS") : T("TOUT PRÉPARER", "PREPARE ALL") } };
            if (UseLarp) list.Add(new[] { "F7", "ARGENT" });
            if (UseMandy) list.Add(new[] { "M", T("METTRE À JOUR MANDY", "UPDATE MANDY") });
            if (UseVamd) list.Add(new[] { "M", File.Exists(Path.Combine(root, "jaxe", "jaxe.exe")) ? T("METTRE À JOUR JAXE", "UPDATE JAXE") : T("PASSER À JAXE", "GET JAXE") });
            if (State() != GameState.None) list.Add(new[] { "S", T("ARRÊTER LE JEU", "STOP THE GAME") });
            list.Add(new[] { "C", T("CACHES", "CACHES") });
            list.Add(new[] { "R", T("RAPPORT", "REPORT") });
            list.Add(new[] { T("ÉCHAP", "ESC"), T("QUITTER", "QUIT") });
            return list.ToArray();
        }

        // Chaque ligne agit d'après son nom (les lignes changent avec le moteur choisi).
        void LeoCycle(int row, int dir)
        {
            var rows = LeoRows();
            if (row < 0 || row >= rows.Length) return;
            switch (rows[row][3])
            {
                case "engine":
                    string[] order = { "larp" };
                    int i = (Math.Max(0, Array.IndexOf(order, EngineChoice)) + dir + order.Length) % order.Length;
                    if (engineBox != null) engineBox.SelectedIndex = 3;
                    else { WriteSetting("engine", order[i]); UpdateBanner(); Refresh2(); }
                    leoRowSel = 0;
                    // Les vérifications du nouveau moteur tout de suite (sinon jusqu'à 8 s avec celles de l'ancien).
                    new System.Threading.Thread(() => { try { RunChecks(); BeginInvoke(new Action(Refresh2)); } catch (Exception) { } }) { IsBackground = true }.Start();
                    break;
                case "larp_console": LarpCycle("console", dir); break;
                case "larp_upscaler": LarpCycle("upscaler", dir); break;
                case "larp_fg": LarpCycle("frame_generation", dir); break;
                case "larp_options": LarpOptions(); break;
                case "preset": SelectMode((modeIndex + dir + modes.Length) % modes.Length); break;
                case "quality": VamdCycle("Quality", dir); break;
                case "framegen": if (UseVamd) VamdCycle("FrameGen", dir); else WriteSetting("mandy_fg", NextOf(MandyFgs, MandyFg, dir)); break;
                case "upscaler": if (UseVamd) VamdCycle("Upscaler", dir); else WriteSetting("mandy_fsr", NextOf(MandyUpscalers, MandyFsr, dir)); break;
                case "console": if (UseVamd) VamdCycle("Console", dir); else WriteSetting("mandy_console", MandySeriesS ? "x" : "s"); break;
                case "frames": WriteSetting("mandy_frames", ((int.Parse(MandyFrames) + dir + 3) % 3).ToString()); break;
                case "folder":
                    using (var d = new FolderBrowserDialog { Description = T("Choisis le dossier qui contient game_scarlett_master.exe", "Choose the folder that holds game_scarlett_master.exe") })
                        if (d.ShowDialog(this) == DialogResult.OK) gameBox.Text = d.SelectedPath;
                    break;
            }
            Refresh2();
            leoTop.Invalidate(); leoPlay.Invalidate();
        }

        void LeoClick(Point p, MouseButtons button)
        {
            int row = Array.FindIndex(leoRows, r => r.Contains(p));
            // Clic gauche : valeur suivante ; clic droit : précédente.
            if (row >= 0) { leoRowSel = row; LeoCycle(row, button == MouseButtons.Right ? -1 : 1); return; }
            if (leoPlayRect.Contains(p)) { LeoKey(Keys.Enter); return; }
            int k = Array.FindIndex(leoHints, r => r.Contains(p));
            var hint = k >= 0 && k < LeoHintList().Length ? LeoHintList()[k][0] : null;
            if (hint == "F7") { MoneyMenu(); return; }
            if (hint == T("ENTRÉE", "ENTER")) LeoKey(Keys.Enter);
            else if (hint == "P") { if (UseLarp) LarpOptions(); else PrepareEngine(); }
            else if (hint == "M") { if (UseVamd) InstallJaxe(); else LeoUpdateMandy(); }
            else if (hint == "C") CleanCaches();
            else if (hint == "S") StopGameCleanly();
            else if (hint == "R") ReportMenu();
            else if (hint == T("ÉCHAP", "ESC")) Close();
            else if (leoThemeRect.Contains(p))
            {
                var menu = new ContextMenuStrip();
                // Un seul thème (Leonida) : ce menu ne choisit que la langue.
                foreach (var l in new[] { new[] { "fr", "Français" }, new[] { "en", "English" } })
                {
                    var code = l[0];
                    var item = new ToolStripMenuItem(l[1]) { Checked = code == Lang };
                    item.Click += (s, e) => { if (code == Lang) return; SetLanguage(code); SaveSettings(); RestartLauncher(); };
                    menu.Items.Add(item);
                }
                menu.Show(leoPlay, p);
            }
        }

        // M : la mise à jour de mandy avec nos correctifs, pour tous les joueurs (UpdateMandyOurs), puis « Tout préparer ».
        void LeoUpdateMandy()
        {
            if (EngineExe == null) { InstallMandy(); return; }
            if (!Directory.Exists(Path.Combine(MandyDir, ".git"))) { Log(T("mandy n'a pas été installé avec git : réinstalle-le pour pouvoir le mettre à jour.", "mandy was not installed with git: install it again to be able to update it.")); return; }
            if (busyNow || State() != GameState.None) { Log(T("Le moteur travaille déjà : attends la fin.", "The engine is already working: wait for it to finish.")); return; }
            Log(T("Mise à jour de mandy avec nos correctifs : suis-la dans sa fenêtre (quelques minutes).", "Updating mandy with our fixes: follow it in its window (a few minutes)."));
            Busy(true);
            new System.Threading.Thread(() => {
                bool ok = false;
                try { ok = UpdateMandyOurs(); }
                finally { try { if (busyNow) Busy(false); } catch (Exception) { } }
                Post(ok ? (Action)PrepareEngine : Refresh2);
            }) { IsBackground = true }.Start();
        }

        void PaintLeoPlay(Graphics g)
        {
            LeonidaArt.PaintBehind(leoPlay, g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = leoPlay.Width, h = leoPlay.Height;
            const int listW = 470, rowH = 46, headH = 42, playH = 64;
            int bottomBar = h - 56, panelH = headH + 6 * rowH + playH, top = Math.Max(10, bottomBar - 14 - panelH);
            var rows = LeoRows();

            using (var back = new SolidBrush(LeonidaArt.Panneau))
            using (var strong = new SolidBrush(LeonidaArt.PanneauFort))
            using (var line = new Pen(LeonidaArt.Ligne))
            using (var white = new SolidBrush(Color.White))
            using (var hover = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
            using (var small = LeonidaArt.Ui(9.75f, true))
            using (var rowF = LeonidaArt.Ui(12f, true))
            {
                // La liste.
                g.FillRectangle(back, 40, top, listW, headH + 6 * rowH);
                LeonidaArt.Txt(g, T("PARTIE", "GAME"), small, LeonidaArt.Gris, 58, top + 14);
                g.DrawLine(line, 40, top + headH - 1, 40 + listW, top + headH - 1);
                leoRows = new Rectangle[rows.Length];
                for (int i = 0; i < rows.Length; i++)
                {
                    var r = new Rectangle(40, top + headH + i * rowH, listW, rowH);
                    leoRows[i] = r;
                    bool sel = i == leoRowSel, on = rows[i][2] == "1";
                    if (sel) g.FillRectangle(white, r); else if (leoHot == i) g.FillRectangle(hover, r);
                    var ink = sel ? Color.Black : on ? LeonidaArt.Texte : Color.FromArgb(120, 120, 130);
                    LeonidaArt.Txt(g, rows[i][0], rowF, ink, r.X + 18, r.Y + 14);
                    string v = rows[i][3] == "folder" ? rows[i][1] : "‹  " + rows[i][1] + "  ›";
                    LeonidaArt.Txt(g, v, rowF, ink, r.X, r.Y + 14, r.Width - 18, true);
                    g.DrawLine(line, r.X, r.Bottom - 1, r.Right, r.Bottom - 1);
                }
                // JOUER : l'état vient de l'ancien bouton (prêt, en cours, à compiler...).
                leoPlayRect = new Rectangle(40, top + headH + 6 * rowH, listW, playH);
                bool install = (UseMandy || UseVamd) && EngineExe == null;
                bool ready = playButton.Enabled || install;
                using (var b = new LinearGradientBrush(leoPlayRect, ready ? LeonidaArt.Orange : Color.FromArgb(70, 70, 78), ready ? LeonidaArt.Rose : Color.FromArgb(50, 50, 58), 0f))
                    g.FillRectangle(b, leoPlayRect);
                if (leoHot == 100 && ready) using (var b = new SolidBrush(Color.FromArgb(28, 255, 255, 255))) g.FillRectangle(b, leoPlayRect);
                string label = install ? (UseVamd ? T("INSTALLER JAXE", "INSTALL JAXE") : T("INSTALLER MANDY", "INSTALL MANDY")) : (playButton.Text ?? "").Replace("→", "").Trim().ToUpperInvariant();
                using (var f = LeonidaArt.Titre(22f)) LeonidaArt.Txt(g, label, f, Color.White, leoPlayRect.X + 22, leoPlayRect.Y + 14);
                if (ready) LeonidaArt.Txt(g, T("ENTRÉE ▶", "ENTER ▶"), small, Color.White, leoPlayRect.X, leoPlayRect.Y + 25, leoPlayRect.Width - 22, true);

                // La fiche de mission.
                int fx = 40 + listW + 16, fw = w - 40 - fx;
                g.FillRectangle(strong, fx, top, fw, panelH);
                int y = top + 22;
                using (var f = LeonidaArt.Titre(27f)) LeonidaArt.Txt(g, playButton.Enabled ? T("PRÊT QUAND TU VEUX", "READY WHEN YOU ARE") : T("PAS ENCORE PRÊT", "NOT READY YET"), f, Color.White, fx + 24, y);
                y += 50;
                int ok = banner != null ? banner.States.Count(s => s == 1) : 0, all = banner != null ? banner.States.Length : 0;
                LeonidaArt.Txt(g, string.Format(T("●  {0} SUR {1}  ·  {2}", "●  {0} OF {1}  ·  {2}"), ok, all, ok == all ? T("TOUT EST VÉRIFIÉ", "ALL CHECKED") : UseMandy || UseVamd ? T("À VÉRIFIER", "TO CHECK") : T("À CORRIGER DANS INSTALLATION", "FIX IT IN SETUP")), small, ok == all ? LeonidaArt.Vert : Color.FromArgb(255, 198, 92), fx + 24, y);
                y += 30;
                string about = UseLarp ? T("LARP AMD 1.2.0 · sauvegardes conservées · P : options · F10 en jeu : réglages graphiques.", "LARP AMD 1.2.0 · saves preserved · P: options · F10 in game: picture settings.") : UseMandy
                    ? (EngineExe == null
                        ? T("mandy n'est pas encore installé. Appuie sur Entrée : Leonida Nights installe tout (Rust, outils Microsoft, mandy, DLSS ou FSR 3), compile et prépare les shaders. De 30 min à 1 h la 1re fois.",
                            "mandy is not installed yet. Press Enter: Leonida Nights installs everything (Rust, Microsoft build tools, mandy, DLSS or FSR 3), builds it and prepares the shaders. 30 min to 1 h the first time.")
                        : MandyDlss && !DlssFilesThere
                        ? T("DLSS choisi, mais les fichiers NVIDIA manquent : lance une fois d3d12\\Get-NVIDIA-DLSS.cmd dans le dossier de mandy (environ 70 Mo), sinon l'image est simplement étirée.",
                            "DLSS is chosen but NVIDIA's files are missing: run d3d12\\Get-NVIDIA-DLSS.cmd once in mandy's folder (about 70 MB), else the picture is just stretched.")
                        : T("mandy de ProjectLeonida, avec DLSS ou FSR 3 selon ta carte (", "mandy by ProjectLeonida, with DLSS or FSR 3 depending on your card (") + gpuName + T("). P prépare tout sans jouer, M le met à jour.", "). P prepares everything without playing, M updates it."))
                    : UseVamd ? VamdLabel + T(" d'eikkapine (v", " by eikkapine (v") + VamdVersion + T(") : le fork de VIctory réglé pour les Radeon RDNA2/3/4, FSR 3/4 et génération d'images FSR 3. Ses shaders sont préparés avant chaque lancement.",
                                                                                     "): the VIctory fork tuned for Radeon RDNA2/3/4, FSR 3/4 and FSR 3 frame generation. Its shaders are prepared before each start.")
                    : T("Le moteur standard d'edupode.", "edupode's standard engine.");
                using (var f = LeonidaArt.Ui(11f))
                    TextRenderer.DrawText(g, about, f, new Rectangle(fx + 24, y, fw - 48, 60), Color.FromArgb(212, 212, 220), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                y += 66;
                // Les vérifications, deux par ligne.
                int cw = (fw - 48 - 1) / 2;
                for (int i = 0; banner != null && i < banner.StepNames.Length; i++)
                {
                    var r = new Rectangle(fx + 24 + (i % 2) * (cw + 1), y + (i / 2) * 44, cw, 43);
                    using (var b = new SolidBrush(Color.FromArgb(18, 18, 24))) g.FillRectangle(b, r);
                    var st = i < banner.States.Length ? banner.States[i] : -1;
                    LeonidaArt.Txt(g, banner.StepNames[i], rowF, LeonidaArt.Texte, r.X + 14, r.Y + 13);
                    LeonidaArt.Txt(g, i < banner.Steps.Length ? banner.Steps[i] : "", rowF, st == 1 ? LeonidaArt.Vert : st == 0 ? Color.FromArgb(255, 198, 92) : LeonidaArt.Gris, r.X, r.Y + 13, r.Width - 14, true);
                }
                // Les chiffres du bas de la fiche : des valeurs vraies, lues sur le disque.
                int cy = top + panelH - 70;
                g.DrawLine(line, fx + 24, cy, fx + fw - 24, cy);
                string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"AmericasLauncher\sources\mandy\d3d12\target\diag\leonida.exe");
                var lastLog = new DirectoryInfo(Path.Combine(dataRoot, "logs")).Exists ? new DirectoryInfo(Path.Combine(dataRoot, "logs")).GetFiles("session-*.log").OrderByDescending(f => f.LastWriteTime).FirstOrDefault() : null;
                string[][] nums = {
                    UseVamd ? new[] { "VERSION", VamdVersion } : new[] { T("MOTEUR COMPILÉ", "ENGINE BUILT"), File.Exists(exe) ? File.GetLastWriteTime(exe).ToString("dd/MM HH:mm") : "—" },
                    new[] { T("DERNIÈRE PARTIE", "LAST GAME"), lastLog != null ? lastLog.LastWriteTime.ToString("dd/MM HH:mm") : "—" },
                    new[] { T("MÉMOIRE VIDÉO", "VIDEO MEMORY"), string.Format(T("{0:0} GO", "{0:0} GB"), vramGb) },
                    new[] { T("PRÉRÉGLAGE", "PROFILE"), UseMandy ? (MandySeriesS ? "SERIES S" : "SERIES X") : UseVamd ? VamdGet("Quality").ToUpperInvariant() : Selected.Short.ToUpperInvariant() },
                };
                int nw = (fw - 48) / 4;
                using (var f = LeonidaArt.Titre(17f))
                    for (int i = 0; i < 4; i++)
                    {
                        LeonidaArt.Txt(g, nums[i][0], small, LeonidaArt.Gris, fx + 24 + i * nw, cy + 14);
                        LeonidaArt.Txt(g, nums[i][1], f, Color.White, fx + 24 + i * nw, cy + 32);
                    }

                // En bas : version et thème à gauche, aides de touches à droite.
                // L'état de la mise à jour, visible : sinon on croit que rien ne se passe.
                var pend = pending;
                string ver = "v" + Updater.Version + (pend != null ? T("  ·  mise à jour v", "  ·  updating to v") + pend.Version + T(" en cours…", "…") : "") + T("  ·  langue ▾", "  ·  language ▾");
                int vw = LeonidaArt.TxtW(g, ver, small) + 24;
                leoThemeRect = new Rectangle(40, bottomBar, vw, 36);
                g.FillRectangle(back, leoThemeRect);
                LeonidaArt.Txt(g, ver, small, leoHot == 101 ? Color.White : Color.FromArgb(212, 212, 220), 52, bottomBar + 11);

                string[][] hints = LeoHintList();
                using (var key = LeonidaArt.Ui(7.5f, true))
                {
                    int total = 0; var widths = new int[hints.Length];
                    for (int i = 0; i < hints.Length; i++) { widths[i] = Math.Max(24, LeonidaArt.TxtW(g, hints[i][0], key) + 14) + 8 + LeonidaArt.TxtW(g, hints[i][1], small); total += widths[i] + (i > 0 ? 22 : 0); }
                    int x = w - 40 - total - 28;
                    g.FillRectangle(back, x, bottomBar, total + 28, 36);
                    x += 14;
                    leoHints = new Rectangle[hints.Length];
                    for (int i = 0; i < hints.Length; i++)
                    {
                        int kw = Math.Max(24, LeonidaArt.TxtW(g, hints[i][0], key) + 14);
                        leoHints[i] = new Rectangle(x, bottomBar, widths[i], 36);
                        var c = leoHot == 200 + i ? LeonidaArt.Rose : Color.White;
                        using (var pen = new Pen(c, 2f)) using (var pill = LeonidaArt.Rounded(new RectangleF(x, bottomBar + 6, kw, 24), 12)) g.DrawPath(pen, pill);
                        LeonidaArt.Txt(g, hints[i][0], key, c, x + (kw - LeonidaArt.TxtW(g, hints[i][0], key)) / 2, bottomBar + 12);
                        LeonidaArt.Txt(g, hints[i][1], small, c, x + kw + 8, bottomBar + 11);
                        x += widths[i] + 22;
                    }
                }
            }
        }
    }
}
