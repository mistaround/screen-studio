using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Globalization;

// Independently implemented Windows HID client. Wire-format reference:
// https://github.com/CalcProgrammer1/OpenRGB/tree/master/Controllers/GigabyteRGBFusion2USBController
// Restricted to the user's IT5711. Only identity and volatile static-effect reports.

public sealed class FusionHid : IDisposable {
 [StructLayout(LayoutKind.Sequential)] struct Interface {public int Size;public Guid Class;public int Flags;public IntPtr Reserved;}
 [StructLayout(LayoutKind.Sequential)] struct Attributes {public int Size;public ushort Vendor,Product,Version;}
 [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid id);
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr SetupDiGetClassDevs(ref Guid id,string enumerator,IntPtr parent,uint flags);
 [DllImport("setupapi.dll",SetLastError=true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr list,IntPtr dev,ref Guid id,uint index,ref Interface data);
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr list,ref Interface data,IntPtr detail,uint size,out uint needed,IntPtr device);
 [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr list);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
 [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle file,ref Attributes attr);
 [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle file,out IntPtr data);
 [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
 [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data,IntPtr caps);
 [DllImport("hid.dll",SetLastError=true)] static extern bool HidD_SetFeature(SafeFileHandle file,byte[] data,int size);
 [DllImport("hid.dll",SetLastError=true)] static extern bool HidD_GetFeature(SafeFileHandle file,byte[] data,int size);
 readonly SafeFileHandle handle;public readonly string Path;public byte[] Identity;
 FusionHid(SafeFileHandle h,string path){handle=h;Path=path;}
 public static FusionHid Open(){
  Guid id;HidD_GetHidGuid(out id);IntPtr list=SetupDiGetClassDevs(ref id,null,IntPtr.Zero,18);if(list==new IntPtr(-1))throw new Win32Exception();
  try {for(uint i=0;;i++){
   var data=new Interface{Size=Marshal.SizeOf(typeof(Interface))};if(!SetupDiEnumDeviceInterfaces(list,IntPtr.Zero,ref id,i,ref data))break;
   uint needed;SetupDiGetDeviceInterfaceDetail(list,ref data,IntPtr.Zero,0,out needed,IntPtr.Zero);IntPtr detail=Marshal.AllocHGlobal((int)needed);string path;
   try{Marshal.WriteInt32(detail,IntPtr.Size==8?8:6);if(!SetupDiGetDeviceInterfaceDetail(list,ref data,detail,needed,out needed,IntPtr.Zero))continue;path=Marshal.PtrToStringUni(IntPtr.Add(detail,4));}finally{Marshal.FreeHGlobal(detail);}
   if(path.IndexOf("vid_048d&pid_5711",StringComparison.OrdinalIgnoreCase)<0)continue;
   SafeFileHandle h=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero);if(h.IsInvalid){h.Dispose();continue;}
   bool keep=false;try{
    var attr=new Attributes{Size=Marshal.SizeOf(typeof(Attributes))};if(!HidD_GetAttributes(h,ref attr)||attr.Vendor!=0x048D||attr.Product!=0x5711)continue;
    IntPtr preparsed;if(!HidD_GetPreparsedData(h,out preparsed))continue;IntPtr caps=Marshal.AllocHGlobal(64);bool match=false;
    try{if(HidP_GetCaps(preparsed,caps)>=0){ushort usage=(ushort)Marshal.ReadInt16(caps,0),page=(ushort)Marshal.ReadInt16(caps,2),feature=(ushort)Marshal.ReadInt16(caps,8);match=usage==0xCC&&page==0xFF89&&feature==64;}}
    finally{Marshal.FreeHGlobal(caps);HidD_FreePreparsedData(preparsed);}if(!match)continue;
    var result=new FusionHid(h,path);keep=true;return result;
   }finally{if(!keep)h.Dispose();}
  }}finally{SetupDiDestroyDeviceInfoList(list);}throw new Exception("未找到 048D:5711 灯光接口（FF89:CC，64 字节）");
 }
 void Send(byte[] data){if(data.Length!=64||data[0]!=0xCC||(data[1]!=0x60&&data[1]!=0x20&&data[1]!=0x28))throw new ArgumentException("Unsupported feature report");if(!HidD_SetFeature(handle,data,64))throw new Win32Exception(Marshal.GetLastWin32Error(),"灯光写入失败");}
 public byte[] QueryIdentity(){var data=new byte[64];data[0]=0xCC;data[1]=0x60;Send(data);data=new byte[64];data[0]=0xCC;if(!HidD_GetFeature(handle,data,64))throw new Win32Exception(Marshal.GetLastWin32Error());if(data[0]!=0xCC)throw new Exception("Unexpected identity report");Identity=data;return data;}
 public string Description {get {var b=Identity??QueryIdentity();return Encoding.ASCII.GetString(b,12,28).TrimEnd('\0')+" · FW "+b[4]+"."+b[5]+"."+b[6]+"."+b[7]+" · device "+b[2];}}
 public void Static(Color color,int brightness,bool on){
  var identity=QueryIdentity();if(!Encoding.ASCII.GetString(identity,12,28).StartsWith("IT5711-GIGABYTE")||identity[7]!=6)throw new Exception("此控制器尚未验证，未发送灯光指令");
  Send(LightingProtocol.Static(color,brightness,on));Send(LightingProtocol.Commit());
 }
 public void Dispose(){handle.Dispose();}
}

public class LightingSettings {
 public string color="#FF301C";public int brightness=65;public bool on=true,followTheme=false,restoreOnOpen=false;public int source=0;
 public LightingSettings Copy(){return (LightingSettings)MemberwiseClone();}
 public void Normalize(){Color c;if(!LightingProtocol.TryColor(color,out c))color="#FF301C";brightness=Math.Max(0,Math.Min(100,brightness));source=source==1?1:0;}
}
public static class LightingProtocol {
 public static bool TryColor(string text,out Color color){uint n;color=Color.Black;string hex=(text??"").Trim().TrimStart('#');if(hex.Length!=6||!UInt32.TryParse(hex,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out n))return false;color=Color.FromArgb((int)((n>>16)&255),(int)((n>>8)&255),(int)(n&255));return true;}
 public static string Hex(Color c){return "#"+c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2");}
 public static byte[] Static(Color c,int brightness,bool on){if(brightness<0||brightness>100)throw new ArgumentOutOfRangeException("brightness");var p=new byte[64];p[0]=0xCC;p[1]=0x20;p[2]=0xFF;p[3]=7;p[11]=1;p[12]=on?(byte)Math.Round(brightness*255.0/100): (byte)0;p[14]=on?c.B:(byte)0;p[15]=on?c.G:(byte)0;p[16]=on?c.R:(byte)0;return p;}
 public static byte[] Commit(){var p=new byte[64];p[0]=0xCC;p[1]=0x28;p[2]=0xFF;p[3]=7;return p;}
 public static Color ThemeColor(string name){
  if(name=="明日香 · 贰号机")return Color.FromArgb(255,48,28);
  if(name=="深海蓝")return Color.FromArgb(108,182,245);if(name=="薄荷绿")return Color.FromArgb(91,225,180);if(name=="暖橙")return Color.FromArgb(255,172,98);if(name=="极简白")return Color.FromArgb(220,226,237);
  return ThemeCatalog.Accent(name);
 }
 public static string Apply(LightingSettings value){
  Color c;if(!TryColor(value.color,out c))throw new ArgumentException("颜色格式应为 #RRGGBB，例如 #FF301C");
  using(var mutex=new Mutex(false,@"Local\ScreenStudioLighting")){
   bool acquired=false;try{try{acquired=mutex.WaitOne(3000);}catch(AbandonedMutexException){acquired=true;}if(!acquired)throw new Exception("灯光接口忙，请稍后重试");using(var dev=FusionHid.Open()){dev.Static(c,value.brightness,value.on);return dev.Description;}}
   finally{if(acquired)mutex.ReleaseMutex();}
  }
 }
}

public sealed class LightingPanel : UserControl {
 LightingSettings state;readonly Func<int,string> theme;readonly Action<LightingSettings> saved;
 readonly FlowLayoutPanel editor;readonly TextBox hex;readonly TrackBar brightness;readonly Label level,feedback,themeLabel;readonly Panel swatch;readonly CheckBox follow,restore;readonly ComboBox source;
 bool loading,busy;LightingSettings pending;string lastTheme;
 readonly Action<string> diagnostic;
 readonly Func<bool> debugEnabled;
 readonly Button detectButton;
 public LightingPanel(LightingSettings value,Func<int,string> theme,Action<LightingSettings> saved,string root,Func<bool> debugEnabled=null,Action<string> diagnostic=null){
  this.theme=theme;this.saved=saved;this.debugEnabled=debugEnabled??(()=>false);this.diagnostic=diagnostic??(_=>{});
  Dock=DockStyle.Fill;BackColor=Color.FromArgb(20,27,39);ForeColor=Color.FromArgb(228,237,247);AutoScroll=true;Padding=new Padding(28);
  editor=new FlowLayoutPanel{Dock=DockStyle.Top,AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false};Controls.Add(editor);
  editor.Controls.Add(Label("机箱灯光",42,18));editor.Controls.Add(Label("主板与接在主板上的风扇 / 灯带 · 统一常亮配色",32,10));
  var colors=Row(48);foreach(var item in new[]{new[]{"明日香红","#FF301C"},new[]{"极光青","#64ECDF"},new[]{"琥珀金","#FFC063"},new[]{"冷白","#DCE2ED"},new[]{"EVA 紫","#9254FF"}}){string name=item[0],code=item[1];var button=Button(name,()=>{follow.Checked=false;hex.Text=code;});colors.Controls.Add(button);}editor.Controls.Add(colors);
  var colorRow=Row(48);swatch=new Panel{Width=58,Height=32,Margin=new Padding(3,3,12,3)};colorRow.Controls.Add(swatch);hex=new TextBox{Width=130,MaxLength=7,AccessibleName="灯光颜色 HEX",BackColor=Color.FromArgb(12,18,28),ForeColor=ForeColor};colorRow.Controls.Add(hex);colorRow.Controls.Add(Button("选择颜色…",()=>{using(var d=new ColorDialog{FullOpen=true,Color=swatch.BackColor})if(d.ShowDialog(this)==DialogResult.OK){follow.Checked=false;hex.Text=LightingProtocol.Hex(d.Color);}}));editor.Controls.Add(colorRow);
  level=Label("灯光亮度",30,10);editor.Controls.Add(level);brightness=new TrackBar{Minimum=0,Maximum=100,TickFrequency=10,Width=520,Height=48,AccessibleName="机箱灯光亮度"};editor.Controls.Add(brightness);
  follow=new CheckBox{Text="跟随屏幕主题配色",AutoSize=true,Margin=new Padding(3,12,3,8)};editor.Controls.Add(follow);
  source=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=220,AccessibleName="灯光跟随来源"};source.Items.AddRange(new[]{"跟随水冷屏主题","跟随侧屏主题"});editor.Controls.Add(source);themeLabel=Label("",32,10);editor.Controls.Add(themeLabel);
  restore=new CheckBox{Text="打开 App 时恢复灯光设置",AutoSize=true,Margin=new Padding(3,10,3,16)};editor.Controls.Add(restore);
  var actions=Row(50);actions.Controls.Add(Button("应用灯光",()=>Request(true)));actions.Controls.Add(Button("关灯",()=>Request(false)));detectButton=Button("检测控制器",()=>Detect());actions.Controls.Add(detectButton);editor.Controls.Add(actions);
  feedback=Label("尚未发送灯光设置",64,10);editor.Controls.Add(feedback);
  editor.Controls.Add(Label("调色后点击“应用灯光”。开启主题联动后，切换所选屏幕的主题会自动调色。\n关灯后联动暂停，点击“应用灯光”重新亮灯。退出 App 后不会主动改变灯光。\n如颜色被 GCC / RGB Fusion 改回，请退出其灯光控制再试。显卡、内存灯暂未接入。",90,9));
  hex.TextChanged+=(s,e)=>Preview();brightness.ValueChanged+=(s,e)=>Preview();follow.CheckedChanged+=(s,e)=>{if(loading)return;state.followTheme=follow.Checked;RememberOptions();RefreshThemeLabel();if(follow.Checked){hex.Text=LightingProtocol.Hex(LightingProtocol.ThemeColor(theme(source.SelectedIndex)));Request(state.on);}};
  source.SelectedIndexChanged+=(s,e)=>{if(loading)return;RememberOptions();RefreshThemeLabel();if(follow.Checked){hex.Text=LightingProtocol.Hex(LightingProtocol.ThemeColor(theme(source.SelectedIndex)));Request(state.on);}};
  restore.CheckedChanged+=(s,e)=>{if(!loading)RememberOptions();};LoadSettings(value);
 }
 Label Label(string text,int height,int size){return new Label{Text=text,Width=820,Height=height,Font=new Font("Microsoft YaHei UI",size),Margin=new Padding(3)};}
 FlowLayoutPanel Row(int height){return new FlowLayoutPanel{Width=820,Height=height,WrapContents=false,Margin=new Padding(0)};}
 Button Button(string text,Action click){var b=new Button{Text=text,AutoSize=true,Height=34,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(35,48,66),ForeColor=ForeColor,Margin=new Padding(3,3,9,3)};b.Click+=(s,e)=>click();return b;}
 void Preview(){Color c;if(LightingProtocol.TryColor(hex.Text,out c))swatch.BackColor=c;level.Text="灯光亮度  "+brightness.Value+"%";}
 void RefreshThemeLabel(){lastTheme=theme(source.SelectedIndex);themeLabel.Text="当前主题："+lastTheme;hex.ReadOnly=follow.Checked;}
 void RememberOptions(){state.followTheme=follow.Checked;state.source=source.SelectedIndex;state.restoreOnOpen=restore.Checked;saved(state.Copy());}
 public void LoadSettings(LightingSettings value){loading=true;try{state=(value??new LightingSettings()).Copy();state.Normalize();hex.Text=state.color;brightness.Value=state.brightness;follow.Checked=state.followTheme;restore.Checked=state.restoreOnOpen;source.SelectedIndex=state.source;RefreshThemeLabel();Preview();}finally{loading=false;}}
 public void ThemeChanged(){string name=theme(source.SelectedIndex);if(name==lastTheme)return;RefreshThemeLabel();if(follow.Checked){hex.Text=LightingProtocol.Hex(LightingProtocol.ThemeColor(name));if(state.on)Request(true);}}
 public void RestoreOnOpen(){if(state.restoreOnOpen)Request(state.on);}
 public bool Busy {get{return busy;}}
 public void Request(bool on){
  if(loading||IsDisposed)return;var desired=state.Copy();desired.followTheme=follow.Checked;desired.source=source.SelectedIndex;desired.restoreOnOpen=restore.Checked;desired.on=on;desired.brightness=brightness.Value;desired.color=follow.Checked?LightingProtocol.Hex(LightingProtocol.ThemeColor(theme(source.SelectedIndex))):hex.Text.Trim();Color c;
  if(!LightingProtocol.TryColor(desired.color,out c)){feedback.Text="颜色格式应为 #RRGGBB，例如 #FF301C";return;}desired.color=LightingProtocol.Hex(c);pending=desired;if(!busy)ApplyPending();
 }
 async void ApplyPending(){
  busy=true;editor.Enabled=false;try{while(pending!=null&&!IsDisposed){var desired=pending;pending=null;feedback.Text="正在发送灯光设置…";
   try{string device=await Task.Run(()=>LightingProtocol.Apply(desired));if(IsDisposed)return;state=desired;saved(state.Copy());hex.Text=state.color;feedback.Text=state.on&&state.brightness>0?"已应用 "+state.color+" · "+state.brightness+"%":"已关灯";diagnostic(feedback.Text+" · "+device);}
   catch(Exception e){if(IsDisposed)return;feedback.Text="灯光未应用，请检查控制器连接";diagnostic(e.ToString());}
  }}finally{busy=false;if(!IsDisposed)editor.Enabled=true;}
 }
 public void UpdateDebug(){detectButton.Visible=debugEnabled();}
 async void Detect(){if(busy||!debugEnabled())return;busy=true;editor.Enabled=false;try{string info=await Task.Run(()=>{using(var d=FusionHid.Open())return d.Description;});if(!IsDisposed){feedback.Text="已检测到灯光控制器";diagnostic(info);}}catch(Exception e){if(!IsDisposed){feedback.Text="检测失败";diagnostic(e.ToString());}}finally{busy=false;if(!IsDisposed)editor.Enabled=true;}}
}
