using System;
using System.Drawing;
using System.Runtime.InteropServices;
public static class IconMaker {
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
 public static void Save(string path){using(var b=new Bitmap(64,64))using(var g=Graphics.FromImage(b)){g.Clear(Color.FromArgb(30,100,220));using(var p=new Pen(Color.White,5)){g.DrawEllipse(p,10,10,42,42);g.DrawLine(p,32,17,32,32);g.DrawLine(p,32,32,44,38);}var h=b.GetHicon();try{using(var i=Icon.FromHandle(h))using(var s=System.IO.File.Create(path))i.Save(s);}finally{DestroyIcon(h);}}}
}
