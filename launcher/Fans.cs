// Leonida Nights : Outils > « Ventilation de la carte graphique ». Règle le ventilateur sans ouvrir MSI Afterburner.
// NVIDIA : NVAPI (nvapi64.dll, interface privée du pilote : mêmes appels et mêmes structures que LibreHardwareMonitor).
// AMD : ADL Overdrive5 (atiadlxx.dll ; les cartes récentes qui ne l'exposent pas sont refusées proprement).
// Garde-fous : jamais sous 30 %, au moins 90 % dès 80 °C, retour au mode automatique du pilote si la température
// n'est plus lisible, si un réglage échoue ou quand le lanceur se ferme.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace VIctoryLauncher
{
    // Un ventilateur de carte graphique : lecture (%, tours/min, température) et réglage.
    internal abstract class GpuFanBackend
    {
        /// Vrai si le lanceur précédent s'est arrêté sans rendre la carte (marqueur fan_dirty) : les réglages lus au démarrage ne sont alors pas ceux d'origine.
        internal static bool WasDirty;
        public string Name = "", Api = "";
        public int Min = 0, Max = 100;
        public abstract bool Read(out int percent, out int rpm, out int tempC); // tempC = -1 si illisible
        public abstract bool Set(int percent);
        public abstract bool Auto();
        // Cartes AMD récentes (Overdrive 8) : la courbe (5 points température → %) est écrite dans la carte, qui la suit seule.
        public virtual bool OnCard { get { return false; } }
        public virtual bool SetCurve(int[][] points) { return false; }

        protected static IntPtr Buf(int size, int version)
        {
            IntPtr p = Marshal.AllocHGlobal(size);
            Marshal.Copy(new byte[size], 0, p, size);
            if (version != 0) Marshal.WriteInt32(p, 0, version);
            return p;
        }

        public static GpuFanBackend Create(out string why)
        {
            string a, b;
            var nv = NvFan.TryCreate(out a);
            if (nv != null) { why = ""; return nv; }
            var amd = AmdFan.TryCreate(out b);
            if (amd != null) { why = ""; return amd; }
            string c;
            var od8 = AmdOd8Fan.TryCreate(out c);
            if (od8 != null) { why = ""; return od8; }
            why = a + "\n" + b + "\n" + c;
            return null;
        }
    }

    sealed class NvFan : GpuFanBackend
    {
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr Query(uint id);
        delegate int DInit();
        delegate int DEnum([Out] IntPtr[] handles, out int count);
        delegate int DBuf(IntPtr gpu, IntPtr buf);
        delegate int DThermal(IntPtr gpu, int sensor, IntPtr buf);
        delegate int DName(IntPtr gpu, StringBuilder name);

        // Tailles des structures du pilote (version = taille | numéro << 16).
        const int StatusSize = 1704, ControlSize = 1452, ThermalSize = 68;
        IntPtr gpu;
        int rcStatus = -99, rcThermal = -99, rcControl = -99, rcSet = -99;
        DBuf getStatus, getControl, setControl;
        DThermal thermal;

        static T Fn<T>(uint id) where T : class
        {
            IntPtr p = Query(id);
            return p == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer(p, typeof(T)) as T;
        }

        public static NvFan TryCreate(out string why)
        {
            why = "";
            try
            {
                if (!Environment.Is64BitProcess) { why = "NVAPI : 64 bits requis"; return null; }
                var init = Fn<DInit>(0x0150E828); var enumGpus = Fn<DEnum>(0xE5AC921F);
                int irc = init == null ? -1 : init();
                if (init == null || enumGpus == null || irc != 0) { why = "NVAPI absent ou refusé (code " + irc + ")"; return null; }
                var handles = new IntPtr[64]; int n;
                if (enumGpus(handles, out n) != 0 || n < 1) { why = "NVAPI : aucune carte"; return null; }
                var f = new NvFan { gpu = handles[0], Api = "NVAPI", Name = "NVIDIA" };
                f.getStatus = Fn<DBuf>(0x35AED5E8); f.getControl = Fn<DBuf>(0x814B209F); f.setControl = Fn<DBuf>(0xA58971A5);
                f.thermal = Fn<DThermal>(0xE3640A56);
                var name = Fn<DName>(0xCEEE8E9F);
                if (name != null) { var sb = new StringBuilder(64); if (name(f.gpu, sb) == 0) f.Name = sb.ToString(); }
                if (f.getStatus == null || f.getControl == null || f.setControl == null || f.thermal == null) { why = "NVAPI : ventilateur non exposé par ce pilote"; return null; }
                int pct, rpm, temp;
                if (!f.Read(out pct, out rpm, out temp) || temp < 0) { why = "NVAPI : ventilateur ou température illisible (état " + f.rcStatus + ", température " + f.rcThermal + ", fonctions " + (f.getStatus != null) + "/" + (f.getControl != null) + "/" + (f.setControl != null) + "/" + (f.thermal != null) + ")"; return null; }
                return f;
            }
            catch (Exception e) { why = "NVAPI : " + e.GetType().Name; return null; }
        }

        public override bool Read(out int percent, out int rpm, out int tempC)
        {
            percent = rpm = 0; tempC = -1;
            IntPtr s = Buf(StatusSize, StatusSize | (1 << 16)), t = Buf(ThermalSize, ThermalSize | (2 << 16));
            try
            {
                rcStatus = getStatus(gpu, s);
                if (rcStatus != 0 || Marshal.ReadInt32(s, 4) < 1) return false;
                rpm = Marshal.ReadInt32(s, 40 + 4); Min = Marshal.ReadInt32(s, 40 + 8); Max = Marshal.ReadInt32(s, 40 + 12); percent = Marshal.ReadInt32(s, 40 + 16);
                if (Max <= 0) Max = 100;
                rcThermal = thermal(gpu, 15, t);
                if (rcThermal == 0 && Marshal.ReadInt32(t, 4) > 0)
                {
                    int v = Marshal.ReadInt32(t, 8 + 12); // température du premier capteur
                    if (v > 0 && v < 130) tempC = v;
                }
                return true;
            }
            finally { Marshal.FreeHGlobal(s); Marshal.FreeHGlobal(t); }
        }

        bool Write(bool manual, int percent)
        {
            IntPtr c = Buf(ControlSize, ControlSize | (1 << 16));
            try
            {
                rcControl = getControl(gpu, c);
                if (rcControl != 0) return false;
                int count = Marshal.ReadInt32(c, 8);
                if (count < 1 || count > 32) return false;
                for (int i = 0; i < count; i++)
                {
                    Marshal.WriteInt32(c, 44 + i * 44 + 4, manual ? percent : 0);
                    Marshal.WriteInt32(c, 44 + i * 44 + 8, manual ? 1 : 0);
                }
                rcSet = setControl(gpu, c);
                return rcSet == 0;
            }
            finally { Marshal.FreeHGlobal(c); }
        }

        public string Codes { get { return "état " + rcStatus + ", température " + rcThermal + ", lecture réglage " + rcControl + ", écriture " + rcSet; } }
        public override bool Set(int percent) { return Write(true, Math.Max(Min, Math.Min(Max, percent))); }
        public override bool Auto() { return Write(false, 0); }
    }

    sealed class AmdFan : GpuFanBackend
    {
        delegate IntPtr DAlloc(int size);
        static readonly DAlloc Alloc = delegate(int size) { return Marshal.AllocHGlobal(size); }; // gardé en vie : ADL le rappelle
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Main_Control_Create(DAlloc cb, int connected, ref IntPtr ctx);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr ctx, ref int n);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Adapter_AdapterInfo_Get(IntPtr ctx, IntPtr info, int size);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Overdrive5_FanSpeedInfo_Get(IntPtr ctx, int adapter, int controller, IntPtr info);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Overdrive5_FanSpeed_Get(IntPtr ctx, int adapter, int controller, IntPtr val);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Overdrive5_FanSpeed_Set(IntPtr ctx, int adapter, int controller, IntPtr val);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Overdrive5_FanSpeedToDefault_Set(IntPtr ctx, int adapter, int controller);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_OverdriveN_Temperature_Get(IntPtr ctx, int adapter, int type, ref int temp);

        const int InfoStride = 1572; // taille d'ADLAdapterInfo
        IntPtr ctx; int adapter;

        public static AmdFan TryCreate(out string why)
        {
            why = "";
            try
            {
                if (!Environment.Is64BitProcess) { why = "ADL : 64 bits requis"; return null; }
                var f = new AmdFan { Api = "ADL" };
                if (ADL2_Main_Control_Create(Alloc, 1, ref f.ctx) != 0) { why = "ADL absent (pas de carte AMD)"; return null; }
                int n = 0;
                if (ADL2_Adapter_NumberOfAdapters_Get(f.ctx, ref n) != 0 || n < 1 || n > 64) { why = "ADL : aucune carte"; return null; }
                IntPtr info = Marshal.AllocHGlobal(n * InfoStride);
                try
                {
                    Marshal.Copy(new byte[n * InfoStride], 0, info, n * InfoStride);
                    if (ADL2_Adapter_AdapterInfo_Get(f.ctx, info, n * InfoStride) != 0) { why = "ADL : liste des cartes illisible"; return null; }
                    bool found = false;
                    for (int i = 0; i < n && !found; i++)
                    {
                        IntPtr a = new IntPtr(info.ToInt64() + (long)i * InfoStride);
                        string udid = Marshal.PtrToStringAnsi(new IntPtr(a.ToInt64() + 8), 256) ?? "";
                        udid = udid.Split('\0')[0];
                        if (!Regex.IsMatch(udid, "PCI_VEN_1002", RegexOptions.IgnoreCase) || Marshal.ReadInt32(a, 792) != 1) continue;
                        f.adapter = Marshal.ReadInt32(a, 4);
                        f.Name = (Marshal.PtrToStringAnsi(new IntPtr(a.ToInt64() + 280), 256) ?? "").Split('\0')[0];
                        found = true;
                    }
                    if (!found) { why = "ADL : aucune carte AMD"; return null; }
                }
                finally { Marshal.FreeHGlobal(info); }
                IntPtr fi = Buf(24, 24);
                try
                {
                    if (ADL2_Overdrive5_FanSpeedInfo_Get(f.ctx, f.adapter, 0, fi) != 0 || (Marshal.ReadInt32(fi, 4) & 2) == 0)
                    { why = "ADL : cette carte AMD ne laisse pas régler son ventilateur (Overdrive5 non pris en charge)"; return null; }
                    f.Min = Marshal.ReadInt32(fi, 8); f.Max = Marshal.ReadInt32(fi, 12);
                    if (f.Max <= 0) f.Max = 100;
                }
                finally { Marshal.FreeHGlobal(fi); }
                int pct, rpm, temp;
                if (!f.Read(out pct, out rpm, out temp) || temp < 0) { why = "ADL : ventilateur ou température illisible sur cette carte"; return null; }
                return f;
            }
            catch (Exception e) { why = "ADL : " + e.GetType().Name; return null; }
        }

        int Speed(int type)
        {
            IntPtr v = Buf(16, 16);
            try { Marshal.WriteInt32(v, 4, type); return ADL2_Overdrive5_FanSpeed_Get(ctx, adapter, 0, v) == 0 ? Marshal.ReadInt32(v, 8) : -1; }
            finally { Marshal.FreeHGlobal(v); }
        }

        public override bool Read(out int percent, out int rpm, out int tempC)
        {
            percent = Speed(1); rpm = Speed(2); tempC = -1;
            int t = 0;
            if (ADL2_OverdriveN_Temperature_Get(ctx, adapter, 1, ref t) == 0 && t / 1000 > 0 && t / 1000 < 130) tempC = t / 1000;
            return percent >= 0;
        }

        public override bool Set(int percent)
        {
            IntPtr v = Buf(16, 16);
            try
            {
                Marshal.WriteInt32(v, 4, 1); Marshal.WriteInt32(v, 8, Math.Max(Min, Math.Min(Max, percent))); Marshal.WriteInt32(v, 12, 1);
                return ADL2_Overdrive5_FanSpeed_Set(ctx, adapter, 0, v) == 0;
            }
            finally { Marshal.FreeHGlobal(v); }
        }

        public override bool Auto() { return ADL2_Overdrive5_FanSpeedToDefault_Set(ctx, adapter, 0) == 0; }
    }

    // Radeon RX 5000 et plus : Overdrive 8. Mêmes appels et mêmes numéros de réglages que le projet TempMonitor (AmdOd8.cs).
    sealed class AmdOd8Fan : GpuFanBackend
    {
        const int Count = 77, FanZero = 15, FanT1 = 19, FanS5 = 28, PowerMode = 36;
        const int CapZero = 1 << 9, CapCurve = 1 << 13, CapPower = 1 << 16;
        delegate IntPtr DAlloc(int size);
        static readonly DAlloc Alloc = delegate(int size) { return Marshal.AllocHGlobal(size); };
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Main_Control_Create(DAlloc cb, int connected, ref IntPtr ctx);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr ctx, ref int n);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Adapter_AdapterInfo_Get(IntPtr ctx, IntPtr info, int size);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Overdrive_Caps(IntPtr ctx, int adapter, ref int supported, ref int enabled, ref int version);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Overdrive8_Init_SettingX2_Get(IntPtr ctx, int adapter, ref int caps, ref int n, ref IntPtr list);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Overdrive8_Current_SettingX2_Get(IntPtr ctx, int adapter, ref int n, ref IntPtr list);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_Overdrive8_Setting_Set(IntPtr ctx, int adapter, IntPtr set, IntPtr current);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)] static extern int ADL2_Adapter_RegValueInt_Get(IntPtr ctx, int adapter, int option, string sub, string key, ref int value);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)] static extern int ADL2_Adapter_RegValueInt_Set(IntPtr ctx, int adapter, int option, string sub, string key, int value);
        [DllImport("atiadlxx.dll", CallingConvention = CallingConvention.Cdecl)] static extern int ADL2_OverdriveN_Temperature_Get(IntPtr ctx, int adapter, int type, ref int temp);

        IntPtr ctx; int adapter, caps, autoDefault = 1;
        int[] min, max, orig;
        bool changed;
        public override bool OnCard { get { return true; } }

        public static AmdOd8Fan TryCreate(out string why)
        {
            why = "";
            try
            {
                if (!Environment.Is64BitProcess) { why = "ADL Overdrive8 : 64 bits requis"; return null; }
                IntPtr ctx = IntPtr.Zero;
                if (ADL2_Main_Control_Create(Alloc, 1, ref ctx) != 0) { why = "ADL absent (pas de carte AMD)"; return null; }
                int n = 0;
                if (ADL2_Adapter_NumberOfAdapters_Get(ctx, ref n) != 0 || n < 1 || n > 64) { why = "ADL : aucune carte"; return null; }
                IntPtr info = Marshal.AllocHGlobal(n * 1572);
                try
                {
                    Marshal.Copy(new byte[n * 1572], 0, info, n * 1572);
                    if (ADL2_Adapter_AdapterInfo_Get(ctx, info, n * 1572) != 0) { why = "ADL : liste des cartes illisible"; return null; }
                    for (int i = 0; i < n; i++)
                    {
                        IntPtr a = new IntPtr(info.ToInt64() + (long)i * 1572);
                        string udid = (Marshal.PtrToStringAnsi(new IntPtr(a.ToInt64() + 8), 256) ?? "").Split('\0')[0];
                        if (!Regex.IsMatch(udid, "PCI_VEN_1002", RegexOptions.IgnoreCase) || Marshal.ReadInt32(a, 792) != 1) continue;
                        int idx = Marshal.ReadInt32(a, 4);
                        var f = Probe(ctx, idx, out why);
                        if (f != null) { f.Name = (Marshal.PtrToStringAnsi(new IntPtr(a.ToInt64() + 280), 256) ?? "").Split('\0')[0]; return f; }
                    }
                }
                finally { Marshal.FreeHGlobal(info); }
                if (why.Length == 0) why = "ADL Overdrive8 : aucune carte AMD";
                return null; // shortcut: le contexte ADL n'est pas détruit (quelques Ko), à régler si on sonde en boucle
            }
            catch (Exception e) { why = "ADL Overdrive8 : " + e.GetType().Name; return null; }
        }

        static AmdOd8Fan Probe(IntPtr ctx, int adapter, out string why)
        {
            int sup = 0, en = 0, ver = 0;
            if (ADL2_Overdrive_Caps(ctx, adapter, ref sup, ref en, ref ver) != 0 || ver != 8) { why = "ADL Overdrive8 : version " + ver + " au lieu de 8"; return null; }
            int caps = 0, n = Count; IntPtr list = IntPtr.Zero;
            int rc = ADL2_Overdrive8_Init_SettingX2_Get(ctx, adapter, ref caps, ref n, ref list);
            if (rc != 0 || list == IntPtr.Zero || n <= FanS5) { why = "ADL Overdrive8 : limites illisibles (code " + rc + ")"; return null; }
            var min = new int[n]; var max = new int[n]; var def = new int[n];
            for (int i = 0; i < n; i++) { min[i] = Marshal.ReadInt32(list, i * 16 + 4); max[i] = Marshal.ReadInt32(list, i * 16 + 8); def[i] = Marshal.ReadInt32(list, i * 16 + 12); } // { id, min, max, défaut }
            Marshal.FreeHGlobal(list);
            if ((caps & CapCurve) == 0) { why = "ADL Overdrive8 : cette carte n'expose pas de courbe de ventilateur"; return null; }
            int[] cur = ReadCurrent(ctx, adapter);
            if (cur == null || cur.Length <= FanS5) { why = "ADL Overdrive8 : réglages actuels illisibles"; return null; }
            if (WasDirty)
            {   // plantage au tour d'avant : la courbe lue est celle du lanceur, on revient aux valeurs par défaut de la carte
                cur = (int[])cur.Clone();
                for (int id = FanT1; id <= FanS5; id++) cur[id] = def[id];
                if ((caps & CapZero) != 0 && cur.Length > FanZero) cur[FanZero] = def[FanZero];
            }
            var f = new AmdOd8Fan { ctx = ctx, adapter = adapter, caps = caps, min = min, max = max, orig = cur, Api = "ADL Overdrive8" };
            try { int v = 1; ADL2_Adapter_RegValueInt_Get(ctx, adapter, 1, null, "IsAutoDefault", ref v); f.autoDefault = v; } catch (Exception) { }
            why = "";
            return f;
        }

        static int[] ReadCurrent(IntPtr ctx, int adapter)
        {
            int n = Count; IntPtr list = IntPtr.Zero;
            if (ADL2_Overdrive8_Current_SettingX2_Get(ctx, adapter, ref n, ref list) != 0 || list == IntPtr.Zero || n < 1) return null;
            var r = new int[n]; Marshal.Copy(list, r, 0, n); Marshal.FreeHGlobal(list);
            return r;
        }

        bool Apply(int[][] items) // { identifiant, valeur }
        {
            int size = Math.Max(Count, min.Length);
            IntPtr set = Buf(4 + size * 12, 0), cur = Buf(4 + size * 4, 0);
            try
            {
                Marshal.WriteInt32(set, 0, Count); Marshal.WriteInt32(cur, 0, Count);
                foreach (var it in items)
                {
                    IntPtr e = new IntPtr(set.ToInt64() + 4 + it[0] * 12);
                    Marshal.WriteInt32(e, 0, it[1]); Marshal.WriteInt32(e, 4, 1); Marshal.WriteInt32(e, 8, 0); // valeur, demandé, sans remise à zéro
                }
                return ADL2_Overdrive8_Setting_Set(ctx, adapter, set, cur) == 0;
            }
            finally { Marshal.FreeHGlobal(set); Marshal.FreeHGlobal(cur); }
        }

        int Clamp(int id, int v) { return id < min.Length && max[id] > min[id] ? Math.Max(min[id], Math.Min(max[id], v)) : v; }

        public override bool Read(out int percent, out int rpm, out int tempC)
        {
            percent = -1; rpm = 0; tempC = -1; // Overdrive 8 ne donne pas le ventilateur en direct : la carte suit sa courbe
            int t = 0;
            if (ADL2_OverdriveN_Temperature_Get(ctx, adapter, 1, ref t) == 0 && t / 1000 > 0 && t / 1000 < 130) tempC = t / 1000;
            return true;
        }

        public override bool SetCurve(int[][] pts)
        {
            if (pts == null || pts.Length != 5) return false;
            // Sans le mode « manuel », la carte ignore la courbe.
            if (!changed && (caps & CapPower) != 0 && orig.Length > PowerMode && orig[PowerMode] != 3 && !Apply(new[] { new[] { PowerMode, 3 } })) return false;
            var items = new System.Collections.Generic.List<int[]>();
            int prev = int.MinValue;
            for (int i = 0; i < 5; i++)
            {
                int tid = FanT1 + i * 2;
                int t = Math.Max(Clamp(tid, pts[i][0]), prev + 1); prev = t;
                items.Add(new[] { tid, t });
                items.Add(new[] { tid + 1, Clamp(tid + 1, pts[i][1]) });
            }
            if ((caps & CapZero) != 0) items.Add(new[] { FanZero, 0 }); // arrêt à l'ouverture désactivé : les petits régimes tournent vraiment
            if (!Apply(items.ToArray())) return false;
            if (!changed) { try { ADL2_Adapter_RegValueInt_Set(ctx, adapter, 1, null, "IsAutoDefault", 0); } catch (Exception) { } }
            changed = true;
            return true;
        }

        public override bool Set(int percent) { return SetCurve(new[] { new[] { 40, percent }, new[] { 50, percent }, new[] { 60, percent }, new[] { 70, percent }, new[] { 80, Math.Max(percent, 90) } }); }

        // Remet la courbe, l'arrêt à l'ouverture et le mode de réglage d'origine.
        public override bool Auto()
        {
            if (!changed) return true;
            var items = new System.Collections.Generic.List<int[]>();
            for (int id = FanT1; id <= FanS5; id++) items.Add(new[] { id, orig[id] });
            if ((caps & CapZero) != 0) items.Add(new[] { FanZero, orig[FanZero] });
            bool ok = Apply(items.ToArray());
            if ((caps & CapPower) != 0 && orig.Length > PowerMode && orig[PowerMode] != 3) ok &= Apply(new[] { new[] { PowerMode, orig[PowerMode] } });
            try { ADL2_Adapter_RegValueInt_Set(ctx, adapter, 1, null, "IsAutoDefault", autoDefault); } catch (Exception) { }
            changed = false;
            return ok;
        }
    }

    partial class LauncherForm
    {
        // Courbes température (°C) → ventilateur (%). « auto » n'a pas de courbe : le pilote décide.
        internal static readonly string[] FanModes = { "auto", "quiet", "balanced", "perf", "max" };
        static readonly int[][] FanQuiet = { new[] { 40, 30 }, new[] { 60, 40 }, new[] { 70, 55 }, new[] { 76, 75 }, new[] { 80, 100 } };
        static readonly int[][] FanBalanced = { new[] { 40, 35 }, new[] { 55, 45 }, new[] { 65, 60 }, new[] { 72, 75 }, new[] { 78, 100 } };
        static readonly int[][] FanMax = { new[] { 40, 100 }, new[] { 50, 100 }, new[] { 60, 100 }, new[] { 70, 100 }, new[] { 80, 100 } };
        static readonly int[][] FanPerf = { new[] { 40, 50 }, new[] { 55, 60 }, new[] { 65, 75 }, new[] { 72, 90 }, new[] { 78, 100 } };

        // Le ventilateur voulu à cette température : jamais sous 30 %, au moins 90 % dès 80 °C, 100 % en mode « max ».
        internal static int FanTarget(string mode, int tempC)
        {
            if (mode == "max") return 100;
            int[][] c = mode == "quiet" ? FanQuiet : mode == "perf" ? FanPerf : FanBalanced;
            int pct;
            if (tempC <= c[0][0]) pct = c[0][1];
            else if (tempC >= c[c.Length - 1][0]) pct = c[c.Length - 1][1];
            else
            {
                int i = 1;
                while (c[i][0] < tempC) i++;
                pct = c[i - 1][1] + (c[i][1] - c[i - 1][1]) * (tempC - c[i - 1][0]) / (c[i][0] - c[i - 1][0]);
            }
            if (tempC >= 80) pct = Math.Max(pct, 90);
            return Math.Max(30, Math.Min(100, pct));
        }

        internal static int[][] FanPoints(string mode) { return mode == "max" ? FanMax : mode == "quiet" ? FanQuiet : mode == "perf" ? FanPerf : FanBalanced; }

        GpuFanBackend fan;
        string fanWhy = "", fanMode = "auto";
        bool fanTried, fanHooked;
        System.Windows.Forms.Timer fanTimer;

        bool FanInit()
        {
            if (!fanTried) { fanTried = true; GpuFanBackend.WasDirty = ReadSetting("fan_dirty") == "1"; fan = GpuFanBackend.Create(out fanWhy); }
            if (fan != null && !fanHooked)
            {
                fanHooked = true;
                FormClosed += (s, e) => FanBack();
                AppDomain.CurrentDomain.ProcessExit += (s, e) => FanBack();
            }
            return fan != null;
        }

        // Rend le ventilateur au pilote (fermeture du lanceur, mode automatique, mesure impossible).
        void FanBack()
        {
            try { if (fanTimer != null) fanTimer.Stop(); if (fan != null && fanMode != "auto") { fan.Auto(); WriteSetting("fan_dirty", "0"); } } catch (Exception) { }
            fanMode = "auto";
        }

        void FanSetMode(string mode)
        {
            if (!FanInit()) return;
            if (mode == "auto") { FanBack(); WriteSetting("fan_mode", "auto"); Log(T("Ventilation : automatique (pilote).", "Fan: automatic (driver).")); return; }
            fanMode = mode; WriteSetting("fan_mode", mode); WriteSetting("fan_dirty", "1"); // effacé par FanBack ; resté à 1 = la carte n'a pas été rendue
            if (fan.OnCard)
            {   // la carte suit sa courbe seule : rien à surveiller depuis le lanceur
                if (fanTimer != null) fanTimer.Stop();
                if (!fan.SetCurve(FanPoints(mode))) { FanBack(); Log(T("Ventilation : la carte a refusé la courbe, retour au mode automatique.", "Fan: the card refused the curve, back to automatic.")); return; }
                Log(T("Ventilation : mode ", "Fan: mode ") + mode + T(" (courbe écrite dans la carte).", " (curve written to the card)."));
                return;
            }
            if (fanTimer == null) { fanTimer = new System.Windows.Forms.Timer { Interval = 3000 }; fanTimer.Tick += (s, e) => FanTick(); }
            fanTimer.Start();
            if (!FanTick()) { FanFailed(mode); return; }
            Log(T("Ventilation : mode ", "Fan: mode ") + mode + ".");
        }

        // Une mesure, un réglage. Faux = impossible (la carte est déjà rendue au pilote).
        bool FanTick()
        {
            try
            {
                int pct, rpm, temp;
                if (fan == null || fanMode == "auto") return true;
                if (fan.Read(out pct, out rpm, out temp) && temp >= 0 && fan.Set(FanTarget(fanMode, temp))) return true;
            }
            catch (Exception) { }
            FanBack();
            return false;
        }

        static bool IsAdmin()
        {
            try { return new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); }
            catch (Exception) { return false; }
        }

        bool fanAskedAdmin;
        // Le pilote NVIDIA refuse d'écrire le ventilateur sans droits administrateur : on propose de relancer le lanceur ainsi.
        void FanFailed(string mode)
        {
            bool admin = IsAdmin();
            Log(T("Ventilation : réglage impossible, retour au mode automatique", "Fan: could not set it, back to automatic") + (fan is NvFan ? " (" + ((NvFan)fan).Codes + (admin ? "" : T(", lanceur sans droits administrateur", ", launcher not elevated")) + ")." : "."));
            WriteSetting("fan_mode", "auto");
            if (admin || fanAskedAdmin || !(fan is NvFan)) return;
            fanAskedAdmin = true;
            if (MessageBox.Show(this, T("Le pilote NVIDIA n'a pas accepté le réglage : il l'exige en général pour les droits administrateur. Relancer le lanceur en administrateur et appliquer le mode « ", "The NVIDIA driver refused the setting: it usually requires administrator rights. Restart the launcher as administrator and apply mode \"") + mode + T(" » ?", "\"?"), "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                WriteSetting("fan_mode", mode); // remis par FanRestore dans le lanceur relancé
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--wait-pid " + Process.GetCurrentProcess().Id) { Verb = "runas", UseShellExecute = true });
                Close();
            }
            catch (Exception) { WriteSetting("fan_mode", "auto"); } // Windows a refusé l'élévation
        }

        // Au démarrage du lanceur : remet le mode choisi la dernière fois (le ventilateur est rendu au pilote à la fermeture).
        void FanRestore()
        {
            string m = ReadSetting("fan_mode");
            if (ReadSetting("fan_dirty") == "1" && (m == null || m == "auto" || Array.IndexOf(FanModes, m) < 0))
            {   // le lanceur d'avant s'est arrêté sans rendre la carte et le mode voulu est « automatique » : on la rend maintenant
                if (FanInit()) { try { fan.Auto(); WriteSetting("fan_dirty", "0"); } catch (Exception) { } }
                return;
            }
            if (m == null || m == "auto" || Array.IndexOf(FanModes, m) < 0) return;
            if (FanInit()) FanSetMode(m);
        }

        void FanWindow()
        {
            var form = new Form { Text = T("Ventilation de la carte graphique", "Graphics card fan"), StartPosition = FormStartPosition.CenterParent, Size = new Size(520, 430), BackColor = Theme.Back, ForeColor = Theme.Text, MinimizeBox = false, MaximizeBox = false, FormBorderStyle = FormBorderStyle.FixedDialog };
            var head = new Label { Left = 16, Top = 14, Width = 480, Height = 40, Font = new Font(Font.FontFamily, 10f, FontStyle.Bold) };
            var live = new Label { Left = 16, Top = 58, Width = 480, Height = 24 };
            var note = new Label { Left = 16, Top = 300, Width = 480, Height = 84, ForeColor = Theme.Text };
            form.Controls.AddRange(new Control[] { head, live, note });
            string[] fr = { "Automatique (pilote)", "Silencieux (30 % à 40 °C, 100 % à 80 °C)", "Équilibré (35 % à 40 °C, 100 % à 78 °C)", "Performance (50 % à 40 °C, 100 % à 78 °C)", "Maximum (100 % tout le temps)" };
            string[] en = { "Automatic (driver)", "Quiet (30% at 40 °C, 100% at 80 °C)", "Balanced (35% at 40 °C, 100% at 78 °C)", "Performance (50% at 40 °C, 100% at 78 °C)", "Maximum (100% all the time)" };
            var radios = new RadioButton[FanModes.Length];
            bool ready = FanInit();
            for (int i = 0; i < radios.Length; i++)
            {
                string mode = FanModes[i];
                radios[i] = new RadioButton { Left = 24, Top = 96 + i * 34, Width = 470, Height = 28, Text = T(fr[i], en[i]), Enabled = ready, Checked = mode == (fanMode ?? "auto"), ForeColor = Theme.Text };
                radios[i].Click += (s, e) =>
                {
                    if (mode != "auto" && fanMode == "auto" && MessageBox.Show(form, T("Le lanceur va piloter le ventilateur de ta carte. Fonction expérimentale : si la température n'est plus lisible, il rend la main au pilote, et il la rend aussi à la fermeture du lanceur. Continuer ?", "The launcher will drive your card's fan. Experimental: if the temperature can't be read it hands control back to the driver, and it does so when the launcher closes too. Continue?"), "Leonida Nights", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                    { foreach (var r in radios) r.Checked = r == radios[0]; return; }
                    FanSetMode(mode);
                    foreach (var r in radios) r.Checked = FanModes[Array.IndexOf(radios, r)] == fanMode;
                };
                form.Controls.Add(radios[i]);
            }
            Action refresh = () =>
            {
                if (!ready) return;
                int pct, rpm, temp;
                live.Text = fan.Read(out pct, out rpm, out temp)
                    ? T("Température ", "Temperature ") + (temp >= 0 ? temp + " °C" : "?") + "   |   " + (pct >= 0 ? T("ventilateur ", "fan ") + pct + " %   " + rpm + " " + T("tr/min", "rpm") : T("la carte suit sa courbe", "the card follows its curve"))
                    : T("Lecture impossible.", "Cannot read.");
            };
            if (ready)
            {
                head.Text = fan.Name + "  (" + fan.Api + ")";
                note.Text = T("Le ventilateur revient en automatique si le lanceur se ferme ou si la température n'est plus lisible. Plancher de sécurité : jamais sous 30 %, au moins 90 % dès 80 °C. Fonction expérimentale côté NVIDIA : en cas de doute, choisis « Automatique ».", "The fan goes back to automatic if the launcher closes or the temperature can't be read. Safety floor: never below 30%, at least 90% from 80 °C. Experimental on NVIDIA: if in doubt, pick \"Automatic\".");
                refresh();
            }
            else
            {
                head.Text = T("Ventilation non disponible sur cette machine", "Fan control unavailable on this machine");
                live.Text = "";
                note.Text = fanWhy + "\n\n" + T("Le pilote ne laisse pas le lanceur régler ce ventilateur. Rien n'a été modifié.", "The driver does not let the launcher drive this fan. Nothing was changed.");
            }
            var t = new System.Windows.Forms.Timer { Interval = 2000 };
            t.Tick += (s, e) => refresh();
            t.Start();
            form.FormClosed += (s, e) => t.Dispose();
            form.ShowDialog(this);
        }
    }
}
