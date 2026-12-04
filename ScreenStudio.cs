using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

public class ScreenSettings {
 public bool modular=false;
 public List<ScreenModule> modules=new List<ScreenModule>();
 public ScreenSettings Copy(){return (ScreenSettings)MemberwiseClone();}
 public bool enabled=true,clock=true,date=true,stats=true,shuffle=false,monitorStrip=false;
 public int fit=1,brightness=100,rotation=0,interval=30,position=2;
 public string text="",theme="深海蓝";
 public List<string> files=new List<string>();
}
public class AppSettings {
 public List<ScreenScene> scenes=new List<ScreenScene>();
 public int fps=5; public bool startOnOpen=false; public bool startupToTray=true;
 public bool debugMode=false,codexUsage=false;
 public string networkAdapter="";
 public LightingSettings lighting=new LightingSettings();
 public ScreenSettings aio=new ScreenSettings {rotation=90};
 public ScreenSettings side=new ScreenSettings {rotation=270};
}
public class Sensors : IDisposable {
 [StructLayout(LayoutKind.Sequential)] struct FT{public uint low,high;public ulong Value {get{return ((ulong)high<<32)|low;}}}
 [DllImport("kernel32")]static extern bool GetSystemTimes(out FT idle,out FT kernel,out FT user);
 [StructLayout(LayoutKind.Sequential)]class Memory {public uint length=(uint)Marshal.SizeOf(typeof(Memory)),load;public ulong total,available,pageTotal,pageAvailable,virtualTotal,virtualAvailable,extended;}
 [DllImport("kernel32",SetLastError=true)]static extern bool GlobalMemoryStatusEx([In,Out]Memory m);
 ulong idle,kernel,user;public readonly NetworkMeter Network=new NetworkMeter();
 public string NetworkAdapter="";
 public volatile CodexUsage Usage; public volatile bool CodexEnabled;
 int readingUsage;
 volatile bool disposed;int querying;public double Cpu,Ram,Down,Up;public string Gpu="—",GpuTemp="—";
 public void Sample(){
  FT i,k,u;if(GetSystemTimes(out i,out k,out u)){ulong total=(k.Value-kernel)+(u.Value-user);Cpu=total==0?0:100.0*(total-(i.Value-idle))/total;idle=i.Value;kernel=k.Value;user=u.Value;}
  var mem=new Memory();if(GlobalMemoryStatusEx(mem))Ram=mem.load;
  try{Network.Sample(NetworkAdapter);Down=Network.Down;Up=Network.Up;}
  catch(NetworkInformationException){Down=Up=0;Network.Ready=false;}
 }
 public void SampleCodex(){
  if(disposed||Interlocked.Exchange(ref readingUsage,1)!=0)return;
  Task.Run(()=>{try{CodexUsage fresh=null;try{fresh=CodexUsage.ReadAccount();}catch(System.ComponentModel.Win32Exception){}catch(IOException){}catch(InvalidOperationException){}catch(AggregateException){}catch(ArgumentException){}if(CodexEnabled)Usage=fresh??CodexUsage.ReadRecent()??Usage;}catch(IOException){Usage=null;}catch(UnauthorizedAccessException){Usage=null;}catch(ArgumentException){Usage=null;}finally{Interlocked.Exchange(ref readingUsage,0);}});
 }
 public void SampleGpu(){if(disposed||Interlocked.Exchange(ref querying,1)!=0)return;Task.Run(()=>{try{
   string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"nvidia-smi.exe");if(!File.Exists(path))return;
   using(var p=new Process()){p.StartInfo=new ProcessStartInfo(path,"--query-gpu=utilization.gpu,temperature.gpu --format=csv,noheader,nounits"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};p.Start();if(!p.WaitForExit(3000)){try{p.Kill();}catch{}return;}string[] a=p.StandardOutput.ReadLine().Split(',');if(a.Length>=2){Gpu=a[0].Trim()+"%";GpuTemp=a[1].Trim()+"°C";}}
  }catch{}finally{Interlocked.Exchange(ref querying,0);}});}
 public void Dispose(){disposed=true;}
}

public sealed class MediaSource : IDisposable {
 readonly object gate=new object();Bitmap frame;Process process;Task worker;volatile bool closing;
 public string Error="";public bool Animated;
 public MediaSource(string path,int w,int h,int fps,int fit,string ffmpeg){
  string ext=Path.GetExtension(path).ToLowerInvariant();Animated=new[]{".gif",".mp4",".mkv",".mov",".webm",".avi",".m4v",".wmv"}.Contains(ext);
  if(!Animated){try{using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var img=Image.FromStream(stream))frame=new Bitmap(img);}catch(Exception e){Error=e.Message;}return;}
  if(!File.Exists(ffmpeg)){Error="缺少 ffmpeg.exe，视频/GIF不可用";return;}
  worker=Task.Run(()=>Decode(path,w,h,fps,fit,ffmpeg));
 }
 static string Q(string p){return "\""+p.Replace("\"","")+"\"";}
 void Decode(string path,int w,int h,int fps,int fit,string ffmpeg){
  try {
   string scale=fit==2?"scale="+w+":"+h:fit==1?"scale="+w+":"+h+":force_original_aspect_ratio=increase,crop="+w+":"+h:"scale="+w+":"+h+":force_original_aspect_ratio=decrease,pad="+w+":"+h+":(ow-iw)/2:(oh-ih)/2:color=0x101923";
   var p=new Process();p.StartInfo=new ProcessStartInfo(ffmpeg,"-hide_banner -loglevel error -nostdin -threads 2 -filter_threads 2 -stream_loop -1 -re -i "+Q(path)+" -an -sn -vf "+Q(scale+",fps="+fps)+" -threads 2 -pix_fmt bgra -f rawvideo pipe:1"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   p.ErrorDataReceived+=(s,e)=>{if(!String.IsNullOrWhiteSpace(e.Data))Error=e.Data;};
   lock(gate){if(closing){p.Dispose();return;}process=p;p.Start();p.BeginErrorReadLine();}
   byte[] bytes=new byte[w*h*4];Stream output=p.StandardOutput.BaseStream;
   while(!closing){int read=0;while(read<bytes.Length&&!closing){int n=output.Read(bytes,read,bytes.Length-read);if(n==0)break;read+=n;}if(read!=bytes.Length)break;
    var b=new Bitmap(w,h,PixelFormat.Format32bppArgb);var bits=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);try{for(int y=0;y<h;y++)Marshal.Copy(bytes,y*w*4,IntPtr.Add(bits.Scan0,y*bits.Stride),w*4);}finally{b.UnlockBits(bits);}
    lock(gate){if(closing){b.Dispose();break;}var old=frame;frame=b;if(old!=null)old.Dispose();}
   }
   if(!closing&&String.IsNullOrWhiteSpace(Error))Error="视频解码已结束，请检查文件";
  }catch(Exception e){if(!closing)Error=e.Message;}
 }
 public Bitmap Snapshot(){lock(gate)return frame==null?null:(Bitmap)frame.Clone();}
 public void Dispose(){closing=true;lock(gate){if(process!=null){try{if(!process.HasExited)process.Kill();}catch{} }if(frame!=null){frame.Dispose();frame=null;}}
  if(worker!=null)try{worker.Wait(1500);}catch{}lock(gate){if(process!=null){process.Dispose();process=null;}}
 }
}

public sealed class DisplayEditor : UserControl {
 public readonly ScreenSettings State;public readonly int W,H;readonly string root;readonly Sensors sensors;readonly Func<int> fps;
 public PictureBox Preview=new PictureBox();public ListBox List=new ListBox();public Label Info=new Label();
 public new CheckBox Enabled;public CheckBox Clock,Date,Stats,Shuffle,MonitorStrip;
 public Func<bool> DebugEnabled=()=>false;public ComboBox Fit,Rotate,Theme,Position;public NumericUpDown Interval;public TrackBar Brightness;public TextBox Caption;
 MediaSource media;int index=-1;DateTime since;string loaded="";readonly Random random=new Random();public Action Changed;
 Color bg=Color.FromArgb(20,27,39),fg=Color.FromArgb(225,232,241);
 public DisplayEditor(string name,int w,int h,ScreenSettings state,string root,Sensors sensors,Func<int> fps){State=state;W=w;H=h;this.root=root;this.sensors=sensors;this.fps=fps;Dock=DockStyle.Fill;BackColor=bg;ForeColor=fg;
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Padding=new Padding(18)};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,56));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,44));Controls.Add(layout);
  var left=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1};left.RowStyles.Add(new RowStyle(SizeType.Absolute,42));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));left.RowStyles.Add(new RowStyle(SizeType.Absolute,65));layout.Controls.Add(left,0,0);
  left.Controls.Add(new Label{Text=name+"  ·  "+w+" × "+h,Font=new Font("Microsoft YaHei UI",13,FontStyle.Bold),Dock=DockStyle.Fill},0,0);
  Preview.Dock=DockStyle.Fill;Preview.BackColor=Color.FromArgb(8,12,20);Preview.SizeMode=PictureBoxSizeMode.Zoom;Preview.AllowDrop=true;Preview.DragEnter+=DragEnterFiles;Preview.DragDrop+=DropFiles;left.Controls.Add(Preview,0,1);
  Info.Dock=DockStyle.Fill;Info.Padding=new Padding(0,10,0,0);Info.ForeColor=Color.FromArgb(151,170,192);Info.Text="预览为正向画布；传输时自动校正安装方向。\n拖入图片 / GIF / 视频，或使用右侧添加按钮。";left.Controls.Add(Info,0,2);
  var right=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(18,0,0,0)};layout.Controls.Add(right,1,0);
  Enabled=Check("启用此屏幕",State.enabled);right.Controls.Add(Enabled);
  List.Width=390;List.Height=155;List.BackColor=Color.FromArgb(12,18,28);List.ForeColor=fg;List.BorderStyle=BorderStyle.FixedSingle;List.AllowDrop=true;List.DisplayMember="Name";List.DragEnter+=DragEnterFiles;List.DragDrop+=DropFiles;right.Controls.Add(List);
  foreach(string file in state.files)List.Items.Add(new MediaItem(file));
  var actions=Row();actions.Controls.Add(Button("添加素材",()=>AddFiles()));actions.Controls.Add(Button("移除",()=>RemoveFile()));actions.Controls.Add(Button("上移",()=>MoveItem(-1)));actions.Controls.Add(Button("下一项",()=>Next()));right.Controls.Add(actions);
  List.DoubleClick+=(s,e)=>{if(List.SelectedIndex>=0)LoadMedia(List.SelectedIndex);};
  var play=Row();Shuffle=Check("随机播放",state.shuffle);play.Controls.Add(Shuffle);play.Controls.Add(new Label{Text="每项秒数",AutoSize=true,Margin=new Padding(10,8,0,0)});Interval=new NumericUpDown{Minimum=3,Maximum=3600,Value=Math.Max(3,Math.Min(3600,state.interval)),Width=75};play.Controls.Add(Interval);right.Controls.Add(play);
  right.Controls.Add(Label("画面适配 / 安装旋转"));var transforms=Row();Fit=Combo(new[]{"完整显示（留边）","填满画面（裁切）","拉伸铺满"},state.fit,190);Rotate=Combo(w>h?new[]{"90°","270°"}:new[]{"0°","90°","180°","270°"},w>h?(state.rotation==90?0:1):state.rotation/90,110);transforms.Controls.Add(Fit);transforms.Controls.Add(Rotate);right.Controls.Add(transforms);
  right.Controls.Add(Label("叠加内容"));var overlays=Row();Clock=Check("时钟",state.clock);Date=Check("日期",state.date);Stats=Check("硬件状态",state.stats);overlays.Controls.Add(Clock);overlays.Controls.Add(Date);overlays.Controls.Add(Stats);right.Controls.Add(overlays);
  MonitorStrip=Check("网速与 Codex 状态条",state.monitorStrip);right.Controls.Add(MonitorStrip);
  right.Controls.Add(Label("主题 / 壁纸叠加位置"));var style=Row();Theme=Combo(ThemeCatalog.AllNames,Array.IndexOf(ThemeCatalog.AllNames,state.theme),160);Position=Combo(new[]{"顶部","居中","底部"},state.position,120);style.Controls.Add(Theme);style.Controls.Add(Position);right.Controls.Add(style);
  Caption=new TextBox{Text=state.text,Width=385,BackColor=Color.FromArgb(12,18,28),ForeColor=fg};right.Controls.Add(Label("自定义文字（可留空）"));right.Controls.Add(Caption);
  right.Controls.Add(Label("画面亮度（软件调暗，不改变硬件背光）"));Brightness=new TrackBar{Minimum=10,Maximum=100,Value=Math.Max(10,Math.Min(100,state.brightness)),Width=385,Height=40,TickFrequency=10};right.Controls.Add(Brightness);
  right.Controls.Add(new Label{Text="监控：CPU占用、内存占用、网络流量；\nNVIDIA显卡可显示占用率及温度。无读数显示 —。\n播放列表按设定秒数切换，单个视频/GIF循环播放。",Width=390,Height=70,ForeColor=Color.FromArgb(151,170,192)});
  EventHandler change=(s,e)=>{Sync();if(Changed!=null)Changed();};Enabled.CheckedChanged+=change;Shuffle.CheckedChanged+=change;Clock.CheckedChanged+=change;Date.CheckedChanged+=change;Stats.CheckedChanged+=change;MonitorStrip.CheckedChanged+=change;Caption.TextChanged+=change;Brightness.ValueChanged+=change;Theme.SelectedIndexChanged+=change;Position.SelectedIndexChanged+=change;Interval.ValueChanged+=change;Rotate.SelectedIndexChanged+=change;
  Fit.SelectedIndexChanged+=(s,e)=>{Sync();Reload();if(Changed!=null)Changed();};
  if(List.Items.Count>0)LoadMedia(0);
 }
 public class MediaItem {public string Path;public string Name{get{return System.IO.Path.GetFileName(Path);}}public MediaItem(string path){Path=path;}}
 Label Label(string text){return new Label{Text=text,Width=390,Height=28,Padding=new Padding(0,8,0,0)};}
 FlowLayoutPanel Row(){return new FlowLayoutPanel{Width=395,Height=38,WrapContents=false,Margin=new Padding(0,3,0,3)};}
 Button Button(string text,Action action){var b=new Button{Text=text,AutoSize=true,Height=30,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(35,48,66),ForeColor=fg};b.Click+=(s,e)=>action();return b;}
 CheckBox Check(string text,bool value){return new CheckBox{Text=text,Checked=value,AutoSize=true,Margin=new Padding(3,8,8,3)};}
 ComboBox Combo(string[] items,int selected,int width){var c=new ComboBox{Width=width,DropDownStyle=ComboBoxStyle.DropDownList,BackColor=Color.FromArgb(30,40,55),ForeColor=fg};c.Items.AddRange(items);c.SelectedIndex=Math.Max(0,selected);return c;}
 void DragEnterFiles(object s,DragEventArgs e){if(e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;}
 void DropFiles(object s,DragEventArgs e){Add((string[])e.Data.GetData(DataFormats.FileDrop));}
 public void AddFiles(){using(var d=new OpenFileDialog{Multiselect=true,Filter="图片、GIF、视频|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.mp4;*.mkv;*.mov;*.webm;*.avi;*.m4v;*.wmv|所有文件|*.*"})if(d.ShowDialog()==DialogResult.OK)Add(d.FileNames);}
 public void Add(string[] paths){foreach(string p in paths){if(File.Exists(p)){List.Items.Add(new MediaItem(Path.GetFullPath(p)));}}Sync();if(index<0&&List.Items.Count>0)LoadMedia(0);if(Changed!=null)Changed();}
 void RemoveFile(){int selected=List.SelectedIndex;if(selected<0)return;List.Items.RemoveAt(selected);Sync();if(List.Items.Count==0){CloseMedia();index=-1;}else LoadMedia(Math.Min(selected,List.Items.Count-1));if(Changed!=null)Changed();}
 void MoveItem(int delta){int i=List.SelectedIndex,j=i+delta;if(i<0||j<0||j>=List.Items.Count)return;var item=List.Items[i];List.Items.RemoveAt(i);List.Items.Insert(j,item);List.SelectedIndex=j;Sync();if(Changed!=null)Changed();}
 public void Sync(){State.enabled=Enabled.Checked;State.clock=Clock.Checked;State.date=Date.Checked;State.stats=Stats.Checked;State.monitorStrip=MonitorStrip.Checked;State.shuffle=Shuffle.Checked;State.fit=Fit.SelectedIndex;State.rotation=W>H?(Rotate.SelectedIndex==0?90:270):Rotate.SelectedIndex*90;State.theme=Theme.Text;State.position=Position.SelectedIndex;State.text=Caption.Text;State.brightness=Brightness.Value;State.interval=(int)Interval.Value;State.files=List.Items.Cast<MediaItem>().Select(x=>x.Path).ToList();}
 public void Apply(ScreenSettings s){State.modular=s.modular;State.modules=ModuleCatalog.Clean(s.modules);CloseMedia();index=-1;List.Items.Clear();Enabled.Checked=s.enabled;Clock.Checked=s.clock;Date.Checked=s.date;Stats.Checked=s.stats;MonitorStrip.Checked=s.monitorStrip;Shuffle.Checked=s.shuffle;Fit.SelectedIndex=Math.Max(0,Math.Min(2,s.fit));Rotate.SelectedIndex=W>H?(s.rotation==90?0:1):Math.Max(0,Math.Min(3,s.rotation/90));Position.SelectedIndex=Math.Max(0,Math.Min(2,s.position));Theme.SelectedItem=s.theme;Caption.Text=s.text;Brightness.Value=Math.Max(10,Math.Min(100,s.brightness));Interval.Value=Math.Max(3,Math.Min(3600,s.interval));if(s.files!=null)foreach(string path in s.files)List.Items.Add(new MediaItem(path));Sync();if(List.Items.Count>0)LoadMedia(0);}
 public void Next(){if(List.Items.Count==0)return;LoadMedia(State.shuffle&&List.Items.Count>1?random.Next(List.Items.Count):(index+1)%List.Items.Count);}
 public void Reload(){if(index>=0&&index<List.Items.Count)LoadMedia(index);}
 public void CloseMedia(){if(media!=null){media.Dispose();media=null;}loaded="";}
 void LoadMedia(int i){CloseMedia();index=i;List.SelectedIndex=i;loaded=((MediaItem)List.Items[i]).Path;since=DateTime.Now;media=new MediaSource(loaded,W,H,fps(),State.fit,Path.Combine(root,"tools","ffmpeg.exe"));}
 public Bitmap Render(){
  if(List.Items.Count>1&&(DateTime.Now-since).TotalSeconds>=State.interval)Next();
  var b=new Bitmap(W,H,PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(b)){
   g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   Color accent=State.theme=="薄荷绿"?Color.FromArgb(91,225,180):State.theme=="暖橙"?Color.FromArgb(255,172,98):State.theme=="极简白"?Color.FromArgb(220,226,237):Color.FromArgb(108,182,245);
   if(ThemeCatalog.Contains(State.theme))ThemeCatalog.Background(g,W,H,State.theme);else using(var brush=new LinearGradientBrush(new Rectangle(0,0,W,H),Color.FromArgb(12,21,37),Color.FromArgb(28,49,70),45))g.FillRectangle(brush,0,0,W,H);
   if(media!=null){using(Bitmap frame=media.Snapshot()){if(frame!=null){double scale=State.fit==1?Math.Max((double)W/frame.Width,(double)H/frame.Height):Math.Min((double)W/frame.Width,(double)H/frame.Height);int dw=State.fit==2?W:(int)Math.Round(frame.Width*scale),dh=State.fit==2?H:(int)Math.Round(frame.Height*scale);g.DrawImage(frame,new Rectangle((W-dw)/2,(H-dh)/2,dw,dh));}}}
   if(State.modular)ModuleCatalog.Draw(g,new Rectangle(0,0,W,H),State.modules,sensors,LightingProtocol.ThemeColor(State.theme),DateTime.Now);
   else{
    if(ThemeCatalog.Contains(State.theme))ThemeCatalog.Overlay(g,W,H,State,sensors,media!=null,DateTime.Now);else DrawOverlay(g,accent);
    if(State.monitorStrip)DrawMonitorStrip(g);
   }
   if(State.brightness<100)using(var dim=new SolidBrush(Color.FromArgb((100-State.brightness)*255/100,0,0,0)))g.FillRectangle(dim,0,0,W,H);
  }
  if(media!=null&&!String.IsNullOrWhiteSpace(media.Error))Info.Text=DebugEnabled()?"素材无法播放 · "+media.Error:"素材无法播放，请检查文件和解码器";else Info.Text=(String.IsNullOrEmpty(loaded)?"内置主题 · "+State.theme:Path.GetFileName(loaded)+" · "+State.theme)+"\n"+(State.enabled?"已启用":"此屏幕已停用")+" · 正向预览 · "+W+" × "+H;
  return b;
 }
 void DrawMonitorStrip(Graphics g){
  string speed=sensors.Network.Ready?"↓ "+NetworkMeter.Rate(sensors.Down)+"   ↑ "+NetworkMeter.Rate(sensors.Up):"网络 —";
  var usage=sensors.CodexEnabled?sensors.Usage:null;
  string quota=usage==null?"":usage.Summary;
  int height=String.IsNullOrEmpty(quota)?32:52;
  int y=State.position==0?H-height-8:8;
  using(var bg=new SolidBrush(Color.FromArgb(224,12,20,32)))using(var ink=new SolidBrush(Color.White))using(var font=new Font("Microsoft YaHei UI",W>H?13:10)){
   g.FillRectangle(bg,8,y,W-16,height);g.DrawString(speed,font,ink,18,y+5);
   if(quota.Length>0)g.DrawString("Codex  "+quota,font,ink,18,y+26);
  }
 }
 void DrawOverlay(Graphics g,Color accent){
  bool wide=W>H;int panelH=State.stats?(wide?175:230):(State.clock||State.date?130:70);if(!State.clock&&!State.date&&!State.stats&&String.IsNullOrWhiteSpace(State.text))return;
  int y=State.position==0?18:State.position==1?(H-panelH)/2:H-panelH-18;using(var shade=new SolidBrush(Color.FromArgb(170,8,14,24)))g.FillRectangle(shade,18,y,W-36,panelH);
  using(var pen=new Pen(accent,3))g.DrawLine(pen,18,y,18,y+panelH);
  using(var small=new Font("Microsoft YaHei UI",wide?20:15,FontStyle.Regular))using(var large=new Font("Segoe UI",wide?44:38,FontStyle.Bold))using(var value=new Font("Segoe UI",wide?27:20,FontStyle.Bold))using(var ink=new SolidBrush(Color.FromArgb(233,241,250)))using(var color=new SolidBrush(accent)){
   int x=36,top=y+12;
   if(State.clock)g.DrawString(DateTime.Now.ToString("HH:mm:ss"),large,ink,x,top);
   if(State.date)g.DrawString(DateTime.Now.ToString("yyyy.MM.dd  ddd"),small,color,x,top+(State.clock?64:0));
   if(!String.IsNullOrWhiteSpace(State.text)){var rect=new RectangleF(wide?450:36,wide?top:top+92,wide?280:W-72,35);g.DrawString(State.text,small,ink,rect,new StringFormat{Trimming=StringTrimming.EllipsisCharacter});}
   if(State.stats){int sy=wide?y+22:y+132;int sx=wide?760:36;int gap=wide?250:140;
    g.DrawString("CPU",small,color,sx,sy);g.DrawString(sensors.Cpu.ToString("0")+"%",value,ink,sx,sy+30);
    g.DrawString("RAM",small,color,sx+gap,sy);g.DrawString(sensors.Ram.ToString("0")+"%",value,ink,sx+gap,sy+30);
    g.DrawString("GPU",small,color,sx+gap*2,sy);g.DrawString(sensors.Gpu,value,ink,sx+gap*2,sy+30);
    if(wide){g.DrawString("GPU TEMP",small,color,sx+gap*3,sy);g.DrawString(sensors.GpuTemp,value,ink,sx+gap*3,sy+30);g.DrawString("↓ "+sensors.Down.ToString("0.0")+" MB/s   ↑ "+sensors.Up.ToString("0.0")+" MB/s",small,ink,760,y+112);}
    else g.DrawString("GPU "+sensors.GpuTemp+"   ↓ "+sensors.Down.ToString("0.0")+" MB/s",small,ink,36,y+197);
   }
  }
 }
 protected override void Dispose(bool disposing){if(disposing){CloseMedia();if(Preview.Image!=null)Preview.Image.Dispose();}base.Dispose(disposing);}
}

public sealed class Studio : Form {
 readonly string root=AppDomain.CurrentDomain.BaseDirectory;AppSettings settings;Sensors sensors=new Sensors();DisplayEditor aio,side;LightingPanel lighting;bool importing;
 TabControl tabs;TabPage debugPage;TextBox debugText;CheckBox debugToggle;MonitorPage monitor;SceneEditor sceneEditor;
 readonly Queue<string> debugLines=new Queue<string>();
 volatile bool debugEnabled;
 System.Windows.Forms.Timer renderTimer=new System.Windows.Forms.Timer(),sampleTimer=new System.Windows.Forms.Timer(),saveTimer=new System.Windows.Forms.Timer();
 string bridgeSignature="";Label status;Button start,stop;NumericUpDown fps;CheckBox auto;Process bridge;NotifyIcon tray;bool closing,starting,launchAtLogon;int samples;
 readonly JavaScriptSerializer json=new JavaScriptSerializer();
 public Studio(bool testing=false,bool startup=false){launchAtLogon=startup;Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Application;Text="Screen Studio · 双屏工作台";Width=1180;Height=900;MinimumSize=new Size(1050,780);StartPosition=FormStartPosition.CenterScreen;BackColor=Color.FromArgb(14,20,31);ForeColor=Color.FromArgb(228,237,247);Font=new Font("Microsoft YaHei UI",9);AutoScaleMode=AutoScaleMode.Dpi;
  try{settings=json.Deserialize<AppSettings>(File.ReadAllText(Path.Combine(root,"settings.json")));}catch{settings=new AppSettings();}if(settings==null)settings=new AppSettings();settings.fps=Math.Max(1,Math.Min(15,settings.fps));if(testing)settings.startOnOpen=false;
  settings.aio=ScreenScene.CopyScreen(settings.aio??new ScreenSettings{rotation=90});
  settings.side=ScreenScene.CopyScreen(settings.side??new ScreenSettings{rotation=270});
  settings.scenes=ScreenScene.Clean(settings.scenes);
  var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};layout.RowStyles.Add(new RowStyle(SizeType.Absolute,112));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,66));Controls.Add(layout);
  var masthead=new Panel{Dock=DockStyle.Fill,BackColor=Color.FromArgb(22,32,48)};
  masthead.Controls.Add(new Label{Text="Screen Studio",Left=55,Top=7,Width=205,Height=44,Font=new Font("Segoe UI",21,FontStyle.Bold)});
  var mark=new PictureBox{Left=17,Top=13,Width=32,Height=32,Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom};masthead.Controls.Add(mark);
  masthead.Controls.Add(new Label{Text="双屏工作台",Left=260,Top=23,AutoSize=true,ForeColor=Color.FromArgb(143,200,213)});
  var header=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=54,Padding=new Padding(13,4,0,0),WrapContents=false};masthead.Controls.Add(header);
  start=Btn("开始显示",StartOutput);stop=Btn("停止显示",StopOutput);header.Controls.Add(start);header.Controls.Add(stop);header.Controls.Add(Btn("导出配置",Export));header.Controls.Add(Btn("导入配置",Import));header.Controls.Add(Btn("打开素材目录",()=>Process.Start("explorer.exe",root)));
  header.Controls.Add(Btn("主题库 · "+ThemeCatalog.Names.Length+" 套",()=>ThemeCatalog.Gallery(this,sensors,ApplyTheme)));header.Controls.Add(Btn("开机启动",ConfigureStartup));header.Controls.Add(new Label{Text="FPS",AutoSize=true,Margin=new Padding(15,12,3,0)});fps=new NumericUpDown{Minimum=1,Maximum=15,Value=Math.Max(1,Math.Min(15,settings.fps)),Width=50,Margin=new Padding(3,8,3,0)};header.Controls.Add(fps);layout.Controls.Add(masthead,0,0);
  tabs=new TabControl{Dock=DockStyle.Fill,DrawMode=TabDrawMode.OwnerDrawFixed,SizeMode=TabSizeMode.Fixed,ItemSize=new Size(147,35)};
  tabs.DrawItem+=(s,e)=>{bool selected=e.Index==tabs.SelectedIndex;using(var fill=new SolidBrush(selected?Color.FromArgb(45,65,88):Color.FromArgb(24,34,49)))e.Graphics.FillRectangle(fill,e.Bounds);TextRenderer.DrawText(e.Graphics,tabs.TabPages[e.Index].Text,Font,e.Bounds,selected?Color.FromArgb(142,238,224):Color.FromArgb(203,216,234),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);};var t1=new TabPage("水冷屏 · TX-360A");var t2=new TabPage("侧屏 · DS916");aio=new DisplayEditor("水冷屏",480,480,settings.aio,root,sensors,()=>settings.fps);side=new DisplayEditor("侧屏",1920,462,settings.side,root,sensors,()=>settings.fps);t1.Controls.Add(aio);t2.Controls.Add(side);tabs.TabPages.Add(t1);tabs.TabPages.Add(t2);layout.Controls.Add(tabs,0,1);
  settings.lighting=settings.lighting??new LightingSettings();settings.lighting.Normalize();
  lighting=new LightingPanel(settings.lighting,i=>i==1?side.Theme.Text:aio.Theme.Text,value=>{settings.lighting=value;Save();},root,()=>debugEnabled,DebugLine);var t3=new TabPage("机箱灯光");t3.Controls.Add(lighting);tabs.TabPages.Add(t3);
  aio.DebugEnabled=side.DebugEnabled=()=>debugEnabled;
  sensors.NetworkAdapter=settings.networkAdapter;sensors.CodexEnabled=settings.codexUsage;
  monitor=new MonitorPage(name=>{settings.networkAdapter=name;sensors.NetworkAdapter=name;Save();}, enabled=>{settings.codexUsage=enabled;sensors.CodexEnabled=enabled;if(enabled)sensors.SampleCodex();else sensors.Usage=null;Save();});
  var monitorTab=new TabPage("实时监控");monitorTab.Controls.Add(monitor);tabs.TabPages.Add(monitorTab);
  sceneEditor=new SceneEditor(sensors,CaptureScene,()=>settings.lighting.Copy(),()=>settings.scenes,Save,ApplyScene);
  var sceneTab=new TabPage("场景编辑器");sceneTab.Controls.Add(sceneEditor);tabs.TabPages.Add(sceneTab);
  debugPage=new TabPage("调试记录");debugText=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=Color.FromArgb(16,24,37),ForeColor=Color.Gainsboro,Font=new Font("Consolas",10)};debugPage.Controls.Add(debugText);
  var bottom=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(24,12,8,8)};status=new Label{Text="就绪 · 先退出 JONSBO-AIO，再开始显示",Width=590,Height=40};auto=new CheckBox{Text="打开本 App 时自动显示",Checked=settings.startOnOpen,AutoSize=true};bottom.Controls.Add(status);bottom.Controls.Add(auto);debugToggle=new CheckBox{Text="调试模式",Checked=settings.debugMode,AutoSize=true};bottom.Controls.Add(debugToggle);layout.Controls.Add(bottom,0,2);
  debugToggle.CheckedChanged+=(s,e)=>{SetDebug(debugToggle.Checked);Save();Render();};SetDebug(debugToggle.Checked);
  aio.Changed=Changed;side.Changed=Changed;auto.CheckedChanged+=(s,e)=>Changed();fps.ValueChanged+=(s,e)=>{settings.fps=(int)fps.Value;renderTimer.Interval=1000/settings.fps;aio.Reload();side.Reload();Changed();};
  renderTimer.Interval=1000/settings.fps;renderTimer.Tick+=(s,e)=>Render();renderTimer.Start();sampleTimer.Interval=1000;sampleTimer.Tick+=(s,e)=>{sensors.Sample();if(samples%5==0)sensors.SampleGpu();if(settings.codexUsage&&samples%120==0)sensors.SampleCodex();samples++;monitor.UpdateReadings(sensors,settings);sceneEditor.RefreshLive();RefreshDebug();CheckBridge();};sampleTimer.Start();sensors.Sample();
  saveTimer.Interval=800;saveTimer.Tick+=(s,e)=>{saveTimer.Stop();Save();if(bridge!=null&&bridgeSignature!=TransportSignature()){StopOutput();StartOutput();}};
  tray=new NotifyIcon{Icon=Icon,Text="Screen Studio",Visible=true};
  var menu=new ContextMenuStrip();
  menu.Items.Add("打开工作台",null,(s,e)=>Restore());
  menu.Items.Add("开始显示",null,(s,e)=>StartOutput());
  menu.Items.Add("停止显示",null,(s,e)=>StopOutput());
  var sceneMenu=new ToolStripMenuItem("切换双屏场景");
  sceneMenu.DropDownOpening+=(s,e)=>{
   while(sceneMenu.DropDownItems.Count>0)sceneMenu.DropDownItems[0].Dispose();
   foreach(var entry in new[]{ModuleCatalog.Starter(false),ModuleCatalog.Starter(true)}.Concat(settings.scenes)){
    ScreenScene choice=entry;
    sceneMenu.DropDownItems.Add(choice.name.Replace("&","&&"),null,(sender,args)=>{
     if(!ApplyScene(choice.Copy()))tray.ShowBalloonTip(2200,"Screen Studio","灯光正在更新，请稍后切换场景。",ToolTipIcon.Info);
    });
   }
  };
  sceneMenu.DropDownItems.Add("场景");menu.Items.Add(sceneMenu);
  menu.Items.Add("退出",null,(s,e)=>{closing=true;Close();});
  tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>Restore();
  Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized)Hide();};FormClosing+=(s,e)=>{closing=true;renderTimer.Stop();sampleTimer.Stop();saveTimer.Stop();Save();StopOutput();tray.Visible=false;tray.Dispose();sensors.Dispose();};
  Shown+=(s,e)=>{Render();Action resume=()=>{if(closing)return;if(settings.startOnOpen)StartOutput();if(!testing)lighting.RestoreOnOpen();};if(startup&&!testing){if(settings.startupToTray){WindowState=FormWindowState.Minimized;Hide();}var delay=new System.Windows.Forms.Timer{Interval=10000};delay.Tick+=(a,b)=>{delay.Stop();delay.Dispose();resume();};FormClosed+=(a,b)=>delay.Dispose();delay.Start();}else resume();};
 }
 Button Btn(string text,Action action){var b=new Button{Text=text,AutoSize=true,Height=38,Margin=new Padding(6,3,6,0),BackColor=Color.FromArgb(31,56,77),ForeColor=ForeColor,FlatStyle=FlatStyle.Flat};b.Click+=(s,e)=>action();return b;}
 void SetDebug(bool enabled){
  debugEnabled=settings.debugMode=enabled;lighting.UpdateDebug();
  if(enabled){if(!tabs.TabPages.Contains(debugPage))tabs.TabPages.Add(debugPage);DebugLine("调试模式已开启");}
  else{tabs.TabPages.Remove(debugPage);lock(debugLines)debugLines.Clear();debugText.Clear();}
 }
 void DebugLine(string line){
  lock(debugLines){if(!debugEnabled)return;while(debugLines.Count>=250)debugLines.Dequeue();debugLines.Enqueue(DateTime.Now.ToString("HH:mm:ss")+"  "+line);}
 }
 void RefreshDebug(){
  if(!debugEnabled||tabs.SelectedTab!=debugPage)return;
  string display;lock(debugLines)display=String.Join(Environment.NewLine,debugLines);
  if(debugText.Text==display)return;debugText.Text=display;debugText.SelectionStart=debugText.TextLength;debugText.ScrollToCaret();
 }
 void ConfigureStartup(){
  try{using(var dialog=new Form{Text="开机启动",Size=new Size(540,300),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=Font}){
   var enabled=new CheckBox{Text="登录 Windows 后自动启动 Screen Studio",Checked=StartupRegistration.Enabled,AutoSize=true,Left=22,Top=22};
   var display=new CheckBox{Text="打开 App 后自动开始双屏显示",Checked=auto.Checked,AutoSize=true,Left=22,Top=62};
   var hidden=new CheckBox{Text="开机启动时最小化到系统托盘",Checked=settings.startupToTray,AutoSize=true,Left=22,Top=102};
   dialog.Controls.AddRange(new Control[]{enabled,display,hidden,new Label{Text="仅当前 Windows 用户生效；登录后等待 10 秒再连接设备。\n灯光沿用“机箱灯光”页中的启动恢复开关。\n移动 App 目录后，请重新保存开机启动设置。",Left=22,Top=140,Width=490,Height=65}});
   var save=new Button{Text="保存",Left=410,Top=215,Width=85};dialog.Controls.Add(save);save.Click+=(s,e)=>{try{StartupRegistration.Set(enabled.Checked,Application.ExecutablePath);settings.startupToTray=hidden.Checked;auto.Checked=display.Checked;Save();Status(enabled.Checked?"已启用登录 Windows 后自动启动":"已关闭开机启动");dialog.Close();}catch(Exception ex){MessageBox.Show(dialog,ex.Message,"无法保存启动项");}};dialog.ShowDialog(this);
  }}catch(Exception e){MessageBox.Show(this,e.Message,"无法读取启动项");}
 }
 ScreenScene CaptureScene(){
  aio.Sync();side.Sync();return ScreenScene.Current(settings.aio,settings.side);
 }
 bool ApplyScene(ScreenScene scene){
  if(lighting.Busy)return false;
  scene.aio.enabled=settings.aio.enabled;scene.side.enabled=settings.side.enabled;
  scene.aio.rotation=settings.aio.rotation;scene.side.rotation=settings.side.rotation;
  importing=true;
  try{aio.Apply(scene.aio);side.Apply(scene.side);}
  finally{importing=false;}
  if(scene.lights!=null){
   scene.lights.restoreOnOpen=settings.lighting.restoreOnOpen;
   lighting.LoadSettings(scene.lights);lighting.Request(scene.lights.on);
  }else lighting.LoadSettings(settings.lighting);
  Save();Render();Status("已应用双屏场景 · "+scene.name);return true;
 }
 void ApplyTheme(string name){aio.Theme.SelectedItem=name;side.Theme.SelectedItem=name;Save();Render();Status("已应用双屏主题："+name+" · 各屏也可独立选择");}
 void Restore(){launchAtLogon=false;Show();WindowState=FormWindowState.Normal;Activate();}
 void Changed(){saveTimer.Stop();saveTimer.Start();if(lighting!=null&&!importing)lighting.ThemeChanged();}
 void Save(){try{aio.Sync();side.Sync();settings.fps=(int)fps.Value;settings.startOnOpen=auto.Checked;AtomicText(Path.Combine(root,"settings.json"),json.Serialize(settings));}catch(Exception e){DebugLine(e.ToString());Status("配置保存失败");}}
 void Status(string s){status.Text=s;}
 static void AtomicText(string path,string text){string temp=path+".tmp";File.WriteAllText(temp,text,System.Text.Encoding.UTF8);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
 static void AtomicPng(string path,Bitmap image){string temp=path+".tmp";image.Save(temp,ImageFormat.Png);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
 void Render(){if(closing)return;try{Directory.CreateDirectory(Path.Combine(root,"live"));RenderOne(aio,"aio.png");RenderOne(side,"side.png");}catch(Exception e){DebugLine(e.ToString());Status("预览更新失败");}}
 void RenderOne(DisplayEditor editor,string name){using(var bitmap=editor.Render()){if(editor.State.enabled)AtomicPng(Path.Combine(root,"live",name),bitmap);var old=editor.Preview.Image;editor.Preview.Image=(Bitmap)bitmap.Clone();if(old!=null)old.Dispose();}}
 string TransportSignature(){return settings.fps+":"+settings.aio.enabled+":"+settings.side.enabled+":"+settings.aio.rotation+":"+settings.side.rotation;}
 void WriteBridgeConfig(){var config=new Dictionary<string,object>{{"aio",settings.aio.enabled},{"side",settings.side.enabled},{"aioImage","../live/aio.png"},{"sideImage","../live/side.png"},{"aioRotation",settings.aio.rotation},{"sideRotation",settings.side.rotation},{"fps",settings.fps},{"port","auto"},{"durationSeconds",0},{"sdk",@"C:\Program Files (x86)\JONSBO-AIO\dll\x64\MSDISPLAYSDKWRRAPER.dll"}};AtomicText(Path.Combine(root,"engine","config.json"),json.Serialize(config));}
 void StartOutput(){if(starting||bridge!=null)return;starting=true;try{Save();if(!settings.aio.enabled&&!settings.side.enabled)throw new Exception("请至少启用一块屏幕");if(settings.side.enabled&&settings.side.rotation!=90&&settings.side.rotation!=270)throw new Exception("侧屏横向画布的安装旋转请选择90°或270°");if(Process.GetProcessesByName("JONSBO-AIO").Length>0)throw new Exception("请从托盘完全退出 JONSBO-AIO");if(Process.GetProcessesByName("ScreenBridge").Length>0)throw new Exception("已有 ScreenBridge 在运行，请先停止旧测试程序");Render();WriteBridgeConfig();
   DebugLine("启动双屏通信");
   var p=new Process();p.StartInfo=new ProcessStartInfo(Path.Combine(root,"engine","ScreenBridge.exe")){WorkingDirectory=Path.Combine(root,"engine"),UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
   DataReceivedEventHandler output=(s,e)=>{if(e.Data==null)return;DebugLine(e.Data);if(!closing&&IsHandleCreated)try{BeginInvoke((Action)(()=>{if(e.Data.StartsWith("Streaming"))Status("正在显示 · 修改素材、主题和叠加内容会实时更新");} ));}catch{}};p.OutputDataReceived+=output;p.ErrorDataReceived+=output;p.Start();bridge=p;bridgeSignature=TransportSignature();p.BeginOutputReadLine();p.BeginErrorReadLine();Status("正在连接两块屏幕…");
  }catch(Exception e){DebugLine(e.ToString());string message=e is IOException||e is System.ComponentModel.Win32Exception?"无法连接屏幕，请检查设备与程序文件":e.Message;Status(message);if(!launchAtLogon)MessageBox.Show(this,message,"无法开始显示",MessageBoxButtons.OK,MessageBoxIcon.Information);}finally{starting=false;}}
 void StopOutput(){if(bridge==null)return;try{File.WriteAllText(Path.Combine(root,"engine","stop.flag"),"stop");if(!bridge.WaitForExit(2500))bridge.Kill();}catch{}finally{bridge.Dispose();bridge=null;}Status("已停止发送 · 预览仍可编辑");}
 void CheckBridge(){if(bridge!=null&&bridge.HasExited){int code=bridge.ExitCode;bridge.Dispose();bridge=null;DebugLine("显示进程退出码："+code);Status("显示已中断，请检查 USB 连接并重试");}start.Enabled=bridge==null;stop.Enabled=bridge!=null;}
 void Export(){Save();using(var d=new SaveFileDialog{Filter="配置文件|*.json",FileName="screen-studio-profile.json"})if(d.ShowDialog()==DialogResult.OK)File.Copy(Path.Combine(root,"settings.json"),d.FileName,true);}
 void Import(){if(lighting.Busy){Status("灯光正在更新，请稍后导入配置。");return;}using(var d=new OpenFileDialog{Filter="配置文件|*.json"})if(d.ShowDialog()==DialogResult.OK){try{var value=json.Deserialize<AppSettings>(File.ReadAllText(d.FileName));if(value==null||value.aio==null||value.side==null||value.fps<1||value.fps>15)throw new Exception("配置格式不正确");importing=true;StopOutput();aio.Apply(ScreenScene.CopyScreen(value.aio));side.Apply(ScreenScene.CopyScreen(value.side));fps.Value=value.fps;auto.Checked=value.startOnOpen;settings.startupToTray=value.startupToTray;settings.networkAdapter=value.networkAdapter??"";sensors.NetworkAdapter=settings.networkAdapter;sensors.CodexEnabled=settings.codexUsage;settings.lighting=value.lighting??new LightingSettings();settings.lighting.Normalize();lighting.LoadSettings(settings.lighting);settings.scenes=ScreenScene.Clean(value.scenes);sceneEditor.ResetFromCurrent();Save();Status("配置已导入；点击开始显示。灯光设置需到机箱灯光页应用。");}catch(Exception e){MessageBox.Show(this,e.Message,"导入失败");}finally{importing=false;}}}
 [STAThread]public static int Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length==2&&args[0]=="--theme-previews"){ThemeCatalog.Export(args[1]);return 0;}
  if(args.Contains("--smoke")){using(var f=new Studio(true)){if(args.Contains("--output"))f.settings.startOnOpen=true;f.Show();Application.DoEvents();var timer=new System.Windows.Forms.Timer{Interval=10000};timer.Tick+=(s,e)=>{timer.Stop();using(var shot=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(shot,new Rectangle(0,0,f.Width,f.Height));shot.Save(Path.Combine(f.root,"interface-preview.png"),ImageFormat.Png);}f.Close();};timer.Start();Application.Run(f);}return 0;}
  bool created;using(var mutex=new Mutex(true,@"Local\JonsboScreenStudio",out created)){if(!created){if(!args.Contains("--autostart"))MessageBox.Show("Screen Studio 已经运行，请从系统托盘打开。");return 1;}try{Application.Run(new Studio(false,args.Contains("--autostart")));return 0;}catch(Exception e){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"crash.log"),e.ToString());MessageBox.Show(e.Message,"Screen Studio 错误");return 1;}}
 }
}






