// Leonida Nights : Outils > « Trouver ce qui ralentit le jeu ». Les rapports RTX 3050 (#25 à #29) montrent un temps par image
// d'environ 30 ms fixes plus 4 µs par appel de dessin : le gros du coût ne vient pas du nombre d'appels. Le moteur applique ses
// réglages graphiques « à chaud » (settings.ini, section untested) ; ce test coupe un groupe d'effets lourds à la fois, mesure
// le temps par image dans le journal du jeu pendant que le joueur reste immobile, remet le réglage d'origine, puis propose
// d'appliquer les groupes qui gagnent le plus. Rien n'est changé sans accord ; tout est remis si le jeu se ferme.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        // { nom du groupe, clé, valeur, clé, valeur… } : les valeurs viennent de la liste que le moteur donne dans settings.ini.
        static readonly string[][] AbGroups = {
            new[] { "Lancer de rayons", "bvh_quality", "low", "rt_directional_shadows", "low", "rt_local_shadows", "low", "rt_lod_light_shadows", "off", "rt_dynamic_shadows", "off" },
            new[] { "Reflets", "reflection_quality", "low", "water_reflection_ssr", "off", "ssro_sample_count", "1" },
            new[] { "Éclairage global", "global_illumination_quality", "low", "lighting_quality", "low" },
            new[] { "Volumétrique (brume, rayons)", "volumetrics_quality", "low", "volumetrics_lighting_quality", "low" },
            new[] { "Eau", "water_simulation_quality", "low" },
            new[] { "Particules", "particle_quality", "low" },
            new[] { "Ombres", "directional_shadow_quality", "low", "local_shadow_quality", "low" } };

        // Les relevés { ms par image, appels de dessin } d'un bout de journal : « 14.4 fps, 69.4 ms/frame (…), 9286 draws/frame ».
        internal static List<double[]> AbParse(string log)
        {
            var list = new List<double[]>();
            foreach (Match m in Regex.Matches(log ?? "", @"([\d.]+) fps, ([\d.]+) ms/frame .*?, (\d+) draws/frame"))
                list.Add(new[] { double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) });
            return list;
        }

        // Moyenne des ms par image des relevés pris en jeu (plus de 1000 appels de dessin) ; -1 s'il n'y en a pas.
        internal static double AbMs(List<double[]> samples)
        {
            var inGame = samples.Where(s => s[1] > 1000).ToList();
            return inGame.Count == 0 ? -1 : inGame.Average(s => s[0]);
        }

        volatile bool abRunning;

        string AbLogText(long from)
        {
            var file = new DirectoryInfo(LarpLogs).GetFiles("play-*.log").OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
            if (file == null) return "";
            using (var fs = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (from > fs.Length) from = 0;
                fs.Seek(from, SeekOrigin.Begin); var buf = new byte[fs.Length - from]; int n = fs.Read(buf, 0, buf.Length);
                return Regex.Replace(Encoding.UTF8.GetString(buf, 0, n), "\u001b\\[[0-9;]*m", "");
            }
        }
        long AbLogEnd()
        {
            var file = new DirectoryInfo(LarpLogs).GetFiles("play-*.log").OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
            return file == null ? 0 : file.Length;
        }

        void AbTestStart()
        {
            if (!UseLarp || !LarpGameUp() || !File.Exists(LarpSettings)) { MessageBox.Show(this, T("Lance le jeu, va dehors (là où ça rame) et reste immobile, puis relance ce test.", "Start the game, go outside (where it is slow) and stay still, then run this test again."), T("Ce qui ralentit le jeu", "What slows the game"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (abRunning) return;
            if (MessageBox.Show(this, T("Le test coupe un groupe d'effets à la fois dans le jeu (rayons, reflets, éclairage, brume, eau, particules, ombres), mesure l'effet sur les FPS, et remet tout. Environ 4 minutes.\n\nReste dehors, IMMOBILE, sans toucher à la caméra ni à la manette. L'image va changer par moments : c'est normal. Lancer ?", "The test turns off one group of effects at a time in the game, measures the effect on FPS, and puts everything back. About 4 minutes.\n\nStay outside, STILL, without touching the camera or the pad. The picture will change at times: that is normal. Start?"), T("Ce qui ralentit le jeu", "What slows the game"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            abRunning = true; string ini = LarpSettings;
            Log(T("Test des effets : ne bouge pas (environ 4 minutes).", "Effects test: stay still (about 4 minutes)."));
            new System.Threading.Thread(() => AbRun(ini)) { IsBackground = true }.Start();
        }

        void AbRun(string ini)
        {
            var original = new Dictionary<string, string>();
            Func<string, bool, double> measure = (label, applied) =>
            {
                System.Threading.Thread.Sleep(9000);              // le jeu refait ses ressources puis se stabilise
                long mark = AbLogEnd(); System.Threading.Thread.Sleep(16000);
                double ms = AbMs(AbParse(AbLogText(mark)));
                Log("  " + label + " : " + (ms < 0 ? T("pas de mesure en jeu", "no in-game measure") : ms.ToString("0.0", CultureInfo.InvariantCulture) + " ms/" + T("image", "frame")));
                return ms;
            };
            var gains = new List<KeyValuePair<string[], double>>();
            try
            {
                double before = measure(T("Départ", "Start"), false);
                if (before < 0) { Log(T("Test annulé : le jeu n'est pas en pleine scène (moins de 1000 appels de dessin).", "Test cancelled: the game is not in a busy scene (under 1000 draw calls).")); return; }
                foreach (var g in AbGroups)
                {
                    if (!LarpGameUp()) { Log(T("Test interrompu : le jeu s'est fermé.", "Test stopped: the game closed.")); return; }
                    var keys = new List<string[]>(); for (int i = 1; i + 1 < g.Length; i += 2) keys.Add(new[] { g[i], g[i + 1] });
                    foreach (var kv in keys) { if (!original.ContainsKey(kv[0])) original[kv[0]] = LarpConfig.Get(ini, kv[0], "default", "untested"); LarpConfig.Set(ini, kv[0], kv[1], "untested"); }
                    double ms = measure(g[0], true);
                    foreach (var kv in keys) LarpConfig.Set(ini, kv[0], original[kv[0]], "untested");
                    if (ms >= 0) gains.Add(new KeyValuePair<string[], double>(g, before - ms));
                }
                double after = measure(T("Retour au départ", "Back to start"), false);
                if (after >= 0) before = (before + after) / 2;      // la scène dérive : on compare à la moyenne du départ et de la fin
                var best = gains.Where(x => x.Value >= 0.1 * before).OrderByDescending(x => x.Value).ToList();
                string table = string.Join("\n", gains.OrderByDescending(x => x.Value).Select(x => (x.Value >= 0.1 * before ? "✔  " : "·  ") + x.Key[0] + " : " + (x.Value >= 0 ? "-" : "+") + Math.Abs(x.Value).ToString("0.0", CultureInfo.InvariantCulture) + " ms").ToArray());
                string head = T("Base : ", "Baseline: ") + before.ToString("0.0", CultureInfo.InvariantCulture) + " ms/" + T("image", "frame") + "\n\n" + table;
                Post(() =>
                {
                    if (best.Count == 0) { MessageBox.Show(this, head + "\n\n" + T("Aucun groupe ne gagne 10 % : soit le coût vient d'ailleurs (moteur ou carte), soit le moteur n'applique pas ces changements pendant la partie. Pour trancher, change l'un de ces effets à la main dans le menu F10 du jeu et regarde les FPS. Le détail est dans le journal du lanceur.", "No group gains 10%: either the cost comes from elsewhere (engine or card), or the engine does not apply these changes while the game runs. To tell, change one of these effects by hand in the game's F10 menu and watch the FPS. Details are in the launcher log."), T("Ce qui ralentit le jeu", "What slows the game"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                    if (MessageBox.Show(this, head + "\n\n" + T("Appliquer les groupes cochés ✔ (gain d'au moins 10 %) ? Tu peux tout remettre dans le menu F10 du jeu.", "Apply the ticked ✔ groups (gain of at least 10%)? You can put everything back in the game's F10 menu."), T("Ce qui ralentit le jeu", "What slows the game"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    foreach (var b in best) for (int i = 1; i + 1 < b.Key.Length; i += 2) LarpConfig.Set(ini, b.Key[i], b.Key[i + 1], "untested");
                    Log(T("Effets appliqués : ", "Effects applied: ") + string.Join(", ", best.Select(b => b.Key[0]).ToArray()));
                });
                Log(head.Replace("\n\n", " · ").Replace("\n", " · "));
            }
            catch (Exception e) { Log("Test des effets : " + e.Message); }
            finally
            {
                foreach (var kv in original) try { LarpConfig.Set(ini, kv.Key, kv.Value, "untested"); } catch (Exception) { } // jamais de réglage laissé en route
                abRunning = false;
            }
        }
    }
}
