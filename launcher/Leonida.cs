// Notre lanceur, thème « Leonida » : la police des grands titres (le reste est dans LeonidaShell.cs).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace VIctoryLauncher
{
    static class Leonida
    {


        // Les grands titres : capitales condensées, penchées (Bahnschrift, livrée avec Windows 10 et 11).
        static readonly string display = new[] { "Bahnschrift SemiBold Condensed", "Bahnschrift Condensed", "Bahnschrift" }
            .FirstOrDefault(n => FontFamily.Families.Any(f => f.Name == n));
        public static Font Display(float pt)
        {
            return display != null ? new Font(display, pt, FontStyle.Bold | FontStyle.Italic) : new Font("Segoe UI Black", pt, FontStyle.Italic);
        }
    }
}
