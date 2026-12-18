using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
class TestGaragePhoto {
 static int Main(string[] a) {
  string dir=Path.Combine(a[1],"garage-photos");
  Directory.CreateDirectory(dir);
  var type=Assembly.LoadFrom(a[0]).GetType("VIctoryLauncher.LauncherForm");
  var flags=BindingFlags.Static|BindingFlags.NonPublic;
  var photo=type.GetMethod("GaragePhotoRead",flags);
  var id=type.GetMethod("GaragePhotoId",flags);
  var keys=new[]{"tempesta","itali-rsx","emerus","furia","banshee","coquette","elegy-90","dominator"};
  for(int n=0;n<keys.Length;n++) if((string)id.Invoke(null,new object[]{"car "+n})!=keys[n]) return 1;
  if(photo.Invoke(null,new object[]{a[1],"../tempesta"})!=null) return 2;
  if(photo.Invoke(null,new object[]{a[1],"tempesta"})!=null) return 3;
  File.WriteAllText(Path.Combine(dir,"tempesta.jpg"),"this is not a jpeg file");
  if(photo.Invoke(null,new object[]{a[1],"tempesta"})!=null) return 4;
  using(var png=new Bitmap(24,18)) png.Save(Path.Combine(dir,"tempesta.png"),ImageFormat.Png);
  string url=(string)photo.Invoke(null,new object[]{a[1],"tempesta"});
  if(url==null||!url.StartsWith("data:image/png;base64,")) return 5;
  Console.WriteLine("PASS: eight vehicle IDs, wrong-path and invalid file rejection, valid local PNG.");
  return 0;
 }
}
