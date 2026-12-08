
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
  object[] values={Path.Combine(folder,"engine"),Path.Combine(folder,"game space"),"s","2500","60","1","pad","playstation","1",Type.Missing};
  var psi=(ProcessStartInfo)type.GetMethod("LarpStartInfo",flags).Invoke(null,values);
  Check(psi.Arguments.Contains("--console series-s") && psi.Arguments.Contains("--stream-budget 2500") && psi.EnvironmentVariables["LARP_PROMPTS"]=="playstation" && psi.EnvironmentVariables["LARP_CONTROLS"]=="pad","launch options and PS5 mapping");
  Check(!psi.EnvironmentVariables.ContainsKey("LARP_FRAME_GENERATION"),"frame generation not forced over F10 settings");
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
  string dini=Path.Combine(folder,"draws.ini");File.WriteAllText(dini,";keep"+Environment.NewLine+"[untested]"+Environment.NewLine+"grass_lod = 2"+Environment.NewLine+"tree_quality = default"+Environment.NewLine);
  var ld=type.GetMethod("LarpApplyLowDraws",flags);int changed=(int)ld.Invoke(null,new object[]{dini});string dtext=File.ReadAllText(dini);
  Check(changed==5 && dtext.Contains("grass_lod = 2") && dtext.Contains("directional_shadow_quality = low") && dtext.Contains("tree_quality = low") && dtext.Contains(";keep"),"low-draw settings written, player's own value kept");
  Check((int)ld.Invoke(null,new object[]{dini})==0,"low-draw settings applied only once");
  var dm=type.GetMethod("DllMissing",flags);string dbin=Path.Combine(folder,"dllbin");Directory.CreateDirectory(Path.Combine(dbin,"fsr"));
  File.WriteAllText(Path.Combine(dbin,"msvcp140.dll"),"x");File.WriteAllText(Path.Combine(dbin,"fsr","amd_fidelityfx_loader_dx12.dll"),"x");
  var dmiss=(System.Collections.Generic.List<string>)dm.Invoke(null,new object[]{dbin,false});
  Check(dmiss.Contains("SDL3.dll") && !dmiss.Contains("msvcp140.dll") && !dmiss.Any(x=>x.StartsWith("dlss")),"missing DLLs found, NVIDIA ones only on NVIDIA");
  Check(((System.Collections.Generic.List<string>)dm.Invoke(null,new object[]{dbin,true})).Contains(@"dlss\nvngx_dlss.dll"),"NVIDIA DLLs required on a GeForce");
  sp=new object[]{"a.txt","o",null,null,true,null};
  Check(sa.Invoke(null,sp)==null,"unknown shader extension refused");
 }
}
