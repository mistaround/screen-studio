using System;
using System.IO;
using System.IO.Ports;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using Microsoft.Win32;

public class Settings {
 public bool aio = true, side = true;
 public string aioImage = "aio.png", sideImage = "side.png", port = "auto";
 public string sdk = @"C:\Program Files (x86)\JONSBO-AIO\dll\x64\MSDISPLAYSDKWRRAPER.dll";
 public int aioRotation = 90, sideRotation = 270, fps = 5, durationSeconds = 0;
}
public class TimingProfile { public int mode; public int[][] timings; }
public static class ScreenBridge {
 static volatile bool quit;
 static uint handle;
 static readonly object gate = new object();
 static readonly ManualResetEvent attached = new ManualResetEvent(false);
 static readonly Attach onAttach = OnAttach;
 static readonly Detach onDetach = OnDetach;
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Attach(uint id, IntPtr modes, int count);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Detach(uint id);
 [StructLayout(LayoutKind.Sequential)] struct Resolution {public int width,height,refresh;}
 [StructLayout(LayoutKind.Sequential)] struct Picture {public int width,height;public IntPtr data;}
 [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibrary(string path);
 const string D="MSDISPLAYSDKWRRAPER.dll";
 [DllImport(D,CallingConvention=CallingConvention.Cdecl)] static extern void Wrraper_MSDisplayRegisterCallback(IntPtr a,IntPtr d);
 [DllImport(D,CallingConvention=CallingConvention.Cdecl)] static extern int Wrraper_MSDisplayStart(int level,IntPtr edid);
 [DllImport(D,CallingConvention=CallingConvention.Cdecl)] static extern int Wrraper_MSDisplayStop();
 [DllImport(D,CallingConvention=CallingConvention.Cdecl)] static extern int Wrraper_MSDisplayReadSN(uint id,IntPtr data);
 [DllImport(D,CallingConvention=CallingConvention.Cdecl)] static extern int Wrraper_MSDisplaySetVideoParam(uint id,ref Resolution r);
 [DllImport(D,CallingConvention=CallingConvention.Cdecl)] static extern int Wrraper_MSDisplaySendPicture(uint id,ref Picture p,[MarshalAs(UnmanagedType.I1)]bool jpeg);
 static void OnAttach(uint id,IntPtr modes,int count) {
  try {IntPtr b=Marshal.AllocHGlobal(1024);try {
   Marshal.Copy(new byte[1024],0,b,1024);Wrraper_MSDisplayReadSN(id,b);
   string sn=Marshal.PtrToStringAnsi(b);
   if(sn!=null && sn.Contains("0480*0480")){lock(gate)handle=id;Console.WriteLine("AIO: "+sn);attached.Set();}
  }finally{Marshal.FreeHGlobal(b);}}catch(Exception e){Console.WriteLine("Device identification: "+e.Message);}
 }
 static void OnDetach(uint id){lock(gate){if(handle==id){handle=0;quit=true;Console.WriteLine("AIO disconnected. Restart after reconnecting.");}}}
 static void Check(int r,string operation){if(r!=0)throw new Exception(operation+" returned "+r);}
 static string DetectPort(){
  string root=@"SYSTEM\CurrentControlSet\Enum\USB\VID_33C3&PID_F101&MI_00";
  using(RegistryKey key=Registry.LocalMachine.OpenSubKey(root)) {
   if(key!=null)foreach(string name in key.GetSubKeyNames())using(RegistryKey p=key.OpenSubKey(name+@"\Device Parameters")) {
    string port=p==null?null:p.GetValue("PortName") as string;
    if(port!=null && Array.IndexOf(SerialPort.GetPortNames(),port)>=0)return port;
   }
  }throw new Exception("DS916 serial port not found. Set port in config.json if necessary.");
 }
 static RotateFlipType Rotation(int angle){switch(angle){case 0:return RotateFlipType.RotateNoneFlipNone;case 90:return RotateFlipType.Rotate90FlipNone;case 180:return RotateFlipType.Rotate180FlipNone;case 270:return RotateFlipType.Rotate270FlipNone;default:throw new Exception("Rotation must be 0, 90, 180 or 270.");}}
 sealed class Frame {
  readonly string path;readonly int w,h,rotation;readonly bool jpeg;
  DateTime stamp=DateTime.MinValue;long size=-1;public byte[] bytes;
  public Frame(string path,int w,int h,int rotation,bool jpeg){this.path=path;this.w=w;this.h=h;this.rotation=rotation;this.jpeg=jpeg;Rotation(rotation);}
  public void Update(){
   try {bool initial=bytes==null;var info=new FileInfo(path);if(!info.Exists)throw new FileNotFoundException("Image missing",path);
    if(bytes!=null && info.LastWriteTimeUtc==stamp && info.Length==size)return;
    using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
    using(var input=Image.FromStream(stream))using(var bmp=new Bitmap(w,h,PixelFormat.Format32bppArgb)) {
     using(Graphics g=Graphics.FromImage(bmp)){g.Clear(Color.FromArgb(24,32,40));g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
      double scale=Math.Min((double)w/input.Width,(double)h/input.Height);int dw=(int)Math.Round(input.Width*scale),dh=(int)Math.Round(input.Height*scale);
      g.DrawImage(input,new Rectangle((w-dw)/2,(h-dh)/2,dw,dh));}
     bmp.RotateFlip(Rotation(rotation));
     if(jpeg){using(var ms=new MemoryStream()){bmp.Save(ms,ImageFormat.Jpeg);bytes=Packet(ms.ToArray());}}
     else {var bits=bmp.LockBits(new Rectangle(0,0,bmp.Width,bmp.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
      try {bytes=new byte[bmp.Width*bmp.Height*4];for(int y=0;y<bmp.Height;y++)Marshal.Copy(IntPtr.Add(bits.Scan0,y*bits.Stride),bytes,y*bmp.Width*4,bmp.Width*4);}finally{bmp.UnlockBits(bits);}}
    }stamp=info.LastWriteTimeUtc;size=info.Length;if(initial)Console.WriteLine("Loaded: "+Path.GetFileName(path));
   }catch(Exception e){if(bytes==null)throw;Console.WriteLine("Keeping previous frame: "+e.Message);}
  }
 }
 static byte[] Packet(byte[] jpeg){var p=new byte[60+jpeg.Length];p[1]=60;p[5]=6;p[17]=79;p[18]=84;p[19]=6;p[24]=27;p[33]=27;
  new byte[]{137,179,255,255,0}.CopyTo(p,39);new byte[]{0,0,0,9,0,0,1,0,3,0,2,3}.CopyTo(p,44);
  BitConverter.GetBytes(p.Length).CopyTo(p,8);BitConverter.GetBytes(jpeg.Length).CopyTo(p,56);jpeg.CopyTo(p,60);return p;}
 public static int Main(string[] args){
  string root=AppDomain.CurrentDomain.BaseDirectory;
  bool validate=Array.IndexOf(args,"--validate")>=0;
  bool started=false;SerialPort serial=null;IntPtr ed=IntPtr.Zero,pixels=IntPtr.Zero;
  bool created;using(var singleton=new Mutex(true,@"Local\JonsboScreenBridge",out created)){
   if(!created){Console.Error.WriteLine("ScreenBridge is already running.");return 1;}
   try {
    Settings s=new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(Path.Combine(root,"config.json")));
    if(s==null || (!s.aio&&!s.side)||s.fps<1||s.fps>15||s.durationSeconds<0)throw new Exception("Invalid config.");
    if(s.side && s.sideRotation!=90 && s.sideRotation!=270)throw new Exception("Landscape DS916 input requires sideRotation 90 or 270.");
    Frame aio=s.aio?new Frame(Path.Combine(root,s.aioImage),480,480,s.aioRotation,false):null;
    Frame side=s.side?new Frame(Path.Combine(root,s.sideImage),1920,462,s.sideRotation,true):null;
    if(aio!=null)aio.Update();if(side!=null)side.Update();
    if(validate){Console.WriteLine("Config and images valid. No device opened.");return 0;}
    if(Process.GetProcessesByName("JONSBO-AIO").Length!=0)throw new Exception("Exit JONSBO-AIO before starting ScreenBridge.");
    string stop=Path.Combine(root,"stop.flag");if(File.Exists(stop))File.Delete(stop);
    Console.CancelKeyPress+=(o,e)=>{e.Cancel=true;quit=true;};
    if(s.aio){if(!File.Exists(s.sdk)||LoadLibrary(s.sdk)==IntPtr.Zero)throw new Exception("Cannot load installed display SDK: "+s.sdk);
     var timing=new JavaScriptSerializer().Deserialize<TimingProfile>(File.ReadAllText(Path.Combine(root,"aio-timing.json")));
     if(timing==null || timing.mode!=2 || timing.timings==null || timing.timings.Length<1 || timing.timings.Length>16)throw new Exception("Invalid AIO timing profile.");
     ed=Marshal.AllocHGlobal(4096);Marshal.Copy(new byte[4096],0,ed,4096);
     Marshal.WriteInt32(ed,0,timing.mode);Marshal.WriteInt32(ed,132,timing.timings.Length);
     for(int t=0;t<timing.timings.Length;t++) {if(timing.timings[t].Length!=12)throw new Exception("Invalid timing fields.");for(int f=0;f<12;f++)Marshal.WriteInt32(ed,136+t*48+f*4,timing.timings[t][f]);}
     Console.WriteLine("AIO custom timings: "+timing.timings.Length);
     Wrraper_MSDisplayRegisterCallback(Marshal.GetFunctionPointerForDelegate(onAttach),Marshal.GetFunctionPointerForDelegate(onDetach));
     Check(Wrraper_MSDisplayStart(0,ed),"SDK start");started=true;
     if(!attached.WaitOne(8000))throw new Exception("480x480 AIO not found.");
     var r=new Resolution{width=480,height=480,refresh=60};Check(Wrraper_MSDisplaySetVideoParam(handle,ref r),"Set mode");pixels=Marshal.AllocHGlobal(480*480*4);
    }
    if(s.side){string port=s.port=="auto"?DetectPort():s.port;serial=new SerialPort(port,115200);serial.WriteTimeout=3000;serial.Open();Console.WriteLine("DS916: "+port);}
    Console.WriteLine("Streaming. Replace image files to update. Ctrl+C or Stop.cmd to stop.");
    var clock=Stopwatch.StartNew();long nextRefresh=0;bool first=true;int frames=0;
    while(!quit&&!File.Exists(stop)&&(s.durationSeconds==0||clock.Elapsed.TotalSeconds<s.durationSeconds)){
     if(clock.ElapsedMilliseconds>=nextRefresh){if(aio!=null)aio.Update();if(side!=null)side.Update();nextRefresh=clock.ElapsedMilliseconds+1000/s.fps;}
     if(aio!=null){Marshal.Copy(aio.bytes,0,pixels,aio.bytes.Length);var p=new Picture{width=480,height=480,data=pixels};Check(Wrraper_MSDisplaySendPicture(handle,ref p,false),"Send AIO");}
     if(side!=null){side.bytes[0]=(byte)(first?3:0);serial.Write(side.bytes,0,side.bytes.Length);}
     first=false;frames++;Thread.Sleep(1000/s.fps);
    }Console.WriteLine("Stopped. Frames sent: "+frames);return 0;
   }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
   finally{if(serial!=null)serial.Dispose();if(started)Wrraper_MSDisplayStop();if(pixels!=IntPtr.Zero)Marshal.FreeHGlobal(pixels);if(ed!=IntPtr.Zero)Marshal.FreeHGlobal(ed);}
  }
 }
}


