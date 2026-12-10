// Notre lanceur, thème « Leonida » : la scène (maquette validée le 08/12/2026).
// La capture de la partie occupe toute la fenêtre ; tout flotte dessus en verre dépoli : en haut la marque, la
// navigation et la machine ; à droite les outils ; en bas la console (réglages et bouton Jouer). Le verre est un
// fond flouté une fois (le fond réduit puis agrandi) sur lequel on pose une teinte, un reflet et un liseré dégradé.
// L'ancienne page Jouer reste dessous, cachée : sa logique (état de Jouer, vérifications, préréglages) sert toujours.
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    static class LeonidaArt
    {
        public static readonly Color Ambre = Color.FromArgb(255, 179, 71), Orange = Color.FromArgb(255, 122, 60), Dusk = Color.FromArgb(63, 143, 160);
        public static readonly Color Vert = Color.FromArgb(143, 212, 166), Texte = Color.FromArgb(244, 237, 227), Gris = Color.FromArgb(168, 154, 136), Doux = Color.FromArgb(205, 191, 174);
        public static readonly Color Encre = Color.FromArgb(27, 16, 6), Alerte = Color.FromArgb(255, 198, 92);

        // Le fond de toute la fenêtre à sa taille (la capture, éclaircie et réchauffée, ombrée en haut et en bas),
        // et sa version floue, qui sert au verre.
        static Bitmap backdrop, blurred;
        static Size backdropSize;
        public static string PhotoPath;
        public static Bitmap Backdrop(Size size)
        {
            if (size.Width <= 0 || size.Height <= 0) return null;
            if (backdrop != null && backdropSize == size) return backdrop;
            if (backdrop != null) backdrop.Dispose();
            if (blurred != null) blurred.Dispose();
            backdrop = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            backdropSize = size;
            using (var g = Graphics.FromImage(backdrop))
            {
                g.Clear(Color.FromArgb(11, 9, 7));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                Image photo = null;
                try { if (PhotoPath != null && File.Exists(PhotoPath)) using (var s = File.OpenRead(PhotoPath)) photo = Image.FromStream(s); } catch (Exception) { }
                if (photo != null)
                {
                    // « cover », cadrée à 42 % / 30 % comme la maquette : la photo remplit la fenêtre sans être déformée.
                    float k = Math.Max(size.Width / (float)photo.Width, size.Height / (float)photo.Height);
                    float w = photo.Width * k, h = photo.Height * k;
                    // Les nuits du jeu sont sombres : ×1,25 en clarté et un peu plus de saturation (1,15).
                    const float s0 = 1.15f, br = 1.25f, lr = 0.3086f, lg = 0.6094f, lb = 0.0820f;
                    var m = new ColorMatrix(new[] {
                        new[] { br * (lr * (1 - s0) + s0), br * lr * (1 - s0), br * lr * (1 - s0), 0f, 0f },
                        new[] { br * lg * (1 - s0), br * (lg * (1 - s0) + s0), br * lg * (1 - s0), 0f, 0f },
                        new[] { br * lb * (1 - s0), br * lb * (1 - s0), br * (lb * (1 - s0) + s0), 0f, 0f },
                        new[] { 0f, 0f, 0f, 1f, 0f }, new[] { 0f, 0f, 0f, 0f, 1f } });
                    using (var ia = new ImageAttributes())
                    {
                        ia.SetColorMatrix(m);
                        g.DrawImage(photo, new Rectangle((int)(-(w - size.Width) * 0.42f), (int)(-(h - size.Height) * 0.30f), (int)w, (int)h), 0, 0, photo.Width, photo.Height, GraphicsUnit.Pixel, ia);
                    }
                    photo.Dispose();
                }
                else using (var b = new LinearGradientBrush(new Rectangle(0, 0, size.Width, size.Height), Color.FromArgb(20, 36, 46), Color.FromArgb(11, 9, 7), 90f)) g.FillRectangle(b, 0, 0, size.Width, size.Height);
                // Le ciel bleu-vert en haut à droite, la chaleur orange en bas à gauche.
                Halo(g, size.Width * 0.78f, size.Height * 0.08f, 1800, 1040, Dusk, 87);
                Halo(g, size.Width * 0.12f, size.Height * 0.78f, 1600, 1040, Orange, 56);
                using (var b = new LinearGradientBrush(new Rectangle(0, 0, size.Width, size.Height), Color.Black, Color.Black, 90f))
                {
                    b.InterpolationColors = new ColorBlend {
                        Colors = new[] { Color.FromArgb(140, 10, 8, 7), Color.FromArgb(0, 10, 8, 7), Color.FromArgb(0, 10, 8, 7), Color.FromArgb(224, 10, 8, 7) },
                        Positions = new[] { 0f, 0.24f, 0.44f, 1f } };
                    g.FillRectangle(b, 0, 0, size.Width, size.Height);
                }
            }
            // Le flou : le fond réduit au douzième puis agrandi (bicubique), deux fois pour l'adoucir.
            blurred = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            using (var small = new Bitmap(Math.Max(1, size.Width / 12), Math.Max(1, size.Height / 12), PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(backdrop, 0, 0, small.Width, small.Height); }
                using (var g = Graphics.FromImage(blurred)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(small, new Rectangle(0, 0, size.Width, size.Height), 0, 0, small.Width, small.Height, GraphicsUnit.Pixel); }
            }
            return backdrop;
        }

        // Une lueur ovale : pleine au centre, nulle au bord.
        static void Halo(Graphics g, float cx, float cy, float w, float h, Color c, int alpha)
        {
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(cx - w / 2, cy - h / 2, w, h);
                using (var b = new PathGradientBrush(p))
                {
                    b.CenterColor = Color.FromArgb(alpha, c); b.SurroundColors = new[] { Color.FromArgb(0, c) };
                    g.FillPath(b, p);
                }
            }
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

        // Un panneau de verre dépoli : ombre, fond flouté, teinte chaude, reflet du haut, liseré ambre → bleu-vert.
        public static void Glass(Control c, Graphics g, RectangleF r, float rad, int alpha)
        {
            for (int i = 5; i >= 1; i--)
                using (var sp = Rounded(new RectangleF(r.X - i * 3, r.Y - i * 3 + 10, r.Width + i * 6, r.Height + i * 6), rad + i * 3))
                using (var sb = new SolidBrush(Color.FromArgb(10, 0, 0, 0))) g.FillPath(sb, sp);
            using (var path = Rounded(r, rad))
            {
                var form = c.FindForm();
                if (form != null && blurred != null)
                {
                    var at = form.PointToClient(c.PointToScreen(Point.Empty));
                    var st = g.Save();
                    g.SetClip(path, CombineMode.Replace);
                    g.DrawImage(blurred, new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height), new Rectangle(at.X + (int)r.X, at.Y + (int)r.Y, (int)r.Width, (int)r.Height), GraphicsUnit.Pixel);
                    g.Restore(st);
                }
                using (var b = new SolidBrush(Color.FromArgb(alpha, 22, 17, 14))) g.FillPath(b, path);
                using (var b = new LinearGradientBrush(r, Color.FromArgb(24, 255, 255, 255), Color.FromArgb(4, 255, 255, 255), 90f)) g.FillPath(b, path);
                using (var b = new LinearGradientBrush(r, Color.White, Color.White, 45f))
                {
                    b.InterpolationColors = new ColorBlend {
                        Colors = new[] { Color.FromArgb(150, 255, 196, 120), Color.FromArgb(24, 255, 255, 255), Color.FromArgb(95, 63, 143, 160) },
                        Positions = new[] { 0f, 0.38f, 1f } };
                    using (var pen = new Pen(b, 1.4f)) g.DrawPath(pen, path);
                }
            }
        }

        // Le logo : une tuile bleu-vert → ambre → orange, le soleil sur l'horizon, la mer sombre dessous.
        public static void Logo(Graphics g, RectangleF r)
        {
            using (var tile = Rounded(r, r.Width * 0.33f))
            {
                using (var b = new LinearGradientBrush(r, Color.White, Color.White, 90f))
                {
                    b.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(42, 111, 134), Color.FromArgb(233, 160, 90), Color.FromArgb(255, 122, 60) }, Positions = new[] { 0f, 0.58f, 1f } };
                    g.FillPath(b, tile);
                }
                var st = g.Save();
                g.SetClip(tile, CombineMode.Replace);
                using (var b = new SolidBrush(Color.FromArgb(26, 16, 12))) g.FillRectangle(b, r.X, r.Y + r.Height * 0.66f, r.Width, r.Height * 0.34f + 1);
                float d = r.Width * 0.35f, cx = r.X + r.Width / 2, cy = r.Y + r.Height * 0.44f + d / 2;
                using (var b = new SolidBrush(Color.FromArgb(70, 255, 210, 138))) g.FillEllipse(b, cx - d * 0.95f, cy - d * 0.95f, d * 1.9f, d * 1.9f);
                using (var b = new SolidBrush(Color.FromArgb(255, 243, 214))) g.FillEllipse(b, cx - d / 2, cy - d / 2, d, d);
                g.Restore(st);
                using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255), 1.2f)) g.DrawPath(pen, tile);
            }
        }

        // Les icônes des outils, tracées sur une grille de 24 (traits ronds de 1,6).
        public static void Icon(Graphics g, string kind, float cx, float cy, Color c)
        {
            var st = g.Save();
            g.TranslateTransform(cx - 11, cy - 11);
            g.ScaleTransform(22f / 24f, 22f / 24f);
            using (var pen = new Pen(c, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                switch (kind)
                {
                    case "argent":
                        g.DrawEllipse(pen, 3.5f, 3.5f, 17, 17);
                        using (var f = new Font(Text, 9f, FontStyle.Bold)) using (var b = new SolidBrush(c)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString("$", f, b, new RectangleF(0, 0.5f, 24, 24), sf);
                        break;
                    case "caches":
                        g.DrawLine(pen, 4, 7, 20, 7);
                        g.DrawLines(pen, new[] { new PointF(9, 7), new PointF(9, 4.5f), new PointF(15, 4.5f), new PointF(15, 7) });
                        g.DrawLines(pen, new[] { new PointF(6.5f, 7), new PointF(7.5f, 19.5f), new PointF(16.5f, 19.5f), new PointF(17.5f, 7) });
                        break;
                    case "rapport":
                        g.DrawLine(pen, 5, 21, 5, 4);
                        g.DrawLines(pen, new[] { new PointF(5, 5), new PointF(18, 5), new PointF(15.5f, 9), new PointF(18, 13), new PointF(5, 13) });
                        break;
                    case "options":
                        g.DrawLine(pen, 4, 7, 14, 7); g.DrawLine(pen, 18, 7, 20, 7);
                        g.DrawLine(pen, 4, 17, 6, 17); g.DrawLine(pen, 10, 17, 20, 17);
                        g.DrawEllipse(pen, 14, 5, 4, 4); g.DrawEllipse(pen, 6, 15, 4, 4);
                        break;
                    case "dl":
                        g.DrawLine(pen, 12, 4, 12, 15); g.DrawLines(pen, new[] { new PointF(7.5f, 10.5f), new PointF(12, 15), new PointF(16.5f, 10.5f) }); g.DrawLines(pen, new[] { new PointF(5, 19), new PointF(19, 19) });
                        break;
                    case "auto":
                        g.DrawLines(pen, new[] { new PointF(13, 3), new PointF(5.5f, 13), new PointF(11.5f, 13), new PointF(10.5f, 21), new PointF(18.5f, 10.5f), new PointF(12.5f, 10.5f), new PointF(13, 3) });
                        break;
                    case "maj":
                        g.DrawArc(pen, 4, 4, 16, 16, 30, 290);
                        g.DrawLine(pen, 18.9f, 16, 18.9f, 11); g.DrawLine(pen, 18.9f, 16, 14, 16);
                        break;
                    case "outils":
                        foreach (var q in new[] { new PointF(4.5f, 4.5f), new PointF(13.5f, 4.5f), new PointF(4.5f, 13.5f), new PointF(13.5f, 13.5f) })
                            using (var p = Rounded(new RectangleF(q.X, q.Y, 6, 6), 1.8f)) g.DrawPath(pen, p);
                        break;
                    default: // arrêter
                        using (var p = Rounded(new RectangleF(6, 6, 12, 12), 2.5f)) g.DrawPath(pen, p);
                        break;
                }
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
        // Le texte dans un cadre : coupé par « … » s'il est trop long, centré si demandé.
        public static void TxtIn(Graphics g, string s, Font f, Color c, Rectangle r, bool center = false)
        {
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | (center ? TextFormatFlags.HorizontalCenter : 0);
            TextRenderer.DrawText(g, s, f, r, c, flags);
        }
        public static int TxtW(Graphics g, string s, Font f) { return TextRenderer.MeasureText(g, s, f, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width; }

        // Segoe UI Variable (Windows 11) : Display pour les titres, Text pour le reste ; Segoe UI sinon.
        static string Family(params string[] names) { return names.FirstOrDefault(n => FontFamily.Families.Any(f => f.Name == n)) ?? "Segoe UI"; }
        public static readonly string Display = Family("Segoe UI Variable Display", "Segoe UI");
        public static readonly string Text = Family("Segoe UI Variable Text", "Segoe UI");
        public static Font Titre(float pt) { return new Font(Display, pt, FontStyle.Bold); }
        public static Font Ui(float pt, bool bold = false) { return new Font(Text, pt, bold ? FontStyle.Bold : FontStyle.Regular); }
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
        Rectangle[] leoTabs = new Rectangle[0], leoRows = new Rectangle[0], leoHints = new Rectangle[0];
        int[] leoTabShown = { 0, 1, 2, 3, 4, 5, 6 };
        Rectangle leoPlayRect, leoThemeRect, leoRebarRect, leoFolderRect, leoQuitRect;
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

            leoTop = new LeonidaSurface { Dock = DockStyle.Top, Height = 96 };
            leoTop.Paint += (s, e) => PaintLeoTop(e.Graphics);
            leoTop.MouseMove += (s, e) => { int h = Array.FindIndex(leoTabs, r => r.Contains(e.Location)); leoTop.Cursor = h >= 0 || leoRebarRect.Contains(e.Location) || leoUpdRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default; };
            leoTop.MouseClick += (s, e) => {
                if (leoRebarRect.Contains(e.Location)) { ShowRebarGuide(); return; }
                if (leoUpdRect.Contains(e.Location)) { UpdatePillClick(); return; }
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
                int hot = h >= 0 ? h : leoPlayRect.Contains(e.Location) ? 100 : leoThemeRect.Contains(e.Location) ? 101 : leoQuitRect.Contains(e.Location) ? 102 : leoFolderRect.Contains(e.Location) ? 103 : -1;
                if (hot < 0) { int k = Array.FindIndex(leoHints, r => r.Contains(e.Location)); if (k >= 0) hot = 200 + k; }
                leoPlay.Cursor = hot >= 0 ? Cursors.Hand : Cursors.Default;
                if (hot != leoHot) { leoHot = hot; leoPlay.Invalidate(); }
            };
            leoPlay.MouseLeave += (s, e) => { leoHot = -1; leoPlay.Invalidate(); };
            leoPlay.MouseClick += (s, e) => { if (autoplayPending) autoplayCancel = true; LeoClick(e.Location, e.Button); };
            play.Controls.Add(leoPlay);
            leoPlay.BringToFront();

        }

        // Les touches de la page Jouer. Dans ProcessCmdKey et pas KeyDown : Entrée, Échap et les flèches sont
        // pris par la navigation des contrôles (bouton qui a le focus) avant d'arriver à KeyDown.
        // Les cases de texte cachées de Julia (dossier du jeu) ne prennent jamais les touches : un « p » y remplaçait le dossier (01/12/2026).
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (autoplayPending) autoplayCancel = true;
            if (vei != null && vei.Visible && !(ActiveControl is TextBoxBase) && VeiKey(keyData)) return true;
            if (leoPlay != null && shownPage == PagePlay && !(ActiveControl is TextBoxBase && leoPlay.Contains(ActiveControl)) && LeoKey(keyData)) { leoPlay.Invalidate(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }


        // Les réglages sont des tuiles côte à côte : gauche / droite changent de tuile, haut / bas changent sa valeur.
        // Les lignes « dossier » et « options LARP » n'ont pas de tuile (le pied de page et la barre d'outils les portent).
        int[] LeoTiles(string[][] rows)
        {
            var list = new List<int>();
            for (int i = 0; i < rows.Length; i++) if (rows[i][3] != "folder" && rows[i][3] != "larp_options") list.Add(i);
            return list.ToArray();
        }

        bool LeoKey(Keys k)
        {
            // Jouer grisé (une préparation victory.exe warm compte comme un jeu en cours) : on dit pourquoi au lieu de rien.
            if (k == Keys.Enter)
            {
                if (UseLarp && !LarpInstalled) LarpInstall();
                else if (UseMandy && EngineExe == null) InstallMandy();
                else if (UseVamd && EngineExe == null) InstallJaxe();
                else if (playButton.Enabled) Play();
                else Log(T("Jouer pas disponible : ", "Play not available: ") + (playButton.Text ?? "").Replace("→", "").Trim());
            }
            else if (k == Keys.F7 && UseLarp) MoneyMenu();
            else if (k == Keys.A && UseLarp) LarpAutoConfigure();
            else if (k == Keys.D && UseLarp) LarpInstall();
            else if (k == Keys.T) LarpToolsMenu();
            else if (k == Keys.P) { if (UseLarp) LarpOptions(); else PrepareEngine(); }
            else if (k == Keys.M && UseMandy) LeoUpdateMandy();
            else if (k == Keys.M && UseVamd) InstallJaxe();
            else if (k == Keys.C) CleanCaches();
            else if (k == Keys.S) StopGameCleanly();
            else if (k == Keys.R) ReportMenu();
            else if (k == Keys.Escape) Close();
            else if (k == Keys.Left || k == Keys.Right)
            {
                var tiles = LeoTiles(LeoRows());
                int at = Array.IndexOf(tiles, leoRowSel);
                if (tiles.Length > 0) leoRowSel = tiles[Math.Max(0, Math.Min(tiles.Length - 1, (at < 0 ? 0 : at) + (k == Keys.Right ? 1 : -1)))];
            }
            else if (k == Keys.Up || k == Keys.Down) LeoCycle(leoRowSel, k == Keys.Down ? 1 : -1);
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
            if (page == PagePlay) LarpAutoplayStart();
            // Premier démarrage avec LARP : on propose une fois les réglages de la machine.
            if (page == PagePlay && UseLarp && ReadSetting("larp_autoconf") == null) { WriteSetting("larp_autoconf", "1"); var t = new Timer { Interval = 1500 }; t.Tick += (s2, e2) => { t.Stop(); t.Dispose(); LarpAutoConfigure(); }; t.Start(); }
        }

        // La version de LARP, lue dans le BUILD.txt de son dossier (« LarpCity v1.2.4-amd »).
        string LarpVersion()
        {
            try
            {
                var f = Path.Combine(LarpDir, "BUILD.txt");
                if (File.Exists(f)) { var m = System.Text.RegularExpressions.Regex.Match(File.ReadLines(f).First(), @"v(\d+(\.\d+)+)"); if (m.Success) return m.Groups[1].Value; }
            }
            catch (Exception) { }
            return "";
        }

        string LeoEngineName() { return UseLarp ? LarpName : UseMandy ? "mandy" : UseVamd ? VamdLabel : "edupode"; }

        void PaintLeoTop(Graphics g)
        {
            LeonidaArt.PaintBehind(leoTop, g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = leoTop.Width;
            LeonidaArt.Logo(g, new RectangleF(34, 24, 46, 46));
            using (var f = LeonidaArt.Titre(15.75f)) LeonidaArt.Txt(g, "Leonida Nights", f, LeonidaArt.Texte, 94, 24);
            using (var f = LeonidaArt.Ui(9.4f)) LeonidaArt.Txt(g, T("Moteur ", "Engine ") + LeoEngineName() + (UseLarp && LarpVersion().Length > 0 ? " · " + LarpVersion() : ""), f, LeonidaArt.Doux, 94, 52);
            leoUpdRect = Rectangle.Empty;
            bool updBad; string updText = UpdatePillText(out updBad);
            if (updText != null)
                using (var f = LeonidaArt.Ui(8.6f, true))
                {
                    int pw = LeonidaArt.TxtW(g, updText, f) + 24;
                    var pr = new Rectangle(94, 72, pw, 20);
                    leoUpdRect = pr;
                    var tone = updBad ? LeonidaArt.Alerte : LeonidaArt.Ambre;
                    using (var path = LeonidaArt.Rounded(pr, 10))
                    {
                        using (var b = new SolidBrush(Color.FromArgb(40, tone))) g.FillPath(b, path);
                        using (var pen = new Pen(Color.FromArgb(150, tone), 1f)) g.DrawPath(pen, path);
                    }
                    LeonidaArt.Txt(g, updText, f, tone, pr.X + 12, pr.Y + 3);
                }

            // La navigation : une capsule de verre au centre, l'onglet courant en pastille ambre.
            // Seulement les onglets du moteur choisi : SHADERS, COMMANDES, INSTALLATION et AIDE sont ceux d'edupode.
            string[] all = { T("Jouer", "Play"), T("Performances", "Performance"), "Shaders", T("Commandes", "Controls"), T("Installation", "Setup"), T("Matériel", "Hardware"), T("Aide", "Help") };
            leoTabShown = UseLarp || UseMandy || UseVamd ? new[] { 0, 1, 5 } : new[] { 0, 1, 2, 3, 4, 5, 6 };
            string[] names = leoTabShown.Select(t => all[t]).ToArray();
            leoTabs = new Rectangle[names.Length];
            using (var f = LeonidaArt.Ui(10.1f))
            using (var fb = LeonidaArt.Ui(10.1f, true))
            {
                int pad = names.Length > 3 ? 14 : 24, total = 10 + (names.Length - 1) * 2;
                var tw = new int[names.Length];
                for (int i = 0; i < names.Length; i++) { tw[i] = LeonidaArt.TxtW(g, names[i], fb) + pad * 2; total += tw[i]; }
                int x = (w - total) / 2, y = 22;
                LeonidaArt.Glass(leoTop, g, new RectangleF(x, y, total, 52), 26, 118);
                x += 5;
                for (int i = 0; i < names.Length; i++)
                {
                    var r = new Rectangle(x, y + 5, tw[i], 42);
                    leoTabs[i] = r;
                    int t = leoTabShown[i];
                    bool on = shownPage == leoTabPages[t] || (shownPage == PageCustom && t == 0) || (shownPage == PageUpdates && t == 6);
                    if (on)
                    {
                        using (var pill = LeonidaArt.Rounded(r, 21))
                        using (var b = new LinearGradientBrush(r, Color.FromArgb(255, 208, 137), LeonidaArt.Ambre, 90f)) g.FillPath(b, pill);
                    }
                    LeonidaArt.Txt(g, names[i], on ? fb : f, on ? LeonidaArt.Encre : LeonidaArt.Doux, r.X + (r.Width - LeonidaArt.TxtW(g, names[i], on ? fb : f)) / 2, r.Y + 11);
                    x += tw[i] + 2;
                }
            }

            // La machine, à droite : carte, mémoire, ReBAR (vert s'il est actif, orange s'il manque ; un clic ouvre le guide) et l'heure.
            string vram = string.Format(T("{0:0} Go", "{0:0} GB"), vramGb), ram = string.Format(T("{0:0} Go", "{0:0} GB"), ramGb);
            var rb = RebarText();
            rb = rb.StartsWith("ReBAR ") ? rb.Substring(6) : rb;
            if (rb.Length > 0) rb = char.ToUpperInvariant(rb[0]) + rb.Substring(1);
            var rbColor = rebar || rebarBios ? LeonidaArt.Vert : RebarMissing() ? LeonidaArt.Alerte : LeonidaArt.Doux;
            string[][] cols = {
                new[] { T("CARTE", "CARD"), gpuName.Replace("AMD ", "").Replace("Radeon ", "").Replace("NVIDIA ", "").Replace("GeForce ", "") + " · " + vram },
                new[] { T("MÉMOIRE", "MEMORY"), ram },
                new[] { "REBAR", rb } };
            using (var lab = LeonidaArt.Ui(8.25f))
            using (var val = LeonidaArt.Ui(9.75f))
            using (var big = LeonidaArt.Titre(16.5f))
            {
                string clock = DateTime.Now.ToString("HH:mm");
                var cw = new int[3]; int total = 18;
                for (int i = 0; i < 3; i++) { cw[i] = Math.Max(LeonidaArt.TxtW(g, cols[i][0], lab), LeonidaArt.TxtW(g, cols[i][1], val)); total += cw[i] + 18; }
                int clockW = LeonidaArt.TxtW(g, clock, big);
                total += 9 + clockW + 18;
                int x = w - 34 - total, y = 20;
                LeonidaArt.Glass(leoTop, g, new RectangleF(x, y, total, 56), 20, 118);
                int cx = x + 18;
                for (int i = 0; i < 3; i++)
                {
                    LeonidaArt.Txt(g, cols[i][0], lab, LeonidaArt.Gris, cx, y + 11);
                    LeonidaArt.Txt(g, cols[i][1], val, i == 2 ? rbColor : LeonidaArt.Texte, cx, y + 28);
                    if (i == 2) leoRebarRect = new Rectangle(cx - 4, y + 6, cw[i] + 8, 44);
                    cx += cw[i] + 18;
                }
                using (var pen = new Pen(Color.FromArgb(36, 255, 255, 255))) g.DrawLine(pen, cx - 9, y + 14, cx - 9, y + 42);
                LeonidaArt.Txt(g, clock, big, LeonidaArt.Texte, cx + 9, y + 15);
            }
        }

        // Les lignes de la liste : nom, valeur, et si la ligne vaut pour le moteur choisi.
        string[][] LeoRows()
        {
            string engine = UseLarp ? LarpName : UseMandy ? "mandy" + (EngineExe == null ? T(" · à installer", " · to install") : "")
                : UseVamd ? VamdLabel : "edupode";
            var folder = new[] { T("Dossier du jeu", "Game folder"), gameBox.Text.Trim().Length > 0 ? gameBox.Text.Trim() : T("à choisir", "choose it"), "1", "folder" };
            var eng = new[] { T("Moteur", "Engine"), engine, "1", "engine" };
            if (UseLarp)
            {
                var larp = new List<string[]> { eng,
                    new[] { "Console", LarpGet("console") == "s" ? "Series S" : "Series X", "1", "larp_console" },
                    new[] { "Upscaler", LarpGet("upscaler") == "default" ? T("Jeu", "Game") : LarpGet("upscaler").ToUpperInvariant(), "1", "larp_upscaler" },
                    new[] { T("Génération d'images", "Frame generation"), LarpGet("frame_generation") == "off" ? T("Aucune", "Off") : LarpGet("frame_generation").Replace("x", "×"), "1", "larp_fg" } };
                // Sur NVIDIA, la génération d'images peut passer par DLSS ou FSR : le choix a sa tuile.
                if (hasNvidia) larp.Add(new[] { T("Générateur", "Generator"), LarpGet("frame_generator").ToUpperInvariant(), "1", "larp_fgen" });
                larp.Add(new[] { "Options LARP", T("Image · mémoire · manette", "Picture · memory · controller"), "1", "larp_options" });
                larp.Add(folder);
                return larp.ToArray();
            }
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


        // Les outils de la barre de droite, selon le moteur : { touche, nom, icône }. M (mise à jour) n'existe que pour mandy et victory-amd.
        string[][] LeoTools()
        {
            var list = new List<string[]>();
            if (UseLarp) { list.Add(new[] { "D", larpNewTag != null ? T("Nouveau !", "New!") : T("Installer", "Install"), "dl" }); list.Add(new[] { "A", T("Auto", "Auto"), "auto" }); list.Add(new[] { "F7", T("Argent", "Money"), "argent" }); }
            list.Add(new[] { "C", T("Caches", "Caches"), "caches" });
            list.Add(new[] { "R", T("Rapport", "Report"), "rapport" });
            list.Add(new[] { "P", UseLarp ? T("Options", "Options") : T("Préparer", "Prepare"), "options" });
            list.Add(new[] { "T", T("Outils", "Tools"), "outils" });
            if (UseMandy || UseVamd) list.Add(new[] { "M", T("Mise à jour", "Update"), "maj" });
            list.Add(new[] { "S", T("Arrêter", "Stop"), "stop" });
            return list.ToArray();
        }

        void LeoTool(string key)
        {
            switch (key)
            {
                case "F7": MoneyMenu(); break;
                case "A": LarpAutoConfigure(); break;
                case "D": LarpInstall(); break;
                case "T": LarpToolsMenu(); break;
                case "P": if (UseLarp) LarpOptions(); else PrepareEngine(); break;
                case "M": if (UseVamd) InstallJaxe(); else LeoUpdateMandy(); break;
                case "C": CleanCaches(); break;
                case "S": StopGameCleanly(); break;
                case "R": ReportMenu(); break;
            }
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
                case "larp_fgen": LarpCycle("frame_generator", dir); break;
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
            if (k >= 0) { var tools = LeoTools(); if (k < tools.Length) LeoTool(tools[k][0]); return; }
            if (leoFolderRect.Contains(p)) { int fi = Array.FindIndex(LeoRows(), x => x[3] == "folder"); if (fi >= 0) LeoCycle(fi, 1); return; }
            if (leoQuitRect.Contains(p)) { Close(); return; }
            if (leoThemeRect.Contains(p))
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

        // Ce qui gêne avant de jouer, dit en clair au-dessus du titre (sinon : rien).
        string LeoWarning()
        {
            if (UseLarp && !LarpInstalled)
                return T("LARP n'est pas installé. Appuie sur Entrée : Leonida Nights le télécharge (moteur LarpCity officiel, environ 130 Mo), l'installe, puis te propose de préparer les shaders.", "LARP is not installed. Press Enter: Leonida Nights downloads it (the official LarpCity engine, about 130 MB), installs it, then offers to prepare the shaders.");
            if (UseMandy && EngineExe == null)
                return T("mandy n'est pas encore installé. Appuie sur Entrée : Leonida Nights installe tout (Rust, outils Microsoft, mandy, DLSS ou FSR 3), compile et prépare les shaders. De 30 min à 1 h la 1re fois.",
                         "mandy is not installed yet. Press Enter: Leonida Nights installs everything (Rust, Microsoft build tools, mandy, DLSS or FSR 3), builds it and prepares the shaders. 30 min to 1 h the first time.");
            if (UseMandy && MandyDlss && !DlssFilesThere)
                return T("DLSS choisi, mais les fichiers NVIDIA manquent : lance une fois d3d12\\Get-NVIDIA-DLSS.cmd dans le dossier de mandy (environ 70 Mo), sinon l'image est simplement étirée.",
                         "DLSS is chosen but NVIDIA's files are missing: run d3d12\\Get-NVIDIA-DLSS.cmd once in mandy's folder (about 70 MB), else the picture is just stretched.");
            if (UseLarp) return LarpExtraWarning();
            return null;
        }

        // Le pied de ce que montre une tuile : la version ou l'origine du moteur.
        string LeoTileFoot(string key)
        {
            if (key != "engine") return "";
            return UseLarp ? (LarpVersion().Length > 0 ? "v" + LarpVersion() : "") : UseMandy ? T("notre version", "our build") : UseVamd ? "eikkapine" : T("standard", "standard");
        }

        void PaintLeoPlay(Graphics g)
        {
            LeonidaArt.PaintBehind(leoPlay, g);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = leoPlay.Width, h = leoPlay.Height;
            var rows = LeoRows();
            var tiles = LeoTiles(rows);
            if (tiles.Length > 0 && Array.IndexOf(tiles, leoRowSel) < 0) leoRowSel = tiles[0];
            int conX = 34, conW = w - 68, conH = 170, conTop = h - 56 - conH;
            bool larpMissing = UseLarp && !LarpInstalled;
            bool install = ((UseMandy || UseVamd) && EngineExe == null) || larpMissing;
            bool ready = playButton.Enabled || install;
            var tools = LeoTools();

            using (var small = LeonidaArt.Ui(9f))
            using (var smallB = LeonidaArt.Ui(8.6f, true))
            using (var body = LeonidaArt.Ui(10.1f))
            {
                // La barre d'outils, à droite : une colonne de verre, icône au-dessus du nom.
                int barW = 72, itemH = tools.Length > 7 ? 58 : 66, barH = tools.Length * itemH + 20, barX = w - 34 - barW;
                int barY = Math.Max(10, Math.Min((conTop - barH) / 2, conTop - 14 - barH));
                LeonidaArt.Glass(leoPlay, g, new RectangleF(barX, barY, barW, barH), 24, 118);
                leoHints = new Rectangle[tools.Length];
                using (var lab = LeonidaArt.Ui(8.4f))
                    for (int i = 0; i < tools.Length; i++)
                    {
                        var r = new Rectangle(barX, barY + 10 + i * itemH, barW, itemH);
                        leoHints[i] = r;
                        bool stop = tools[i][2] == "stop", idle = stop && State() == GameState.None;
                        if (leoHot == 200 + i) using (var pill = LeonidaArt.Rounded(new RectangleF(r.X + 6, r.Y + 3, r.Width - 12, r.Height - 6), 16)) using (var b = new SolidBrush(Color.FromArgb(26, 255, 255, 255))) g.FillPath(b, pill);
                        if (i > 0) using (var pen = new Pen(Color.FromArgb(22, 255, 255, 255))) g.DrawLine(pen, r.X + 12, r.Y, r.Right - 12, r.Y);
                        var ink = idle ? Color.FromArgb(120, 110, 100) : stop ? Color.FromArgb(255, 163, 138) : LeonidaArt.Texte;
                        LeonidaArt.Icon(g, tools[i][2], r.X + barW / 2f, r.Y + (itemH < 60 ? 22 : 26), ink);
                        LeonidaArt.TxtIn(g, tools[i][1], lab, idle ? Color.FromArgb(120, 110, 100) : LeonidaArt.Doux, new Rectangle(r.X, r.Y + (itemH < 60 ? 36 : 41), r.Width, 16), true);
                    }

                // Les widgets en direct : carte, mémoire, processeur, FPS, pipelines (LiveTiles.cs).
                PaintLiveTiles(g, 36, 22, barX - 36 - 24);

                // La légende, à gauche au-dessus de la console : le titre, puis l'état en une ligne.
                int ok = banner != null ? banner.States.Count(s => s == 1) : 0, total = banner != null ? banner.States.Length : 0;
                bool allOk = ok == total;
                var lastLog = new DirectoryInfo(Path.Combine(dataRoot, "logs")).Exists ? new DirectoryInfo(Path.Combine(dataRoot, "logs")).GetFiles("session-*.log").OrderByDescending(f => f.LastWriteTime).FirstOrDefault() : null;
                string sub = string.Format(T("{0} vérifications sur {1}", "{0} of {1} checks"), ok, total);
                if (!allOk && banner != null)
                {
                    var bad = new List<string>();
                    for (int i = 0; i < banner.StepNames.Length; i++) if (i >= banner.States.Length || banner.States[i] != 1) bad.Add(banner.StepNames[i]);
                    sub += T(" · à voir : ", " · to check: ") + string.Join(", ", bad.ToArray());
                }
                if (lastLog != null) sub += T(" · dernière partie ", " · last game ") + (lastLog.LastWriteTime.Date == DateTime.Today ? T("aujourd'hui à ", "today at ") + lastLog.LastWriteTime.ToString("HH:mm") : lastLog.LastWriteTime.ToString("dd/MM HH:mm"));
                if (UseLarp && larpLive != null) sub = larpLive;
                int subY = conTop - 18 - 22, titleY = subY - 52;
                using (var f = LeonidaArt.Titre(30f)) LeonidaArt.Txt(g, playButton.Enabled ? T("Prêt à jouer", "Ready to play") : T("Pas encore prêt", "Not ready yet"), f, LeonidaArt.Texte, 36, titleY);
                using (var b = new SolidBrush(allOk ? LeonidaArt.Vert : LeonidaArt.Alerte)) g.FillEllipse(b, 37, subY + 7, 7, 7);
                LeonidaArt.TxtIn(g, sub, body, LeonidaArt.Doux, new Rectangle(52, subY, Math.Max(100, barX - 52 - 20), 22));
                var warn = LeoWarning();
                if (warn != null)
                    TextRenderer.DrawText(g, warn, body, new Rectangle(36, titleY - 54, Math.Min(720, Math.Max(200, barX - 80)), 46), LeonidaArt.Alerte, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);

                // La console : les réglages en tuiles, le bouton Jouer à droite.
                LeonidaArt.Glass(leoPlay, g, new RectangleF(conX, conTop, conW, conH), 30, 118);
                int pad = 22, playW = 232, gap = 12, tileH = conH - 2 * pad, n = Math.Max(1, tiles.Length);
                int tileW = (conW - 2 * pad - playW - gap - gap * (n - 1)) / n;
                leoRows = new Rectangle[rows.Length];
                for (int t = 0; t < tiles.Length; t++)
                {
                    int i = tiles[t];
                    var r = new Rectangle(conX + pad + t * (tileW + gap), conTop + pad, tileW, tileH);
                    leoRows[i] = r;
                    bool sel = i == leoRowSel, on = rows[i][2] == "1", hot = leoHot == i;
                    using (var path = LeonidaArt.Rounded(r, 20))
                    {
                        using (var b = new SolidBrush(sel ? Color.FromArgb(26, 255, 179, 71) : Color.FromArgb(hot ? 26 : 13, 255, 255, 255))) g.FillPath(b, path);
                        if (sel) using (var pen = new Pen(Color.FromArgb(105, 255, 179, 71), 1.4f)) g.DrawPath(pen, path);
                    }
                    LeonidaArt.Txt(g, rows[i][0], small, LeonidaArt.Gris, r.X + 18, r.Y + 17);
                    using (var f = LeonidaArt.Titre(tileW >= 190 ? 15f : 12.5f))
                        LeonidaArt.TxtIn(g, rows[i][1], f, on ? LeonidaArt.Texte : Color.FromArgb(130, 120, 108), new Rectangle(r.X + 18, r.Y + 46, tileW - 36, 30));
                    string foot = LeoTileFoot(rows[i][3]);
                    if (foot.Length > 0) LeonidaArt.TxtIn(g, foot, small, LeonidaArt.Gris, new Rectangle(r.X + 18, r.Bottom - 34, tileW - 60, 18));
                    using (var f = LeonidaArt.Ui(13.5f)) LeonidaArt.Txt(g, "›", f, LeonidaArt.Ambre, r.X, r.Bottom - 38, r.Width - 18, true);
                }

                // JOUER : l'état vient de l'ancien bouton (prêt, en cours, à compiler...).
                leoPlayRect = new Rectangle(conX + conW - pad - playW, conTop + pad, playW, tileH);
                using (var path = LeonidaArt.Rounded(leoPlayRect, 22))
                {
                    if (ready)
                        for (int i = 6; i >= 1; i--)
                            using (var gp = LeonidaArt.Rounded(new RectangleF(leoPlayRect.X - i * 3, leoPlayRect.Y - i * 3 + 8, leoPlayRect.Width + i * 6, leoPlayRect.Height + i * 6), 22 + i * 3))
                            using (var gb = new SolidBrush(Color.FromArgb(13, 255, 140, 50))) g.FillPath(gb, gp);
                    using (var b = new LinearGradientBrush(leoPlayRect, ready ? Color.FromArgb(255, 208, 137) : Color.FromArgb(74, 68, 62), ready ? LeonidaArt.Orange : Color.FromArgb(50, 45, 40), 60f))
                    {
                        if (ready) b.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(255, 208, 137), LeonidaArt.Ambre, LeonidaArt.Orange }, Positions = new[] { 0f, 0.45f, 1f } };
                        g.FillPath(b, path);
                    }
                    if (leoHot == 100 && ready) using (var b = new SolidBrush(Color.FromArgb(28, 255, 255, 255))) g.FillPath(b, path);
                    using (var pen = new Pen(Color.FromArgb(ready ? 120 : 30, 255, 255, 255), 1f)) g.DrawPath(pen, path);
                }
                string label = install ? (larpMissing ? T("Installer LARP", "Install LARP") : UseVamd ? T("Installer jaxe", "Install jaxe") : T("Installer mandy", "Install mandy")) : (playButton.Text ?? "").Replace("→", "").Trim();
                if (label.Length > 0 && label == label.ToUpperInvariant()) label = label.Substring(0, 1) + label.Substring(1).ToLowerInvariant();
                using (var f = LeonidaArt.Titre(label.Length > 9 ? 16f : 24f))
                {
                    int ty = leoPlayRect.Y + (ready ? 38 : 50);
                    LeonidaArt.TxtIn(g, label, f, ready ? LeonidaArt.Encre : LeonidaArt.Doux, new Rectangle(leoPlayRect.X + 10, ty, leoPlayRect.Width - 20, 40), true);
                }
                if (ready) LeonidaArt.TxtIn(g, T("ENTRÉE", "ENTER"), smallB, Color.FromArgb(98, 62, 24), new Rectangle(leoPlayRect.X, leoPlayRect.Y + 82, leoPlayRect.Width, 18), true);

                // Le pied : dossier du jeu à gauche ; langue, version et Quitter à droite.
                int fy = h - 40;
                string folder = gameBox.Text.Trim().Length > 0 ? gameBox.Text.Trim() : T("à choisir", "choose it");
                string left = T("Dossier du jeu : ", "Game folder: ") + folder;
                int lw = LeonidaArt.TxtW(g, left, small);
                leoFolderRect = new Rectangle(34, fy - 6, lw + 12, 26);
                LeonidaArt.Txt(g, left, small, leoHot == 103 ? Color.White : LeonidaArt.Doux, 40, fy);
                var pend = pending;
                string ver = "v" + Updater.Version + (pend != null ? T(" · mise à jour v", " · update v") + pend.Version + (State() != GameState.None || busyNow ? T(" prête", " ready") : ReadSetting("autoupdate") == "0" ? T(" prête (pastille en haut)", " ready (badge at the top)") : T(" en cours…", "…")) : "");
                string lang = (Fr ? "Français" : "English") + " ▾", quit = T("Quitter · Échap", "Quit · Esc");
                int x = w - 40;
                int qw = LeonidaArt.TxtW(g, quit, small); x -= qw;
                leoQuitRect = new Rectangle(x - 6, fy - 6, qw + 12, 26);
                LeonidaArt.Txt(g, quit, small, leoHot == 102 ? Color.White : LeonidaArt.Doux, x, fy);
                int vw = LeonidaArt.TxtW(g, ver, small); x -= 22 + vw;
                LeonidaArt.Txt(g, ver, small, LeonidaArt.Gris, x, fy);
                int gw = LeonidaArt.TxtW(g, lang, small); x -= 22 + gw;
                leoThemeRect = new Rectangle(x - 6, fy - 6, gw + 12, 26);
                LeonidaArt.Txt(g, lang, small, leoHot == 101 ? Color.White : LeonidaArt.Doux, x, fy);
            }
        }
    }
}
