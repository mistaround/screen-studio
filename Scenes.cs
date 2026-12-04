using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

public sealed class ScreenModule {
 public string kind="clock",label="";
 public int x=50,y=50,w=425,h=225;
 public ScreenModule Copy(){return (ScreenModule)MemberwiseClone();}
 public void Normalize(){
  w=Math.Max(125,Math.Min(1000,w));h=Math.Max(125,Math.Min(1000,h));
  x=Math.Max(0,Math.Min(1000-w,x));y=Math.Max(0,Math.Min(1000-h,y));
  label=label??"";
  if(label.Length>80)label=label.Substring(0,80);
 }
}

public sealed class ScreenScene {
 public string name="";
 public ScreenSettings aio,side;
 public LightingSettings lights;
 public override string ToString(){return name;}
 public ScreenScene Copy(){
  return new ScreenScene{name=name,aio=CopyScreen(aio),side=CopyScreen(side),lights=lights==null?null:lights.Copy()};
 }
 public static ScreenSettings CopyScreen(ScreenSettings s){
  var copy=s.Copy();
  copy.files=(s.files??new List<string>()).Where(path=>!String.IsNullOrWhiteSpace(path)).ToList();
  copy.modules=ModuleCatalog.Clean(s.modules);
  if(!ThemeCatalog.AllNames.Contains(copy.theme))copy.theme="深海蓝";
  copy.text=copy.text??"";
  return copy;
 }
 public static List<ScreenScene> Clean(IEnumerable<ScreenScene> items){
  return (items??Enumerable.Empty<ScreenScene>()).Where(s=>s!=null&&s.aio!=null&&s.side!=null&&!String.IsNullOrWhiteSpace(s.name)).Take(30).Select(s=>s.Copy()).ToList();
 }
 public static ScreenScene Current(ScreenSettings aio,ScreenSettings side){
  return new ScreenScene{name="当前双屏",aio=CopyScreen(aio),side=CopyScreen(side)};
 }
}

public static class ModuleCatalog {
 public static readonly string[] Ids={"clock","date","cpu","gpu","gpuTemp","ram","network","codex","text"};
 public static readonly string[] Names={"时钟","日期","CPU 占用","GPU 占用","GPU 温度","内存","网络速率","Codex 用量","文字"};
 public static string Name(string id){int index=Array.IndexOf(Ids,id);return index<0?"组件":Names[index];}
 public static List<ScreenModule> Clean(IEnumerable<ScreenModule> source){
  var modules=new List<ScreenModule>();
  foreach(var item in (source??Enumerable.Empty<ScreenModule>()).Where(m=>m!=null&&Ids.Contains(m.kind)).Take(24)){
   var copy=item.Copy();copy.Normalize();modules.Add(copy);
  }
  return modules;
 }
 static ScreenModule Place(string id,int x,int y,int w,int h){return new ScreenModule{kind=id,x=x,y=y,w=w,h=h};}
 public static ScreenScene Starter(bool game){
  string theme=game?"琥珀终端":"明日香 · 贰号机";
  var square=new ScreenSettings{theme=theme,modular=true,rotation=90,modules=new List<ScreenModule>()};
  var wide=new ScreenSettings{theme=game?"琥珀终端":"赤焰机甲",modular=true,rotation=270,modules=new List<ScreenModule>()};
  if(game){
   square.modules.AddRange(new[]{Place("clock",50,50,900,210),Place("cpu",50,325,425,250),Place("gpu",525,325,425,250),Place("ram",50,625,425,275),Place("gpuTemp",525,625,425,275)});
   wide.modules.AddRange(new[]{Place("cpu",25,160,225,680),Place("gpu",275,160,225,680),Place("gpuTemp",525,160,200,680),Place("network",750,160,225,680)});
  }else{
   square.modules.AddRange(new[]{Place("clock",50,55,375,190),Place("date",50,270,325,140)});
   wide.modules.AddRange(new[]{Place("codex",25,160,400,680),Place("network",450,160,300,680),Place("gpuTemp",775,160,200,680)});
  }
  return new ScreenScene{name=game?"琥珀 · 游戏监控":"明日香 · 双屏联动",aio=square,side=wide,lights=new LightingSettings{color=game?"#FFC063":"#FF301C"}};
 }
 public static Rectangle Bounds(ScreenModule module,Rectangle canvas){
  return new Rectangle(canvas.X+canvas.Width*module.x/1000,canvas.Y+canvas.Height*module.y/1000,
   Math.Max(1,canvas.Width*module.w/1000),Math.Max(1,canvas.Height*module.h/1000));
 }
 public static void Draw(Graphics g,Rectangle canvas,IEnumerable<ScreenModule> modules,Sensors data,Color accent,DateTime now){
  foreach(var module in modules){
   Rectangle card=Bounds(module,canvas);
   using(var shade=new SolidBrush(Color.FromArgb(224,14,24,40)))g.FillRectangle(shade,card);
   using(var pen=new Pen(Color.FromArgb(100,accent)))g.DrawRectangle(pen,card.X,card.Y,card.Width-1,card.Height-1);
   using(var brush=new SolidBrush(accent))g.FillRectangle(brush,card.X,card.Y,Math.Min(card.Width,Math.Max(2,card.Width/18)),Math.Max(2,card.Height/16));
   string value=Reading(module,data,now);
   string title=module.kind=="text"?"":String.IsNullOrWhiteSpace(module.label)?Name(module.kind):module.label;
   int pad=Math.Max(3,Math.Min(card.Width,card.Height)/10);
   Rectangle inner=Rectangle.Inflate(card,-pad,-pad);
   if(inner.Width<5||inner.Height<8)continue;
   int titleHeight=title.Length==0?0:Math.Max(7,inner.Height/4);
   DrawText(g,title,new Rectangle(inner.X,inner.Y,inner.Width,titleHeight),accent,Math.Min(27,titleHeight*.62f));
   int lines=1+value.Count(c=>c=='\n');
   var area=new Rectangle(inner.X,inner.Y+titleHeight,inner.Width,inner.Height-titleHeight);
   DrawText(g,value,area,Color.White,Math.Min(60,area.Height*.62f/lines));
  }
 }
 static void DrawText(Graphics g,string text,Rectangle area,Color color,float size){
  if(text.Length==0||size<4||area.Width<=0||area.Height<=0)return;
  using(var format=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.LineLimit|StringFormatFlags.NoWrap})
  using(var brush=new SolidBrush(color)){
   string longest=text.Split('\n').OrderByDescending(l=>l.Length).First();
   using(var font=new Font("Microsoft YaHei UI",size,FontStyle.Regular,GraphicsUnit.Pixel)){
    float measured=g.MeasureString(longest,font).Width;
    if(measured>area.Width)size=Math.Max(4,size*area.Width/measured);
   }
   using(var font=new Font("Microsoft YaHei UI",size,FontStyle.Regular,GraphicsUnit.Pixel))
    g.DrawString(text,font,brush,area,format);
  }
 }
 static string Reading(ScreenModule m,Sensors s,DateTime now){
  switch(m.kind){
   case "clock":return now.ToString("HH:mm:ss");
   case "date":return now.ToString("MM-dd  ddd");
   case "cpu":return s.Cpu.ToString("0")+"%";
   case "gpu":return s.Gpu;
   case "gpuTemp":return s.GpuTemp;
   case "ram":return s.Ram.ToString("0")+"%";
   case "network":return s.Network.Ready?"↓ "+NetworkMeter.Rate(s.Down)+"\n↑ "+NetworkMeter.Rate(s.Up):"等待网卡数据";
   case "codex":
    var usage=s.CodexEnabled?s.Usage:null;
    return usage==null?(s.CodexEnabled?"等待用量数据":"在实时监控中启用"):
     usage.Windows.Length==0?usage.Summary:String.Join("\n",usage.Windows.Select(w=>w.Label));
   case "text":return String.IsNullOrEmpty(m.label)?"自定义文字":m.label;
   default:return "";
  }
 }
}
