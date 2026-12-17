
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Diagnostics;
class TestLarp {
 static BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
 static void Check(bool ok,string why) { if(!ok) throw new Exception(why); Console.WriteLine("PASS "+why); }
 [STAThread] static void Main(string[] args) {
  var assembly=Assembly.LoadFrom(args[0]); var type=assembly.GetType("VIctoryLauncher.LauncherForm");
  var form=FormatterServices.GetUninitializedObject(type); string folder=Path.GetFullPath(args[1]); Directory.CreateDirectory(folder);
  string cfg=Path.Combine(folder,"launcher.ini"), engine=Path.GetFullPath(args[2]);
  File.WriteAllText(cfg,"engine=larp\nlarp_dir="+engine+"\nlarp_console=s\n");
  foreach(var pair in new[]{new object[]{"settingsFile",cfg},new object[]{"settingsLock",new object()},new object[]{"root",folder},new object[]{"dataRoot",Path.Combine(folder,"luz")},new object[]{"gameBox",new TextBox{Text=@"G:\Jeux\leonida"}}}) type.GetField((string)pair[0],flags).SetValue(form,pair[1]);
  Func<string,object> get=n=>type.GetProperty(n,flags).GetValue(form,null);
  Check((string)get("EngineChoice")=="larp","LARP engine selected");
  File.WriteAllText(cfg,"larp_dir="+engine+"\n");
  Check((string)get("EngineChoice")=="larp","new installations default to LARP");
  File.WriteAllText(cfg,"engine=larp\nlarp_dir="+engine+"\nlarp_console=s\n");
  Check((string)get("EngineExe")==Path.Combine(engine,"bin","larp.exe"),"game executable points to LARP");
  Check((string)get("EngineCacheDir")==Path.Combine(engine,"cache"),"LARP cache isolated");
  Check((string)get("SavesDir")==Path.Combine(engine,"data","7952987A","saves"),"save backup targets LARP");
  Check(((string[])get("GameProcessNames")).SequenceEqual(new[]{"larp"}),"stop command targets larp process");
  var rows=(string[][])type.GetMethod("LeoRows",flags).Invoke(form,null);
  Check(rows.Length==6 && rows.Any(x=>x[3]=="larp_options") && rows.All(x=>x[3]!="preset"),"original six-row shell uses LARP options");
  type.GetMethod("LarpSet",flags).Invoke(form,new object[]{"frame_generation","2x"});
  Check((string)type.GetMethod("LarpGet",flags).Invoke(form,new object[]{"upscaler"})=="fsr" && (string)type.GetMethod("LarpGet",flags).Invoke(form,new object[]{"frame_generator"})=="fsr","Radeon 2x selects compatible FSR upscaler and generator");
  var iniType=assembly.GetType("VIctoryLauncher.LarpConfig");string ini=Path.Combine(folder,"settings.ini");File.WriteAllText(ini,";keep\n[picture]\nupscaler=default\n[menu]\nprompts=playstation\n");
  iniType.GetMethod("Set",flags).Invoke(null,new object[]{ini,"upscaler","fsr","picture"});
  Check((string)iniType.GetMethod("Get",flags).Invoke(null,new object[]{ini,"prompts","?","menu"})=="playstation" && File.ReadAllText(ini).Contains(";keep"),"settings preserve other sections and comments");
  Directory.CreateDirectory(Path.Combine(folder,"engine","bin"));Directory.CreateDirectory(Path.Combine(folder,"game space"));File.WriteAllText(Path.Combine(folder,"engine","bin","larp.exe"),"fixture");File.WriteAllText(Path.Combine(folder,"game space","game_scarlett_master.exe"),"fixture");
  object[] values={Path.Combine(folder,"engine"),Path.Combine(folder,"game space"),"s","2500","60","1","pad","playstation","1",Type.Missing,Type.Missing,false};
  var psi=(ProcessStartInfo)type.GetMethod("LarpStartInfo",flags).Invoke(null,values);
  Check(psi.Arguments.Contains("--console series-s") && psi.Arguments.Contains("--stream-budget 2500") && psi.EnvironmentVariables["LARP_PROMPTS"]=="playstation" && psi.EnvironmentVariables["LARP_CONTROLS"]=="pad","launch options and PS5 mapping");
  Check(!psi.EnvironmentVariables.ContainsKey("LARP_FRAME_GENERATION"),"frame generation not forced over F10 settings");
  File.WriteAllText(Path.Combine(folder,"engine","bin","vodka.exe"),"fixture");object[] vv=(object[])values.Clone();vv[10]=Path.Combine(folder,"shared data");vv[11]=true;
  var vp=(ProcessStartInfo)type.GetMethod("LarpStartInfo",flags).Invoke(null,vv);
  Check(vp.FileName.EndsWith("vodka.exe") && vp.EnvironmentVariables["LARP_DATA_DIR"]==Path.Combine(folder,"shared data") && vp.EnvironmentVariables["LARP_MODS_DIR"]==Path.Combine(folder,"engine","mods") && !psi.EnvironmentVariables.ContainsKey("LARP_MODS_DIR"),"VODKA starts vodka.exe with the shared saves and our mods");
  string rz=Path.Combine(folder,"rdna-zip","vodka-win64"),rr=Path.Combine(folder,"rdna-rt"),rt=Path.Combine(folder,"rdna-target");
  Directory.CreateDirectory(Path.Combine(rz,"shader-replace"));File.WriteAllText(Path.Combine(rz,"vodka.exe"),"x");File.WriteAllText(Path.Combine(rz,"vodka-launcher.exe"),"x");File.WriteAllText(Path.Combine(rz,"shader-replace","a.dxil"),"x");
  Directory.CreateDirectory(Path.Combine(rr,"D3D12"));Directory.CreateDirectory(Path.Combine(rr,"fsr"));File.WriteAllText(Path.Combine(rr,"D3D12","D3D12Core.dll"),"x");File.WriteAllText(Path.Combine(rr,"fsr","f.dll"),"x");File.WriteAllText(Path.Combine(rr,"SDL3.dll"),"x");
  var place=type.GetMethod("VodkaRdnaPlace",flags);bool noRt=false;try{place.Invoke(null,new object[]{Path.Combine(folder,"rdna-zip"),rt,Path.Combine(folder,"nope"),"v0.7.0"});}catch(TargetInvocationException ex){noRt=ex.InnerException is InvalidOperationException;}
  Check(noRt,"VODKA Radeon refuses to install without LARP AMD's runtimes");
  var un=assembly.GetType("VIctoryLauncher.Unelevated");var psiT=new ProcessStartInfo("C:\\g\\vodka.exe","run \"x\" --execute");psiT.EnvironmentVariables["ZED"]="1";psiT.EnvironmentVariables["ABE"]="2";
  Check((string)un.GetMethod("CommandLine",flags).Invoke(null,new object[]{psiT,"C:\\l\\play.log"})=="cmd.exe /d /s /c \"\"C:\\g\\vodka.exe\" run \"x\" --execute >> \"C:\\l\\play.log\" 2>&1\"","unelevated start writes the game output to the log through cmd.exe");
  string eb=(string)un.GetMethod("EnvBlock",flags).Invoke(null,new object[]{psiT.EnvironmentVariables});Check((eb.StartsWith("ABE=2\0") || eb.Contains("\0ABE=2\0")) && eb.Contains("\0ZED=1\0") && eb.IndexOf("ABE=2")<eb.IndexOf("ZED=1") && eb.EndsWith("\0\0"),"unelevated environment block is sorted and double-terminated");
  var xp=assembly.GetType("VIctoryLauncher.XPad");
  var ed=(System.Collections.Generic.List<ushort>)xp.GetMethod("Edges",flags).Invoke(null,new object[]{(ushort)0x1000,(ushort)0x3000});
  Check(ed.Count==1 && ed[0]==0x2000,"gamepad: only the newly pressed button counts (B pressed while A is held)");
  Check((ushort)xp.GetMethod("Combine",flags).Invoke(null,new object[]{(ushort)0,(short)0,(short)-20000})==0x2 && (ushort)xp.GetMethod("Combine",flags).Invoke(null,new object[]{(ushort)0,(short)5000,(short)5000})==0,"gamepad: the left stick acts as a d-pad beyond its dead zone only");
  bool pct=false;try{psiT.Arguments="%PATH%";un.GetMethod("CommandLine",flags).Invoke(null,new object[]{psiT,"x"});}catch(TargetInvocationException){pct=true;}Check(pct,"a % in the engine command is refused");
  place.Invoke(null,new object[]{Path.Combine(folder,"rdna-zip"),rt,rr,"v0.7.0"});
  Check(File.Exists(Path.Combine(rt,"bin","vodka.exe")) && File.Exists(Path.Combine(rt,"bin","shader-replace","a.dxil")) && File.Exists(Path.Combine(rt,"bin","D3D12","D3D12Core.dll")) && File.Exists(Path.Combine(rt,"bin","fsr","f.dll")) && File.Exists(Path.Combine(rt,"bin","SDL3.dll")) && !File.Exists(Path.Combine(rt,"bin","vodka-launcher.exe")) && File.ReadAllText(Path.Combine(rt,"BUILD.txt")).StartsWith("v0.7.0"),"VODKA Radeon install: exe, replacements and AMD runtimes, not the zip's launcher");
  values[3]="2500 --bad";bool refused=false;try{type.GetMethod("LarpStartInfo",flags).Invoke(null,values);}catch(TargetInvocationException ex){refused=ex.InnerException is ArgumentException;}
  Check(refused,"invalid command-line budget refused");
  var sa=type.GetMethod("ShaderArgs",flags);object[] sp={"a.frag","a.frag.spv",null,null,true,null};
  Check((string)sa.Invoke(null,sp)!=null && (string)sp[5]=="glslc.exe","glsl goes to glslc");
  sp=new object[]{"a.hlsl","a.hlsl.spv","ps_6_0","main",true,null};
  Check(((string)sa.Invoke(null,sp)).Contains("-spirv") && (string)sp[5]=="dxc.exe","hlsl goes to dxc with spirv");
  sp=new object[]{"a.hlsl","o","ps_6_0 & calc","main",true,null};
  Check(sa.Invoke(null,sp)==null,"hlsl profile with injection refused");
  var ls=assembly.GetType("VIctoryLauncher.LiveStats");object[] ra={0.0,0.0};ls.GetMethod("Ram",flags).Invoke(null,ra);
  var gl=ls.GetMethod("GpuLoad",flags);gl.Invoke(null,null);System.Threading.Thread.Sleep(1200);float g1=(float)gl.Invoke(null,null);
  Check((double)ra[1]>1 && (double)ra[0]>0 && (double)ra[0]<(double)ra[1],"live tiles read the PC memory");
  Check(g1>=-1f && g1<=1f,"live tiles read a GPU load between 0 and 1 (or none)");
  var hk=assembly.GetType("VIctoryLauncher.OverlayHud").GetMethod("FreeKeys",flags);
  Check(((string[])hk.Invoke(null,new object[]{"jump=Space; map=F9"}))[0]=="F4","overlay takes F4 when the game does not use it");
  Check(((string[])hk.Invoke(null,new object[]{"photo = F4"}))[0]=="F6","overlay skips F4 when the game binds it");
  string dini=Path.Combine(folder,"draws.ini");File.WriteAllText(dini,";keep"+Environment.NewLine+"[untested]"+Environment.NewLine+"grass_lod = 2"+Environment.NewLine+"tree_quality = low"+Environment.NewLine+"small_cull_threshold = 2"+Environment.NewLine);
  var ld=type.GetMethod("LarpUndoLowDraws",flags);int changed=(int)ld.Invoke(null,new object[]{dini});string dtext=File.ReadAllText(dini);
  Check(changed==2 && dtext.Contains("grass_lod = 2") && dtext.Contains("tree_quality = default") && dtext.Contains("small_cull_threshold = default") && dtext.Contains(";keep"),"the 1.0.40 low-draw settings are undone, the player's own value kept");
  Check((int)ld.Invoke(null,new object[]{dini})==0,"undo happens only once");
  var dm=type.GetMethod("DllMissing",flags);string dbin=Path.Combine(folder,"dllbin");Directory.CreateDirectory(Path.Combine(dbin,"fsr"));
  File.WriteAllText(Path.Combine(dbin,"msvcp140.dll"),"x");File.WriteAllText(Path.Combine(dbin,"fsr","amd_fidelityfx_loader_dx12.dll"),"x");
  var dmiss=(System.Collections.Generic.List<string>)dm.Invoke(null,new object[]{dbin,false});
  Check(dmiss.Contains("SDL3.dll") && !dmiss.Contains("msvcp140.dll") && !dmiss.Any(x=>x.StartsWith("dlss")),"missing DLLs found, NVIDIA ones only on NVIDIA");
  Check(((System.Collections.Generic.List<string>)dm.Invoke(null,new object[]{dbin,true})).Contains(@"dlss\nvngx_dlss.dll"),"NVIDIA DLLs required on a GeForce");
  string alog="x 14.4 fps, 69.4 ms/frame (10.8 ms preparing: copies 0.1 ms 0.3 MB; 0.0 ms on the GPU; 0.1 ms copying back 0.0 MB), 9286 draws/frame; dropped"+Environment.NewLine+"60.0 fps, 16.7 ms/frame (1.0 ms preparing: copies 0.1 ms 0.0 MB; 0.0 ms on the GPU; 0.1 ms copying back 0.0 MB), 12 draws/frame; dropped"+Environment.NewLine+"18.4 fps, 54.5 ms/frame (9.9 ms preparing: copies 0.1 ms 0.3 MB; 0.1 ms on the GPU; 0.1 ms copying back 0.0 MB), 7310 draws/frame; dropped";
  var ap=(System.Collections.Generic.List<double[]>)type.GetMethod("AbParse",flags).Invoke(null,new object[]{alog});
  Check(ap.Count==3 && ap[0][0]==69.4 && ap[0][1]==9286,"A/B test reads ms per frame and draws from the game log");
  Check(Math.Abs((double)type.GetMethod("AbMs",flags).Invoke(null,new object[]{ap})-61.95)<0.01,"A/B test averages only in-game samples (menus ignored)");
  Check((double)type.GetMethod("AbMs",flags).Invoke(null,new object[]{new System.Collections.Generic.List<double[]>()})==-1,"A/B test says no measure without an in-game sample");
  var ft=type.GetMethod("FanTarget",flags);Func<string,int,int> fan=(m,t)=>(int)ft.Invoke(null,new object[]{m,t});
  Check(fan("quiet",20)==30 && fan("quiet",50)==35 && fan("balanced",65)==60 && fan("perf",72)==90,"fan curves: floor 30 %, interpolated between points");
  Check(fan("quiet",80)>=90 && fan("quiet",76)==75 && fan("balanced",95)==100 && fan("max",10)==100,"fan: at least 90 % from 80 C, max mode always 100");
  if (Environment.GetEnvironmentVariable("LEONIDA_TEST_GPU") == "1") {
   object[] fargs={null};var fb=assembly.GetType("VIctoryLauncher.GpuFanBackend").GetMethod("Create",flags).Invoke(null,fargs);
   Console.WriteLine("INFO fan backend on this PC: "+(fb==null?"none ("+fargs[0]+")":fb.GetType().Name));
  } else Console.WriteLine("INFO optional GPU fan driver probe skipped");
  var pp=type.GetMethod("PipelinesPendingIn",flags);
  Check((int)pp.Invoke(null,new object[]{alog+" dropped per frame: 0 without a host pipeline (83578 being made), 0"+Environment.NewLine+"x (120 being made)"})==120,"pending pipelines: the last count of the log is used");
  Check((int)pp.Invoke(null,new object[]{"nothing here"})==0 && (int)pp.Invoke(null,new object[]{null})==0,"pending pipelines: no count means none");
  sp=new object[]{"a.txt","o",null,null,true,null};
  Check(sa.Invoke(null,sp)==null,"unknown shader extension refused");
 }
}
