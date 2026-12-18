// Leonida Nights : les jauges néon dans le jeu. Une petite fenêtre au-dessus du jeu, sans bordure, qui laisse passer les
// clics et ne prend jamais le focus, avec une jauge en anneau par mesure (carte, mémoire carte, processeur, mémoire du PC,
// FPS) et un petit texte pour la cacher. Une touche globale (F4 si rien ne l'utilise, sinon F6, F8 ou F12) l'affiche ou la
// cache. Les mesures sont celles des tuiles de l'accueil (LiveTiles.cs). Ça se voit sur une fenêtre du jeu sans bordure
// (le réglage du lanceur) ; un plein écran exclusif passerait devant.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    class OverlayHud : Form
    {
        const int WM_HOTKEY = 0x0312, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000, WS_EX_LAYERED = 0x80000;
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

        public LiveTile[] Tiles = new LiveTile[0];
        public string KeyName = "";                       // la touche qui cache, une fois prise
        public bool Wanted = false;
        public IntPtr GameWindow;                        // le choix du joueur (touche ou menu)
        static readonly Color[] Neon = { Color.FromArgb(0, 229, 255), Color.FromArgb(255, 60, 200), Color.FromArgb(150, 255, 60), Color.FromArgb(160, 110, 255), Color.FromArgb(255, 230, 60), Color.FromArgb(255, 140, 40) };
        public event Action Toggled;

        public OverlayHud()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(10, 8, 20); Opacity = 0.9; DoubleBuffered = true; Size = new Size(430, 120);
        }

        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED; return cp; } }
        protected override bool ShowWithoutActivation { get { return true; } }

        // Les touches que le jeu annonce dans ses raccourcis (bindings.ini) ne sont pas prises.
        public static string[] FreeKeys(string bindingsText)
        {
            var used = new System.Collections.Generic.HashSet<string>(Regex.Matches(bindingsText ?? "", @"\bF(\d{1,2})\b", RegexOptions.IgnoreCase).Cast<Match>().Select(m => "F" + m.Groups[1].Value));
            return new[] { "F4", "F6", "F8", "F12" }.Where(k => !used.Contains(k)).ToArray();
        }

        // Prend la première touche libre ; vide si aucune n'est disponible (déjà prises par un autre programme).
        public void ClaimKey(string bindingsText)
        {
            foreach (var k in FreeKeys(bindingsText))
                if (RegisterHotKey(Handle, 1, 0, (uint)(0x70 + int.Parse(k.Substring(1)) - 1))) { KeyName = k; return; }
            KeyName = "";
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == 1) { if (GameWindow == IntPtr.Zero || GetForegroundWindow() != GameWindow) return; Wanted = !Wanted; if (Toggled != null) Toggled(); return; }
            base.WndProc(ref m);
        }
        protected override void OnHandleDestroyed(EventArgs e) { try { UnregisterHotKey(Handle, 1); } catch (Exception) { } base.OnHandleDestroyed(e); }

        // Aligné au centre du bord supérieur de la fenêtre du jeu, jamais sur un autre écran.
        public bool Follow(IntPtr gameWindow)
        {
            RECT r;
            if (gameWindow == IntPtr.Zero || GetForegroundWindow() != gameWindow || !GetWindowRect(gameWindow, out r) || r.R - r.L < Width || r.B - r.T < Height + 32) return false;
            int x = r.L + (r.R - r.L - Width) / 2, y = r.T + 32;
            SetWindowPos(Handle, new IntPtr(-1), x, y, Width, Height, 0x0010 | 0x0040);
            return true;
        }

        static string ShortTitle(int i, string title) { return i == 1 ? "VRAM" : i == 3 ? "RAM" : title.ToUpperInvariant(); }

        static Pen NeonPen(Color c, float w, int alpha) { return new Pen(Color.FromArgb(alpha, c), w) { StartCap = LineCap.Round, EndCap = LineCap.Round }; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using (var path = new GraphicsPath())
            {
                var rc = new Rectangle(1, 1, Width - 3, Height - 3); int d = 22;
                path.AddArc(rc.X, rc.Y, d, d, 180, 90); path.AddArc(rc.Right - d, rc.Y, d, d, 270, 90); path.AddArc(rc.Right - d, rc.Bottom - d, d, d, 0, 90); path.AddArc(rc.X, rc.Bottom - d, d, d, 90, 90); path.CloseFigure();
                using (var pen = new Pen(Color.FromArgb(120, 0, 229, 255), 1.4f)) g.DrawPath(pen, path);
            }
            int n = Math.Max(1, Tiles.Length), cell = (Width - 20) / n;
            using (var small = new Font("Segoe UI", 7.6f)) using (var val = new Font("Segoe UI Semibold", 9.5f)) using (var sf = new StringFormat { Alignment = StringAlignment.Center })
            {
                for (int i = 0; i < Tiles.Length; i++)
                {
                    var t = Tiles[i]; var col = t.Fraction >= 0.9f && i != 4 ? Color.FromArgb(255, 70, 90) : Neon[i % Neon.Length]; // le FPS n'alerte jamais : plein = bien
                    int cx = 10 + i * cell + cell / 2; var ring = new Rectangle(cx - 25, 12, 50, 50);
                    using (var pen = new Pen(Color.FromArgb(40, 255, 255, 255), 4f)) g.DrawArc(pen, ring, 135, 270);
                    if (t.Fraction >= 0)
                    {
                        float sweep = Math.Max(2f, 270f * Math.Min(1f, t.Fraction));
                        using (var p = NeonPen(col, 11f, 26)) g.DrawArc(p, ring, 135, sweep);   // le halo, du plus large au plus fin
                        using (var p = NeonPen(col, 7f, 44)) g.DrawArc(p, ring, 135, sweep);
                        using (var p = NeonPen(col, 3.6f, 255)) g.DrawArc(p, ring, 135, sweep);
                    }
                    using (var b = new SolidBrush(t.Fraction < 0 ? Color.FromArgb(140, 150, 160) : Color.White)) g.DrawString(t.Value, val, b, new RectangleF(cx - 32, 29, 64, 18), sf);
                    using (var b = new SolidBrush(col)) g.DrawString(ShortTitle(i, t.Title), small, b, new RectangleF(cx - cell / 2f, 66, cell, 14), sf);
                }
                string hint = KeyName.Length > 0 ? KeyName + " : cacher les jauges" : "touche F4/F6/F8/F12 prise : cache depuis le menu Outils";
                using (var b = new SolidBrush(Color.FromArgb(150, 190, 200))) g.DrawString(hint, small, b, new RectangleF(0, 96, Width, 14), sf);
            }
        }
    }

    partial class LauncherForm
    {
        OverlayHud hud;

        // Appelé toutes les 2 secondes avec les tuiles : montre ou cache la fenêtre selon le jeu et le choix du joueur.
        void OverlayTick()
        {
            try
            {
                if (hud == null)
                {
                    hud = new OverlayHud { Tiles = new[] { tGpu, tVram, tCpu, tRam, tFps }, Wanted = false };
                    hud.Toggled += () => WriteSetting("overlay", hud.Wanted ? "1" : "0");
                    string bindings = ""; try { bindings = File.ReadAllText(Path.Combine(LarpDir, "bindings.ini")); } catch (Exception) { }
                    var h = hud.Handle; hud.ClaimKey(bindings);
                }
                hud.GameWindow = gameProc == null ? IntPtr.Zero : gameProc.MainWindowHandle;
                bool show = UseLarp && hud.Wanted && LarpGameUp() && hud.Follow(hud.GameWindow);
                if (show) { if (!hud.Visible) hud.Show(); hud.Invalidate(); }
                else if (hud.Visible) hud.Hide();
            }
            catch (Exception) { }
        }

        void OverlayToggle() { if (hud != null) { hud.Wanted = !hud.Wanted; WriteSetting("overlay", hud.Wanted ? "1" : "0"); } else WriteSetting("overlay", ReadSetting("overlay") == "0" ? "1" : "0"); OverlayTick(); }
        bool OverlayOn() { return hud != null ? hud.Wanted : ReadSetting("overlay") != "0"; }
    }
}
