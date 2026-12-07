using System;
using System.Reflection;
class TestMoney {
 static int Main(string[] args) {
 var a=Assembly.LoadFrom(args[0]); var t=a.GetType("VIctoryLauncher.LauncherForm");
 var m=t.GetMethod("MoneyCommand",BindingFlags.Static|BindingFlags.NonPublic);
 foreach(int n in new[]{1,10000,50000000}) if((string)m.Invoke(null,new object[]{n})!="trainer money "+n+"\n") throw new Exception("command");
 foreach(int n in new[]{0,-1,50000001,int.MaxValue}) { bool rejected=false;try {m.Invoke(null,new object[]{n});}catch(TargetInvocationException ex){rejected=ex.InnerException is ArgumentOutOfRangeException;}if(!rejected)throw new Exception("range"); }
 Console.WriteLine("PASS: commands and invalid amounts (7 cases)");return 0;
 }
}
