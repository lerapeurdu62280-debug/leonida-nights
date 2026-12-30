using System;
using System.Collections;
using System.IO;
using System.Reflection;
// Les lectures de Extras.cs : journal d'une partie, rapport d'un joueur, nom de carte. Aucun jeu lancé.
class TestExtras {
 static BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
 static void Check(bool ok, string why) { if (!ok) throw new Exception(why); Console.WriteLine("PASS " + why); }
 static object Field(object o, string n) { return o.GetType().GetField(n, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(o); }
 static void Main(string[] args) {
  var t = Reflection(args[0]);
  string log = "INFO 22.6 fps, 44.2 ms/frame (6.8 ms preparing: copies 0.1 ms 0.3 MB; 0.2 ms on the GPU), 7894 draws/frame; x\n"
   + "INFO 60.0 fps, 16.6 ms/frame (1 ms preparing), 120 draws/frame; menu\n"
   + "INFO card memory: the card's own in use 6650 MB of a budget of 6500 MB, the PC's\n";
  var run = t.GetMethod("ParseRun", flags).Invoke(null, new object[] { log });
  Check(((IList)Field(run, "Fps")).Count == 1 && Math.Abs((double)((IList)Field(run, "Fps"))[0] - 22.6) < 0.01, "the menu frame (120 draws) is left out of the in-game FPS");
  Check(Math.Abs((double)((IList)Field(run, "Mem"))[0] - 102.3) < 0.1, "card memory percent is read from the log");
  string report = "GPU: AMD Radeon RX 6600 (8 GB)   ReBAR activé\nEngine: LARP AMD   preset=Modest PC\n-- En jeu (plus de 1000 appels) (52 relevés) --\nFPS : moyenne 22.4, médiane 22.2\nMémoire propre de la carte : moyenne 93 %, maximum 102.7 %\nupscaler_mode = balanced\ntexture_detail = 1 level down\nframe_generation = off\n";
  var row = t.GetMethod("ParseReport", flags).Invoke(null, new object[] { report });
  Check(row != null && (string)Field(row, "Mode") == "balanced" && (string)Field(row, "Tex") == "1 level down" && Math.Abs((double)Field(row, "Fps") - 22.4) < 0.01 && (double)Field(row, "Mem") == 93, "a player report gives the card, FPS, memory and settings");
  Check(t.GetMethod("ParseReport", flags).Invoke(null, new object[] { "pas un rapport" }) == null, "text that is not a report is ignored");
  var key = t.GetMethod("GpuKey", flags);
  Check((string)key.Invoke(null, new object[] { "AMD Radeon RX 6600" }) == "RX6600" && (string)key.Invoke(null, new object[] { "NVIDIA GeForce RTX 3050" }) == "RTX3050" && (string)key.Invoke(null, new object[] { "RTX 3050" }) == "RTX3050", "the same card is recognised under different names");
  Check(string.Join(",", (string[])t.GetField("MenuKeys", flags).GetValue(null)) == "Insert,Suppr,Origine,F9,F10,Pause", "menu keys keep the order of the mod (settings.rs OPEN_VK)");
  var amd = t.GetMethod("LarpFindRelease", flags).Invoke(null, new object[] { null, true, "recent" });
  Check((string)Field(amd, "Tag") == "amd-4.7.4" && ((string)Field(amd, "Url")).StartsWith("https://git.gtahub.st/") && ((string)t.GetField("LarpAmdSha", flags).GetValue(null)).Length == 64, "LARP AMD is the pinned larp-amd build, with its SHA-256");
  t.GetMethod("SetLanguage", flags).Invoke(null, new object[] { "de" });
  string tr = (string)t.GetMethod("T", flags).Invoke(null, new object[] { "x", "In-game menu key" });
  t.GetMethod("SetLanguage", flags).Invoke(null, new object[] { "fr" });
  Check(tr != "In-game menu key" && tr != "x", "T() takes the new interface texts from the language file (de)");
  Check((string)t.GetMethod("PsText", flags).Invoke(null, new object[] { "mandy's \"x\"\n'; calc; '\u2019" }) == "mandy''s x ''; calc; ''''", "text put into a PowerShell string cannot close it (quotes doubled, line breaks removed)");
  string root = Path.Combine(Path.GetTempPath(), "ln-test-" + Guid.NewGuid().ToString("N")), from = Path.Combine(root, "a"), to = Path.Combine(root, "b");
  Directory.CreateDirectory(Path.Combine(from, "sub")); File.WriteAllText(Path.Combine(from, "sub", "x.sav"), "1"); File.SetLastWriteTimeUtc(Path.Combine(from, "sub", "x.sav"), new DateTime(2020, 1, 1));
  t.GetMethod("MoveDirectory", flags).Invoke(null, new object[] { from, to });
  Check(!Directory.Exists(from) && File.Exists(Path.Combine(to, "sub", "x.sav")) && File.GetLastWriteTimeUtc(Path.Combine(to, "sub", "x.sav")) > DateTime.UtcNow.AddMinutes(-5), "an imported save folder is moved and takes today's date");
  Directory.Delete(root, true);
  var analyse = t.GetMethod("LarpAnalysis", flags);
  Func<string, string> lost = l => (string)analyse.Invoke(null, new object[] { l, "play.log" });
  Check(lost("2026-12-27T09:46:07Z  INFO larp_gpu::host: device-removed data (DRED) on (LARP_D3D12_DRED): auto-breadcrumbs").Contains("0 perte(s)"), "the engine's DRED information line is not a lost card");
  Check(lost("2026-12-27T09:46:07Z ERROR larp_gpu::host: host GPU device removed after a submission").Contains("1 perte(s)"), "a real device removed is still counted");
 }
 static Type Reflection(string exe) { return Assembly.LoadFrom(exe).GetType("VIctoryLauncher.LauncherForm"); }
}
