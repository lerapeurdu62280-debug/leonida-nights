// HDR pour LARP, LARP AMD et VODKA : ReShade 6.8.0 (add-ons) + hdr-larp (sov87, GPL-3.0-or-later), proposé dans Réglages > Moteur.
// Le lanceur télécharge deux fichiers à l'empreinte figée ici (installateur ReShade, zip hdr-larp), n'exécute JAMAIS l'installateur :
// il en sort ReShade64.dll (copié en bin\dxgi.dll) et larp-hdr.addon64, vérifiés un par un, et pose le ReShade.ini de départ.
// Sécurité : un dxgi.dll à côté d'un exe élevé serait chargé avec les droits administrateur (et ReShade.ini peut désigner d'autres add-ons).
// EngineGuard (Larp.cs) refuse donc toute élévation tant que bin\ contient un dxgi.dll ou un add-on, même vérifié (HdrBinSafe) ;
// le réglage NVIDIA qui demande ces droits est fait avant la pose des fichiers HDR (HdrInstall).
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    partial class LauncherForm
    {
        public const string ReShadeSetupSha = "afe4c8f13048306307983b8b3d41d5bf00a86820440b0e57dea10950e1176445";   // ReShade_Setup_6.8.0_Addon.exe (reshade.me)
        public const string ReShadeDllSha = "0cee63f9c9f13f3ac909c5b4903f4dbb4b719a7ab3b4f13b0deaf83c814b94f7";     // ReShade64.dll dans cet installateur
        public const string HdrZipSha = "281b0f3a168fcaace3ca2c4eec92dfeade0f870bd02bc2c9a0fae01de795b45d";         // hdr-larp-v1.4.0.zip
        public const string HdrAddonSha = "ace77940fb80a50da1929c8279c8867fa14cb22b22d351cc74a5dde79368ea21";       // larp-hdr.addon64
        public const string HdrIniSha = "0d9734284b207b932a9ce9573c17c4991f691bdd1197442e97ae388a0c85ea38";         // ReShade.ini de départ
        const string ReShadeUrl = "https://reshade.me/downloads/ReShade_Setup_6.8.0_Addon.exe";
        const string HdrUrl = "https://github.com/sov87/hdr-larp/releases/download/v1.4.0/hdr-larp-v1.4.0.zip";

        static string HdrHash(string file)
        {
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(file))
                return string.Concat(sha.ComputeHash(f).Select(b => b.ToString("x2")).ToArray());
        }

        string HdrBin { get { return Path.Combine(LarpDir, "bin"); } }
        bool HdrInstalled
        {
            get
            {
                try { return File.Exists(Path.Combine(HdrBin, "larp-hdr.addon64")) && File.Exists(Path.Combine(HdrBin, "dxgi.dll")); }
                catch (Exception) { return false; }
            }
        }

        // Vrai seulement si bin\ n'a ni dxgi.dll ni add-on : rien de chargeable par ReShade ne doit se trouver près d'un exe élevé.
        internal static bool HdrBinSafe(string bin)
        {
            try
            {
                if (!Directory.Exists(bin)) return true;
                return !File.Exists(Path.Combine(bin, "dxgi.dll")) && Directory.GetFiles(bin, "*.addon*").Length == 0;
            }
            catch (Exception) { return false; }
        }

        static void HdrExtract(ZipArchive z, string name, string to, string want)
        {
            var e = z.GetEntry(name);
            if (e == null) throw new InvalidOperationException(name + " : absent du paquet / missing from the package");
            using (var s = e.Open()) using (var o = File.Create(to)) s.CopyTo(o);
            if (HdrHash(to) != want) { File.Delete(to); throw new InvalidOperationException(name + " : empreinte SHA-256 inattendue / unexpected SHA-256"); }
        }

        void HdrInstall()
        {
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant d'installer le HDR.", "Close the game before installing HDR.")); return; }
            if (!LarpInstalled) { Log(T("Installe d'abord le moteur (touche Entrée sur l'accueil).", "Install the engine first (Enter on the home page).")); return; }
            string bin = HdrBin;
            string foreign = Path.Combine(bin, "dxgi.dll");
            if (File.Exists(foreign) && HdrHash(foreign) != ReShadeDllSha)
            { MessageBox.Show(this, T("Un autre dxgi.dll (un autre ReShade ou outil) est déjà dans le dossier du moteur : je n'y touche pas. Retire-le toi-même, puis réessaie.", "Another dxgi.dll (another ReShade or tool) is already in the engine folder: I will not touch it. Remove it yourself, then retry.") + "\n\n" + bin, "Leonida Nights"); return; }
            if (MessageBox.Show(this, T("Installer le HDR pour ", "Install HDR for ") + LarpName + " ?\n\n"
                + T("Il te faut un écran HDR et le HDR de Windows activé (Win + Alt + B).\n\n", "You need an HDR display and Windows HDR turned on (Win + Alt + B).\n\n")
                + T("Le lanceur télécharge ReShade 6.8.0 (reshade.me) et hdr-larp 1.4.0 (sov87, GPL-3.0), vérifie leurs empreintes SHA-256 figées dans le lanceur, puis les pose dans :\n", "The launcher downloads ReShade 6.8.0 (reshade.me) and hdr-larp 1.4.0 (sov87, GPL-3.0), checks their SHA-256 fingerprints pinned in the launcher, then places them in:\n") + bin + "\n\n"
                + T("Environ 7 Mo. Fonction expérimentale, retrait en un clic. Continuer ?", "About 7 MB. Experimental feature, one click to remove. Continue?"),
                "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            Busy(true);
            new System.Threading.Thread(() =>
            {
                string error = null, tmp = Path.Combine(Path.GetTempPath(), "leonida-hdr-" + Guid.NewGuid().ToString("N"));
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                    Directory.CreateDirectory(tmp);
                    string setup = Path.Combine(tmp, "reshade-setup.exe"), zip = Path.Combine(tmp, "hdr-larp.zip");
                    using (var web = new WebClient())
                    {
                        web.Headers["User-Agent"] = "Leonida-Nights-launcher";
                        Post(() => Log(T("HDR : téléchargement de ReShade 6.8.0…", "HDR: downloading ReShade 6.8.0…")));
                        web.DownloadFile(ReShadeUrl, setup);
                        if (HdrHash(setup) != ReShadeSetupSha) throw new InvalidOperationException(T("ReShade : fichier téléchargé inattendu (SHA-256 différent).", "ReShade: unexpected download (different SHA-256)."));
                        Post(() => Log(T("HDR : téléchargement de hdr-larp 1.4.0…", "HDR: downloading hdr-larp 1.4.0…")));
                        web.DownloadFile(HdrUrl, zip);
                        if (HdrHash(zip) != HdrZipSha) throw new InvalidOperationException(T("hdr-larp : fichier téléchargé inattendu (SHA-256 différent).", "hdr-larp: unexpected download (different SHA-256)."));
                    }
                    string dll = Path.Combine(tmp, "dxgi.dll"), addon = Path.Combine(tmp, "larp-hdr.addon64"), ini = Path.Combine(tmp, "ReShade.ini");
                    // L'installateur de ReShade est un exe suivi d'un zip : on lit le zip, on ne lance jamais l'exe.
                    byte[] all = File.ReadAllBytes(setup); int at = -1;
                    for (int i = 0; i + 3 < all.Length; i++) if (all[i] == 0x50 && all[i + 1] == 0x4B && all[i + 2] == 3 && all[i + 3] == 4) { at = i; break; }
                    if (at < 0) throw new InvalidOperationException(T("ReShade : paquet illisible.", "ReShade: unreadable package."));
                    using (var z = new ZipArchive(new MemoryStream(all, at, all.Length - at, false), ZipArchiveMode.Read)) HdrExtract(z, "ReShade64.dll", dll, ReShadeDllSha);
                    using (var z = ZipFile.OpenRead(zip)) { HdrExtract(z, "larp-hdr.addon64", addon, HdrAddonSha); HdrExtract(z, "ReShade.ini", ini, HdrIniSha); }
                    if (hasNvidia) LarpNvHeapFix(); // demande les droits administrateur : à faire AVANT de poser dxgi.dll près de l'exe
                    Directory.CreateDirectory(bin);
                    File.Copy(dll, Path.Combine(bin, "dxgi.dll"), true);
                    File.Copy(addon, Path.Combine(bin, "larp-hdr.addon64"), true);
                    string userIni = Path.Combine(bin, "ReShade.ini");
                    if (!File.Exists(userIni)) File.Copy(ini, userIni);
                }
                catch (Exception ex) { error = ex is AggregateException && ex.InnerException != null ? ex.InnerException.Message : ex.Message; }
                finally { try { Directory.Delete(tmp, true); } catch (Exception) { } try { if (busyNow) Busy(false); } catch (Exception) { } }
                Post(() =>
                {
                    Refresh2(); if (leoPlay != null) leoPlay.Invalidate();
                    if (error != null) { Log(T("HDR : installation impossible : ", "HDR: install failed: ") + error); return; }
                    Log(T("HDR installé. Active le HDR de Windows (Win + Alt + B), lance le jeu, active HDR dans ses options d'affichage, puis touche Début (Home) pour régler dans l'onglet RenoDX. Laisse le HDR natif du moteur éteint.", "HDR installed. Turn on Windows HDR (Win + Alt + B), start the game, enable HDR in its display options, then press Home to tune in the RenoDX tab. Leave the engine's own HDR off."));
                });
            }) { IsBackground = true }.Start();
        }

        // Retire seulement nos fichiers (empreintes connues) ; un autre dxgi.dll, un ReShade.ini modifié et larp-hdr.ini sont laissés.
        void HdrRemove()
        {
            if (busyNow || State() != GameState.None) { Log(T("Ferme le jeu avant de retirer le HDR.", "Close the game before removing HDR.")); return; }
            string bin = HdrBin;
            try
            {
                string dxgi = Path.Combine(bin, "dxgi.dll"), addon = Path.Combine(bin, "larp-hdr.addon64"), ini = Path.Combine(bin, "ReShade.ini");
                if (File.Exists(dxgi) && HdrHash(dxgi) == ReShadeDllSha) File.Delete(dxgi);
                if (File.Exists(addon)) File.Delete(addon);
                if (File.Exists(ini) && HdrHash(ini) == HdrIniSha) File.Delete(ini);
                Log(T("HDR retiré.", "HDR removed."));
            }
            catch (Exception ex) { Log("HDR : " + ex.Message); }
            Refresh2(); if (leoPlay != null) leoPlay.Invalidate();
        }
    }
}
