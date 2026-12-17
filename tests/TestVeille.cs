using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Draw the launcher without showing a window or launching a game, then exercise the navigation.
class TestVeille
{
    static readonly BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    [DllImport("kernel32.dll")]
    static extern uint SetErrorMode(uint mode);
    [STAThread]
    static int Main(string[] args)
    {
        SetErrorMode(0x0001 | 0x0002 | 0x8000);
        try { Run(args); return 0; }
        catch (Exception ex) { Console.Error.WriteLine("Interface test failed: " + ex); return 1; }
    }
    static void Run(string[] args)
    {
        string root = AppDomain.CurrentDomain.BaseDirectory;
        string portable = Path.Combine(root, "portable.txt");
        string settings = Path.Combine(root, "donnees", "launcher.ini");
        byte[] oldPortable = File.Exists(portable) ? File.ReadAllBytes(portable) : null;
        byte[] oldSettings = File.Exists(settings) ? File.ReadAllBytes(settings) : null;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settings));
            File.WriteAllText(portable, "");
            File.WriteAllText(settings, "engine=larp\r\n");
            var assembly = Assembly.LoadFrom(args[0]);
            foreach (string resource in new[] { "nights-background.png", "nights-garage.png" })
                using (var stream = assembly.GetManifestResourceStream(resource))
                {
                    if (stream == null) throw new Exception("Missing image resource: " + resource);
                    using (var image = Image.FromStream(stream))
                        if (image.Width < 400 || image.Height < 200) throw new Exception("Image is too small: " + resource);
                }
            var theme = assembly.GetType("VIctoryLauncher.Theme");
            theme.GetMethod("Use", BindingFlags.Static | BindingFlags.Public).Invoke(null, new object[] { "leonida" });
            var type = assembly.GetType("VIctoryLauncher.LauncherForm");
            using (var form = (Form)Activator.CreateInstance(type))
            {
                var surface = (Control)type.GetField("vei", Instance).GetValue(form);
                if (surface == null) throw new Exception("LARP surface missing");
                type.GetField("veiHwAsked", Instance).SetValue(form, true);
                type.GetField("fanTried", Instance).SetValue(form, true);
                type.GetField("veiNews", Instance).SetValue(form, false);
                type.GetField("veiCommunityBusy", Instance).SetValue(form, true);
                var writeSetting = type.GetMethod("WriteSetting", Instance);
                var expert = type.GetProperty("VeiExpert", Instance);
                if ((bool)expert.GetValue(form, null)) throw new Exception("Expert mode should be off by default");
                var allOptions = (IList)type.GetMethod("VeiOpts", Instance).Invoke(form, new object[] { 0 });
                bool foundExpert = false, foundBasic = false;
                foreach (var option in allOptions)
                    if ((bool)option.GetType().GetField("Expert").GetValue(option)) foundExpert = true; else foundBasic = true;
                if (!foundExpert || !foundBasic) throw new Exception("Image settings must contain basic and expert options");
                writeSetting.Invoke(form, new object[] { "settings_expert", "1" });
                if (!(bool)expert.GetValue(form, null)) throw new Exception("Expert mode did not turn on");
                var paint = type.GetMethod("PaintVeille", Instance);
                using (var graph = new Bitmap(300, 72))
                {
                    using (var g = Graphics.FromImage(graph))
                    {
                        g.Clear(Color.Black);
                        type.GetMethod("VeiGlowSpark", Instance).Invoke(form, new object[] { g, new Rectangle(0, 0, 300, 72), new List<double> { 60, 60, 60, 60 } });
                    }
                    bool centered = false;
                    for (int y = 33; y <= 38; y++) if (graph.GetPixel(100, y).G > 150) centered = true;
                    if (!centered) throw new Exception("A steady 60 FPS graph was not centered on its scale");
                }
                writeSetting.Invoke(form, new object[] { "settings_expert", "0" });
                type.GetField("veiSub", Instance).SetValue(form, 8);
                using (var testImage = new Bitmap(1144, 681))
                using (var testGraphics = Graphics.FromImage(testImage))
                    type.GetMethod("PaintReglages", Instance).Invoke(form, new object[] { testGraphics, new Rectangle(220, 100, 900, 550) });
                if ((int)type.GetField("veiSub", Instance).GetValue(form) != 0) throw new Exception("Hidden expert category remained selected");
                writeSetting.Invoke(form, new object[] { "settings_expert", "1" });
                var hits = (IList)type.GetField("veiHits", Instance).GetValue(form);
                hits.Clear();
                using (var image = new Bitmap(1144, 681))
                using (var g = Graphics.FromImage(image))
                    type.GetMethod("PaintPlayState", Instance).Invoke(form, new object[] { g, new Rectangle(218, 126, 902, 507), true });
                bool stopVisible = false;
                foreach (var hit in hits)
                    if (((Rectangle)hit.GetType().GetField("R").GetValue(hit)).Contains(500, 600) || ((Rectangle)hit.GetType().GetField("R").GetValue(hit)).Contains(500, 570)) stopVisible = true;
                if (!stopVisible) throw new Exception("Stop action is missing from the running-game layout");
                foreach (var size in new[] { new Size(1200, 900), new Size(1144, 681) })
                {
                    form.ClientSize = size;
                    surface.Size = size;
                    for (int page = 0; page < 9; page++)
                    {
                        type.GetField("veiPage", Instance).SetValue(form, page);
                        int subCount = page == 4 ? 13 : 1;
                        for (int sub = 0; sub < subCount; sub++)
                        {
                            type.GetField("veiSub", Instance).SetValue(form, sub);
                            using (var bmp = new Bitmap(size.Width, size.Height))
                            using (var g = Graphics.FromImage(bmp)) paint.Invoke(form, new object[] { g, size });
                            if (size.Width == 1144 && page == 0)
                            {
                                var gpuField = type.GetField("gpuName", Instance);
                                string oldGpu = (string)gpuField.GetValue(form);
                                var banner = type.GetField("banner", Instance).GetValue(form);
                                var statesProperty = banner.GetType().GetProperty("States");
                                var oldStates = (int[])statesProperty.GetValue(banner, null);
                                try
                                {
                                    gpuField.SetValue(form, "NVIDIA GeForce RTX 5090 SUPER ULTRA LONG GRAPHICS CARD");
                                    statesProperty.SetValue(banner, new[] { 0, 1, 1, 1 }, null);
                                    using (var full = new Bitmap(size.Width, size.Height))
                                    using (var graphics = Graphics.FromImage(full)) paint.Invoke(form, new object[] { graphics, size });
                                    Rectangle warning = Rectangle.Empty;
                                    foreach (var hit in hits)
                                    {
                                        var r = (Rectangle)hit.GetType().GetField("R").GetValue(hit);
                                        if (r.Y == 24 && r.Height == 22 && r.X > 250 && r.Right < 700) { warning = r; break; }
                                    }
                                    if (warning.IsEmpty) throw new Exception("System warning is not reachable with a long GPU name");
                                    var click = (Action<Point, MouseButtons>)surface.GetType().GetField("Tap").GetValue(surface);
                                    click(new Point(warning.X + 2, warning.Y + 2), MouseButtons.Left);
                                    if ((int)type.GetField("veiPage", Instance).GetValue(form) != 4)
                                        throw new Exception("System warning does not open the relevant settings");
                                }
                                finally { gpuField.SetValue(form, oldGpu); statesProperty.SetValue(banner, oldStates, null); }
                            }
                            if (size.Width == 1144 && page == 6)
                            {
                                var hardware = Activator.CreateInstance(type.GetNestedType("HardwareInfo", BindingFlags.NonPublic), true);
                                type.GetField("veiHw", Instance).SetValue(form, hardware);
                                using (var full = new Bitmap(size.Width, size.Height))
                                using (var graphics = Graphics.FromImage(full)) paint.Invoke(form, new object[] { graphics, size });
                                int areaWidth = size.Width - 242;
                                int cardRight = 218 + areaWidth - Math.Min(420, (areaWidth - 14) / 2) - 14;
                                int bottom = size.Height - 48, actionCount = 0;
                                foreach (var hit in hits)
                                {
                                    var r = (Rectangle)hit.GetType().GetField("R").GetValue(hit);
                                    if (r.X >= 218 && r.Right <= cardRight && r.Y >= bottom - 104 && r.Bottom <= bottom) actionCount++;
                                }
                                if (actionCount != 4) throw new Exception("A hardware action is hidden at minimum size");
                                type.GetField("veiHw", Instance).SetValue(form, null);
                            }
                        }
                    }
                }
                var rail = (int[])type.GetProperty("VeiRail", Instance).GetValue(form, null);
                var tap = (Action<Point, MouseButtons>)surface.GetType().GetField("Tap").GetValue(surface);
                int height = Math.Min(surface.Height - 204, rail.Length * 44 + 20);
                int row = Math.Min(44, (height - 16) / rail.Length);
                for (int i = 0; i < rail.Length; i++)
                {
                    using (var bmp = new Bitmap(surface.Width, surface.Height))
                    using (var g = Graphics.FromImage(bmp)) paint.Invoke(form, new object[] { g, surface.Size });
                    tap(new Point(40, 164 + i * row + row / 2), MouseButtons.Left);
                    if ((int)type.GetField("veiPage", Instance).GetValue(form) != rail[i])
                        throw new Exception("Navigation failed for page " + rail[i]);
                }
                form.ClientSize = new Size(1672, 941);
                surface.Size = form.ClientSize;
                form.CreateControl();
                surface.CreateControl();
                type.GetField("veiPage", Instance).SetValue(form, 0);
                using (var bmp = new Bitmap(surface.Width, surface.Height))
                    surface.DrawToBitmap(bmp, new Rectangle(Point.Empty, surface.Size));
                if ((float)surface.GetType().GetProperty("LayoutScale", Instance).GetValue(surface, null) <= 1f)
                    throw new Exception("Large-window scaling was not enabled");
                var logicalSize = (Size)surface.GetType().GetProperty("LayoutSize", Instance).GetValue(surface, null);
                foreach (var point in new[] { new Point(40, 164), new Point(600, 400), new Point(logicalSize.Width - 30, logicalSize.Height - 40) })
                {
                    var scaled = (Point)surface.GetType().GetMethod("PixelPoint").Invoke(surface, new object[] { point });
                    var roundTrip = (Point)surface.GetType().GetMethod("LayoutPoint", Instance).Invoke(surface, new object[] { scaled });
                    if (Math.Abs(roundTrip.X - point.X) > 1 || Math.Abs(roundTrip.Y - point.Y) > 1)
                        throw new Exception("Scaled menu or pointer coordinates drifted");
                }
                int logicalHeight = Math.Min(logicalSize.Height - 204, rail.Length * 44 + 20);
                int logicalRow = Math.Min(44, (logicalHeight - 16) / rail.Length);
                for (int i = 0; i < rail.Length; i++)
                {
                    using (var bmp = new Bitmap(surface.Width, surface.Height))
                        surface.DrawToBitmap(bmp, new Rectangle(Point.Empty, surface.Size));
                    var logicalPoint = new Point(40, 164 + i * logicalRow + logicalRow / 2);
                    var pixel = (Point)surface.GetType().GetMethod("PixelPoint").Invoke(surface, new object[] { logicalPoint });
                    if (pixel.Y >= surface.Height - 36) throw new Exception("Scaled navigation is outside the viewport");
                    surface.GetType().GetMethod("OnMouseUp", Instance).Invoke(surface, new object[] { new MouseEventArgs(MouseButtons.Left, 1, pixel.X, pixel.Y, 0) });
                    if ((int)type.GetField("veiPage", Instance).GetValue(form) != rail[i])
                        throw new Exception("Scaled navigation click missed page " + rail[i]);
                }
                type.GetField("veiPage", Instance).SetValue(form, 0);
                using (var bmp = new Bitmap(surface.Width, surface.Height))
                    surface.DrawToBitmap(bmp, new Rectangle(Point.Empty, surface.Size));
                int oldCar = (int)type.GetField("veiCar", Instance).GetValue(form);
                var nextCar = (Point)surface.GetType().GetMethod("PixelPoint").Invoke(surface, new object[] { new Point(logicalSize.Width - 48, 155) });
                surface.GetType().GetMethod("OnMouseUp", Instance).Invoke(surface, new object[] { new MouseEventArgs(MouseButtons.Left, 1, nextCar.X, nextCar.Y, 0) });
                if ((int)type.GetField("veiCar", Instance).GetValue(form) != (oldCar + 1) % 8)
                    throw new Exception("Scaled garage carousel click missed its target");
                using (var bmp = new Bitmap(surface.Width, surface.Height))
                    surface.DrawToBitmap(bmp, new Rectangle(Point.Empty, surface.Size));
                var money = (Point)surface.GetType().GetMethod("PixelPoint").Invoke(surface, new object[] { new Point(logicalSize.Width - 150, 528) });
                surface.GetType().GetMethod("OnMouseUp", Instance).Invoke(surface, new object[] { new MouseEventArgs(MouseButtons.Left, 1, money.X, money.Y, 0) });
                if ((int)type.GetField("veiCash", Instance).GetValue(form) != 2)
                    throw new Exception("Scaled money selection click missed its target");
            }
            foreach (string engine in new[] { "mandy", "vamd", "edupode" })
            {
                File.WriteAllText(settings, "engine=" + engine + "\r\n");
                using (var form = (Form)Activator.CreateInstance(type))
                {
                    if ((string)type.GetProperty("EngineChoice", Instance).GetValue(form, null) != engine)
                        throw new Exception("Wrong engine selected: " + engine);
                    var nav = (IList)type.GetField("nav", Instance).GetValue(form);
                    int page = (int)type.GetField("shownPage", Instance).GetValue(form);
                    if (nav.Count != 16) throw new Exception("Legacy navigation is missing: " + engine);
                    for (int i = 0; i < nav.Count; i++)
                    {
                        bool active = (bool)nav[i].GetType().GetProperty("Active").GetValue(nav[i], null);
                        if (active != (i % 8 == page || (page == 8 && i % 8 == 0)))
                            throw new Exception("Incorrect navigation selection: " + engine);
                    }
                    form.ClientSize = new Size(1200, 900);
                    form.CreateControl();
                    var top = (Control)type.GetField("leoTop", Instance).GetValue(form);
                    var play = (Control)type.GetField("leoPlay", Instance).GetValue(form);
                    top.Size = new Size(1200, 96);
                    play.Size = new Size(984, 804);
                    using (var bmp = new Bitmap(1200, 900))
                    using (var g = Graphics.FromImage(bmp))
                    {
                        type.GetMethod("PaintLeoTop", Instance).Invoke(form, new object[] { g });
                        type.GetMethod("PaintLeoPlay", Instance).Invoke(form, new object[] { g });
                    }
                }
            }
            Console.WriteLine("PASS all pages render at two sizes and navigation reaches every category");
            Console.WriteLine("PASS alternative engines render and retain the correct navigation selection");
        }
        finally
        {
            Restore(portable, oldPortable);
            Restore(settings, oldSettings);
        }
    }
    static void Restore(string path, byte[] original)
    {
        if (original == null) { if (File.Exists(path)) File.Delete(path); }
        else File.WriteAllBytes(path, original);
    }
}
