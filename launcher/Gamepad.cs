// Manette dans le lanceur : XInput (xinput1_4.dll, fourni par Windows), lue seulement quand le lanceur est la fenêtre active et qu'aucune
// partie n'est en cours (jamais de boutons volés au jeu). LB/RB changent de page, haut/bas font défiler, A valide (Jouer), B revient.
// Les touches de la manette s'affichent en bas du rail quand une manette est branchée : Xbox, ou PlayStation si le réglage « Touches PlayStation »
// choisi dans Réglages (XInput ne dit pas la marque de la manette).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    static class XPad
    {
        [StructLayout(LayoutKind.Sequential)] struct XINPUT_GAMEPAD { public ushort wButtons; public byte bLeftTrigger, bRightTrigger; public short sThumbLX, sThumbLY, sThumbRX, sThumbRY; }
        [StructLayout(LayoutKind.Sequential)] struct XINPUT_STATE { public uint dwPacketNumber; public XINPUT_GAMEPAD Gamepad; }
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32), DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint index, out XINPUT_STATE state);

        internal const ushort Up = 0x1, Down = 0x2, Left = 0x4, Right = 0x8, LB = 0x100, RB = 0x200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;
        static bool broken;

        // Faux si aucune manette (ou pas de XInput) ; le bâton gauche compte comme une croix directionnelle.
        internal static bool Poll(out ushort mask)
        {
            mask = 0;
            if (broken) return false;
            try
            {
                for (uint i = 0; i < 4; i++)
                {
                    XINPUT_STATE s;
                    if (XInputGetState(i, out s) != 0) continue;
                    mask = Combine(s.Gamepad.wButtons, s.Gamepad.sThumbLX, s.Gamepad.sThumbLY);
                    return true;
                }
            }
            catch (DllNotFoundException) { broken = true; }
            catch (EntryPointNotFoundException) { broken = true; }
            return false;
        }

        internal static ushort Combine(ushort buttons, short lx, short ly)
        {
            int m = buttons;
            if (ly > 16000) m |= Up; else if (ly < -16000) m |= Down;
            if (lx > 16000) m |= Right; else if (lx < -16000) m |= Left;
            return (ushort)m;
        }

        // Les boutons tout juste enfoncés entre deux lectures.
        internal static List<ushort> Edges(ushort previous, ushort now)
        {
            var list = new List<ushort>();
            for (int bit = 0; bit < 16; bit++) { ushort b = (ushort)(1 << bit); if ((now & b) != 0 && (previous & b) == 0) list.Add(b); }
            return list;
        }
    }

    partial class LauncherForm
    {
        Timer padTimer; ushort padPrev = 0xFFFF; bool padConnected, padDemo; DateTime padNextProbe = DateTime.MinValue;

        void StartPad()
        {
            padDemo = Array.IndexOf(Environment.GetCommandLineArgs(), "--pad-demo") >= 0;
            if (padDemo) padConnected = true;
            padTimer = new Timer { Interval = 100 };
            padTimer.Tick += (s, e) => { try { PadTick(); } catch (Exception ex) { Log("manette : " + ex.Message); } };
            padTimer.Start();
        }

        void PadTick()
        {
            if (padDemo) return;
            var web = webView as Microsoft.Web.WebView2.WinForms.WebView2;
            bool webActive = web != null && web.Visible && web.CoreWebView2 != null;
            if (!webActive && (vei == null || !vei.Visible)) return;
            if (State() != GameState.None) { padPrev = 0xFFFF; return; } // pendant la partie : rien lu, et rien ne part au retour
            if (!padConnected && DateTime.Now < padNextProbe) return;
            ushort mask; bool on = XPad.Poll(out mask);
            if (on != padConnected) { padConnected = on; if (vei != null) vei.Invalidate(); }
            if (!on) { padNextProbe = DateTime.Now.AddSeconds(3); padPrev = 0xFFFF; return; }
            if (Form.ActiveForm != this) { padPrev = mask; return; }
            if (webActive)
            {
                foreach (ushort b in XPad.Edges(padPrev, mask))
                {
                    string key = b == XPad.A ? "accept" : b == XPad.B ? "back" : b == XPad.X ? "play" : b == XPad.Y ? "search" : b == XPad.LB ? "previous" : b == XPad.RB ? "next" : b == XPad.Up ? "up" : b == XPad.Down ? "down" : b == XPad.Left ? "left" : b == XPad.Right ? "right" : null;
                    if (key != null) web.CoreWebView2.ExecuteScriptAsync("window.leonidaPad('" + key + "')");
                }
                padPrev = mask; return;
            }
            foreach (ushort b in XPad.Edges(padPrev, mask)) PadPress(b);
            if (!veiNews && (mask & (XPad.Up | XPad.Down)) != 0 && (mask & (XPad.Up | XPad.Down)) != (XPad.Up | XPad.Down))
            { veiScroll = Math.Max(0, Math.Min(veiMaxScroll, veiScroll + ((mask & XPad.Down) != 0 ? 48 : -48))); vei.Invalidate(); }
            padPrev = mask;
        }

        internal void PadPress(ushort button)
        {
            if (button == XPad.A) VeiKey(Keys.Enter);
            else if (button == XPad.B) { if (veiNews || veiPage != 0) VeiKey(Keys.Escape); } // sur l'accueil, B ne ferme jamais le lanceur
            else if ((button == XPad.LB || button == XPad.RB) && !veiNews)
            {
                int n = VeiRail.Length, at = Math.Max(0, Array.IndexOf(VeiRail, veiPage));
                VeiGo(VeiRail[(at + (button == XPad.RB ? 1 : n - 1)) % n]);
            }
        }

        bool PadPlayStation { get { return ReadSetting("pad_style") == "playstation"; } } // Xbox par défaut : XInput ne dit pas la marque de la manette

        // Une touche de manette dessinée : Xbox (A, B, X, Y en couleur) ou PlayStation (croix, rond, carré, triangle) ; LB/RB deviennent L1/R1.
        void PadGlyph(Graphics g, ushort button, int cx, int cy, bool ps)
        {
            var oldSmooth = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            if (button == XPad.LB || button == XPad.RB)
            {
                string t = ps ? (button == XPad.LB ? "L1" : "R1") : (button == XPad.LB ? "LB" : "RB");
                var r = new Rectangle(cx - 11, cy - 7, 22, 14);
                Vei.Fill(g, r, 4, Color.FromArgb(150, 160, 190, 200));
                Vei.In(g, t, Vei.F(7f, true), Color.FromArgb(5, 18, 24), r, true);
            }
            else if (!ps)
            {
                Color c = button == XPad.A ? Color.FromArgb(104, 196, 74) : button == XPad.B ? Color.FromArgb(226, 72, 72) : button == XPad.X ? Color.FromArgb(70, 136, 232) : Color.FromArgb(240, 196, 48);
                using (var b = new SolidBrush(c)) g.FillEllipse(b, cx - 8, cy - 8, 16, 16);
                string t = button == XPad.A ? "A" : button == XPad.B ? "B" : button == XPad.X ? "X" : "Y";
                Vei.In(g, t, Vei.F(7.5f, true), Color.FromArgb(10, 20, 24), new Rectangle(cx - 8, cy - 8, 16, 16), true);
            }
            else
            {
                Color c = button == XPad.A ? Color.FromArgb(110, 160, 255) : button == XPad.B ? Color.FromArgb(255, 100, 110) : button == XPad.X ? Color.FromArgb(255, 150, 200) : Color.FromArgb(110, 220, 150);
                using (var pen = new Pen(c, 2f))
                {
                    if (button == XPad.A) { g.DrawLine(pen, cx - 5, cy - 5, cx + 5, cy + 5); g.DrawLine(pen, cx + 5, cy - 5, cx - 5, cy + 5); }
                    else if (button == XPad.B) g.DrawEllipse(pen, cx - 5, cy - 5, 10, 10);
                    else if (button == XPad.X) g.DrawRectangle(pen, cx - 5, cy - 5, 10, 10);
                    else g.DrawPolygon(pen, new[] { new Point(cx, cy - 6), new Point(cx + 6, cy + 5), new Point(cx - 6, cy + 5) });
                }
            }
            g.SmoothingMode = oldSmooth;
        }

        // Sous le rail : LB/RB pour changer de page, A pour jouer, B pour revenir.
        void PaintPadHints(Graphics g, int x, int y)
        {
            bool ps = PadPlayStation;
            var rows = new[] {
                new { b = XPad.LB, b2 = XPad.RB, t = T("Changer de page", "Change page") },
                new { b = XPad.A, b2 = (ushort)0, t = veiPage == 0 ? T("Jouer", "Play") : T("Valider", "Confirm") },
                new { b = XPad.B, b2 = (ushort)0, t = T("Retour", "Back") } };
            int yy = y;
            foreach (var r in rows)
            {
                PadGlyph(g, r.b, x + 13, yy + 8, ps);
                int tx = x + 32;
                if (r.b2 != 0) { PadGlyph(g, r.b2, x + 40, yy + 8, ps); tx = x + 58; }
                Vei.Txt(g, r.t, Vei.F(8.4f, mono: true), Vei.Dim, tx, yy + 1);
                yy += 20;
            }
        }
    }
}
