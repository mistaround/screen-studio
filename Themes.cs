using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

// Original layouts; inspired by the general dashboard patterns of InfoPanel
// and Turing Smart Screen. No third-party theme assets or code are included.
public static class ThemeCatalog {
 public static readonly string[] Names={"赤焰机甲","极光轨道","琥珀终端","纸白仪表","暮色山峦","明日香 · 贰号机"};
 public static readonly string[] Descriptions={"黑红机械 / 分段负载条 / 高对比读数","蓝紫轨道 / 环形负载 / 冷色玻璃面板","琥珀字符 / 终端排版 / 实时系统读数","暖白纸面 / 克制留白 / 大号数字","日落山景 / 留白时钟 / 轻量监控","明日香插画 / EVA 红橙 / 人物与实时监控"};
 public static string AssetRoot=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"themes","assets");
 static readonly System.Collections.Generic.Dictionary<string,Bitmap> artCache=new System.Collections.Generic.Dictionary<string,Bitmap>();
 public static string[] AllNames {get{return new[]{"深海蓝","薄荷绿","暖橙","极简白"}.Concat(Names).ToArray();}}
 public static bool Contains(string name){return Array.IndexOf(Names,name)>=0;}
 public static Color Accent(string name){return name==Names[5]?C(255,151,77):name==Names[0]?C(255,79,66):name==Names[1]?C(100,236,223):name==Names[2]?C(255,192,99):name==Names[3]?C(36,94,88):C(255,205,160);}
 static Color C(int r,int g,int b){return Color.FromArgb(r,g,b);}
 static Color Ink(string name){return name==Names[3]?C(35,43,45):C(238,243,248);}
 static Color Muted(string name){return name==Names[3]?C(108,116,113):name==Names[2]?C(187,145,83):C(147,164,186);}
 static void Fill(Graphics g,Color c,float x,float y,float w,float h){using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);}
 static void Line(Graphics g,Color c,float x1,float y1,float x2,float y2,float width){using(var p=new Pen(c,width))g.DrawLine(p,x1,y1,x2,y2);}
 static void Text(Graphics g,string text,float size,Color c,float x,float y,float w,float h,bool bold=false,string face="Segoe UI",StringAlignment align=StringAlignment.Near){
  using(var f=new Font(face,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))using(var b=new SolidBrush(c))using(var sf=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap,Alignment=align,LineAlignment=StringAlignment.Center})g.DrawString(text,f,b,new RectangleF(x,y,w,h),sf);
 }
 static float Pct(double n){return (float)Math.Max(0,Math.Min(100,n));}
 static double Gpu(Sensors s){double n;return Double.TryParse(s.Gpu.TrimEnd('%'),out n)?n:0;}
 static void Bar(Graphics g,float x,float y,float w,float h,double value,Color c,bool segments){
  if(segments){float gap=4,sw=(w-gap*23)/24;for(int i=0;i<24;i++)Fill(g,Color.FromArgb(i<Math.Ceiling(Pct(value)*24/100)?240:35,c),x+i*(sw+gap),y,sw,h);}
  else {Fill(g,Color.FromArgb(30,c),x,y,w,h);if(value>0)Fill(g,c,x,y,w*Pct(value)/100,h);}
 }
 static void Ring(Graphics g,float x,float y,float size,double value,Color c,float thickness){
  using(var p=new Pen(Color.FromArgb(32,c),thickness))g.DrawArc(p,x,y,size,size,135,270);
  if(value>0)using(var p=new Pen(c,thickness)){p.StartCap=p.EndCap=LineCap.Round;g.DrawArc(p,x,y,size,size,135,Math.Max(.1f,270*Pct(value)/100));}
 }
 public static void Background(Graphics g,int w,int h,string name){
  var rect=new Rectangle(0,0,w,h);bool wide=w>h;Color a=Accent(name);
  if(name==Names[5]){AsukaBackground(g,w,h);return;}
  if(name==Names[3]){g.Clear(C(241,239,231));Fill(g,C(228,228,217),wide?w-440:350,0,wide?440:130,h);for(int y=0;y<h;y+=8)Line(g,Color.FromArgb(7,76,81,66),0,y,w,y,1);return;}
  Color top=name==Names[0]?C(18,20,24):name==Names[1]?C(14,21,47):name==Names[2]?C(20,19,15):C(71,55,88);
  Color bottom=name==Names[0]?C(35,18,24):name==Names[1]?C(38,34,75):name==Names[2]?C(33,27,18):C(202,131,124);
  using(var b=new LinearGradientBrush(rect,top,bottom,70))g.FillRectangle(b,rect);
  if(name==Names[0]){
   for(int x=-h;x<w;x+=48)Line(g,Color.FromArgb(10,a),x,0,x+h,h,1);
   using(var b=new SolidBrush(Color.FromArgb(22,a)))g.FillPolygon(b,new[]{new Point(w-180,0),new Point(w,0),new Point(w,h),new Point(w-340,h)});
   Fill(g,a,0,0,wide?510:190,6);for(int x=w-156;x<w-20;x+=22)Line(g,a,x,25,x-12,45,6);
  }else if(name==Names[1]){
   using(var p=new Pen(Color.FromArgb(20,132,151,247),2))for(int i=0;i<8;i++)g.DrawEllipse(p,w*.63f-i*28,-h*.75f-i*22,h*2+i*56,h*2+i*44);
   for(int i=0;i<42;i++){int x=(i*157+29)%w,y=(i*83+41)%h;Fill(g,Color.FromArgb(70,a),x,y,2,2);}
  }else if(name==Names[2]){
   for(int y=0;y<h;y+=4)Line(g,Color.FromArgb(7,a),0,y,w,y,1);
   for(int x=24;x<w;x+=32)for(int y=24;y<h;y+=32)Fill(g,Color.FromArgb(28,a),x,y,1,1);
  }else{
   float sunX=wide?w*.70f:355,sunY=wide?118:145,sun=wide?130:85;
   using(var b=new SolidBrush(C(250,204,153)))g.FillEllipse(b,sunX-sun/2,sunY-sun/2,sun,sun);
   Mountain(g,w,h,.47f,C(120,91,124),0);Mountain(g,w,h,.63f,C(75,65,101),1);Mountain(g,w,h,.79f,C(40,47,75),2);
  }
 }
 static void Mountain(Graphics g,int w,int h,float y,Color c,int layer){
  var pts=new PointF[14];pts[0]=new PointF(-10,h+10);for(int i=0;i<12;i++)pts[i+1]=new PointF(-30+i*(w+60)/11f,h*y+(float)Math.Sin(i*1.7+layer*1.6)*h*.08f);pts[13]=new PointF(w+10,h+10);
  using(var path=new GraphicsPath()){path.AddPolygon(pts);using(var b=new SolidBrush(c))g.FillPath(b,path);}
 }
 public static void Overlay(Graphics g,int w,int h,ScreenSettings s,Sensors data,bool wallpaper,DateTime now){
  if(!s.clock&&!s.date&&!s.stats&&String.IsNullOrWhiteSpace(s.text))return;
  if(wallpaper){Compact(g,w,h,s,data,now);return;}
  int kind=Array.IndexOf(Names,s.theme);
  if(kind==5){Asuka(g,w,h,s,data,now);return;}
  if(kind==4){Landscape(g,w,h,s,data,now);return;}
  if(w>h)Wide(g,w,h,s,data,now,kind);else Square(g,s,data,now,kind);
 }
 static void Header(Graphics g,string name,int w,string title,string subtitle){
  Text(g,title,18,Accent(name),32,22,w-64,28,true,name==Names[2]?"Consolas":"Segoe UI");
  Text(g,subtitle,12,Muted(name),32,52,w-64,20);
 }
 static void Metric(Graphics g,string label,string value,double n,float x,float y,float w,string name,bool segmented,bool showBar=true){
  Text(g,label,16,Muted(name),x,y,w,24,true);Text(g,value,42,Ink(name),x,y+25,w,54,true,name==Names[2]?"Consolas":"Segoe UI");if(showBar)Bar(g,x,y+94,w,segmented?13:4,n,Accent(name),segmented);
 }
 static void Footer(Graphics g,int w,int h,ScreenSettings s,Sensors d){
  Color c=Muted(s.theme);Line(g,Color.FromArgb(65,c),32,h-62,w-32,h-62,1);
  if(s.stats)Text(g,"GPU "+d.GpuTemp+"    NET ↓ "+d.Down.ToString("0.0")+"  ↑ "+d.Up.ToString("0.0")+" MB/s",w>h?18:13,c,32,h-51,w-64,26,false,s.theme==Names[2]?"Consolas":"Segoe UI");
  if(!String.IsNullOrWhiteSpace(s.text))Text(g,s.text,13,Accent(s.theme),32,h-26,w-64,22);
 }
 static void Square(Graphics g,ScreenSettings s,Sensors d,DateTime now,int kind){
  string n=s.theme;Color a=Accent(n),ink=Ink(n),muted=Muted(n);
  string[] titles={"CORE / 01","ORBITAL","SYSTEM CONSOLE","daily / system"};
  Header(g,n,480,titles[kind],s.date?now.ToString("ddd, dd MMM yyyy").ToUpperInvariant():"LIVE TELEMETRY");
  if(kind==0){
   if(s.clock)Text(g,now.ToString("HH:mm"),64,ink,28,78,280,82,true);
   Text(g,"TX / 360",13,a,325,100,123,25,true,"Segoe UI",StringAlignment.Far);
   if(s.stats){string[] labels={"CPU LOAD","GPU LOAD","MEMORY"};string[] vals={d.Cpu.ToString("0")+"%",d.Gpu,d.Ram.ToString("0")+"%"};double[] v={d.Cpu,Gpu(d),d.Ram};for(int i=0;i<3;i++){int y=181+i*75;Text(g,labels[i],15,muted,32,y,260,24,true);Text(g,vals[i],28,ink,320,y-5,128,34,true,"Segoe UI",StringAlignment.Far);Bar(g,32,y+36,416,12,v[i],a,true);}}
  }else if(kind==1){
   if(s.stats){Ring(g,123,103,234,d.Cpu,a,12);Text(g,"CPU LOAD",14,muted,142,156,196,28,true,"Segoe UI",StringAlignment.Center);Text(g,d.Cpu.ToString("0")+"%",64,ink,134,183,212,86,true,"Segoe UI",StringAlignment.Center);Text(g,"GPU  "+d.Gpu+"     RAM  "+d.Ram.ToString("0")+"%",18,a,32,353,416,32,true,"Segoe UI",StringAlignment.Center);}
   if(s.clock)Text(g,now.ToString("HH:mm:ss"),s.stats?19:64,ink,32,s.stats?283:180,416,s.stats?34:90,false,"Segoe UI",StringAlignment.Center);
  }else if(kind==2){
   Line(g,a,32,85,448,85,1);if(s.clock)Text(g,now.ToString("HH:mm:ss"),55,a,28,98,420,75,true,"Consolas");
   if(s.stats){string[] labels={"cpu.usage", "gpu.usage", "mem.used"};string[] vals={d.Cpu.ToString("0")+" %",d.Gpu,d.Ram.ToString("0")+" %"};double[] v={d.Cpu,Gpu(d),d.Ram};for(int i=0;i<3;i++){int y=195+i*69;Text(g,"> "+labels[i],20,a,32,y,255,32,false,"Consolas");Text(g,vals[i],24,ink,290,y,158,32,true,"Consolas",StringAlignment.Far);Bar(g,32,y+39,416,7,v[i],a,true);}}
  }else{
   if(s.clock)Text(g,now.ToString("HH:mm"),86,ink,24,88,424,110,true);
   if(s.stats){Metric(g,"CPU",d.Cpu.ToString("0")+"%",d.Cpu,32,220,182,n,false);Metric(g,"GPU",d.Gpu,Gpu(d),266,220,182,n,false);Text(g,"MEMORY",14,muted,32,357,160,24,true);Text(g,d.Ram.ToString("0")+"%",30,ink,282,342,166,46,true,"Segoe UI",StringAlignment.Far);Bar(g,32,392,416,4,d.Ram,a,false);}
  }
  Footer(g,480,480,s,d);
 }
 static void Wide(Graphics g,int w,int h,ScreenSettings s,Sensors d,DateTime now,int kind){
  string n=s.theme;Color a=Accent(n),ink=Ink(n),muted=Muted(n);
  string[] titles={"CORE / SYSTEM TELEMETRY","ORBITAL / SYSTEM OVERVIEW","SYSTEM CONSOLE  /  LIVE","daily / system"};
  Header(g,n,w,titles[kind],s.date?now.ToString("dddd, dd MMMM yyyy").ToUpperInvariant():"DS916");
  if(s.clock)Text(g,now.ToString("HH:mm"),kind==2?94:112,ink,28,120,455,150,true,kind==2?"Consolas":"Segoe UI");
  if(s.clock)Text(g,now.ToString("ss"),24,a,40,280,100,40,false,kind==2?"Consolas":"Segoe UI");
  Line(g,Color.FromArgb(50,a),495,115,495,350,1);
  if(s.stats){string[] labels={"CPU LOAD","GPU LOAD","MEMORY","GPU TEMP"};string[] vals={d.Cpu.ToString("0")+"%",d.Gpu,d.Ram.ToString("0")+"%",d.GpuTemp};double[] v={d.Cpu,Gpu(d),d.Ram,0};
   for(int i=0;i<4;i++){int x=555+i*335;
    if(kind==1&&i<3){Ring(g,x+22,134,190,v[i],a,9);Text(g,labels[i],17,muted,x+10,182,214,30,true,"Segoe UI",StringAlignment.Center);Text(g,vals[i],46,ink,x+5,217,224,66,true,"Segoe UI",StringAlignment.Center);}
    else {Metric(g,kind==2?"> "+labels[i].ToLowerInvariant():labels[i],vals[i],v[i],x,kind==3?156:160,270,n,kind==0||kind==2,i<3);}
   }
  }
  Footer(g,w,h,s,d);
 }
 static void Landscape(Graphics g,int w,int h,ScreenSettings s,Sensors d,DateTime now){
  bool wide=w>h;Color ink=C(255,238,222);float x=wide?56:32;
  Text(g,"AFTERGLOW",14,Color.FromArgb(210,ink),x,wide?30:26,400,26,true);
  if(s.clock)Text(g,now.ToString("HH:mm"),wide?110:80,ink,x-5,wide?76:70,460,wide?135:100,true);
  if(s.date)Text(g,now.ToString("dddd, dd MMMM"),wide?21:17,ink,x,wide?213:173,450,32);
  if(s.stats){int y=wide?304:308;Fill(g,Color.FromArgb(150,20,29,48),wide?40:20,y,w-(wide?80:40),wide?115:148);
   if(wide){string[] l={"CPU","GPU","MEMORY","GPU TEMP","NETWORK ↓"};string[] v={d.Cpu.ToString("0")+"%",d.Gpu,d.Ram.ToString("0")+"%",d.GpuTemp,d.Down.ToString("0.0")+" MB/s"};for(int i=0;i<5;i++){int xx=68+i*360;Text(g,l[i],16,Accent(s.theme),xx,y+14,330,28,true);Text(g,v[i],36,ink,xx,y+48,330,47,true);}}
   else {string[] l={"CPU","GPU","RAM"};string[] v={d.Cpu.ToString("0")+"%",d.Gpu,d.Ram.ToString("0")+"%"};for(int i=0;i<3;i++){int xx=36+i*143;Text(g,l[i],14,Accent(s.theme),xx,y+14,130,25,true);Text(g,v[i],30,ink,xx,y+43,130,45,true);}Text(g,"GPU "+d.GpuTemp+"   ↓ "+d.Down.ToString("0.0")+" MB/s",15,ink,36,y+102,408,28);}
  }
  if(!String.IsNullOrWhiteSpace(s.text))Text(g,s.text,wide?22:17,ink,x,wide?257:225,wide?w-112:416,36);
 }
 static void AsukaBackground(Graphics g,int w,int h){
  string path=Path.Combine(AssetRoot,w>h?"asuka-wide.png":"asuka-square.png"),key=path+":"+w+":"+h;
  Bitmap art;
  if(!artCache.TryGetValue(key,out art)){
   if(!File.Exists(path)){g.Clear(C(24,12,14));Text(g,"主题插画缺失，请保留 themes/assets 文件夹",16,Color.White,20,20,w-40,40,false,"Microsoft YaHei UI");return;}
   using(var input=Image.FromFile(path)){
    art=new Bitmap(w,h,PixelFormat.Format32bppArgb);using(var paint=Graphics.FromImage(art)){paint.InterpolationMode=InterpolationMode.HighQualityBicubic;float scale=Math.Max((float)w/input.Width,(float)h/input.Height);float dw=input.Width*scale,dh=input.Height*scale;paint.DrawImage(input,new RectangleF((w-dw)/2,(h-dh)/2,dw,dh));}
   }artCache.Add(key,art);
  }g.DrawImageUnscaled(art,0,0);
 }
 static void Asuka(Graphics g,int w,int h,ScreenSettings s,Sensors d,DateTime now){
  bool wide=w>h;Color amber=Accent(s.theme),white=C(255,242,230),red=C(255,68,42);
  if(wide){
   Fill(g,Color.FromArgb(100,8,9,13),600,22,w-626,h-44);
   Text(g,"EVA / UNIT 02",23,amber,626,38,390,34,true);
   Text(g,"PILOT / ASUKA LANGLEY",17,white,1030,42,790,28,true,"Segoe UI",StringAlignment.Far);
   if(s.clock)Text(g,now.ToString("HH:mm"),88,white,620,111,346,110,true);
   if(s.date)Text(g,now.ToString("ddd, dd MMM yyyy").ToUpperInvariant(),18,amber,626,232,340,30);
   if(s.stats){string[] labels={"CPU LOAD","GPU LOAD","MEMORY","GPU TEMP"};string[] vals={d.Cpu.ToString("0")+"%",d.Gpu,d.Ram.ToString("0")+"%",d.GpuTemp};double[] v={d.Cpu,Gpu(d),d.Ram,0};
    for(int i=0;i<4;i++){int x=1000+i*213;Text(g,labels[i],16,amber,x,150,192,26,true);Text(g,vals[i],43,white,x,190,192,60,true);if(i<3)Bar(g,x,276,182,6,v[i],red,false);}
    Line(g,Color.FromArgb(110,red),626,339,w-65,339,1);Text(g,"NETWORK   ↓ "+d.Down.ToString("0.0")+" MB/s     ↑ "+d.Up.ToString("0.0")+" MB/s",19,white,626,357,1190,35);
   }
   if(!String.IsNullOrWhiteSpace(s.text))Text(g,s.text,18,amber,626,402,1190,30,false,"Microsoft YaHei UI");
  }else{
   using(var shade=new LinearGradientBrush(new Rectangle(0,0,235,176),Color.FromArgb(165,8,6,7),Color.FromArgb(0,8,6,7),0f))g.FillRectangle(shade,0,0,235,176);
   Text(g,"EVA / 02",20,amber,24,21,180,30,true);
   if(s.clock)Text(g,now.ToString("HH:mm"),46,white,21,58,204,62,true);
   if(s.date)Text(g,now.ToString("MM.dd  ddd"),13,white,24,125,170,25);
   if(!String.IsNullOrWhiteSpace(s.text))Text(g,s.text,13,amber,24,156,180,30,false,"Microsoft YaHei UI");
   Text(g,"ASUKA LANGLEY / UNIT 02",13,amber,24,322,432,25,true);
   if(s.stats){Fill(g,Color.FromArgb(210,10,7,9),16,353,448,111);Fill(g,red,16,353,448,2);string[] labels={"CPU","GPU","RAM"};string[] vals={d.Cpu.ToString("0")+"%",d.Gpu,d.Ram.ToString("0")+"%"};double[] v={d.Cpu,Gpu(d),d.Ram};
    for(int i=0;i<3;i++){int x=28+i*145;Text(g,labels[i],12,amber,x,362,130,21,true);Text(g,vals[i],30,white,x,386,130,38,true);Bar(g,x,429,125,3,v[i],red,false);}
    Text(g,"GPU "+d.GpuTemp+"   NET ↓ "+d.Down.ToString("0.0")+" MB/s",12,white,28,438,420,22);
   }
  }
 }
 static void Compact(Graphics g,int w,int h,ScreenSettings s,Sensors d,DateTime now){
  bool wide=w>h;int ph=s.stats?(wide?146:215):(s.clock||s.date?128:70);int y=s.position==0?22:s.position==1?(h-ph)/2:h-ph-22;
  bool light=s.theme==Names[3];Color ink=Ink(s.theme),a=Accent(s.theme);Fill(g,light?Color.FromArgb(220,241,239,231):Color.FromArgb(205,12,18,30),22,y,w-44,ph);Fill(g,a,22,y,4,ph);
  if(s.clock)Text(g,now.ToString("HH:mm"),wide?64:48,ink,40,y+8,wide?390:400,70,true);
  if(s.date)Text(g,now.ToString("ddd, dd MMM"),wide?20:15,a,40,y+(s.clock?79:12),400,28);
  if(s.stats){string[] labels={"CPU","GPU","RAM"};string[] vals={d.Cpu.ToString("0")+"%",d.Gpu,d.Ram.ToString("0")+"%"};for(int i=0;i<3;i++){int x=wide?580+i*310:40+i*140,sy=wide?y+22:y+116;Text(g,labels[i],wide?19:14,a,x,sy,wide?280:130,24,true);Text(g,vals[i],wide?40:28,ink,x,sy+27,wide?280:130,45,true);}if(wide){Text(g,"GPU TEMP",19,a,1510,y+22,340,24,true);Text(g,d.GpuTemp,40,ink,1510,y+49,340,50,true);}else Text(g,"GPU "+d.GpuTemp+"  ↓ "+d.Down.ToString("0.0")+" MB/s",13,ink,40,y+184,400,23);}
  if(!String.IsNullOrWhiteSpace(s.text)){int cy=s.position==0?y+ph+8:y-40;Fill(g,Color.FromArgb(190,12,18,30),22,cy,w-44,32);Text(g,s.text,18,Color.White,40,cy,w-80,32);}
 }
 public static Bitmap Preview(string name,int w,int h,Sensors d){var b=new Bitmap(w,h);using(var g=Graphics.FromImage(b)){g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;Background(g,w,h,name);Overlay(g,w,h,new ScreenSettings{theme=name},d,false,new DateTime(2026,11,23,21,36,48));}return b;}
 public static void Export(string directory){
  AssetRoot=Path.Combine(Path.GetFullPath(directory),"assets");
  Directory.CreateDirectory(directory);using(var d=new Sensors{Cpu=38,Ram=64,Gpu="72%",GpuTemp="58°C",Down=12.6,Up=1.8})using(var sheet=new Bitmap(1440,Names.Length*315+126))using(var g=Graphics.FromImage(sheet)){
   g.Clear(C(12,17,26));g.InterpolationMode=InterpolationMode.HighQualityBicubic;Text(g,"SCREEN STUDIO  /  THEME COLLECTION",30,Color.White,30,16,1380,45,true);Text(g,"双屏主题预览 · 示例数据，实际播放使用实时读数",17,C(147,164,186),30,60,1380,30,false,"Microsoft YaHei UI");
   for(int i=0;i<Names.Length;i++){int y=110+i*315;Text(g,Names[i],23,Color.White,30,y,600,32,true,"Microsoft YaHei UI");Text(g,Descriptions[i],16,C(147,164,186),280,y,1100,32,false,"Microsoft YaHei UI");using(var square=Preview(Names[i],480,480,d))using(var wide=Preview(Names[i],1920,462,d)){square.Save(Path.Combine(directory,(i+1)+"-aio.png"),ImageFormat.Png);wide.Save(Path.Combine(directory,(i+1)+"-side.png"),ImageFormat.Png);g.DrawImage(square,new Rectangle(30,y+44,240,240));g.DrawImage(wide,new Rectangle(300,y+44,1108,267));}}
   sheet.Save(Path.Combine(directory,"theme-collection.png"),ImageFormat.Png);
  }
 }
 public static void Gallery(Form owner,Sensors data,Action<string> apply){
  using(var f=new Form{Text="双屏主题库",Size=new Size(940,800),MinimumSize=new Size(900,600),StartPosition=FormStartPosition.CenterParent,BackColor=C(14,20,31),ForeColor=Color.White,Font=new Font("Microsoft YaHei UI",9)}){
   var list=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(16)};
   var hint=new Label{Dock=DockStyle.Top,Height=62,Padding=new Padding(20,12,15,0),Text="选择一套，同时应用到两块屏。也可在各屏的主题下拉框分别选择。\n保留播放列表与安装方向；有壁纸时使用监控浮层。预览时间为示例，监控取当前读数。"};f.Controls.Add(list);f.Controls.Add(hint);
   var images=new System.Collections.Generic.List<Bitmap>();
   try {for(int i=0;i<Names.Length;i++){string name=Names[i];var card=new Panel{Size=new Size(865,176),Margin=new Padding(0,0,0,12),BackColor=C(23,32,45)};
     card.Controls.Add(new Label{Text=name+"   /   "+Descriptions[i],Location=new Point(12,8),Size=new Size(825,26)});
     var a=Preview(name,480,480,data);var b=Preview(name,1920,462,data);images.Add(a);images.Add(b);
     card.Controls.Add(new PictureBox{Image=a,SizeMode=PictureBoxSizeMode.Zoom,Location=new Point(12,42),Size=new Size(118,118)});
     card.Controls.Add(new PictureBox{Image=b,SizeMode=PictureBoxSizeMode.Zoom,Location=new Point(146,42),Size=new Size(490,118)});
     var button=new Button{Text="应用双屏",Location=new Point(675,68),Size=new Size(160,42),FlatStyle=FlatStyle.Flat,BackColor=C(35,58,77),ForeColor=Color.White};button.Click+=(s,e)=>{apply(name);hint.Text="已应用「"+name+"」· 可以继续切换比较；关闭此窗口即可返回素材编辑。\n壁纸、视频、监控开关、亮度和安装方向保持原设置。";};card.Controls.Add(button);list.Controls.Add(card);
    }f.ShowDialog(owner);
   }finally{foreach(var image in images)image.Dispose();}
  }
 }
}
