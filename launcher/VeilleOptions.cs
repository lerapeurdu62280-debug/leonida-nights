// Leonida Nights : tous les réglages du moteur LARP dans l'interface Veille.
// LARP décrit lui-même chaque réglage dans data\<titre>\settings.ini (un commentaire « Titre. Aide », puis
// « Values: ... »). On lit ce catalogue : chaque nouveau réglage d'une version de LARP apparaît sans changer le lanceur.
// Les titres sont traduits ici ; une clé inconnue garde le texte anglais de LARP plutôt que d'être cachée.
// Les touches clavier et souris vont dans controls.ini (copié de controls.example.ini, comme le dit le README de LARP).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    sealed class LarpOpt { public string Key, Section, Title, Desc, Group; public string[] Values; }

    partial class LauncherForm
    {
        // clé | titre | aide | groupe (jeu, ombres, textures, monde, avance)
        const string LarpFr = @"
reflex|NVIDIA Reflex|Moins de latence ; Boost garde la carte à fond (cartes NVIDIA)|jeu
scaling_mode|Échelle de rendu du jeu|Taille de rendu du jeu, sans DLSS ni FSR|jeu
taa|Anticrénelage temporel|0 le coupe, 1 est le réglage du jeu|jeu
motion_blur|Flou de mouvement|Le flou quand la caméra ou les véhicules bougent|jeu
motion_blur_limit|Longueur maximale du flou|Le jeu utilise 16|jeu
motion_blur_scale|Force du flou|Le jeu utilise 1|jeu
gamma|Gamma|Luminosité de l'image : 15 est le réglage du jeu|jeu
sync_interval|Synchronisation verticale|Rafraîchissements par image, seulement sans limite de FPS|jeu
first_person|Vue à la première personne|Comme la touche F7 en jeu|jeu
language|Langue du jeu|Textes et menus du jeu|jeu
desired_fps|FPS souhaités (jeu)|Valeur gardée par le jeu à côté de la limite|jeu
graphics_quality_preset|Préréglage graphique du jeu|Numéro de préréglage interne|jeu
sharpen_intensity|Netteté avancée|Seconde netteté de la partie avancée|jeu
directional_shadow_quality|Ombres du soleil|Qualité des ombres du soleil|ombres
global_illumination_quality|Illumination globale|La lumière qui rebondit|ombres
lighting_quality|Éclairage|Qualité de l'éclairage|ombres
local_shadow_quality|Ombres des lampes|Ombres des lumières proches|ombres
rt_directional_shadows|Ombres du soleil en ray tracing|Plus précises, plus lourdes|ombres
rt_local_shadows|Ombres des lampes en ray tracing|Plus précises, plus lourdes|ombres
rt_lod_light_shadows|Lumières lointaines en ray tracing|Ombres des lumières au loin|ombres
rt_dynamic_shadows|Objets mobiles en ray tracing|Ombres de ce qui bouge|ombres
shadow_alpha_shadow_quality|Ombres des surfaces transparentes|Feuillages, grillages|ombres
shadow_alpha_tinted_shadows|Ombres colorées|Ombres teintées des vitres|ombres
shadow_grass_shadows|Ombres de l'herbe|Qualité des ombres de l'herbe|ombres
shadow_long_shadows|Ombres longues|Ombres étirées du soir|ombres
shadow_particle_shadows|Ombres des particules|Fumée, poussière|ombres
shadow_soft_shadows|Ombres douces|Bords adoucis|ombres
directional_screen_space_shadow_quality|Ombres fines du soleil|Ombres d'écran (0 à 3)|ombres
world_height_shadow_quality|Ombres du relief|Ombres des collines et bâtiments (0 à 3)|ombres
volumetrics_quality|Effets volumétriques|Brouillard, rayons de lumière|ombres
volumetrics_lighting_quality|Éclairage volumétrique|Lumière dans le brouillard|ombres
volumetrics_raymarch_resolution_unclamped|Volumétrie pleine résolution|Plus beau, beaucoup plus lourd|ombres
timecycle_quality|Cycle jour et nuit|Qualité des effets de l'heure|ombres
bvh_quality|Structures du ray tracing|Qualité des structures de ray tracing|ombres
alpha_transmission|Lumière à travers les feuilles|Feuilles, tissus|ombres
subsurface_scatter_quality|Peau et matières douces|Lumière sous la peau|ombres
reflection_quality|Reflets|Qualité des reflets|ombres
mirror_quality|Rétroviseurs et miroirs|Qualité des miroirs|ombres
ssro_sample_count|Échantillons des reflets d'écran|Reflets et occlusion d'écran|ombres
lens_flares_screen_res_div_exponent|Reflets d'objectif|Résolution des halos (0 = pleine)|ombres
texture_quality|Qualité des textures|Réglage du jeu|textures
texture_streaming_quality|Chargement des textures|Qualité du streaming|textures
texture_upgrades_a_frame|Textures améliorées par image|Plus haut = plus vite net, plus de saccades|textures
texture_level_bias|Biais des textures|Négatif = plus net, positif = plus flou|textures
texture_distance_all|Distance des textures (tout)|Facteur sur toutes les distances|textures
texture_distance_high_mat|Distance, matières détaillées|Facteur de distance|textures
texture_distance_medium_mat|Distance, matières moyennes|Facteur de distance|textures
texture_distance_low_mat|Distance, matières simples|Facteur de distance|textures
texture_distance_buildings|Distance, bâtiments|Facteur de distance|textures
texture_distance_objects|Distance, objets|Facteur de distance|textures
texture_distance_hd_models|Distance, modèles HD|Facteur de distance|textures
texture_distance_lone_hd|Distance, modèles HD isolés|Facteur de distance|textures
texture_distance_distant|Distance, modèles lointains|Facteur de distance|textures
texture_distance_far_1|Distance, très loin 1|Facteur de distance|textures
texture_distance_far_2|Distance, très loin 2|Facteur de distance|textures
texture_distance_far_3|Distance, très loin 3|Facteur de distance|textures
texture_distance_far_4|Distance, très loin 4|Facteur de distance|textures
people_texture_limit|Textures des personnages|Qualité maximale|textures
people_props_texture_limit|Textures des accessoires|Qualité maximale|textures
vehicle_texture_limit|Textures des véhicules|Qualité maximale|textures
weapon_texture_limit|Textures des armes|Qualité maximale|textures
decoration_texture_shift|Textures des décorations|Divise la résolution (0 = pleine)|textures
pom_quality|Relief des surfaces|Occlusion de parallaxe|textures
decal_quality|Décalcomanies|Traces, tags, impacts|textures
object_detail_distance|Distance des détails|Facteur de distance des objets|textures
imposter_quality|Objets lointains simplifiés|Qualité des imposteurs|textures
small_cull_threshold|Petits objets cachés|Taille sous laquelle ils disparaissent|textures
vehicle_lod_bias|Détail des véhicules|Négatif = moins de détail|textures
vehicle_hd_count|Véhicules en haute définition|Nombre à la fois|textures
hair_gpu_memory_budget|Mémoire des cheveux|Budget sur la carte|textures
water_quality|Eau|Qualité de l'eau|monde
water_lighting_quality|Éclairage de l'eau|Qualité|monde
water_reflection_res_x|Reflet de l'eau, largeur|En pixels|monde
water_reflection_res_y|Reflet de l'eau, hauteur|En pixels|monde
water_reflection_ssr|Reflets d'écran sur l'eau|Plus réaliste, plus lourd|monde
water_simulation_quality|Simulation de l'eau|Qualité|monde
water_surface_wave_sim_quality|Vagues|Qualité de la simulation|monde
water_tessellation_quality|Relief de l'eau|Tessellation|monde
tree_quality|Arbres|Qualité des arbres|monde
tree_tessellation_enabled|Relief des arbres|Tessellation des arbres|monde
grass_lod|Distance de l'herbe|Facteur de distance|monde
particle_quality|Particules|Fumée, étincelles, poussière|monde
fur_display_quality|Fourrure|Animaux|monde
hair_simulation_quality|Simulation des cheveux|Qualité|monde
deepsurface_quality|Sol qui se déforme|Sable, boue, neige|monde
tessellation|Tessellation|Relief des surfaces|monde
damage_models_enabled|Dégâts visibles|Véhicules et objets abîmés|monde
map_msaa|Anticrénelage de la carte|La carte du jeu|monde
async_compute_enabled|Calcul asynchrone|File de calcul en parallèle|avance
transfer_queues_enabled|Files de transfert|Copies en parallèle|avance
vrs_enabled|Ombrage à taux variable|Moins de calcul sur les zones floues|avance
";
        static Dictionary<string, string[]> larpFr;
        static string[] FrOf(string key)
        {
            if (larpFr == null)
            {
                larpFr = new Dictionary<string, string[]>();
                foreach (var line in LarpFr.Split('\n')) { var p = line.Trim().Split('|'); if (p.Length == 4) larpFr[p[0]] = p; }
            }
            string[] r; return larpFr.TryGetValue(key, out r) ? r : null;
        }

        // Les réglages que les pages Image et Jeu montrent déjà avec leurs propres libellés.
        static readonly string[] CatalogSkip = { "frame_rate", "upscaler", "upscaler_mode", "upscaler_sharpening", "frame_generation", "frame_generator", "texture_detail" };
        List<LarpOpt> catalog = new List<LarpOpt>(); DateTime catalogAt; string catalogPath;

        List<LarpOpt> LarpCatalog()
        {
            try
            {
                string path = LarpSettings;
                if (!File.Exists(path)) { catalog = new List<LarpOpt>(); return catalog; }
                var at = File.GetLastWriteTime(path);
                if (path == catalogPath && at == catalogAt) return catalog;
                catalogPath = path; catalogAt = at;
                var list = new List<LarpOpt>(); var comments = new List<string>(); string section = "";
                foreach (var raw in File.ReadAllLines(path))
                {
                    var line = raw.Trim().TrimStart('﻿');
                    if (line.Length == 0) { comments.Clear(); continue; }
                    if (line.StartsWith("[")) { section = line.Trim('[', ']').Trim(); comments.Clear(); continue; }
                    if (line.StartsWith(";")) { comments.Add(line.TrimStart(';').Trim()); continue; }
                    int eq = line.IndexOf('='); if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    var o = new LarpOpt { Key = key, Section = section };
                    string first = comments.FirstOrDefault() ?? "", vals = comments.FirstOrDefault(c => c.StartsWith("Values:"));
                    int dot = first.IndexOf(". ");
                    o.Title = dot > 0 ? first.Substring(0, dot) : first.TrimEnd('.');
                    o.Desc = dot > 0 ? first.Substring(dot + 2) : "";
                    if (vals != null)
                    {
                        string v = vals.Substring(7).Trim(); int end = v.IndexOf(". "); if (end >= 0) v = v.Substring(0, end); v = v.TrimEnd('.');
                        var items = new List<string>();
                        foreach (var it in v.Split(',').Select(x => x.Trim()))
                        {
                            var m = System.Text.RegularExpressions.Regex.Match(it, @"^(-?\d+) to (-?\d+)$");
                            if (m.Success) { int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[2].Value); for (int i = a; i <= b && items.Count < 80; i++) items.Add(i.ToString(CultureInfo.InvariantCulture)); }
                            else if (it.Length > 0) items.Add(it);
                        }
                        o.Values = items.ToArray();
                    }
                    else if (key == "first_person") o.Values = new[] { "off", "on" };
                    else if (key == "language") o.Values = new[] { "en", "fr", "de", "es", "it", "pl", "pt-BR", "ru", "tr", "zh-CN", "zh-TW" };
                    comments.Clear();
                    if (o.Values == null || o.Values.Length < 2 || Array.IndexOf(CatalogSkip, key) >= 0) continue;
                    var fr = FrOf(key);
                    o.Group = fr != null ? fr[3] : "avance";
                    if (fr != null && Fr) { o.Title = fr[1]; o.Desc = fr[2]; }
                    if (o.Title.Length == 0) o.Title = key;
                    if (section == "untested") o.Desc += T(" · effet pas encore vérifié par LARP", " · effect not yet confirmed by LARP");
                    list.Add(o);
                }
                catalog = list;
            }
            catch (Exception) { }
            return catalog;
        }

        string ValueLabel(string v)
        {
            switch (v)
            {
                case "default": return T("Jeu", "Game");
                case "low": return T("Bas", "Low");
                case "medium": return T("Moyen", "Medium");
                case "high": return T("Élevé", "High");
                case "ultra": return "Ultra";
                case "off": return T("Non", "Off");
                case "on": return T("Oui", "On");
                case "boost": return "Boost";
            }
            return Fr ? v.Replace('.', ',') : v;
        }

        string CatalogGet(LarpOpt o) { return LarpConfig.Get(LarpSettings, o.Key, "default", o.Section); }

        // Écrit un réglage, d'où qu'il vienne (les 9 réglages historiques passent par LarpSet et ses règles).
        void VeiWrite(string key, string value)
        {
            if (LarpFields.Any(f => f[0] == key)) { LarpSet(key, value); return; }
            var o = LarpCatalog().FirstOrDefault(x => x.Key == key);
            if (o == null || !o.Values.Contains(value)) throw new ArgumentException("Unsupported LARP value: " + key);
            LarpConfig.Set(LarpSettings, key, value, o.Section);
        }
        string VeiRead(string key)
        {
            if (LarpFields.Any(f => f[0] == key)) return LarpGet(key);
            var o = LarpCatalog().FirstOrDefault(x => x.Key == key);
            return o == null ? null : CatalogGet(o);
        }
        string VeiTitleOf(string key)
        {
            var f = LarpFields.FirstOrDefault(x => x[0] == key); if (f != null) return f[1];
            var o = LarpCatalog().FirstOrDefault(x => x.Key == key); return o != null ? o.Title : key;
        }

        List<VOpt> CatalogOpts(string group)
        {
            var l = new List<VOpt>();
            var items = LarpCatalog().Where(o => o.Group == group).ToList();
            if (!File.Exists(LarpSettings))
            {
                l.Add(Button(T("Lancez le jeu une fois", "Start the game once"), T("LARP écrit alors la liste complète de ses réglages, qui s'affichent ici", "LARP then writes the full list of its settings, shown here"), T("Jouer", "Play"), () => LeoKey(Keys.Enter)));
                return l;
            }
            l.Add(Button(T("Tout remettre comme le jeu", "Reset all to the game's own"), string.Format(T("{0} réglages sur cette page", "{0} settings on this page"), items.Count), T("Remettre", "Reset"), () =>
            {
                if (!VeiOkToChange()) return;
                if (MessageBox.Show(this, T("Remettre les réglages de cette page sur « Jeu » ?", "Put this page's settings back to \"Game\"?"), "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                foreach (var o in items) try { LarpConfig.Set(LarpSettings, o.Key, "default", o.Section); } catch (Exception ex) { Log(ex.Message); }
                catalogAt = DateTime.MinValue;
            }));
            foreach (var o in items)
            {
                var opt = o;
                l.Add(new VOpt
                {
                    Kind = "seg", Title = opt.Title, Desc = opt.Desc, Labels = opt.Values.Select(ValueLabel).ToArray(),
                    Cur = () => Math.Max(0, Array.IndexOf(opt.Values, CatalogGet(opt))),
                    Pick = i => { if (!VeiOkToChange()) return; try { LarpConfig.Set(LarpSettings, opt.Key, opt.Values[i], opt.Section); catalogAt = DateTime.MinValue; } catch (Exception ex) { Log("LARP " + opt.Key + " : " + ex.Message); } }
                });
            }
            return l;
        }

        // ------------------------------------------------------------ clavier et souris (controls.ini)
        string ControlsFile { get { return Path.Combine(LarpHome, "controls.ini"); } }
        string ControlsExample { get { return Path.Combine(LarpHome, "controls.example.ini"); } }

        // Les actions qu'on peut lier à une touche : clé de LARP, nom français.
        static readonly string[][] Bindings = {
            new[] { "move_up", "Avancer", "Move forward" }, new[] { "move_down", "Reculer", "Move back" }, new[] { "move_left", "Gauche", "Left" }, new[] { "move_right", "Droite", "Right" },
            new[] { "sprint", "Courir", "Sprint" }, new[] { "jump", "Sauter", "Jump" }, new[] { "crouch", "S'accroupir", "Crouch" }, new[] { "walk", "Marcher lentement", "Walk slowly" },
            new[] { "reload", "Recharger", "Reload" }, new[] { "aim_key", "Viser", "Aim" }, new[] { "shoot_key", "Tirer", "Shoot" }, new[] { "cover", "Se mettre à couvert", "Cover" },
            new[] { "weapon_wheel", "Roue des armes", "Weapon wheel" }, new[] { "enter_vehicle", "Monter dans un véhicule", "Enter vehicle" }, new[] { "interact", "Interagir", "Interact" },
            new[] { "look_behind", "Regarder derrière", "Look behind" }, new[] { "focus", "Concentration", "Focus" }, new[] { "view", "Changer de vue", "Change view" },
            new[] { "handbrake", "Frein à main", "Handbrake" }, new[] { "horn", "Klaxon", "Horn" }, new[] { "radio_wheel", "Radio", "Radio" }, new[] { "headlights", "Phares", "Headlights" },
            new[] { "confirm", "Valider", "Confirm" }, new[] { "cancel", "Annuler", "Cancel" }, new[] { "menu", "Menu", "Menu" }, new[] { "pause", "Pause", "Pause" }, new[] { "map", "Carte", "Map" },
            new[] { "right_stick_mouse", "Caméra à la souris", "Mouse camera" }, new[] { "left_stick_drag", "Énigmes : stick gauche", "Puzzles: left stick" }, new[] { "right_stick_drag", "Énigmes : stick droit", "Puzzles: right stick" },
            new[] { "dpad_up", "Croix : haut", "D-pad up" }, new[] { "dpad_down", "Croix : bas", "D-pad down" }, new[] { "dpad_left", "Croix : gauche", "D-pad left" }, new[] { "dpad_right", "Croix : droite", "D-pad right" },
            new[] { "flight_throttle_up", "Vol : accélérer", "Flight: throttle up" }, new[] { "flight_throttle_down", "Vol : ralentir", "Flight: throttle down" },
            new[] { "flight_pitch_up", "Vol : cabrer", "Flight: pitch up" }, new[] { "flight_pitch_down", "Vol : piquer", "Flight: pitch down" },
            new[] { "flight_roll_left", "Vol : roulis gauche", "Flight: roll left" }, new[] { "flight_roll_right", "Vol : roulis droit", "Flight: roll right" },
            new[] { "flight_yaw_left", "Vol : lacet gauche", "Flight: yaw left" }, new[] { "flight_yaw_right", "Vol : lacet droit", "Flight: yaw right" },
            new[] { "flight_fire", "Vol : tirer", "Flight: fire" }, new[] { "flight_gear", "Vol : train d'atterrissage", "Flight: landing gear" } };

        // La valeur d'origine, lue dans l'exemple de LARP (lignes actives ou en commentaire « ; clé = valeur »).
        string ControlDefault(string key, string fallback)
        {
            try
            {
                if (!File.Exists(ControlsExample)) return fallback;
                foreach (var raw in File.ReadAllLines(ControlsExample))
                {
                    var line = raw.Trim().TrimStart(';').Trim(); int eq = line.IndexOf('=');
                    if (eq > 0 && line.Substring(0, eq).Trim() == key) return line.Substring(eq + 1).Split(';')[0].Trim();
                }
            }
            catch (Exception) { }
            return fallback;
        }
        string ControlGet(string key, string fallback) { return File.Exists(ControlsFile) ? LarpConfig.Get(ControlsFile, key, ControlDefault(key, fallback), null) : ControlDefault(key, fallback); }
        void ControlSet(string key, string value)
        {
            if (!VeiOkToChange()) return;
            try
            {
                if (!File.Exists(ControlsFile) && File.Exists(ControlsExample)) File.Copy(ControlsExample, ControlsFile);
                LarpConfig.Set(ControlsFile, key, value, null);
            }
            catch (Exception ex) { Log("controls.ini : " + ex.Message); }
        }

        VOpt CtlSeg(string title, string desc, string key, string[] values, string[] labels, string fallback)
        {
            return new VOpt { Kind = "seg", Title = title, Desc = desc, Labels = labels, Cur = () => Math.Max(0, Array.IndexOf(values, ControlGet(key, fallback))), Pick = i => ControlSet(key, values[i]) };
        }
        VOpt CtlSw(string title, string desc, string key, string fallback)
        {
            return Switch(title, desc, () => ControlGet(key, fallback) == "1", on => ControlSet(key, on ? "1" : "0"));
        }

        // Le nom LARP d'une touche du clavier ; null si LARP ne la connaît pas (sûr d'après controls.example.ini).
        static string LarpKeyName(Keys k)
        {
            if (k >= Keys.A && k <= Keys.Z) return k.ToString();
            if (k >= Keys.F1 && k <= Keys.F12) return k.ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "NUM" + (k - Keys.NumPad0);
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)(k - Keys.D0)).ToString();
            switch (k)
            {
                case Keys.Space: return "SPACE"; case Keys.Return: return "ENTER"; case Keys.Back: return "BACKSPACE"; case Keys.Tab: return "TAB";
                case Keys.Capital: return "CAPSLOCK"; case Keys.ShiftKey: case Keys.LShiftKey: case Keys.RShiftKey: return "SHIFT";
                case Keys.ControlKey: case Keys.LControlKey: case Keys.RControlKey: return "CTRL"; case Keys.Menu: case Keys.LMenu: case Keys.RMenu: return "ALT";
                case Keys.Up: return "UP"; case Keys.Down: return "DOWN"; case Keys.Left: return "LEFT"; case Keys.Right: return "RIGHT";
                case Keys.Add: return "NUMADD"; case Keys.Subtract: return "NUMSUBTRACT"; case Keys.Escape: return "ESC";
            }
            return null;
        }

        // Une petite fenêtre : « appuie sur une touche », ou un bouton de souris, ou aucune.
        void BindKey(string key, string name)
        {
            if (!VeiOkToChange()) return;
            string chosen = null;
            using (var form = new Form { Text = name, Size = new Size(460, 250), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, KeyPreview = true, BackColor = Vei.Bg, ForeColor = Vei.Foam })
            {
                var lab = new Label { Left = 16, Top = 14, Width = 420, Height = 60, Text = string.Format(T("Appuie sur la touche pour « {0} ».\nActuellement : {1}\nOu choisis un bouton de souris :", "Press the key for \"{0}\".\nNow: {1}\nOr pick a mouse button:"), name, ControlGet(key, "none")) };
                var keep = new CheckBox { Left = 16, Top = 170, Width = 420, Text = T("Garder aussi la touche actuelle", "Keep the current key too"), ForeColor = Vei.Foam };
                form.Controls.Add(lab); form.Controls.Add(keep);
                string[] mouse = { "MOUSE1", "MOUSE2", "MOUSE3", "MOUSE4", "MOUSE5", "none" };
                for (int i = 0; i < mouse.Length; i++)
                {
                    string m = mouse[i];
                    var b = new Button { Left = 16 + i * 70, Top = 90, Width = 64, Height = 30, Text = m == "none" ? T("Aucune", "None") : m.Replace("MOUSE", T("Souris ", "Mouse ")), FlatStyle = FlatStyle.Flat, ForeColor = Vei.Foam, TabStop = false };
                    b.Click += (s, e) => { chosen = m; form.DialogResult = DialogResult.OK; };
                    form.Controls.Add(b);
                }
                form.KeyDown += (s, e) =>
                {
                    e.Handled = true; e.SuppressKeyPress = true;
                    string n = LarpKeyName(e.KeyCode);
                    if (n == null) { lab.Text = T("Cette touche n'est pas reconnue par LARP : choisis-en une autre.", "LARP does not know this key: pick another one."); return; }
                    chosen = n; form.DialogResult = DialogResult.OK;
                };
                if (form.ShowDialog(this) != DialogResult.OK || chosen == null) return;
                string now = ControlGet(key, "none");
                string value = keep.Checked && chosen != "none" && now != "none" && now.Length > 0 ? now + ", " + chosen : chosen;
                ControlSet(key, value);
                Log(string.Format(T("Touche « {0} » : {1}", "Key \"{0}\": {1}"), name, value));
            }
        }

        List<VOpt> ControlOpts()
        {
            var l = new List<VOpt>();
            l.Add(CtlSeg(T("Profil des touches", "Key profile"), T("Personnalisé utilise les touches ci-dessous", "Custom uses the keys below"), "profile", new[] { "classic", "modern", "custom" }, new[] { T("Classique", "Classic"), T("Moderne", "Modern"), T("Personnalisé", "Custom") }, "classic"));
            l.Add(CtlSeg(T("Sensibilité de la souris", "Mouse sensitivity"), T("1,0 = normale", "1.0 = normal"), "sensitivity", new[] { "0.25", "0.5", "0.75", "1.0", "1.25", "1.5", "2.0", "3.0" }, new[] { "0,25", "0,5", "0,75", "1", "1,25", "1,5", "2", "3" }, "1.0"));
            l.Add(CtlSeg(T("Sensibilité en visant", "Aiming sensitivity"), T("Multiplie la sensibilité arme levée", "Multiplies sensitivity while aiming"), "ads_sensitivity", new[] { "0.25", "0.5", "0.75", "1.0", "1.5", "2.0" }, new[] { "0,25", "0,5", "0,75", "1", "1,5", "2" }, "1.0"));
            l.Add(CtlSw(T("Inverser la souris (haut / bas)", "Invert mouse (up / down)"), T("Pour ceux qui pilotent comme un avion", "For those who fly like a plane"), "invert_y", "0"));
            l.Add(CtlSw(T("Inverser la molette", "Invert the wheel"), "", "wheel_invert", "0"));
            l.Add(CtlSw(T("Recentrer la caméra en voiture", "Re-centre the car camera"), T("Non = la caméra reste où vous l'avez laissée", "Off = the camera stays where you left it"), "vehicle_auto_center", "1"));
            l.Add(CtlSw(T("Conduite au clavier", "Keyboard driving"), T("Avancer / reculer = gaz / frein, Espace = frein à main", "Forward / back = gas / brake, Space = handbrake"), "keyboard_driving", "1"));
            l.Add(CtlSw(T("Coup de poing au clic gauche", "Punch with left click"), T("À mains nues, le clic gauche frappe", "Unarmed, left click punches"), "lmb_melee", "0"));
            l.Add(CtlSeg(T("Vitesse de la marche lente", "Slow walk speed"), T("Part du stick quand on tient Marcher", "Stick share while holding Walk"), "walk_scale", new[] { "0.2", "0.3", "0.4", "0.5", "0.6", "0.8" }, new[] { "0,2", "0,3", "0,4", "0,5", "0,6", "0,8" }, "0.4"));
            l.Add(CtlSw(T("Piloter avec la souris", "Fly with the mouse"), T("Avion et hélicoptère : la souris tangue et roule", "Plane and helicopter: the mouse pitches and rolls"), "flight_mouse", "0"));
            l.Add(CtlSeg(T("Amplitude des énigmes à la souris", "Mouse puzzle range"), T("Mouvement pour pousser un stick à fond", "Movement for a full stick"), "stick_drag_range", new[] { "100", "200", "400", "800", "1600" }, new[] { "100", "200", "400", "800", "1600" }, "400"));
            foreach (var b in Bindings)
            {
                string key = b[0], name = T(b[1], b[2]);
                l.Add(PathOpt(name, "", () => ControlGet(key, "none"), T("Changer", "Change"), () => BindKey(key, name)));
            }
            l.Add(Button(T("Revenir aux touches d'origine", "Back to the original keys"), T("Votre fichier est gardé à côté (controls.ini.avant-…)", "Your file is kept aside (controls.ini.avant-…)"), T("Revenir", "Reset"), () =>
            {
                if (!File.Exists(ControlsFile)) { Log(T("Vous avez déjà les touches d'origine.", "You already have the original keys.")); return; }
                if (MessageBox.Show(this, T("Revenir aux touches d'origine de LARP ?", "Go back to LARP's original keys?"), "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                try { File.Move(ControlsFile, ControlsFile + ".avant-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")); Log(T("Touches d'origine remises.", "Original keys back.")); } catch (Exception ex) { Log(ex.Message); }
            }));
            return l;
        }
    }
}
