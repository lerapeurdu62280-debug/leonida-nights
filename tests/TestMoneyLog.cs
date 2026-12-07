using System;
using System.IO;
using System.Text;
using System.Reflection;
class TestMoneyLog {
 static int Main(string[] args) {
 string path=Path.GetFullPath(args[1]);
 using(var writer=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.ReadWrite)) {
 byte[] text=Encoding.UTF8.GetBytes("trainer: hooked the game's cheat-input handler"); writer.Write(text,0,text.Length);writer.Flush();
 var type=Assembly.LoadFrom(args[0]).GetType("VIctoryLauncher.LauncherForm");
 var method=type.GetMethod("ReadMoneyLog",BindingFlags.NonPublic|BindingFlags.Static);
 try {
 string result=method==null?File.ReadAllText(path):(string)method.Invoke(null,new object[]{path});
 if(!result.Contains("hooked the game's cheat-input handler")) throw new Exception("Missing content");
 writer.WriteByte(10);writer.Flush(); Console.WriteLine("PASS active writer and shared reader coexist");return 0;
 } catch(Exception ex) {Console.WriteLine("FAIL "+ex.GetBaseException().Message);return 1;}
 }
 }
}
