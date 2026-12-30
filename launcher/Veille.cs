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
        public static readonly Color Bg = Color.FromArgb(2, 8, 13), Card = Color.FromArgb(6, 22, 30), CardHi = Color.FromArgb(12, 38, 50);
        public static readonly Color Foam = Color.FromArgb(230, 246, 248), Dim = Color.FromArgb(143, 178, 184), Line = Color.FromArgb(30, 74, 84);
        public static readonly Color Coral = Color.FromArgb(255, 155, 53), CoralHi = Color.FromArgb(255, 181, 94), Mint = Color.FromArgb(45, 237, 228), Sun = Color.FromArgb(255, 215, 154);
        public static readonly Color Ion = Color.FromArgb(45, 237, 228), IonHi = Color.FromArgb(185, 251, 255), Teal = Color.FromArgb(32, 203, 189);
        public static readonly Color Pink = Color.FromArgb(233, 43, 105);
        public static readonly Color Warn = Color.FromArgb(255, 150, 90);

        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        public static Font F(float pt, bool bold = false, bool title = false, bool mono = false)
        {
            string k = pt + "|" + bold + "|" + title + "|" + mono;
            Font f;
            if (!fonts.TryGetValue(k, out f))
            {
                string fam = mono ? "Consolas" : title ? "Impact" : LeonidaArt.Text;
                f = new Font(fam, pt, title ? FontStyle.Italic : bold ? FontStyle.Bold : FontStyle.Regular);
                fonts[k] = f;
            }
            return f;
        }

        static readonly Dictionary<string, Bitmap> pics = new Dictionary<string, Bitmap>();
        public static Bitmap Pic(string name)
        {
            Bitmap b;
            if (pics.TryGetValue(name, out b)) return b;
            try { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) if (s != null) b = new Bitmap(s); } catch (Exception) { }
            pics[name] = b;
            return b;
        }
        public static Bitmap Photo() { return Pic("plage.jpg"); }

        // Le fond de toutes les pages : la vue depuis l'habitacle, assombrie sur les bords, calculée une fois par taille.
        static Bitmap bg; static Size bgSize;
        public static void Backdrop(Graphics g, Size size)
        {
            if (bg == null || bgSize != size)
            {
                if (bg != null) bg.Dispose();
                bg = new Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height)); bgSize = size;
                using (var gg = Graphics.FromImage(bg))
                {
                    var r = new Rectangle(0, 0, size.Width, size.Height);
                    gg.Clear(Bg);
                    var p = Pic("nights-background.png");
                    if (p != null)
                    {
                        float k = Math.Max(r.Width / (float)p.Width, r.Height / (float)p.Height), w = p.Width * k, h = p.Height * k;
                        gg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        using (var ia = new ImageAttributes())
                        {
                            ia.SetColorMatrix(new ColorMatrix(new[] { new[] { 1.08f, 0, 0, 0, 0 }, new[] { 0, 1.12f, 0, 0, 0 }, new[] { 0, 0, 1.12f, 0, 0 }, new[] { 0f, 0, 0, 1, 0 }, new[] { 0f, 0, 0, 0, 1 } }));
                            gg.DrawImage(p, new Rectangle((int)((r.Width - w) / 2), (int)((r.Height - h) * 0.46f), (int)w + 1, (int)h + 1), 0, 0, p.Width, p.Height, GraphicsUnit.Pixel, ia);
                        }
                    }
                    using (var gp = new GraphicsPath())
                    {
                        gp.AddEllipse(-r.Width * 0.1f, -r.Height * 0.06f, r.Width * 1.2f, r.Height * 1.08f);
                        using (var pb = new PathGradientBrush(gp)) { pb.CenterColor = Color.FromArgb(0, Bg); pb.SurroundColors = new[] { Color.FromArgb(210, Bg) }; pb.FocusScales = new PointF(0.45f, 0.4f); gg.FillRectangle(pb, r); }
                    }
                    using (var b = new LinearGradientBrush(r, Color.Black, Color.Black, 90f))
                    {
                        b.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(190, Bg), Color.FromArgb(0, Bg), Color.FromArgb(0, Bg), Color.FromArgb(240, Bg) }, Positions = new[] { 0f, 0.13f, 0.68f, 1f } };
                        gg.FillRectangle(b, r);
                    }
                }
            }
            g.DrawImage(bg, new Rectangle(0, 0, size.Width, size.Height), 0, 0, bg.Width, bg.Height, GraphicsUnit.Pixel);
        }
        public static void DrawPic(Graphics g, Bitmap p, Rectangle r, float rad, float fx, float fy)
        {
            if (p == null || r.Width < 4 || r.Height < 4) return;
            float k = Math.Max(r.Width / (float)p.Width, r.Height / (float)p.Height);
            float w = p.Width * k, h = p.Height * k;
            var st = g.Save();
            using (var path = LeonidaArt.Rounded(r, rad)) g.SetClip(path, CombineMode.Replace);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(p, new RectangleF(r.X - (w - r.Width) * fx, r.Y - (h - r.Height) * fy, w, h));
            g.Restore(st);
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
            rad = Math.Min(rad, 8f);
            if (r.Width < 4 || r.Height < 4) return;
            for (int i = 3; i >= 1; i--) using (var sp = LeonidaArt.Rounded(new RectangleF(r.X - i * 2, r.Y + i * 4, r.Width + i * 4, r.Height + i * 2), rad + i * 2)) using (var sb = new SolidBrush(Color.FromArgb(22, 0, 0, 0))) g.FillPath(sb, sp);
            using (var path = LeonidaArt.Rounded(r, rad))
            {
                using (var b = new SolidBrush(Color.FromArgb(hi ? 230 : 215, hi ? CardHi : Card))) g.FillPath(b, path);
                using (var b = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(20, 255, 255, 255), Color.FromArgb(3, 255, 255, 255), 90f)) g.FillPath(b, path);
                if (edge != null) { using (var pen = new Pen(edge.Value, 1f)) g.DrawPath(pen, path); return; }
                using (var lb = new LinearGradientBrush(new Rectangle(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), Color.Black, Color.Black, 60f))
                {
                    lb.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(170, Ion), Color.FromArgb(26, Ion), Color.FromArgb(22, Coral), Color.FromArgb(140, Coral) }, Positions = new[] { 0f, 0.38f, 0.66f, 1f } };
                    using (var pen = new Pen(lb, 1f)) g.DrawPath(pen, path);
                }
            }
        }
        // Un halo doux autour d'un point (les lueurs du cockpit).
        public static void Glow(Graphics g, float cx, float cy, float rad, Color c, int alpha)
        {
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(cx - rad, cy - rad, rad * 2, rad * 2);
                using (var pb = new PathGradientBrush(gp)) { pb.CenterColor = Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), c); pb.SurroundColors = new[] { Color.FromArgb(0, c) }; g.FillPath(pb, gp); }
            }
        }
        // Le bouton principal ion (« Faire venir »).
        public static void IonBtn(Graphics g, Rectangle r, float rad, bool glow)
        {
            rad = Math.Min(rad, 5f);
            if (glow) for (int i = 4; i >= 1; i--) using (var gp = LeonidaArt.Rounded(new RectangleF(r.X - i * 3, r.Y - i * 3, r.Width + i * 6, r.Height + i * 6), rad + i * 3)) using (var gb = new SolidBrush(Color.FromArgb(16, Ion))) g.FillPath(gb, gp);
            using (var path = LeonidaArt.Rounded(r, rad)) using (var b = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), IonHi, Ion, 90f)) g.FillPath(b, path);
        }
        public static void Fill(Graphics g, Rectangle r, float rad, Color c) { using (var path = LeonidaArt.Rounded(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, path); }
        public static void Outline(Graphics g, Rectangle r, float rad, Color c, float w = 1f) { using (var path = LeonidaArt.Rounded(r, rad)) using (var pen = new Pen(c, w)) g.DrawPath(pen, path); }

        public static void Coral_(Graphics g, Rectangle r, float rad, bool glow)
        {
            rad = Math.Min(rad, 5f);
            if (glow) for (int i = 5; i >= 1; i--) using (var gp = LeonidaArt.Rounded(new RectangleF(r.X - i * 3, r.Y - i * 3 + 7, r.Width + i * 6, r.Height + i * 6), rad + i * 3)) using (var gb = new SolidBrush(Color.FromArgb(14, Coral))) g.FillPath(gb, gp);
            using (var path = LeonidaArt.Rounded(r, rad))
            using (var b = new LinearGradientBrush(r, CoralHi, Coral, 70f)) g.FillPath(b, path);
        }

        public static void Wrap(Graphics g, string s, Font f, Color c, Rectangle r)
        {
            using (var b = new SolidBrush(c))
            using (var format = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.LineLimit, Trimming = StringTrimming.EllipsisWord })
                g.DrawString(s ?? "", f, b, r, format);
        }
        public static int WrapH(Graphics g, string s, Font f, int w)
        {
            using (var format = new StringFormat(StringFormat.GenericTypographic))
                return (int)Math.Ceiling(g.MeasureString(s ?? "", f, new SizeF(Math.Max(1, w), 1000), format).Height);
        }
        public static void Txt(Graphics g, string s, Font f, Color c, int x, int y)
        {
            using (var b = new SolidBrush(c)) using (var format = new StringFormat(StringFormat.GenericTypographic))
                g.DrawString(s ?? "", f, b, new PointF(x, y), format);
        }
        public static void Right(Graphics g, string s, Font f, Color c, int right, int y) { Txt(g, s, f, c, right - W(g, s, f), y); }
        public static void In(Graphics g, string s, Font f, Color c, Rectangle r, bool center = false)
        {
            using (var b = new SolidBrush(c))
            using (var format = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter, Alignment = center ? StringAlignment.Center : StringAlignment.Near })
                g.DrawString(s ?? "", f, b, r, format);
        }
        public static void RightIn(Graphics g, string s, Font f, Color c, Rectangle r)
        {
            using (var b = new SolidBrush(c))
            using (var format = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter, Alignment = StringAlignment.Far })
                g.DrawString(s ?? "", f, b, r, format);
        }
        public static int W(Graphics g, string s, Font f)
        {
            using (var format = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.MeasureTrailingSpaces })
                return (int)Math.Ceiling(g.MeasureString(s ?? "", f, int.MaxValue, format).Width);
        }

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
                    case "essais": g.DrawLines(pen, new[] { new PointF(9, 3), new PointF(15, 3), new PointF(14, 3), new PointF(14, 10), new PointF(19.5f, 19), new PointF(19, 21), new PointF(5, 21), new PointF(4.5f, 19), new PointF(10, 10), new PointF(10, 3) }); g.DrawLine(pen, 7.5f, 16, 16.5f, 16); break;
                    case "performance": g.DrawRectangle(pen, 4, 14, 3, 7); g.DrawRectangle(pen, 10, 9, 3, 12); g.DrawRectangle(pen, 16, 4, 3, 17); break;
                    case "rapports": g.DrawLines(pen, new[] { new PointF(6, 3.5f), new PointF(14, 3.5f), new PointF(18.5f, 8), new PointF(18.5f, 20.5f), new PointF(6, 20.5f), new PointF(6, 3.5f) }); g.DrawLine(pen, 9, 13, 15.5f, 13); g.DrawLine(pen, 9, 16.5f, 15.5f, 16.5f); break;
                    case "reglages": g.DrawLine(pen, 4, 7, 20, 7); g.DrawLine(pen, 4, 17, 20, 17); g.DrawEllipse(pen, 13, 4.5f, 5, 5); g.DrawEllipse(pen, 6, 14.5f, 5, 5); break;
                    case "chip": g.DrawRectangle(pen, 6, 6, 12, 12); g.DrawRectangle(pen, 9.5f, 9.5f, 5, 5); foreach (var v in new[] { 9f, 15f }) { g.DrawLine(pen, v, 2.5f, v, 6); g.DrawLine(pen, v, 18, v, 21.5f); g.DrawLine(pen, 2.5f, v, 6, v); g.DrawLine(pen, 18, v, 21.5f, v); } break;
                    case "screen": g.DrawRectangle(pen, 3.5f, 4.5f, 17, 11.5f); g.DrawLine(pen, 9, 20, 15, 20); g.DrawLine(pen, 12, 16, 12, 20); break;
                    case "gauge": g.DrawArc(pen, 3.5f, 6, 17, 17, 180, 180); g.DrawLine(pen, 12, 15, 16, 10); break;
                    case "warn": g.DrawPolygon(pen, new[] { new PointF(12, 3.5f), new PointF(21.5f, 20), new PointF(2.5f, 20) }); g.DrawLine(pen, 12, 10, 12, 14.5f); g.DrawLine(pen, 12, 17.3f, 12, 17.4f); break;
                    case "check": g.DrawEllipse(pen, 3, 3, 18, 18); g.DrawLines(pen, new[] { new PointF(8, 12.5f), new PointF(11, 15.5f), new PointF(16.5f, 9) }); break;
                    case "iphone": g.DrawRectangle(pen, 6.5f, 2.5f, 11, 19); g.DrawLine(pen, 10.5f, 5.2f, 13.5f, 5.2f); g.DrawLine(pen, 10.5f, 18.8f, 13.5f, 18.8f); break;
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
        float LayoutScale { get { return Math.Max(1f, Math.Min(2f, Math.Min(ClientSize.Width / 1144f, ClientSize.Height / 681f))); } }
        Size LayoutSize { get { float s = LayoutScale; return new Size(Math.Max(1, (int)Math.Ceiling(ClientSize.Width / s)), Math.Max(1, (int)Math.Ceiling(ClientSize.Height / s))); } }
        Point LayoutPoint(Point p) { var s = LayoutSize; return new Point((int)((long)p.X * s.Width / Math.Max(1, ClientSize.Width)), (int)((long)p.Y * s.Height / Math.Max(1, ClientSize.Height))); }
        public Point PixelPoint(Point p) { var s = LayoutSize; return new Point((int)((long)p.X * ClientSize.Width / s.Width), (int)((long)p.Y * ClientSize.Height / s.Height)); }
        public VeilleSurface()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Vei.Bg;
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            var size = LayoutSize;
            e.Graphics.Clear(Vei.Bg);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            e.Graphics.ScaleTransform(ClientSize.Width / (float)size.Width, ClientSize.Height / (float)size.Height);
            if (Draw != null) Draw(e.Graphics, size);
        }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (Hover != null) Hover(LayoutPoint(e.Location)); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (Hover != null) Hover(new Point(-1, -1)); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (Tap != null) Tap(LayoutPoint(e.Location), e.Button); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); if (Wheel != null) Wheel(e.Delta); }
    }

    // Une ligne de réglage : un titre, une aide et un contrôle (segments, interrupteur, liste, bouton, chemin ou jauge).
    sealed class VOpt
    {
        public string Title, Desc, Kind, BtnText;
        public string[] Labels;
        public Func<int> Cur; public Action<int> Pick; public Func<int, bool> Off;
        public Func<bool> On; public Action<bool> Set;
        public Func<string> Val; public Action Click; public bool Hot, Expert;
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
        static readonly string[] VeiPages = { "play", "sante", "essais", "rapports", "reglages", "gauge", "chip", "garage", "iphone" };
        // L'ordre de la planche de bord : Jouer, Garage, Performances, Santé, Essais, Rapports, Matériel, Réglages.
        static readonly int[] VeiRailBase = { 0, 7, 5, 1, 2, 3, 6, 4 }, VeiRailPhone = { 0, 7, 8, 5, 1, 2, 3, 6, 4 };
        // La page iPhone (Pocket-iOS) n'existe que là où Pocket-iOS peut tourner (pas sur NVIDIA, voir PocketOn).
        int[] VeiRail { get { return hasNvidia ? VeiRailBase : VeiRailPhone; } }
        // Les mesures en direct (LiveTiles) pour les anneaux du réacteur : -1 = inconnu.
        float veiGpu = -1, veiCpu = -1; double veiVramMb = -1, veiRamUsed = -1;
        Rectangle veiCore; int veiCar = 2, veiCash = 1;
        bool veiNews;

        // « Quoi de neuf » : affiché une fois après chaque mise à jour, puis par le lien Nouveautés du bas.
        // Une version par bloc : la plus récente en premier ; garder court, en mots de joueur.
        static readonly string[][] VeiNewsFr = {
            new[] { "2.0.1", "Rapports : la fausse « perte de carte » annoncée à chaque partie VODKA est corrigée ; en cas de vraie perte, le rapport montre maintenant la ligne du journal." },
            new[] { "1.0.102", "HDR : l'installation marche de nouveau (le paquet ReShade était lu au mauvais endroit : « nombre d'entrées attendu dans End Of Central Directory »)." },
            new[] { "1.0.101", "Sécurité : le code de la télécommande n'apparaît plus dans les rapports (un nouveau code est créé, bouton « Régénérer » dans Réglages) ; LARP est vérifié par empreinte pour toutes les cartes ; mise à jour du lanceur en deux renommages. Un chemin avec guillemets dans launcher.ini ne bloque plus le démarrage. Alimentation : correctif en un clic. Rapports : version du moteur et du jeu. Portugais et traductions complétées." },
            new[] { "1.0.100", "Le diagnostic de démarrage est rangé hors du dossier des journaux : il n'est jamais joint à un rapport. Lanceur en administrateur : il n'est ni écrit ni ouvert (seul le chemin est indiqué)." },
            new[] { "1.0.99", "Manette : le lanceur se pilote à la manette (LB/RB changent de page, haut/bas font défiler, A joue, B revient) et affiche les touches Xbox ou PlayStation sous le menu.", "Préparation des shaders : un anneau de progression et un bouton Annuler sur l'accueil.", "Si le jeu s'arrête au démarrage, un fichier de diagnostic explique pourquoi (Réglages > Moteur > Dernier diagnostic de démarrage)." },
            new[] { "1.0.98", "Cartes Radeon : VODKA est validé et n'est plus présenté comme un essai ; le bouton VODKA sous Jouer et l'interrupteur de Réglages > Moteur s'appellent simplement VODKA." },
            new[] { "1.0.97", "Sécurité : si le lanceur est lancé en administrateur (par exemple pour le ventilateur NVIDIA), le moteur démarre avec les droits normaux du bureau, jamais avec les droits administrateur ; le jeu et le HDR marchent donc dans ce cas aussi." },
            new[] { "1.0.96", "Sécurité : si le lanceur est en administrateur avec le HDR installé, aucun programme du moteur ne démarre (jeu, rapport, réglage NVIDIA), pas seulement le jeu." },
            new[] { "1.0.95", "Sécurité : le réglage NVIDIA qui demande les droits administrateur part maintenant d'une copie vérifiée de vodka.exe, seule dans un dossier neuf : plus aucune DLL du dossier du moteur (HDR compris) ne peut s'y charger. Le HDR et ce réglage fonctionnent de nouveau ensemble.", "Si le lanceur est lancé en administrateur avec le HDR installé, le jeu ne démarre pas (ReShade se chargerait avec ces droits) : relance le lanceur normalement ou retire le HDR." },
            new[] { "1.0.94", "Sécurité HDR : tant que le HDR est installé, le lanceur ne demande plus les droits administrateur (le réglage NVIDIA est fait avant la pose du HDR). Retire le HDR pour le refaire." },
            new[] { "1.0.93", "HDR : Réglages > Moteur propose d'installer le HDR (ReShade 6.8.0 + hdr-larp de sov87). Le lanceur télécharge, vérifie les empreintes SHA-256 et pose tout, retrait en un clic. Il faut un écran HDR et le HDR de Windows (Win + Alt + B). Expérimental.", "Sécurité : un fichier inconnu dans le dossier du moteur (dxgi.dll, add-on) bloque la demande de droits administrateur." },
            new[] { "1.0.92", "Cartes Radeon : deux boutons sous Jouer, LARP AMD ou VODKA (essai) ; le choix règle tout seul le jeu pour ton PC (calibrage automatique). VODKA reste en essai : retour à LARP AMD en un clic, mêmes sauvegardes.", "Si le jeu s'arrête, le journal du lanceur dit en une phrase ce que le code d'erreur veut dire (pilote, carte réinitialisée, fichier manquant…).", "LarpCity n'est plus utilisé : LARP AMD est la seule source du moteur, figée et vérifiée. Les rapports vont sur la page GitHub du lanceur." },
            new[] { "1.0.83", "Moteur VODKA 0.7.5 : RTX installé et mis à jour tout seul, Radeon toujours en essai dans Réglages > Moteur (LARP AMD reste le moteur de départ, retour en un clic, mêmes sauvegardes). Corrige entre autres les particules, la pluie et le ray tracing côté VODKA." },
            new[] { "1.0.82", "Nouvelle interface « planche de bord » : accueil à la maquette (FPS, jauges, Garage, Argent), mode expert dans Réglages pour masquer les options techniques sans perdre leurs valeurs, accueil qui remplit la fenêtre." },
            new[] { "1.0.81", "Cartes Radeon : VODKA 0.7.0 (support Radeon expérimental) à essayer dans Réglages > Moteur, environ +20 à +40 % de FPS mesurés sur RX 6600. LARP AMD reste le moteur de départ, retour en un clic, mêmes sauvegardes." },
            new[] { "1.0.75", "Cartes NVIDIA RTX : VODKA devient le moteur, installé et mis à jour tout seul ; l'ancien LARP est supprimé (sauvegardes et réglages gardés). LARP reste pour les cartes AMD." },
            new[] { "1.0.74", "Pocket-iOS : tant que l'iPhone virtuel n'est pas fabriqué (2 à 4 heures, une fois), le jeu se lance normalement sans l'iPhone ; la fabrication tourne en priorité basse." },
            new[] { "1.0.73", "Pocket-iOS s'installe aussi quand le lanceur est sur un autre disque que Windows. Télécommande : code secret plus solide (l'ancien est remplacé : recopie l'adresse) et jamais écrit dans les rapports ; la télécommande de l'iPhone reste sur ton PC seulement." },
            new[] { "1.0.72", "Pocket-iOS (cartes non NVIDIA) : un iPhone virtuel iOS 27 dans le téléphone 3D du jeu, installé et piloté depuis Options > Moteur (iPhone, apps .ipa, jeu). Notre Garage marche aussi depuis Safari sur l'iPhone." },
            new[] { "1.0.71", "Garage : l'argent gardé et les 6 lieux de téléportation suivent quand tu passes de LARP à VODKA ou l'inverse." },
            new[] { "1.0.70", "VODKA arrive en un seul paquet complet, vérifié par le lanceur : fini les erreurs d'installation des composants.", "VODKA se met à jour tout seul à l'ouverture du lanceur, jeu fermé." },
            new[] { "1.0.69", "Génération d'images coupée une fois si ta partie tourne sous 40 vraies images/s : en dessous, elle dédouble ce qui bouge vite (pare-chocs en double en voiture). Tu peux la remettre dans les options." },
            new[] { "1.0.68", "Cartes NVIDIA : nouveau moteur VODKA (LARP plus rapide pour les RTX). Le lanceur le propose une fois ; changement dans Options > Moteur NVIDIA. Mêmes sauvegardes, toutes les options du lanceur.", "Nouveau bouton Supprimer les anciens caches : les shaders des moteurs que tu n'utilises plus (mandy, edupode, LARP ou VODKA)." },
            new[] { "1.0.67", "Téléportation : six lieux dans le Garage. Mets-toi sur un endroit en jeu, Noter, puis Aller pour y revenir.", "Argent : la réserve de la maison est gardée elle aussi d'une partie à l'autre." },
            new[] { "1.0.66", "Argent : ta poche, ton compte courant et ton compte famille sont gardés d'une partie à l'autre. Le jeu les ramenait à leur plafond d'origine au chargement ; le mod les note pendant la partie et les rend.", "Poche vide : Créditer mon personnage met l'argent sur ton compte en banque, à retirer au distributeur." },
            new[] { "1.0.65", "Garage : vos soldes poche, banque et coffre s'affichent en direct au-dessus du bloc Argent.", "Soigner remplit aussi l'armure.", "Argent : la poche n'est plus limitée à 20 000 $ pendant la partie (méthode de worldsmith by worldsmithh) ; ce qui dépasse est retiré au chargement, à dépenser avant de quitter.", "BuckMe : le compte courant et le compte famille ne sont plus bloqués au premier palier (15 000 $ et 5 000 $) : jusqu'à 1 500 000 $, relevé à chaque partie." },
            new[] { "1.0.64", "Argent : le Garage remplit ta poche (jusqu'à 20 000 $, plafond du jeu). Il ne crée plus d'argent au coffre de la maison, qui bloquait retraits et virements : si c'est ton cas, recharge ta dernière sauvegarde.", "Voitures : les 8 du Garage ont leur nom (Tempesta, Itali RSX, Emerus, Furia, Banshee, Coquette, '90 Elegy, Dominator) et le mod les demande avec la bonne clé de modèle.", "Mode portable : un fichier portable.txt à côté du lanceur garde ses réglages dans le dossier donnees, à côté de lui (tout sur le même disque)." },
            new[] { "1.0.63", "Budget de streaming laissé en automatique : forcé à 3 000 Mo sur les cartes de 12 Go, il faisait perdre la carte au jeu (RTX 3060). Il est remis en automatique une fois." },
            new[] { "1.0.62", "Cartes NVIDIA : le lanceur règle le tas de shaders du pilote (2 048 Mo dès 12 Go) avant de jouer, la cause connue des plantages « device removed ». Windows demande l'autorisation une fois." },
            new[] { "1.0.61", "Faire venir une voiture : le modèle est chargé avant (jusqu'à 15 s), et le lanceur dit quand une voiture n'est pas disponible.", "Rapports : après chaque partie, envoi automatique (plantage ou partie normale) si vous l'avez accepté.", "Argent : à dépenser dans la partie, le jeu ne le garde pas à la sauvegarde ni au dépôt." },
            new[] { "1.0.60", "Garage réparé : le mod trouve enfin la partie. Voitures, soins, étoiles, météo et argent marchent en jeu.", "L'argent arrive tout de suite dans l'inventaire ; les chiffres affichés suivent au prochain achat ou au rechargement de la partie.", "Réglages auto : ils partent maintenant de votre dernière partie mesurée. Sous 40 vraies images/s, la génération d'images est coupée (elle ajoutait du retard et du flou).", "Le bouton Réglages recommandés de l'accueil applique vraiment les réglages." },
            new[] { "1.0.59", "Quoi de neuf : ce résumé s'affiche après chaque mise à jour ; le lien Nouveautés, en bas, le rouvre." },
            new[] { "1.0.58", "Nouveau design Cockpit sur toutes les pages : la vue depuis l'habitacle, des panneaux en verre et la navigation en bas.", "Le bouton Jouer devient un réacteur, entouré des jauges de votre PC en direct.", "Argent dans le Garage, de 10 000 $ à 10 M$ : la poche jusqu'à 20 000 $, le reste au coffre de la maison." },
            new[] { "1.0.57", "Page Garage : 8 véhicules, soins, réparation, étoiles de police et météo, sans rien afficher dans le jeu." },
            new[] { "1.0.56", "Boutons Préparer les pipelines et Arrêter le jeu sur l'accueil.", "Le menu qui s'affichait au démarrage du jeu est retiré." },
            new[] { "1.0.55", "Génération d'images FSR activée par défaut sur Radeon, version du pilote affichée, nombres à la française." } };
        static readonly string[][] VeiNewsEn = {
            new[] { "2.0.1", "Reports: the false \"card lost\" shown after every VODKA session is fixed; on a real loss, the report now shows the log line." },
            new[] { "1.0.102", "HDR: installation works again (the ReShade package was read at the wrong place: 'expected entry count in End Of Central Directory')." },
            new[] { "1.0.101", "Security: the remote code no longer appears in reports (a new code is created, 'Regenerate' button in Settings); LARP is checked by hash for every card; launcher update done in two renames. A quoted path in launcher.ini no longer blocks start-up. Power: one-click fix. Reports: engine and game version. Portuguese and missing translations completed." },
            new[] { "1.0.100", "The start-up diagnostic is kept outside the logs folder: it is never attached to a report. Launcher running as administrator: it is neither written nor opened (only the path is shown)." },
            new[] { "1.0.99", "Gamepad: the launcher can be driven with a controller (LB/RB change page, up/down scroll, A plays, B goes back) and shows the Xbox or PlayStation buttons under the menu.", "Shader preparation: a progress ring and a Cancel button on the home page.", "If the game stops at start, a diagnostic file says why (Settings > Engine > Last start-up diagnostic)." },
            new[] { "1.0.98", "Radeon cards: VODKA is validated and no longer shown as a trial; the VODKA button under Play and the Settings > Engine switch are simply called VODKA." },
            new[] { "1.0.97", "Security: if the launcher runs as administrator (for example for the NVIDIA fan), the engine starts with the desktop's normal rights, never administrator rights; the game and HDR work in that case too." },
            new[] { "1.0.96", "Security: if the launcher runs as administrator with HDR installed, no engine program starts (game, report, NVIDIA setting), not only the game." },
            new[] { "1.0.95", "Security: the NVIDIA setting that asks for administrator rights now starts from a verified copy of vodka.exe alone in a new folder: no DLL from the engine folder (HDR included) can load into it. HDR and this setting work together again.", "If the launcher runs as administrator with HDR installed, the game does not start (ReShade would load with those rights): restart the launcher normally or remove HDR." },
            new[] { "1.0.94", "HDR security: while HDR is installed, the launcher no longer asks for administrator rights (the NVIDIA setting is done before HDR is placed). Remove HDR to redo it." },
            new[] { "1.0.93", "HDR: Settings > Engine offers to install HDR (ReShade 6.8.0 + sov87's hdr-larp). The launcher downloads, checks the SHA-256 fingerprints and places everything, one click to remove. You need an HDR display and Windows HDR (Win + Alt + B). Experimental.", "Security: an unknown file in the engine folder (dxgi.dll, add-on) blocks the administrator rights request." },
            new[] { "1.0.92", "Radeon cards: two buttons under Play, LARP AMD or VODKA (trial); picking one sets the game up for your PC by itself (automatic calibration). VODKA stays a trial: one click back to LARP AMD, same saves.", "If the game stops, the launcher log now says in one sentence what the error code means (driver, card reset, missing file...).", "LarpCity is no longer used: LARP AMD is the only engine source, pinned and verified. Reports go to the launcher's GitHub page." },
            new[] { "1.0.83", "VODKA engine 0.7.5: RTX installed and updated automatically, Radeon still a trial in Settings > Engine (LARP AMD stays the default engine, one click back, same saves). Fixes particles, rain and ray tracing on the VODKA side, among others." },
            new[] { "1.0.82", "New dashboard interface: home page matching the mockup (FPS, gauges, Garage, Money), Expert mode in Settings to hide technical options without losing their values, home page filling the window." },
            new[] { "1.0.81", "Radeon cards: VODKA 0.7.0 (experimental Radeon support) to try in Settings > Engine, about +20 to +40 % FPS measured on an RX 6600. LARP AMD stays the starting engine, one click back, same saves." },
            new[] { "1.0.75", "NVIDIA RTX cards: VODKA becomes the engine, installed and updated by itself; the old LARP is removed (saves and settings kept). LARP stays for AMD cards." },
            new[] { "1.0.74", "Pocket-iOS: until the virtual iPhone is built (2 to 4 hours, once), the game starts normally without the iPhone; the build runs at low priority." },
            new[] { "1.0.73", "Pocket-iOS now installs when the launcher is on a different drive from Windows. Remote: stronger secret code (the old one is replaced: copy the address again) and never written into reports; the iPhone's remote stays on your PC only." },
            new[] { "1.0.72", "Pocket-iOS (non-NVIDIA cards): a virtual iOS 27 iPhone in the game's 3D phone, installed and driven from Options > Engine (iPhone, .ipa apps, game). Our Garage also works from Safari on the iPhone." },
            new[] { "1.0.71", "Garage: your kept money and the 6 teleport spots follow you when you switch between LARP and VODKA." },
            new[] { "1.0.70", "VODKA now comes as one complete pack checked by the launcher: no more errors installing its parts.", "VODKA updates itself when the launcher opens, with the game closed." },
            new[] { "1.0.69", "Frame generation turned off once if your game runs under 40 real FPS: below that it doubles fast-moving things (a double bumper while driving). You can turn it back on in the options." },
            new[] { "1.0.68", "NVIDIA cards: new VODKA engine (a faster LARP for RTX). The launcher offers it once; switch in Options > NVIDIA engine. Same saves, every launcher option.", "New Remove the old caches button: the shaders of engines you no longer use (mandy, edupode, LARP or VODKA)." },
            new[] { "1.0.67", "Teleport: six spots in the Garage. Stand on a place in game, Save, then Go to come back.", "Money: the house stash is kept from one game to the next too." },
            new[] { "1.0.66", "Money: your pocket, checking and family accounts are kept from one game to the next. The game cut them back to their original cap on load; the mod notes them while you play and gives them back.", "Empty pocket: Credit my character puts the money on your bank account, to withdraw at an ATM." },
            new[] { "1.0.65", "Garage: your pocket, bank and stash balances show live above the Money block.", "Heal also fills your armour.", "Money: the pocket is no longer capped at $20,000 during play (method by worldsmith by worldsmithh); the excess is removed on load, spend it before quitting.", "BuckMe: the checking and family accounts are no longer stuck at the first tier ($15,000 and $5,000): up to $1,500,000, applied in every game." },
            new[] { "1.0.64", "Money: the Garage fills your pocket (up to $20,000, the game's cap). It no longer creates money in the house stash, which blocked withdrawals and transfers: if that happened to you, reload your last save.", "Cars: the 8 Garage cars have their names (Tempesta, Itali RSX, Emerus, Furia, Banshee, Coquette, '90 Elegy, Dominator) and the mod asks for them with the right model key.", "Portable mode: a portable.txt file beside the launcher keeps its settings in the donnees folder beside it (everything on one drive)." },
            new[] { "1.0.63", "Streaming budget left on automatic: forced to 3,000 MB on 12 GB cards, it made the game lose the card (RTX 3060). It is set back to automatic once." },
            new[] { "1.0.62", "NVIDIA cards: the launcher sets the driver's shader heap (2,048 MB from 12 GB) before playing, the known cause of \"device removed\" crashes. Windows asks for permission once." },
            new[] { "1.0.61", "Bringing a car: its model is loaded first (up to 15 s), and the launcher says when a car is not available.", "Reports: after each game, sent automatically (crash or normal game) if you accepted.", "Money: to spend in the game, the game does not keep it in a save or a deposit." },
            new[] { "1.0.60", "Garage fixed: the mod now finds the game. Vehicles, heal, stars, weather and money work in game.", "Money reaches the inventory at once; the figures on screen follow at the next purchase or when the save is reloaded.", "Auto settings now start from your last measured game. Under 40 real FPS, frame generation is turned off (it added lag and blur).", "The home Recommended settings button now really applies them." },
            new[] { "1.0.59", "What's new: this summary shows after each update; the What's new link at the bottom opens it again." },
            new[] { "1.0.58", "New Cockpit design on every page: the view from the cabin, glass panels and the navigation at the bottom.", "The Play button becomes a reactor, ringed by your PC's live gauges.", "Money in the Garage, from $10,000 to $10M: the pocket up to $20,000, the rest in the home safe." },
            new[] { "1.0.57", "Garage page: 8 vehicles, heal, repair, police stars and weather, with nothing shown in the game." },
            new[] { "1.0.56", "Prepare the pipelines and Stop the game buttons on the home page.", "The menu shown when the game started is gone." },
            new[] { "1.0.55", "FSR frame generation on by default on Radeon, driver version shown." } };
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
            if (ReadSetting("seen_version") != Updater.Version && Array.IndexOf(Environment.GetCommandLineArgs(), "--veille-shot") < 0) { veiNews = true; WriteSetting("seen_version", Updater.Version); }
            Controls.Add(vei);
            vei.BringToFront();
            // La lecture du matériel part au premier affichage (PaintVeille) : avant, la fenêtre n'existe pas et le résultat serait perdu.
            var t = new Timer { Interval = 1000 };
            t.Tick += (s, e) => { if (vei.Visible) vei.Invalidate(); };
            t.Start();
            // Le réacteur de Jouer tourne et respire : seul son carré est redessiné, et jamais pendant une partie.
            var spin = new Timer { Interval = 50 };
            spin.Tick += (s, e) => { if (vei.Visible && veiPage == 0 && !veiCore.IsEmpty && WindowState != FormWindowState.Minimized && State() == GameState.None) vei.Invalidate(veiCore); };
            spin.Tick += (s, e) => { if (pipePrep && vei.Visible && veiPage == 0 && !veiPrepRect.IsEmpty && WindowState != FormWindowState.Minimized) vei.Invalidate(veiPrepRect); };
            spin.Start();
            StartPad();
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--prep-demo") >= 0) PipelinePrepDemo();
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
                            veiPage = 0; veiNews = true; vei.Invalidate(); vei.Update(); Application.DoEvents(); System.Threading.Thread.Sleep(120);
                            using (var bmp = new Bitmap(ClientSize.Width, ClientSize.Height)) { using (var gg = Graphics.FromImage(bmp)) gg.CopyFromScreen(PointToScreen(Point.Empty), Point.Empty, ClientSize); bmp.Save(Path.Combine(dir, size.Width + "-nouveautes.png"), ImageFormat.Png); }
                            veiNews = false;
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
            if (veiNews && (k == Keys.Escape || k == Keys.Enter)) { veiNews = false; vei.Invalidate(); return true; }
            if (k == Keys.Enter && veiPage == 0) LeoKey(Keys.Enter);
            else if (k == Keys.F7 && UseLarp) MoneyMenu();
            else if (k == Keys.Escape) { if (veiPage != 0) VeiGo(0); else Close(); }
            else if (k >= Keys.D1 && k <= Keys.D9 && k - Keys.D1 < VeiRail.Length) VeiGo(VeiRail[k - Keys.D1]);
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
            if (hot && enabled) { Vei.Coral_(g, r, 5, over); Vei.In(g, text, Vei.F(9.5f, true), LeonidaArt.Encre, new Rectangle(r.X, r.Y + (r.Height - 18) / 2, r.Width, 20), true); }
            else
            {
                Vei.Fill(g, r, 5, Color.FromArgb(over ? 210 : 150, 6, 22, 30));
                Vei.Outline(g, r, 5, Color.FromArgb(over ? 170 : 70, Vei.Ion));
                Vei.In(g, text, Vei.F(9.5f, true), enabled ? Vei.Foam : Vei.Dim, new Rectangle(r.X, r.Y + (r.Height - 18) / 2, r.Width, 20), true);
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
            Vei.Backdrop(g, size);
            veiCore = Rectangle.Empty;
            int left = 218, right = w - 24, dockTop = h - 36;
            PaintHeader(g, 26, 24, right);
            PaintRail(g, w, 156, h);
            PaintTicker(g, 0, h - 36, w, 36);
            var area = new Rectangle(left, 126, right - left, dockTop - 12 - 126);
            if (veiPage == 0) PaintPlay(g, area);
            else if (veiPage == 1) PaintSante(g, area);
            else if (veiPage == 2) PaintEssais(g, area);
            else if (veiPage == 3) PaintRapports(g, area);
            else if (veiPage == 5) PaintPerf(g, area);
            else if (veiPage == 6) PaintMateriel(g, area);
            else if (veiPage == 7) PaintGarage(g, area);
            else if (veiPage == 8) PaintIphone(g, area);
            else PaintReglages(g, area);
            if (veiNews) PaintNews(g, size);
        }

        void PaintNews(Graphics g, Size size)
        {
            veiHits.Clear(); veiCore = Rectangle.Empty;
            using (var b = new SolidBrush(Color.FromArgb(185, 2, 8, 13))) g.FillRectangle(b, 0, 0, size.Width, size.Height);
            Hit(new Rectangle(0, 0, size.Width, size.Height), b => { });
            var news = Fr ? VeiNewsFr : VeiNewsEn;
            int cw = Math.Min(720, size.Width - 120), tw = cw - 96;
            var fb = Vei.F(10f); int h = 160;
            // Seulement les versions qui tiennent en entier (la plus récente toujours).
            var shown = new List<string[]>();
            foreach (var v in news)
            {
                int bh = 38; for (int i = 1; i < v.Length; i++) bh += Vei.WrapH(g, v[i], fb, tw) + 10;
                if (shown.Count > 0 && h + bh > size.Height - 80) break;
                shown.Add(v); h += bh;
            }
            news = shown.ToArray();
            h = Math.Min(h, size.Height - 40);
            var c = new Rectangle((size.Width - cw) / 2, (size.Height - h) / 2, cw, h);
            Vei.Glow(g, c.X + c.Width / 2f, c.Y, c.Width * 0.6f, Vei.Ion, 40);
            Vei.CardBox(g, c, 24, true);
            int x = c.X + 34, y = c.Y + 28;
            Vei.Txt(g, T("QUOI DE NEUF", "WHAT'S NEW"), Vei.F(8f, true, mono: true), Vei.IonHi, x, y);
            Vei.Txt(g, string.Format(T("Leonida Nights {0}", "Leonida Nights {0}"), Updater.Version), Vei.F(19f, title: true), Vei.Foam, x, y + 18);
            y += 66;
            var st = g.Save(); g.SetClip(new Rectangle(c.X, y - 4, c.Width, c.Bottom - 70 - y));
            foreach (var v in news)
            {
                bool cur = v[0] == Updater.Version;
                Vei.Txt(g, "v" + v[0], Vei.F(10.5f, true, mono: true), cur ? Vei.CoralHi : Vei.Dim, x, y);
                if (cur) { int bw = Vei.W(g, T("NOUVEAU", "NEW"), Vei.F(7.4f, true, mono: true)) + 16; var br = new Rectangle(x + 76, y + 1, bw, 18); Vei.Fill(g, br, 9, Vei.Coral); Vei.In(g, T("NOUVEAU", "NEW"), Vei.F(7.4f, true, mono: true), Color.FromArgb(29, 10, 0), new Rectangle(br.X, br.Y + 2, br.Width, 14), true); }
                y += 30;
                for (int i = 1; i < v.Length; i++)
                {
                    using (var b = new SolidBrush(cur ? Vei.Ion : Vei.Dim)) g.FillEllipse(b, x + 4, y + 7, 6, 6);
                    if (cur) Vei.Glow(g, x + 7, y + 10, 8, Vei.Ion, 70);
                    int lh = Vei.WrapH(g, v[i], fb, tw);
                    Vei.Wrap(g, v[i], fb, cur ? Vei.Foam : Vei.Dim, new Rectangle(x + 24, y, tw, lh + 2));
                    y += lh + 10;
                }
                y += 8;
            }
            g.Restore(st);
            var ok = new Rectangle(c.Right - 34 - 170, c.Bottom - 58, 170, 38);
            Vei.Coral_(g, ok, 12, Over(ok));
            Vei.In(g, T("C'est parti", "Let's go"), Vei.F(10f, true), Color.FromArgb(29, 10, 0), new Rectangle(ok.X, ok.Y + 10, ok.Width, 20), true);
            Hit(ok, b => { veiNews = false; });
            Vei.Txt(g, T("Entrée ou Échap pour fermer", "Enter or Esc to close"), Vei.F(8f, mono: true), Vei.Dim, x, ok.Y + 12);
        }

        // La planche de bord : la navigation, centrée en bas, comme le tableau de bord sous le pare-brise.
        void PaintRail(Graphics g, int w, int top, int height)
        {
            string[] names = { T("JOUER", "PLAY"), T("SANTÉ", "HEALTH"), T("ESSAIS", "TRIALS"), T("RAPPORTS", "REPORTS"), T("RÉGLAGES", "SETTINGS"), T("PERFORMANCES", "PERFORMANCE"), T("MATÉRIEL", "HARDWARE"), T("GARAGE", "GARAGE"), "IPHONE" };
            int n = VeiRail.Length;
            var rail = new Rectangle(16, top, 180, Math.Min(height - top - 48, n * 44 + 20));
            Vei.Fill(g, rail, 10, Color.FromArgb(220, 3, 17, 24));
            using (var pen = new Pen(Color.FromArgb(65, Vei.Ion))) g.DrawLine(pen, rail.Right, rail.Y, rail.Right, rail.Bottom);
            int row = Math.Min(44, (rail.Height - 16) / n);
            for (int k = 0; k < n; k++)
            {
                int i = VeiRail[k];
                var r = new Rectangle(rail.X + 8, rail.Y + 8 + k * row, rail.Width - 16, row - 3);
                bool on = veiPage == i, over = Over(r);
                if (on)
                {
                    using (var b = new LinearGradientBrush(r, Vei.Pink, Color.FromArgb(91, 13, 47), 0f))
                        g.FillPolygon(b, new[] { new Point(r.X + 9, r.Y), new Point(r.Right, r.Y), new Point(r.Right - 9, r.Bottom), new Point(r.X, r.Bottom) });
                }
                else if (over) Vei.Fill(g, r, 6, Color.FromArgb(28, Vei.Ion));
                Vei.Icon(g, i == 5 ? "performance" : VeiPages[i], r.X + 22, r.Y + r.Height / 2f, on ? Vei.Foam : Vei.Dim, 21);
                using (var navFont = on ? new Font("Impact", 11f, FontStyle.Italic) : new Font("Bahnschrift Condensed", names[i].Length > 10 ? 11f : 12f, FontStyle.Regular))
                    Vei.In(g, names[i], navFont, on ? Vei.Foam : Vei.Dim, new Rectangle(r.X + 43, r.Y + (r.Height - 19) / 2, r.Width - 45, 19));
                int page = i;
                Hit(r, b => VeiGo(page));
            }
            if (padConnected && height - rail.Bottom - 40 >= 64) PaintPadHints(g, rail.X + 6, rail.Bottom + 10);
        }

        // La ligne d'état du haut : le nom, l'état du système en segments, le matériel et l'heure.
        void PaintHeader(Graphics g, int x, int y, int right)
        {
            bool wide = vei.ClientSize.Width >= 1500 && right >= 1180;
            var fn = Vei.F(wide ? 30f : 23f, title: true);
            Vei.Txt(g, "LEONIDA", fn, Vei.Foam, x, y + (wide ? 6 : -4));
            int nx = x + Vei.W(g, "LEONIDA ", fn);
            Vei.Txt(g, "NIGHTS", fn, Vei.Pink, nx, y + (wide ? 6 : -4));
            int sx = nx + Vei.W(g, "NIGHTS", fn) + (wide ? 68 : 26);
            if (wide) y += 40;
            int ok = banner != null ? banner.States.Count(st => st == 1) : 0, total = banner != null ? banner.States.Length : 0;
            bool allOk = total > 0 && ok == total;
            var fm = Vei.F(7.8f, mono: true);
            string clock = DateTime.Now.ToString("HH:mm");
            var fc = Vei.F(14f, title: true);
            string ver = LarpVersion();
            string[][] cols = {
                new[] { VeiGpuShort(), string.Format(T("{0:0} GO", "{0:0} GB"), vramGb) },
                new[] { T("RAM", "RAM"), string.Format(T("{0:0} GO", "{0:0} GB"), ramGb) },
                new[] { (LarpName ?? "").ToUpperInvariant(), ver.Length > 0 ? ver : "v" + Updater.Version } };
            var labelWidths = new int[cols.Length]; var valueWidths = new int[cols.Length];
            int hardwareLeft = right - Vei.W(g, clock, fc) - 26;
            for (int i = 0; i < cols.Length; i++)
            {
                labelWidths[i] = Vei.W(g, cols[i][0] + " · ", fm);
                if (i == 0) labelWidths[i] = Math.Min(140, labelWidths[i]);
                valueWidths[i] = Vei.W(g, cols[i][1], Vei.F(8.2f, true, mono: true));
                hardwareLeft -= labelWidths[i] + valueWidths[i] + 20;
            }
            hardwareLeft += 20;
            Vei.Txt(g, T("SYSTÈME", "SYSTEM"), fm, Vei.Dim, sx, y + 4); sx += Vei.W(g, T("SYSTÈME", "SYSTEM"), fm) + 12;
            int segs = Math.Max(1, total);
            for (int i = 0; i < segs; i++)
            {
                bool lit = total > 0 && banner.States[i] == 1;
                using (var b = new SolidBrush(lit ? Vei.Teal : Color.FromArgb(40, Vei.Ion))) g.FillRectangle(b, sx + i * 17, y + 9, 14, 4);
                if (lit) Vei.Glow(g, sx + i * 17 + 7, y + 11, 9, Vei.Teal, 60);
            }
            sx += segs * 17 + 10;
            string state = total == 0 ? T("VÉRIFICATION", "CHECKING") : allOk ? "NOMINAL" : T("À VÉRIFIER", "TO CHECK");
            int stateX = sx, stateWidth = Vei.W(g, state, fm);
            Vei.Txt(g, state, fm, allOk || total == 0 ? Vei.Dim : Vei.Warn, sx, y + 4);
            sx += stateWidth + 12;
            // Ce qu'il y a à vérifier, dit en clair, et un clic qui mène à l'endroit où le régler (4 contrôles : Jeu, Moteur, Shaders, Windows).
            if (!allOk && banner != null)
            {
                string[] hint = { T("Jeu : choisis le dossier du jeu (Réglages)", "Game: pick the game folder (Settings)"), T("Moteur : pas installé (Réglages, Moteur)", "Engine: not installed (Settings, Engine)"), T("Shaders : à préparer (accueil)", "Shaders: to prepare (home)"), T("Windows : réglages à corriger (Santé)", "Windows: settings to fix (Health)") };
                int[] go = { 4, 4, 0, 1 }; int first = -1, nbad = 0;
                for (int i = 0; i < banner.States.Length && i < hint.Length; i++) if (banner.States[i] != 1) { if (first < 0) first = i; nbad++; }
                if (first >= 0)
                {
                    string why = hint[first] + (nbad > 1 ? "  (+" + (nbad - 1) + ")" : "");
                    int gp = go[first];
                    Hit(new Rectangle(stateX, y, stateWidth, 22), b => VeiGo(gp));
                    var wf = Vei.F(8.4f, true);
                    int ww = Math.Min(Vei.W(g, why, wf) + 20, Math.Max(0, hardwareLeft - sx - 12));
                    if (ww >= 60)
                    {
                        var wr = new Rectangle(sx, y - 1, ww, 22);
                        Vei.Fill(g, wr, 11, Color.FromArgb(36, Vei.Warn)); Vei.Outline(g, wr, 11, Color.FromArgb(140, Vei.Warn));
                        Vei.In(g, why, wf, Vei.Warn, new Rectangle(wr.X + 10, wr.Y + 3, wr.Width - 20, 17));
                        Hit(wr, b => VeiGo(gp));
                    }
                }
            }
            // La pastille de mise à jour du lanceur.
            bool bad; string pill = UpdatePillText(out bad);
            if (pill != null)
            {
                int pw = Math.Min(Vei.W(g, pill, Vei.F(8.4f, true)) + 22, Math.Max(60, right - stateX)); var pr = new Rectangle(stateX, y + 26, pw, 22);
                Vei.Fill(g, pr, 11, Color.FromArgb(40, bad ? Vei.Warn : Vei.Ion)); Vei.Outline(g, pr, 11, Color.FromArgb(150, bad ? Vei.Warn : Vei.Ion));
                Vei.In(g, pill, Vei.F(8.4f, true), bad ? Vei.Warn : Vei.Ion, new Rectangle(pr.X + 11, pr.Y + 3, pr.Width - 22, 17));
                Hit(pr, b => UpdatePillClick());
            }
            int cx = right - Vei.W(g, clock, fc);
            Vei.Txt(g, clock, fc, Vei.Foam, cx, y - 2);
            cx -= 26;
            for (int i = 2; i >= 0; i--)
            {
                string a = cols[i][0] + " · ", b2 = cols[i][1];
                int wb = valueWidths[i], wa = labelWidths[i];
                cx -= wb; Vei.Txt(g, b2, Vei.F(8.2f, true, mono: true), Vei.Foam, cx, y + 4);
                cx -= wa; Vei.In(g, a, fm, Vei.Dim, new Rectangle(cx, y + 4, wa, 18));
                cx -= 20;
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
            if (larpNewTag != null) list.Add(string.Format(T("La version {0} de ", "Version {0} of ") + LarpName + T(" est disponible", " is available"), larpNewTag));
            if (list.Count == 0 || list.Count == 1 && larpNewTag != null) { list.Add(T("Vos sauvegardes sont copiées avant chaque partie", "Your saves are copied before each game")); list.Add(T("Plus de mémoire libre sur la carte = moins de saccades", "More free card memory = fewer stutters")); }
            return list.ToArray();
        }

        // Le bulletin, sous la planche de bord ; à droite la langue, l'aide et Quitter.
        void PaintTicker(Graphics g, int x, int y, int w, int h)
        {
            var fm = Vei.F(8.4f, mono: true);
            int rx = w - 30;
            var links = new[] { new[] { T("Quitter", "Quit"), "q" }, new[] { T("Aide", "Help"), "a" }, new[] { T("Nouveautés", "What's new"), "n" }, new[] { LangName() + " ▾", "l" } };
            foreach (var l in links)
            {
                int lw = Vei.W(g, l[0], fm); rx -= lw;
                var r = new Rectangle(rx - 6, y + 4, lw + 12, h - 8);
                Vei.Txt(g, l[0], fm, Over(r) ? Vei.Foam : Vei.Dim, rx, y + 9);
                string k = l[1];
                Hit(r, b => { if (k == "q") Close(); else if (k == "a") VeiHelp(); else if (k == "n") veiNews = true; else VeiLangMenu(new Point(r.X, r.Y)); });
                rx -= 22;
            }
            var items = VeiBulletin();
            string head = "● " + T("BULLETIN", "BULLETIN");
            int tx = 30, limit = rx - 10;
            Vei.Txt(g, head, Vei.F(8.4f, true, mono: true), Vei.IonHi, tx, y + 9); tx += Vei.W(g, head, Vei.F(8.4f, true, mono: true)) + 16;
            var st = g.Save(); g.SetClip(new Rectangle(tx, y, Math.Max(10, limit - tx), h));
            for (int i = 0; i < items.Length && tx < limit; i++)
            {
                Vei.Txt(g, items[i], Vei.F(9.4f), Vei.Foam, tx, y + 7);
                tx += Vei.W(g, items[i], Vei.F(9.4f)) + 12;
                if (i < items.Length - 1) Vei.Txt(g, "·", Vei.F(9.4f, true), Vei.Ion, tx, y + 7);
                tx += 18;
            }
            g.Restore(st);
        }

        void VeiLangMenu(Point at)
        {
            var menu = new ContextMenuStrip();
            foreach (var l in Languages())
            {
                var code = l.Key; var item = new ToolStripMenuItem(l.Value) { Checked = code == Lang };
                item.Click += (s, e) => { if (code == Lang) return; SetLanguage(code); SaveSettings(); RestartLauncher(); };
                menu.Items.Add(item);
            }
            var pixel = vei.PixelPoint(at);
            menu.Show(vei, new Point(pixel.X, pixel.Y - 60));
        }

        void VeiHelp()
        {
            MessageBox.Show(this, "Leonida Nights " + Updater.Version + "\n\n" + T("Un lanceur libre (GPL-3.0) pour jouer à Leonida avec LARP : réglages automatiques, essais, santé de la partie, rapports entre joueurs.\n\nTouches : Entrée = jouer · 1 à 7 = pages · F7 = argent · S = arrêter le jeu · Échap = retour.\n\nCode et problèmes : github.com/lerapeurdu62280-debug/leonida-nights", "A free launcher (GPL-3.0) to play Leonida with LARP: automatic settings, trials, game health, reports between players.\n\nKeys: Enter = play · 1 to 7 = pages · F7 = money · S = stop the game · Esc = back.\n\nCode and issues: github.com/lerapeurdu62280-debug/leonida-nights"), "Leonida Nights");
        }

        // ------------------------------------------------------------ la page Jouer
        // La page Jouer : le réacteur au centre (Jouer, entouré des jauges en direct), deux ailes en verre de part et d'autre.
        void PaintPlay(Graphics g, Rectangle a)
        {
            PaintPlayState(g, a, State() != GameState.None);
        }

        void PaintPlayState(Graphics g, Rectangle a, bool playing)
        {
            string title = playing ? T("PARTIE EN COURS", "GAME IN PROGRESS") : T("PRÊT À JOUER", "READY TO PLAY");
            using (var b = new SolidBrush(Vei.Pink)) g.FillPolygon(b, new[] { new Point(a.X, a.Y + 4), new Point(a.X + 8, a.Y + 4), new Point(a.X - 2, a.Y + 44), new Point(a.X - 10, a.Y + 44) });
            Vei.Txt(g, title, Vei.F(31f, title: true), Vei.Foam, a.X + 14, a.Y - 4);
            int rightWidth = Math.Min(360, Math.Max(280, a.Width / 3));
            int gap = 16, bottom = VodkaRdnaPossible || pipePrep ? 104 : 54; // Radeon : une rangée de plus sous Jouer (LARP AMD / VODKA)
            int sessionWidth = a.Width - rightWidth - gap;
            int sessionHeight = Math.Min(a.Height - 56 - bottom, Math.Max(310, Math.Min(520, (int)(sessionWidth * 0.66f))));
            var session = new Rectangle(a.X, a.Y + 56, sessionWidth, sessionHeight);
            var garage = new Rectangle(session.Right + gap, a.Y + 4, rightWidth, a.Height - 8);
            if (playing)
            {
                var live = new Rectangle(session.Right - 142, a.Y + 10, 136, 25);
                Vei.Fill(g, live, 4, Color.FromArgb(180, Vei.Card));
                Vei.Outline(g, live, 4, Color.FromArgb(180, Vei.Ion));
                using (var b = new SolidBrush(Vei.Ion)) g.FillEllipse(b, live.X + 11, live.Y + 9, 7, 7);
                Vei.In(g, T("EN DIRECT", "LIVE"), Vei.F(9f, true), Vei.Foam, new Rectangle(live.X + 26, live.Y + 4, live.Width - 30, 18));
            }
            PaintSessionWing(g, session);
            PaintGarageWing(g, garage);
            var play = new Rectangle(session.X + Math.Max(0, (session.Width - 326) / 2), session.Bottom + 10, Math.Min(326, session.Width), 54);
            bool enabled = playing || VeiReady;
            if (enabled)
            {
                using (var b = new LinearGradientBrush(play, Vei.Pink, Color.FromArgb(153, 27, 73), 0f))
                using (var path = LeonidaArt.Rounded(play, 5)) g.FillPath(b, path);
                using (var b = new SolidBrush(Color.FromArgb(110, 2, 8, 13)))
                {
                    g.FillPolygon(b, new[] { new Point(play.Right - 24, play.Y), new Point(play.Right - 20, play.Y), new Point(play.Right - 34, play.Bottom), new Point(play.Right - 38, play.Bottom) });
                    g.FillPolygon(b, new[] { new Point(play.Right - 15, play.Y), new Point(play.Right - 11, play.Y), new Point(play.Right - 25, play.Bottom), new Point(play.Right - 29, play.Bottom) });
                }
                Hit(play, b => { if (playing) StopGameCleanly(); else LeoKey(Keys.Enter); });
            }
            else Vei.Fill(g, play, 5, Color.FromArgb(85, 48, 37, 46));
            string playText = playing ? T("ARRÊTER LE JEU", "STOP GAME") : T("JOUER", "PLAY");
            var playFont = Vei.F(18f, title: true);
            int groupWidth = Vei.W(g, playText, playFont) + 32;
            int groupX = play.X + (play.Width - groupWidth) / 2;
            Color playColor = enabled ? Vei.Foam : Vei.Dim;
            using (var b = new SolidBrush(playColor))
            {
                if (playing) g.FillRectangle(b, groupX, play.Y + 20, 14, 14);
                else g.FillPolygon(b, new[] { new Point(groupX, play.Y + 19), new Point(groupX, play.Y + 35), new Point(groupX + 14, play.Y + 27) });
            }
            Vei.Txt(g, playText, playFont, playColor, groupX + 26, play.Y + 13);
            if (pipePrep) PaintPrepStrip(g, new Rectangle(session.X, play.Bottom + 8, session.Width, 30));
            else if (VodkaRdnaPossible) PaintEngineChoice(g, new Rectangle(play.X, play.Bottom + 8, play.Width, 30), playing);
        }

        // Radeon : deux boutons sous Jouer pour choisir le moteur, LARP AMD ou VODKA ; le choix lance le calibrage automatique.
        void PaintEngineChoice(Graphics g, Rectangle row, bool playing)
        {
            Vei.Fill(g, row, 6, Color.FromArgb(150, Vei.Card));
            Vei.Outline(g, row, 6, Color.FromArgb(70, Vei.Ion));
            string[] names = { "LARP AMD", "VODKA" };
            int half = row.Width / 2;
            for (int i = 0; i < 2; i++)
            {
                var cell = new Rectangle(row.X + i * half, row.Y, i == 0 ? half : row.Width - half, row.Height);
                bool selected = (i == 1) == UseVodka;
                if (selected) Vei.Fill(g, Rectangle.Inflate(cell, -3, -3), 4, Color.FromArgb(215, Vei.Pink));
                Vei.In(g, names[i], Vei.F(9.5f, true), selected ? Vei.Foam : Vei.Dim, cell, true);
                if (!playing && !selected) { bool toVodka = i == 1; Hit(cell, b => EngineSwitchHome(toVodka)); }
            }
        }

        void PaintReactor(Graphics g, int cx, int cy, int R)
        {
            veiCore = new Rectangle(cx - R - 30, cy - R - 30, 2 * R + 60, 2 * R + 60);
            double t = Environment.TickCount / 1000.0;
            bool ok = VeiReady, larpMissing = UseLarp && !LarpInstalled, inGame = State() != GameState.None;
            float pulse = (float)(0.5 + 0.5 * Math.Sin(t * 2 * Math.PI / 3.2));
            Vei.Glow(g, cx, cy, R * 1.15f, ok ? Vei.Coral : Vei.Ion, (int)((ok ? 46 : 22) + pulse * 22));
            var st = g.Save();
            g.TranslateTransform(cx, cy);
            // L'anneau extérieur gradué, qui tourne lentement.
            g.RotateTransform((float)(t * 9 % 360));
            using (var pen = new Pen(Color.FromArgb(120, Vei.Ion), 1f) { DashPattern = new[] { 1f, 7f } }) g.DrawEllipse(pen, -R, -R, 2 * R, 2 * R);
            using (var pen = new Pen(Vei.Ion, 2f)) for (int k = 0; k < 4; k++) { g.DrawLine(pen, 0, -R + 1, 0, -R + 11); g.RotateTransform(90); }
            g.Restore(st);
            using (var pen = new Pen(Color.FromArgb(45, Vei.Ion))) g.DrawEllipse(pen, cx - R + 8, cy - R + 8, 2 * R - 16, 2 * R - 16);
            // Les jauges : mémoire de la carte (dégradé sarcelle → ambre), processeur (ion).
            float vram = veiVramMb > 0 && vramGb > 0 ? (float)Math.Min(1, veiVramMb / (vramGb * 1024)) : 0f, cpu = Math.Max(0, veiCpu);
            int r1 = R - 24, r2 = R - 38;
            using (var pen = new Pen(Color.FromArgb(22, Vei.Ion), 6f)) g.DrawEllipse(pen, cx - r1, cy - r1, 2 * r1, 2 * r1);
            if (vram > 0.005f)
            {
                var rr = new Rectangle(cx - r1, cy - r1, 2 * r1, 2 * r1);
                using (var lb = new LinearGradientBrush(new Rectangle(rr.X - 1, rr.Y - 1, rr.Width + 2, rr.Height + 2), Vei.Teal, Vei.Coral, 45f))
                {
                    using (var halo = new Pen(Color.FromArgb(50, Vei.Coral), 12f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(halo, rr, -90, 360 * vram);
                    using (var pen = new Pen(lb, 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pen, rr, -90, 360 * vram);
                }
            }
            using (var pen = new Pen(Color.FromArgb(22, Vei.Ion), 3f)) g.DrawEllipse(pen, cx - r2, cy - r2, 2 * r2, 2 * r2);
            if (cpu > 0.005f) using (var pen = new Pen(Vei.Ion, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pen, cx - r2, cy - r2, 2 * r2, 2 * r2, -90, 360 * cpu);
            // L'anneau ambre en pointillés, qui tourne dans l'autre sens.
            int r3 = R - 52;
            st = g.Save(); g.TranslateTransform(cx, cy); g.RotateTransform((float)(-t * 16 % 360));
            using (var pen = new Pen(Color.FromArgb(95, Vei.Coral), 1f) { DashPattern = new[] { 40f, 14f, 4f, 14f } }) g.DrawEllipse(pen, -r3, -r3, 2 * r3, 2 * r3);
            g.Restore(st);
            // Le cœur : la sphère ambrée qui respire ; grise si le jeu n'est pas prêt.
            int rc = R - 68;
            var core = new RectangleF(cx - rc, cy - rc, 2 * rc, 2 * rc);
            for (int i = 4; i >= 1; i--) using (var b = new SolidBrush(Color.FromArgb((int)((ok ? 16 : 6) + pulse * 6), ok ? Vei.Coral : Vei.Ion))) g.FillEllipse(b, core.X - i * 5, core.Y - i * 5, core.Width + i * 10, core.Height + i * 10);
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(core);
                using (var pb = new PathGradientBrush(gp))
                {
                    pb.CenterPoint = new PointF(cx, cy - rc * 0.32f);
                    pb.CenterColor = ok ? Color.FromArgb(255, 232, 190) : Color.FromArgb(70, 96, 104);
                    pb.SurroundColors = new[] { ok ? Color.FromArgb(196, 88, 14) : Color.FromArgb(18, 34, 40) };
                    pb.FocusScales = new PointF(0.55f, 0.55f);
                    g.FillPath(pb, gp);
                }
            }
            using (var pen = new Pen(ok ? Color.FromArgb(170, 255, 215, 154) : Color.FromArgb(80, Vei.Ion), 1f)) g.DrawEllipse(pen, core);
            using (var pen = new Pen(ok ? Color.FromArgb(80, 60, 22, 0) : Color.FromArgb(50, Vei.Ion), 1f) { DashPattern = new[] { 3f, 3f } }) g.DrawEllipse(pen, core.X + 14, core.Y + 14, core.Width - 28, core.Height - 28);
            Color ink = ok ? Color.FromArgb(29, 10, 0) : Vei.Dim, inkSoft = ok ? Color.FromArgb(200, 40, 14, 0) : Vei.Dim;
            string label = larpMissing ? T("INSTALLER", "INSTALL") : (playButton.Text ?? "").Replace("→", "").Trim().ToUpperInvariant();
            if (label.Length == 0) label = T("JOUER", "PLAY");
            float big = Math.Max(16f, Math.Min(32f, rc / 3.2f)); while (big > 14f && Vei.W(g, label, Vei.F(big, title: true)) > rc * 1.6f) big -= 1f;
            string top = inGame ? T("EN JEU", "IN GAME") : ok ? T("PRÊT À PARTIR", "READY TO GO") : T("À RÉGLER", "TO FIX");
            Vei.In(g, top, Vei.F(7.6f, mono: true), inkSoft, new Rectangle(cx - rc, cy - (int)(big * 1.2f) - 14, 2 * rc, 16), true);
            Vei.In(g, label, Vei.F(big, title: true), ink, new Rectangle(cx - rc, cy - (int)(big * 0.85f), 2 * rc, (int)(big * 1.8f)), true);
            Vei.In(g, T("ENTRÉE", "ENTER"), Vei.F(7.6f, mono: true), inkSoft, new Rectangle(cx - rc, cy + (int)(big * 0.95f) + 4, 2 * rc, 16), true);
            Hit(Rectangle.Round(core), b => LeoKey(Keys.Enter));
            // Les quatre étiquettes autour des anneaux.
            var ci = CultureInfo.CurrentCulture;
            string[][] tags = {
                new[] { T("MÉMOIRE CARTE", "CARD MEMORY"), vram > 0 ? (vram * 100).ToString("0", ci) + " %" : "—" },
                new[] { T("PROCESSEUR", "PROCESSOR"), veiCpu >= 0 ? (veiCpu * 100).ToString("0", ci) + " %" : "—" },
                new[] { T("CARTE", "CARD"), veiGpu >= 0 ? (veiGpu * 100).ToString("0", ci) + " %" : "—" },
                new[] { T("MÉMOIRE PC", "PC MEMORY"), veiRamUsed > 0 ? veiRamUsed.ToString("0.0", ci) + T(" Go", " GB") : "—" } };
            for (int k = 0; k < 4; k++)
            {
                bool leftSide = k % 2 == 0; int ty = k < 2 ? cy - (int)(R * 0.5f) : cy + (int)(R * 0.3f);
                int edge = leftSide ? cx - R - 14 : cx + R + 14;
                var f1 = Vei.F(7.4f, mono: true); var f2 = Vei.F(12.5f, title: true);
                int w1 = Vei.W(g, tags[k][0], f1), w2 = Vei.W(g, tags[k][1], f2);
                if (leftSide) { Vei.Txt(g, tags[k][0], f1, Vei.Dim, edge - w1, ty); Vei.Txt(g, tags[k][1], f2, Vei.Foam, edge - w2, ty + 14); }
                else { Vei.Txt(g, tags[k][0], f1, Vei.Dim, edge, ty); Vei.Txt(g, tags[k][1], f2, Vei.Foam, edge, ty + 14); }
                int lx = leftSide ? edge + 6 : edge - 28;
                using (var lb = new LinearGradientBrush(new Rectangle(lx - 1, ty + 6, 24, 2), leftSide ? Color.FromArgb(0, Vei.Ion) : Vei.Ion, leftSide ? Vei.Ion : Color.FromArgb(0, Vei.Ion), 0f)) g.FillRectangle(lb, lx, ty + 6, 22, 1);
            }
        }

        // L'aile gauche : la dernière session.
        void PaintSessionWing(Graphics g, Rectangle L)
        {
            Vei.Fill(g, L, 4, Color.FromArgb(215, Vei.Bg));
            using (var pen = new Pen(Color.FromArgb(75, Vei.Line))) g.DrawLine(pen, L.X, L.Y, L.Right, L.Y);
            var run = VeiRun(); bool up = LarpGameUp(); var ci = CultureInfo.CurrentCulture;
            int x = L.X + 6, w = L.Width - 12, y = L.Y + 16;
            var lastLog = LarpNewestPlayLog();
            if (!up) Vei.Txt(g, T("DERNIÈRE SESSION", "LAST SESSION"), Vei.F(8f, true, mono: true), Vei.IonHi, x, y);
            if (!up && lastLog != null) Vei.Right(g, File.GetLastWriteTime(lastLog).ToString("dd/MM HH:mm"), Vei.F(8f, mono: true), Vei.Dim, x + w, y);
            double fps = up && larpFps > 0 ? larpFps : run.Fps.Count > 0 ? run.Avg : 0;
            string fs = fps > 0 ? fps.ToString("0.0", ci) : "—";
            var ff = Vei.F(52f, title: true);
            Vei.Txt(g, fs, ff, Vei.Foam, x, y + (up ? 2 : 22));
            int fw = Vei.W(g, fs, ff);
            Vei.Txt(g, "FPS", Vei.F(16f, title: true), Vei.Dim, x + Math.Min(fw + 14, 145), y + (up ? 28 : 48));
            int underlineY = y + (up ? 91 : 111);
            using (var accent = new SolidBrush(Vei.Pink))
                g.FillPolygon(accent, new[] { new Point(x + 3, underlineY), new Point(x + 120, underlineY), new Point(x + 116, underlineY + 4), new Point(x, underlineY + 4) });
            int extra = Math.Max(0, Math.Min(80, (L.Height - 400) / 2));
            int graphX = x + 198;
            VeiGlowSpark(g, new Rectangle(graphX, y + (up ? 8 : 28), Math.Max(40, w - 198), 72 + extra / 2), run.Fps);
            int metricY = y + (up ? 116 : 126) + extra, cellW = w / 4;
            var tiles = new[] { tGpu, tVram, tCpu, tRam };
            string[] labels = { T("Carte", "GPU"), T("Mémoire carte", "Card memory"), T("Processeur", "CPU"), T("Mémoire PC", "PC memory") };
            string[] icons = { "screen", "chip", "chip", "chip" };
            using (var pen = new Pen(Color.FromArgb(70, Vei.Line))) g.DrawLine(pen, x, metricY - 12, x + w, metricY - 12);
            for (int i = 0; i < tiles.Length; i++)
            {
                var tile = tiles[i]; int mx = x + cellW * i; int mw = i == 3 ? w - cellW * i : cellW - 8;
                if (i > 0) using (var pen = new Pen(Color.FromArgb(100, Vei.Line))) g.DrawLine(pen, mx - 4, metricY, mx - 4, metricY + 68);
                Vei.Icon(g, icons[i], mx + 11, metricY + 12, Vei.Ion, 18);
                Vei.In(g, labels[i], Vei.F(8f), Vei.Dim, new Rectangle(mx + 25, metricY, Math.Max(10, mw - 25), 18));
                string val = tile == null ? "—" : i == 1 && tile.Fraction >= 0 ? (tile.Fraction * 100).ToString("0", ci) + " %" : tile.Value;
                Vei.In(g, val, Vei.F(16f, title: true), Vei.Foam, new Rectangle(mx + 25, metricY + 19, Math.Max(10, mw - 25), 27));
                var track = new Rectangle(mx + 1, metricY + 53, Math.Max(8, mw - 4), 7);
                Vei.Fill(g, track, 3, Color.FromArgb(40, Vei.Ion));
                if (tile != null && tile.Fraction >= 0) {
                    var fill = new Rectangle(track.X, track.Y, Math.Max(1, (int)(track.Width * Math.Min(1f, tile.Fraction))), track.Height);
                    if (fill.Width >= 6) Vei.Fill(g, fill, 3, tile.Fraction >= 0.9f ? Vei.Coral : Vei.Ion);
                    else using (var b = new SolidBrush(tile.Fraction >= 0.9f ? Vei.Coral : Vei.Ion)) g.FillRectangle(b, fill);
                }
            }
            int cardsY = Math.Max(y + 210, L.Bottom - 112), cardsH = Math.Max(78, L.Bottom - cardsY - 16), adviceW = (w - 12) / 2;
            var adv = new Rectangle(x, cardsY, adviceW, cardsH);
            var ess = new Rectangle(adv.Right + 12, cardsY, w - adviceW - 12, cardsH);
            double mem = up && larpMemPct > 0 ? larpMemPct : run.Mem.Count > 0 ? run.MemAvg : 0;
            bool act = veiTune.Count > 0, measured = fps > 0 && mem > 0; Color ac = act ? Vei.Coral : Vei.Teal;
            Vei.Fill(g, adv, 8, Color.FromArgb(24, ac)); Vei.Outline(g, adv, 8, Color.FromArgb(90, ac));
            Vei.Icon(g, act ? "warn" : measured ? "check" : "gauge", adv.X + 23, adv.Y + 24, ac, 24);
            Vei.In(g, act ? VeiTuneTitle() : measured ? T("La carte est à l'aise", "The card is comfortable") : T("En attente de mesures", "Waiting for measurements"), Vei.F(13f, title: true), act ? Vei.CoralHi : Vei.Ion, new Rectangle(adv.X + 46, adv.Y + 9, adv.Width - 58, 22));
            Vei.In(g, act ? T("Un réglage conseillé.", "A suggested setting.") : measured ? T("Rien à changer pour l'instant.", "Nothing to change for now.") : T("Lancez une partie pour un conseil.", "Play a game for a recommendation."), Vei.F(8.5f), Vei.Foam, new Rectangle(adv.X + 46, adv.Y + 30, adv.Width - 58, 18));
            if (act) Pill(g, new Rectangle(adv.X + 46, adv.Bottom - 30, 96, 24), T("Appliquer", "Apply"), true, () => LarpApplyChanges(veiTune));
            else
            {
                var rebar = new Rectangle(adv.X + 46, adv.Bottom - 26, Math.Min(130, adv.Width - 58), 18);
                Vei.Fill(g, rebar, 5, Color.FromArgb(45, Vei.Ion));
                Vei.In(g, string.Format(T("ReBAR {0}", "ReBAR {0}"), RebarText().Replace("ReBAR ", "")), Vei.F(8f, mono: true), Vei.Ion, new Rectangle(rebar.X + 6, rebar.Y + 1, rebar.Width - 12, 16));
            }
            Vei.Fill(g, ess, 8, Color.FromArgb(Over(ess) ? 200 : 150, Vei.CardHi)); Vei.Outline(g, ess, 8, Color.FromArgb(90, Vei.Line));
            Vei.Icon(g, "essais", ess.X + 20, ess.Y + 24, Vei.Foam, 20);
            Vei.In(g, T("Essais automatiques", "Automatic trials"), Vei.F(13f, title: true), Vei.Foam, new Rectangle(ess.X + 38, ess.Y + 10, ess.Width - 48, 22));
            Vei.In(g, T("3 parties, le meilleur réglage gagne", "3 games, the best setting wins"), Vei.F(8.4f), Vei.Dim, new Rectangle(ess.X + 14, ess.Y + 40, ess.Width - 28, 20));
            Hit(ess, b => VeiGo(2));
        }

        void VeiGlowSpark(Graphics g, Rectangle r, List<double> v)
        {
            if (r.Width < 60 || r.Height < 24) return;
            if (v.Count < 2) { Vei.In(g, T("Pas de courbe : lancez une partie.", "No curve: play a game."), Vei.F(8.8f), Vei.Dim, new Rectangle(r.X, r.Y + r.Height / 2 - 8, r.Width, 18)); return; }
            double lo = v.Min(), hi = v.Max(), center = Math.Round((lo + hi) / 2.0);
            double half = Math.Max(2.0, Math.Ceiling((hi - lo) / 2.0) + 1.0);
            double min = Math.Max(0, center - half), max = center + half;
            if (max <= min) max = min + 1;
            var plot = new Rectangle(r.X, r.Y, r.Width - 32, r.Height);
            using (var pen = new Pen(Color.FromArgb(65, Vei.Ion)) { DashPattern = new[] { 2f, 5f } })
                for (int i = 0; i < 3; i++) g.DrawLine(pen, plot.X, plot.Y + i * (plot.Height - 1) / 2, plot.Right, plot.Y + i * (plot.Height - 1) / 2);
            for (int i = 0; i < 3; i++)
                Vei.In(g, (max - i * (max - min) / 2).ToString("0", CultureInfo.CurrentCulture), Vei.F(7.5f), Vei.Dim, new Rectangle(plot.Right + 4, plot.Y + i * (plot.Height - 1) / 2 - 5, 28, 15));
            int n = Math.Min(v.Count, 48); var pts = new List<PointF>();
            for (int i = 0; i < n; i++) { double val = v[(int)((long)i * (v.Count - 1) / Math.Max(1, n - 1))]; pts.Add(new PointF(plot.X + (plot.Width - 1) * i / (float)(n - 1), plot.Bottom - 1 - (float)((plot.Height - 1) * Math.Max(0, Math.Min(1, (val - min) / (max - min)))))); }
            var area = new List<PointF>(pts) { new PointF(plot.Right, plot.Bottom), new PointF(plot.X, plot.Bottom) };
            using (var b = new LinearGradientBrush(new Rectangle(plot.X, plot.Y - 1, plot.Width, plot.Height + 2), Color.FromArgb(80, Vei.Ion), Color.FromArgb(0, Vei.Ion), 90f)) g.FillPolygon(b, area.ToArray());
            using (var pen = new Pen(Color.FromArgb(70, Vei.Ion), 5f) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts.ToArray());
            using (var pen = new Pen(Vei.IonHi, 1.6f) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts.ToArray());
            var last = pts[pts.Count - 1]; Vei.Glow(g, last.X, last.Y, 10, Vei.Ion, 120);
            using (var b = new SolidBrush(Vei.IonHi)) g.FillEllipse(b, last.X - 3, last.Y - 3, 6, 6);
        }

        static readonly long[] VeiCashSteps = { 1000, 5000, 10000, 20000 }; // la poche du jeu plafonne à 20 000 $ (le coffre bloquait la banque)
        static readonly string[] VeiCashNames = { "+1 k", "+5 k", "+10 k", "+20 k" };
        static readonly string[] VeiCarNames = { "Tempesta", "Itali RSX", "Emerus", "Furia", "Banshee", "Coquette", "'90 Elegy", "Dominator" }; // même ordre que CARS du mod

        // L'aile droite : le garage (un véhicule à la fois) et l'argent.
        void PaintGarageWing(Graphics g, Rectangle Rw)
        {
            int cashHeight = 176, gap = 12;
            int garageHeight = Math.Min(Rw.Height - cashHeight - gap, Math.Max(260, (int)(Rw.Width * 0.95f)));
            var garage = new Rectangle(Rw.X, Rw.Y, Rw.Width, garageHeight);
            var cash = new Rectangle(Rw.X, garage.Bottom + gap, Rw.Width, cashHeight);
            Vei.CardBox(g, garage, 8);
            Vei.CardBox(g, cash, 8);
            var st = GarageStatus(); bool ready = st != null && st.Length > 0 && st[0].Trim() == "pret=1";
            int x = Rw.X + 20, w = Rw.Width - 40, y = Rw.Y + 20;
            using (var b = new SolidBrush(Vei.Pink)) g.FillPolygon(b, new[] { new Point(x - 9, y - 4), new Point(x - 4, y - 4), new Point(x - 10, y + 16), new Point(x - 15, y + 16) });
            Vei.Txt(g, T("GARAGE", "GARAGE"), Vei.F(14f, title: true), Vei.Foam, x, y - 3);
            // ‹ 03 / 08 › : on passe d'un véhicule à l'autre.
            string cnt = (veiCar + 1).ToString("00") + " / 08";
            var fm = Vei.F(8f, mono: true); int cwid = Vei.W(g, cnt, fm);
            var nxt = new Rectangle(x + w - 18, y - 4, 22, 22); var prv = new Rectangle(nxt.X - cwid - 30, y - 4, 22, 22);
            Vei.Txt(g, "‹", Vei.F(10f, true), Over(prv) ? Vei.Ion : Vei.Dim, prv.X + 6, prv.Y + 1);
            Vei.Txt(g, cnt, fm, Vei.Foam, prv.Right + 4, y);
            Vei.Txt(g, "›", Vei.F(10f, true), Over(nxt) ? Vei.Ion : Vei.Dim, nxt.X + 6, nxt.Y + 1);
            Hit(prv, b => { veiCar = (veiCar + 7) % 8; }); Hit(nxt, b => { veiCar = (veiCar + 1) % 8; });
            int picH = Math.Max(80, garage.Height - 140);
            var pic = new Rectangle(Rw.X + 10, y + 22, Rw.Width - 20, picH);
            Vei.DrawPic(g, Vei.Pic("nights-garage.png"), pic, 14, 0.5f, 0.55f);
            using (var lb = new LinearGradientBrush(new Rectangle(pic.X, pic.Y - 1, pic.Width, pic.Height + 2), Color.Black, Color.Black, 90f))
            {
                lb.InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(150, Vei.Card), Color.FromArgb(0, Vei.Card), Color.FromArgb(0, Vei.Card), Color.FromArgb(220, Vei.Card) }, Positions = new[] { 0f, 0.22f, 0.7f, 1f } };
                using (var path = LeonidaArt.Rounded(pic, 14)) g.FillPath(lb, path);
            }
            y = pic.Bottom + 8;
            Vei.Txt(g, VeiCarNames[veiCar], Vei.F(15f, title: true), Vei.Foam, x, y);
            y += 34;
            for (int i = 0; i < 8; i++)
            {
                var d = new Rectangle(x + i * 22, y, 18, 3);
                using (var b = new SolidBrush(i == veiCar ? Vei.Ion : Color.FromArgb(50, Vei.Ion))) g.FillRectangle(b, d);
                if (i == veiCar) Vei.Glow(g, d.X + 9, d.Y + 1, 12, Vei.Ion, 90);
                int car = i; Hit(new Rectangle(d.X, d.Y - 8, 20, 18), b => { veiCar = car; });
            }
            y += 14;
            int bw = (w - 8) / 2;
            var go = new Rectangle(x, y, bw, 36); var heal = new Rectangle(x + bw + 8, y, bw, 36);
            if (ready) Vei.IonBtn(g, go, 10, Over(go)); else { Vei.Fill(g, go, 10, Color.FromArgb(30, Vei.Ion)); Vei.Outline(g, go, 10, Color.FromArgb(50, Vei.Ion)); }
            Vei.In(g, T("FAIRE VENIR", "BRING IT"), Vei.F(11f, title: true), ready ? Color.FromArgb(2, 22, 26) : Vei.Dim, new Rectangle(go.X, go.Y + 9, go.Width, 20), true);
            if (ready) Hit(go, b => GarageSend("car " + veiCar));
            Pill(g, heal, T("Soigner + armure", "Heal + armour"), false, () => GarageSend("heal\narmour"), ready);
            PaintCash(g, new Rectangle(x, cash.Y + 14, w, cash.Height - 28), st, ready);
        }

        // Le bloc Argent (aile du garage et page Garage).
        void PaintCash(Graphics g, Rectangle r, string[] st, bool ready)
        {
            bool can = ready && st.Any(l => l.Contains("argent=1"));
            using (var b = new SolidBrush(Vei.Pink)) g.FillPolygon(b, new[] { new Point(r.X - 9, r.Y - 4), new Point(r.X - 4, r.Y - 4), new Point(r.X - 10, r.Y + 16), new Point(r.X - 15, r.Y + 16) });
            Vei.Txt(g, T("ARGENT", "MONEY"), Vei.F(13f, title: true), Vei.Foam, r.X, r.Y - 3);
            // Soldes lus par le mod dans le jeu : « comptes=poche;banque;coffre ».
            string acc = st == null ? null : st.Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("comptes="));
            long[] m = acc == null ? null : acc.Substring(8).Split(';').Select(v => { long n; return long.TryParse(v, out n) ? n : -1; }).ToArray();
            string bal = m != null && m.Length == 3 && m.All(v => v >= 0) ? string.Format(CultureInfo.CurrentCulture, T("POCHE {0:N0} · BANQUE {1:N0} · COFFRE {2:N0}", "POCKET {0:N0} · BANK {1:N0} · STASH {2:N0}"), m[0], m[1], m[2]) : T("DANS LA PARTIE", "IN YOUR GAME");
            Vei.In(g, bal, Vei.F(7.8f, mono: true), Vei.Dim, new Rectangle(r.X + 80, r.Y, Math.Max(1, r.Width - 80), 18));
            string sum = "+ " + VeiCashSteps[veiCash].ToString("N0", CultureInfo.CurrentCulture) + " $";
            Vei.Txt(g, sum, Vei.F(18f, title: true), Vei.CoralHi, r.X, r.Y + 18);
            int cy = r.Y + 54, cwd = (r.Width - 18) / 4;
            for (int i = 0; i < 4; i++)
            {
                var c = new Rectangle(r.X + i * (cwd + 6), cy, cwd, 28); bool on = i == veiCash;
                if (on) { Vei.Fill(g, c, 8, Vei.Coral); Vei.Glow(g, c.X + c.Width / 2f, c.Y + 14, c.Width * 0.7f, Vei.Coral, 50); }
                else Vei.Outline(g, c, 8, Color.FromArgb(Over(c) ? 150 : 60, Vei.Ion));
                Vei.In(g, VeiCashNames[i], Vei.F(8.2f, on, mono: true), on ? Color.FromArgb(29, 10, 0) : Vei.Dim, new Rectangle(c.X, c.Y + 6, c.Width, 16), true);
                int k = i; Hit(c, b => { veiCash = k; });
            }
            var btn = new Rectangle(r.X, cy + 38, r.Width, 36);
            if (can)
            {
                Vei.Coral_(g, btn, 5, Over(btn));
                using (var b = new SolidBrush(Color.FromArgb(160, 2, 8, 13)))
                {
                    g.FillPolygon(b, new[] { new Point(btn.Right - 19, btn.Y), new Point(btn.Right - 16, btn.Y), new Point(btn.Right - 27, btn.Bottom), new Point(btn.Right - 30, btn.Bottom) });
                    g.FillPolygon(b, new[] { new Point(btn.Right - 11, btn.Y), new Point(btn.Right - 8, btn.Y), new Point(btn.Right - 19, btn.Bottom), new Point(btn.Right - 22, btn.Bottom) });
                }
                Vei.In(g, T("Créditer mon personnage", "Credit my character"), Vei.F(9.4f, true), Color.FromArgb(29, 10, 0), new Rectangle(btn.X, btn.Y + 9, btn.Width - 24, 20), true);
                Hit(btn, b => GarageSend("money " + VeiCashSteps[veiCash]));
            }
            else
            {
                Vei.Fill(g, btn, 10, Color.FromArgb(26, Vei.Coral)); Vei.Outline(g, btn, 10, Color.FromArgb(70, Vei.Coral));
                Vei.In(g, ready ? T("Argent : bientôt dans le mod", "Money: coming to the mod") : T("Créditer mon personnage", "Credit my character"), Vei.F(9.2f, true), Color.FromArgb(170, Vei.CoralHi), new Rectangle(btn.X, btn.Y + 9, btn.Width, 20), true);
            }
            if (btn.Bottom + 24 <= r.Bottom + 4)
            {
                string state = st == null ? T("Jeu fermé", "Game closed") : ready ? T("Mod prêt", "Mod ready") : T("En attente de votre partie", "Waiting for your save");
                Color sc = ready ? Vei.Ion : st == null ? Vei.Dim : Vei.Warn;
                using (var b = new SolidBrush(sc)) g.FillEllipse(b, r.X, btn.Bottom + 14, 6, 6);
                Vei.Txt(g, state, Vei.F(8.4f), sc, r.X + 12, btn.Bottom + 9);
            }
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
        int PageHead(Graphics g, Rectangle a, string eyebrow, string title, string btn, Action act, bool hot = false, int reserved = 0)
        {
            using (var b = new SolidBrush(Vei.Pink)) g.FillPolygon(b, new[] { new Point(a.X, a.Y + 2), new Point(a.X + 7, a.Y + 2), new Point(a.X - 2, a.Y + 48), new Point(a.X - 9, a.Y + 48) });
            int bw = btn == null ? 0 : PillW(g, btn) + 12;
            int textWidth = Math.Max(40, a.Width - 12 - (bw > 0 ? bw + 16 : 0) - reserved);
            Vei.In(g, eyebrow, Vei.F(21f, title: true), Vei.Foam, new Rectangle(a.X + 12, a.Y - 2, textWidth, 34));
            Vei.In(g, title, Vei.F(9.2f), Vei.Dim, new Rectangle(a.X + 12, a.Y + 37, textWidth, 20));
            if (btn != null) Pill(g, new Rectangle(a.Right - bw, a.Y + 12, bw, 40), btn, hot, act);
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
                if (mi < 2 && LarpGet("upscaler") != "default" && LarpGet("upscaler") != "off") { names.Add(VeiChange(new[] { "upscaler_mode", mode[mi + 1] })); res.Add(null); }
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
            Vei.Txt(g, "Leonida Nights · GitHub", Vei.F(8.8f, mono: true), Vei.Dim, c2.X + 226, c2.Bottom - 46);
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
        string[] VeiSubNames { get { return new[] { T("Image", "Picture"), T("Jeu et commandes", "Game and controls"), T("Moteur ", "Engine ") + (UseVodka ? "VODKA" : "LARP"), T("Sauvegardes et espace", "Saves and space"), T("Lanceur", "Launcher"), T("Rapports et vie privée", "Reports and privacy"), T("Profils et partage", "Profiles and sharing"),
            T("Qualité du jeu", "Game quality"), T("Ombres et lumière", "Shadows and light"), T("Textures et distances", "Textures and distances"), T("Eau, nature et effets", "Water, nature, effects"), T("Moteur avancé", "Advanced engine"), T("Clavier et souris", "Keyboard and mouse") }; } }
        // L'ordre du menu : d'abord l'image, puis la qualité fine, puis le jeu, le moteur et le lanceur.
        static readonly int[] VeiSubOrder = { 0, 7, 8, 9, 10, 11, 1, 12, 2, 3, 4, 5, 6 };

        bool VeiExpert { get { return ReadSetting("settings_expert") == "1"; } }
        VOpt Expert(VOpt option) { option.Expert = true; return option; }

        void PaintReglages(Graphics g, Rectangle a)
        {
            int y = PageHead(g, a, T("RÉGLAGES", "SETTINGS"), T("Tout régler, sans fouiller", "Everything set, no digging"), T("Réglages auto pour ce PC", "Auto settings for this PC"), LarpAutoConfigure);
            var expertRow = new Rectangle(a.X, y, a.Width, 52);
            Vei.CardBox(g, expertRow, 8);
            DrawOpt(g, Switch(T("Mode expert", "Expert mode"), T("Afficher les réglages techniques supplémentaires", "Show additional technical settings"), () => VeiExpert, on => {
                WriteSetting("settings_expert", on ? "1" : "0"); SaveSettings();
                if (!on && veiSub >= 7) veiSub = 0;
                veiScroll = 0; vei.Invalidate();
            }), new Rectangle(expertRow.X + 20, expertRow.Y, expertRow.Width - 40, expertRow.Height));
            y += 62;
            int menuW = 210, gap = 14;
            string[] names = VeiSubNames;
            int[] order = VeiExpert ? VeiSubOrder : new[] { 0, 1, 2, 3, 4, 5, 6 };
            if (!VeiExpert && veiSub >= 7) { veiSub = 0; veiScroll = 0; }
            int itemH = Math.Max(26, Math.Min(46, (a.Bottom - y) / order.Length));
            for (int k = 0; k < order.Length; k++)
            {
                int i = order[k];
                var r = new Rectangle(a.X, y + k * itemH, menuW, itemH - 4); bool on = i == veiSub;
                if (on) { Vei.Fill(g, r, 14, Color.FromArgb(150, Vei.CardHi)); Vei.Outline(g, r, 14, Vei.Line); } else if (Over(r)) Vei.Fill(g, r, 14, Color.FromArgb(18, 255, 255, 255));
                Vei.In(g, names[i], Vei.F(itemH < 38 ? 9.6f : 10.4f, on), on ? Vei.Foam : Vei.Dim, new Rectangle(r.X + 16, r.Y + (r.Height - 18) / 2, r.Width - 24, 22));
                int si = i; Hit(r, b => { veiSub = si; veiScroll = 0; });
            }
            var card = new Rectangle(a.X + menuW + gap, y, a.Width - menuW - gap, a.Bottom - y);
            Vei.CardBox(g, card, 22);
            var opts = VeiOpts(veiSub).Where(o => VeiExpert || !o.Expert).ToList();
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
            menu.Show(vei, vei.PixelPoint(at));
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
                Switch(T("Envoi automatique après chaque partie", "Automatic sending after each game"), T("Matériel, réglages, FPS et erreurs du lanceur. Votre nom et vos dossiers personnels sont masqués", "Hardware, settings, FPS and launcher errors. Your name and personal folders are masked"), () => AutoReportOk, on => { WriteSetting("report_auto2", on ? "1" : "0"); SaveSettings(); if (on) SendReport("hardware", "", true, false); }),
                Expert(Switch(T("Joindre les journaux complets", "Attach the full logs"), T("Plus lourd, utile aux développeurs", "Heavier, useful to developers"), () => SessionLogsOn, on => { WriteSetting("share_logs", on ? "1" : "0"); WriteSetting("share_logs_v", "3"); SaveSettings(); })),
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
                l.Add(Expert(LSel(T("Budget de streaming", "Streaming budget"), T("Défaut conseillé sous 10 Go de mémoire carte", "Default advised under 10 GB of card memory"), "stream_budget", new[] { "default", "2000", "2500", "3000" }, new[] { T("Automatique", "Automatic"), "2000 Mo", "2500 Mo", "3000 Mo" })));
                string scr = LarpScreenSize();
                var sizes = new List<string> { "" }; var sl = new List<string> { T("Celle du jeu", "The game's own") };
                if (scr.Length > 0) { sizes.Add(scr); sl.Add(T("Taille de mon écran, ", "My screen size, ") + scr); }
                foreach (var s in new[] { "1280x720", "1920x1080", "2560x1440", "3840x2160" }) if (!sizes.Contains(s)) { sizes.Add(s); sl.Add(s); }
                l.Add(new VOpt { Kind = "sel", Title = T("Taille de sortie", "Output size"), Desc = T("Évite de calculer des pixels inutiles", "Avoids rendering needless pixels"), Labels = sl.ToArray(), Cur = () => Math.Max(0, sizes.IndexOf(ReadSetting("larp_resolution") ?? "")), Pick = i => { WriteSetting("larp_resolution", sizes[i]); SaveSettings(); } });
                l.Add(Expert(Button(T("Taille de sortie : tout recalculer", "Output size: recompute"), T("Remet la taille de mon écran et prévient si le jeu la dépasse", "Sets my screen size and warns if the game goes beyond"), T("Mon écran", "My screen"), () => { if (scr.Length > 0) { WriteSetting("larp_resolution", scr); SaveSettings(); } })));
            }
            else if (sub == 1)
            {
                l.Add(new VOpt { Kind = "seg", Title = T("Console émulée", "Emulated console"), Desc = T("Series X demande 12 Go de carte et 16 Go de RAM", "Series X needs 12 GB of card and 16 GB of RAM"), Labels = new[] { "Series S", "Series X" }, Cur = () => LarpGet("console") == "x" ? 1 : 0, Pick = i => VeiSetLarp("console", i == 1 ? "x" : "s") });
                l.Add(LSeg(T("Mode de contrôle", "Control mode"), T("Manette ou clavier-souris", "Controller or keyboard-mouse"), "controls", new[] { "auto", "pad", "mnk" }, new[] { "Auto", T("Manette", "Controller"), T("Clavier-souris", "Keyboard-mouse") }));
                l.Add(LSeg(T("Boutons affichés", "Buttons shown"), T("Les icônes montrées dans les menus du jeu", "The icons shown in the game's menus"), "prompts", new[] { "auto", "playstation", "xbox", "keys" }, new[] { "Auto", "PlayStation", "Xbox", T("Clavier", "Keyboard") }));
                l.Add(LSeg(T("Gâchettes DualSense", "DualSense triggers"), T("Retour de force des gâchettes de la manette PlayStation", "Force feedback of the PlayStation controller triggers"), "ds_triggers", new[] { "auto", "1", "0" }, new[] { "Auto", T("Oui", "On"), T("Non", "Off") }));
                l.Add(PathOpt(T("Dossier du jeu", "Game folder"), T("Là où se trouve game_scarlett_master.exe", "Where game_scarlett_master.exe is"), () => gameBox.Text.Trim().Length > 0 ? gameBox.Text.Trim() : T("à choisir", "choose it"), T("Changer", "Change"), () => { using (var dlg = new FolderBrowserDialog { Description = T("Choisis le dossier qui contient game_scarlett_master.exe", "Choose the folder that holds game_scarlett_master.exe") }) if (dlg.ShowDialog(this) == DialogResult.OK) { gameBox.Text = dlg.SelectedPath; SaveSettings(); Refresh2(); } }));
                l.Add(Switch(T("Touches PlayStation pour la manette", "PlayStation buttons for the gamepad"), T("Dans le lanceur, affiche croix, rond, carré, triangle au lieu de A, B, X, Y", "In the launcher, show cross, circle, square, triangle instead of A, B, X, Y"), () => ReadSetting("pad_style") == "playstation", on => { WriteSetting("pad_style", on ? "playstation" : "xbox"); SaveSettings(); }));
                l.Add(Switch(T("Lancer le jeu à l'ouverture du lanceur", "Start the game when the launcher opens"), T("Compte à rebours de 6 secondes, une touche l'annule", "6-second countdown, any key cancels it"), () => ReadSetting("larp_autoplay") == "1", on => { WriteSetting("larp_autoplay", on ? "1" : "0"); SaveSettings(); }));
                l.Add(Switch(T("Jauges dans le jeu", "In-game gauges"), T("FPS, mémoire carte et processeur en surimpression", "FPS, card memory and CPU as an overlay"), OverlayOn, on => { if (on != OverlayOn()) OverlayToggle(); }));
                l.Add(Button(T("Touche du menu en jeu", "In-game menu key"), T("Ouvre le garage (véhicules, argent, soins) dans le jeu : ", "Opens the garage (vehicles, money, healing) in the game: ") + MenuKeys[MenuKeyIndex()], T("Choisir", "Choose"), MenuKeyAsk));
                l.Add(Button(T("Garage (F7)", "Garage (F7)"), T("Faire apparaître un véhicule, se soigner, la police, la météo", "Spawn a vehicle, heal, the police, the weather"), T("Ouvrir", "Open"), MoneyMenu));
                l.Add(Button(T("Assistant de premier lancement", "First-start assistant"), T("Propose les réglages de cette machine étape par étape", "Offers this machine's settings step by step"), T("Lancer", "Start"), LarpWizard));
                l.Add(Button(T("Réglages auto pour ce PC", "Auto settings for this PC"), T("Les meilleurs réglages selon la carte, la mémoire et la RAM", "The best settings for the card, memory and RAM"), T("Régler", "Set"), LarpAutoConfigure, true));
            }
            else if (sub == 2)
            {
                if (!hasNvidia) l.Add(Switch("Pocket-iOS", T("Un iPhone virtuel iOS 27 dans le téléphone 3D du jeu (par FaZeBuns) : le jeu démarre avec son moteur et l'iPhone, sans Garage", "A virtual iOS 27 iPhone in the game's 3D phone (by FaZeBuns): the game starts with its engine and the iPhone, without the Garage"), () => PocketOn, on => { if (on && !PocketInstalled) PocketInstall(); else { WriteSetting("pocket_ios", on ? "1" : "0"); SaveSettings(); } }));
                if (VodkaRdnaPossible && UseLarp) l.Add(Switch("VODKA", T("Validé sur Radeon par Leonida Nights (support encore expérimental côté VODKA), +20 à +40 % de FPS sur RX 6600. Shaders à refaire (25 min), retour en un clic", "Validated on Radeon by Leonida Nights (support still experimental on the VODKA side), +20 to +40 % FPS on an RX 6600. Shaders rebuilt (25 min), one click back"), () => UseVodka, on => VodkaUse(on)));
                l.Add(Switch(T("HDR (ReShade + hdr-larp)", "HDR (ReShade + hdr-larp)"), T("Écran HDR requis : tout est téléchargé et vérifié, retrait en un clic (expérimental)", "HDR display required: all downloaded and verified, one click to remove (experimental)"), () => HdrInstalled, on => { if (on) HdrInstall(); else HdrRemove(); }));
                l.Add(Button(T("Version de ", "Version of ") + LarpName, (LarpInstalledTag().Length > 0 ? T("Installée : ", "Installed: ") + LarpInstalledTag() : T("Pas installé", "Not installed")) + (larpNewTag != null ? T(" · disponible : ", " · available: ") + larpNewTag : ""), larpNewTag != null || !LarpInstalled ? T("Mettre à jour", "Update") : T("Réinstaller", "Reinstall"), LarpInstall, larpNewTag != null || !LarpInstalled));
                l.Add(Button(T("Revenir à la version précédente", "Go back to the previous version"), LarpKeptTag().Length > 0 ? string.Format(T("La {0} est gardée de côté à chaque mise à jour", "{0} is kept aside at each update"), LarpKeptTag()) : T("Une copie est gardée à chaque mise à jour", "A copy is kept at each update"), T("Revenir", "Go back"), LarpRestorePrevious));
                l.Add(Button(T("Dernier diagnostic de démarrage", "Last start-up diagnostic"), T("Pourquoi le jeu s'est arrêté au lancement (fichier local, rien n'est envoyé)", "Why the game stopped at launch (local file, nothing is sent)"), T("Ouvrir", "Open"), LarpLaunchFileOpen));
                l.Add(Button(T("Vérifier l'installation", "Check the install"), T("Fichiers du moteur, dossier du jeu, cache des shaders", "Engine files, game folder, shader cache"), T("Vérifier", "Check"), LarpVerify));
                l.Add(Button(T("Vérifier les DLL nécessaires", "Check the required DLLs"), T("Visual C++, Agility, DLSS sur GeForce", "Visual C++, Agility, DLSS on GeForce"), T("Vérifier", "Check"), LarpDllCheck));
                l.Add(Button(T("Préparer les pipelines", "Prepare the pipelines"), T("Lance le jeu et prévient quand tout est construit", "Starts the game and warns when everything is built"), T("Préparer", "Prepare"), LarpPrepareShadersAsk));
                l.Add(Button(T("Test de 2 minutes", "2-minute test"), T("Mesure la partie et propose des réglages", "Measures the game and suggests settings"), T("Mesurer", "Measure"), LarpTestStart));
                l.Add(Button(T("Chercher la cause des FPS bas", "Find why FPS are low"), T("Deux mesures, un verdict : carte ou processeur", "Two measures, one verdict: card or CPU"), T("Chercher", "Find"), LarpCauseStart));
                l.Add(Expert(Switch(T("Diagnostic GPU (DRED)", "GPU diagnostics (DRED)"), T("Aide les développeurs si la carte plante, un peu plus lent", "Helps developers if the card crashes, a bit slower"), () => LarpGet("dred") == "1", on => VeiSetLarp("dred", on ? "1" : "0"))));
                l.Add(Expert(PathOpt(T("Dossier du moteur", "Engine folder"), T("Cache et journaux inclus", "Cache and logs included"), () => LarpDir, T("Ouvrir", "Open"), () => OpenFolder(LarpDir))));
                l.Add(Expert(Button(T("Journaux du moteur", "Engine logs"), T("Les play-*.log de chaque partie", "The play-*.log of each game"), T("Ouvrir", "Open"), () => OpenFolder(LarpLogs))));
                l.Add(Expert(Button(T("Compilateur de shaders", "Shader compiler"), T("Vulkan SDK : glslc et DXC", "Vulkan SDK: glslc and DXC"), T("Installer", "Install"), ShaderInstall)));
            }
            else if (sub == 3)
            {
                l.Add(Button(T("Restaurer une copie", "Restore a backup"), T("Choisir une sauvegarde datée", "Pick a dated save"), T("Restaurer", "Restore"), RestoreBackup));
                l.Add(Button(T("Exporter en zip", "Export as zip"), T("Un fichier sur le Bureau", "A file on the Desktop"), T("Exporter", "Export"), ExportSave));
                l.Add(Button(T("Importer un zip", "Import a zip"), T("Remplace la sauvegarde actuelle après copie de sécurité", "Replaces the current save after a safety copy"), T("Importer", "Import"), ImportSave));
                l.Add(PathOpt(T("Dossier des copies", "Backups folder"), T("Une copie datée à chaque partie, jamais écrasée", "A dated copy for each game, never overwritten"), () => SaveBackups, T("Ouvrir", "Open"), () => OpenFolder(SaveBackups)));
                l.Add(PathOpt(T("Dossier des sauvegardes", "Saves folder"), T("Les sauvegardes du jeu", "The game's saves"), () => SavesDir, T("Ouvrir", "Open"), () => OpenFolder(SavesDir)));
                l.Add(new VOpt { Kind = "gauge", Title = T("Jeu", "Game"), Desc = VeiDiskText(gameBox.Text), Frac = () => VeiDiskUsed(gameBox.Text) });
                l.Add(new VOpt { Kind = "gauge", Title = T("Moteur et caches", "Engine and caches"), Desc = VeiDiskText(LarpDir), Frac = () => VeiDiskUsed(LarpDir) });
                l.Add(Expert(Button(T("Ouvrir le cache des shaders", "Open the shader cache"), T("Reconstruit tout seul au prochain lancement si vous le videz", "Rebuilds by itself at the next start if you empty it"), T("Ouvrir", "Open"), () => OpenFolder(Path.Combine(LarpDir, "cache")))));
                l.Add(Button(T("Supprimer les anciens caches", "Remove the old caches"), T("Shaders et pipelines des moteurs que vous n'utilisez plus (mandy, edupode, LARP ou VODKA…) : liste et taille avant de supprimer", "Shaders and pipelines of engines you no longer use (mandy, edupode, LARP or VODKA…): list and size before removing"), T("Nettoyer", "Clean"), CleanCaches));
            }
            else if (sub == 4)
            {
                l.Add(new VOpt { Kind = "seg", Title = T("Langue du lanceur", "Launcher language"), Desc = "", Labels = Languages().Select(x => x.Value).ToArray(), Cur = () => Math.Max(0, Languages().FindIndex(x => x.Key == Lang)), Pick = i => { string code = Languages()[i].Key; if (code == Lang) return; SetLanguage(code); SaveSettings(); RestartLauncher(); } });
                l.Add(Switch(T("Mises à jour automatiques du lanceur", "Automatic launcher updates"), T("Signées, vérifiées avant installation", "Signed, checked before install"), () => ReadSetting("autoupdate") != "0", on => { WriteSetting("autoupdate", on ? "1" : "0"); SaveSettings(); }));
                l.Add(Button(T("Chercher une mise à jour maintenant", "Check for an update now"), T("Version actuelle : ", "Current version: ") + Updater.Version, T("Chercher", "Check"), () => new System.Threading.Thread(() => CheckForUpdate(true)) { IsBackground = true }.Start()));
                if (File.Exists(PrevExe)) l.Add(Button(string.Format(T("Revenir à la version {0} du lanceur", "Go back to launcher version {0}"), ReadSetting("prev_version") ?? "?"), T("La précédente est gardée", "The previous one is kept"), T("Revenir", "Go back"), RollbackLauncher));
                l.Add(Switch(T("Télécommande par téléphone", "Phone remote"), T("Réseau local seulement, code secret dans l'adresse", "Local network only, secret code in the address"), () => RemoteLan, on => { if (on != RemoteLan) RemoteToggle(); }));
                l.Add(Button(T("Adresse de la télécommande", "Remote address"), T("Copie l'adresse à ouvrir sur le téléphone", "Copies the address to open on the phone"), T("Copier", "Copy"), () => { if (remoteListener != null) { try { Clipboard.SetText(RemoteAddress()); Log(T("Adresse copiée.", "Address copied.")); } catch (Exception) { } } else Log(T("Activez d'abord la télécommande.", "Turn the remote on first.")); }));
                l.Add(Button(T("Alimentation : performances maximales", "Power: best performance"), powerOk ? T("Déjà réglée", "Already set") : T("Windows bride le processeur : un clic pour corriger (un portable doit être branché)", "Windows throttles the CPU: one click to fix (a laptop must be plugged in)"), T("Corriger", "Fix"), () => { RunWait("powercfg", "/overlaysetactive ded574b5-45a0-4f42-8737-46345c09c238", false); Refresh2(); Log(BestPower() ? T("Alimentation en performances maximales.", "Power set to best performance.") : T("Windows a refusé le changement : réglage manuel dans Paramètres > Alimentation.", "Windows refused the change: set it by hand in Settings > Power.")); }, !powerOk));
                l.Add(Button(T("Régénérer le code de la télécommande", "Regenerate the remote code"), T("Les anciennes adresses ne marchent plus", "Old addresses stop working"), T("Régénérer", "Regenerate"), () => { RemoteRegenerate(); Log(T("Nouveau code : l'ancienne adresse ne marche plus.", "New code: the old address no longer works.")); }));
                l.Add(Expert(new VOpt { Kind = "seg", Title = T("Ventilation de la carte", "Card fan"), Desc = T("Courbe écrite dans la carte pendant la partie", "Curve written to the card during the game"), Labels = new[] { "Auto", T("Silencieux", "Quiet"), T("Équilibré", "Balanced"), "Perf.", "Max" }, Cur = () => Math.Max(0, Array.IndexOf(FanModes, fanMode)), Pick = i => FanSetMode(FanModes[i]) }));
                l.Add(Button(T("Fenêtre de ventilation", "Fan window"), T("Réglage fin et mesures", "Fine tuning and readings"), T("Ouvrir", "Open"), FanWindow));
                l.Add(Expert(Button(T("Logiciels utiles (winget)", "Useful software (winget)"), T("Installe ce qui manque en un clic", "Installs what is missing in one click"), T("Ouvrir", "Open"), WingetWindow)));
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
        string GarageDir { get { return Path.Combine(PocketReady ? PocketDir : LarpDir, "mods"); } }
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
            // Téléportation : six lieux notés sur place par le joueur, en bas de la grille.
            int placeH = 104, py = a.Bottom - placeH;
            var pc = new Rectangle(a.X, py, gridW, placeH); Vei.CardBox(g, pc, 20);
            Vei.Txt(g, T("Téléportation", "Teleport"), Vei.F(11f, true), Vei.Foam, pc.X + 18, pc.Y + 12);
            Vei.Txt(g, T("Allez sur un lieu en jeu, « Noter », puis « Aller » pour y revenir.", "Stand on a spot in game, \"Save\", then \"Go\" to come back."), Vei.F(8.6f), Vei.Dim, pc.X + 150, pc.Y + 15);
            var noted = new HashSet<string>();
            try { var lf = Path.Combine(GarageDir, "leonida-lieux.txt"); if (File.Exists(lf)) foreach (var l in File.ReadAllLines(lf)) { int eq = l.IndexOf('='); if (eq > 0) noted.Add(l.Substring(0, eq).Trim()); } } catch (Exception) { }
            int pw = (pc.Width - 24 - 5 * 8) / 6;
            for (int i = 0; i < 6; i++)
            {
                int slot = i; bool has = noted.Contains(i.ToString());
                int px = pc.X + 12 + i * (pw + 8);
                Vei.Txt(g, T("Lieu ", "Spot ") + (i + 1) + (has ? "" : T(" · vide", " · empty")), Vei.F(9f, true), has ? Vei.Foam : Vei.Dim, px + 4, pc.Y + 40);
                int bw = (pw - 6) / 2;
                Pill(g, new Rectangle(px, pc.Bottom - 40, bw, 30), T("Aller", "Go"), has, () => GarageSend("go " + slot), ready && has);
                Pill(g, new Rectangle(px + bw + 6, pc.Bottom - 40, bw, 30), T("Noter", "Save"), false, () => GarageSend("note " + slot), ready);
            }
            int cols = 4, rows = 2, cw = (gridW - (cols - 1) * gap) / cols, ch = (py - gap - y - gap) / rows;
            for (int i = 0; i < 8; i++)
            {
                var c = new Rectangle(a.X + (i % cols) * (cw + gap), y + (i / cols) * (ch + gap), cw, ch);
                bool over = Over(c);
                Vei.CardBox(g, c, 20, over, over && ready ? Vei.Coral : (Color?)null);
                var ph = new Rectangle(c.X + 10, c.Y + 10, c.Width - 20, Math.Max(40, c.Height - 104));
                Vei.DrawPic(g, Vei.Pic("nights-garage.png"), ph, 14, (i % 4) / 3f, i < 4 ? 0.45f : 0.6f);
                using (var b = new LinearGradientBrush(new Rectangle(ph.X, ph.Y - 1, ph.Width, ph.Height + 2), Color.FromArgb(0, Vei.Card), Color.FromArgb(210, Vei.Card), 90f)) using (var path = LeonidaArt.Rounded(ph, 14)) g.FillPath(b, path);
                Vei.Txt(g, (i + 1).ToString("00"), Vei.F(22f, title: true), Vei.Foam, ph.X + 12, ph.Bottom - 44);
                Vei.Txt(g, VeiCarNames[i], Vei.F(11f, true), Vei.Foam, c.X + 16, ph.Bottom + 12);
                var br = new Rectangle(c.X + 12, c.Bottom - 50, c.Width - 24, 38);
                int car = i;
                if (ready) { Vei.IonBtn(g, br, 10, over); Vei.In(g, T("Faire venir", "Bring it"), Vei.F(9.4f, true), Color.FromArgb(2, 22, 26), new Rectangle(br.X, br.Y + 10, br.Width, 20), true); Hit(br, b => GarageSend("car " + car)); }
                else Pill(g, br, T("Faire venir", "Bring it"), false, null, false);
            }

            // La colonne des coups de pouce.
            var side = new Rectangle(a.Right - sideW, y, sideW, a.Bottom - y);
            Vei.CardBox(g, side, 22);
            Vei.Txt(g, T("Coups de pouce", "Boosts"), Vei.F(13f, true), Vei.Foam, side.X + 22, side.Y + 20);
            Vei.Txt(g, T("Sur votre personnage, en direct", "On your character, live"), Vei.F(9f), Vei.Dim, side.X + 22, side.Y + 46);
            var acts = new[] {
                new[] { T("Soigner", "Heal"), T("Santé, armure et véhicule", "Health, armour and vehicle"), "heal\narmour", "sante" },
                new[] { T("Réparer le véhicule", "Repair the vehicle"), T("Celui où vous êtes", "The one you are in"), "repair", "check" },
                new[] { T("Une étoile en moins", "One star less"), T("Recherche de police", "Police search"), "wanted-", "chev" },
                new[] { T("Une étoile en plus", "One star more"), T("Recherche de police", "Police search"), "wanted+", "warn" },
                new[] { T("Météo suivante", "Next weather"), T("Change le temps qu'il fait", "Changes the weather"), "weather", "gauge" } };
            int cashH = 150, ay = side.Y + 76, ah = Math.Max(40, Math.Min(60, (side.Bottom - cashH - 16 - ay) / acts.Length));
            foreach (var act in acts)
            {
                var r = new Rectangle(side.X + 12, ay, side.Width - 24, ah - 6); bool over = ready && Over(r);
                if (over) Vei.Fill(g, r, 14, Color.FromArgb(30, 255, 255, 255));
                Vei.Icon(g, act[3], r.X + 24, r.Y + r.Height / 2, ready ? Vei.Ion : Vei.Dim, 20);
                Vei.Txt(g, act[0], Vei.F(10.4f, true), ready ? Vei.Foam : Vei.Dim, r.X + 48, r.Y + r.Height / 2 - 19);
                Vei.Txt(g, act[1], Vei.F(8.6f), Vei.Dim, r.X + 48, r.Y + r.Height / 2 + 1);
                string order = act[2];
                if (ready) Hit(r, b => GarageSend(order));
                ay += ah;
            }
            // L'argent, en bas de la colonne.
            using (var pen = new Pen(Color.FromArgb(30, Vei.Ion))) g.DrawLine(pen, side.X + 22, side.Bottom - cashH - 8, side.Right - 22, side.Bottom - cashH - 8);
            PaintCash(g, new Rectangle(side.X + 22, side.Bottom - cashH + 6, side.Width - 44, cashH - 20), st, ready);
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
            var actions = new[] {
                new KeyValuePair<string, Action>(T("Guide ReBAR", "ReBAR guide"), ShowRebarGuide),
                new KeyValuePair<string, Action>(T("Vérifier les DLL", "Check the DLLs"), LarpDllCheck),
                new KeyValuePair<string, Action>(T("Logiciels utiles", "Useful software"), WingetWindow),
                new KeyValuePair<string, Action>(T("Programmes lourds", "Heavy programs"), HeavyProgramsShow) };
            int available = c.Width - 44;
            bool wrapActions = actions.Sum(act => Math.Min(available, PillW(g, act.Key))) + (actions.Length - 1) * 10 > available;
            int ry = c.Y + 14, rh = Math.Max(26, Math.Min(44, (c.Height - (wrapActions ? 118 : 80)) / Math.Max(1, rows.Count)));
            for (int i = 0; i < rows.Count; i++)
            {
                if (i > 0) using (var pen = new Pen(Color.FromArgb(60, Vei.Line))) g.DrawLine(pen, c.X + 20, ry, c.Right - 20, ry);
                Vei.Txt(g, rows[i][0], Vei.F(9.4f), Vei.Dim, c.X + 22, ry + (rh - 16) / 2);
                bool rebarRow = rows[i][0] == "Resizable BAR";
                Color col = rebarRow ? (rebar || rebarBios ? Vei.Mint : RebarMissing() ? Vei.Warn : Vei.Foam) : Vei.Foam;
                int lw = 170; var vr = new Rectangle(c.X + 22 + lw, ry + (rh - 16) / 2, c.Width - 44 - lw, 18);
                Vei.RightIn(g, rows[i][1], Vei.F(9.6f, true), col, vr);
                ry += rh;
            }
            int bx = c.X + 22, by = c.Bottom - (wrapActions ? 100 : 56);
            foreach (var act in actions)
            {
                int bw = Math.Min(available, PillW(g, act.Key));
                if (bx > c.X + 22 && bx + bw > c.Right - 22) { bx = c.X + 22; by += 44; }
                Pill(g, new Rectangle(bx, by, bw, 38), act.Key, false, act.Value);
                bx += bw + 10;
            }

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
