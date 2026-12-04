using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Diagnostics;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Windows.Forms;

public sealed class NetworkMeter {
 Dictionary<string,long[]> previous=new Dictionary<string,long[]>();
 readonly Stopwatch clock=Stopwatch.StartNew();
 double last;
 public double Down,Up;
 public bool Ready;
 public string[] Names=new string[0];
 public void Sample(string adapter){
  var next=new Dictionary<string,long[]>();
  double now=clock.Elapsed.TotalSeconds, seconds=now-last;
  long down=0,up=0;
  bool comparable=false;
  var names=new List<string>();
  foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
   if(nic.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
   names.Add(nic.Name);
   if(nic.OperationalStatus!=OperationalStatus.Up || (!String.IsNullOrEmpty(adapter)&&nic.Name!=adapter))continue;
   try{
    var stats=nic.GetIPStatistics();
    next[nic.Id]=new[]{stats.BytesReceived,stats.BytesSent};
    long[] baseline;
    if(!previous.TryGetValue(nic.Id,out baseline))continue;
    if(stats.BytesReceived<baseline[0]||stats.BytesSent<baseline[1])continue;
    down+=stats.BytesReceived-baseline[0];up+=stats.BytesSent-baseline[1];comparable=true;
   }catch(NetworkInformationException){}
  }
  Names=names.Distinct().OrderBy(x=>x).ToArray();
  previous=next;last=now;Ready=comparable&&seconds>0;
  Down=Ready?down/seconds/1048576:0;
  Up=Ready?up/seconds/1048576:0;
 }
 public static string Rate(double mib){
  return mib>=1?mib.ToString("0.0")+" MiB/s":(mib*1024).ToString("0")+" KiB/s";
 }
}

public sealed class CodexUsage {
 public sealed class Window {
  public double Used;
  public long Minutes,Reset;
  public string Period {get{return Minutes==10080?"周":Minutes==300?"5 小时":Minutes>0?Minutes+" 分钟":"额度";}}
  public bool Expired {get{return Reset>0&&new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Reset)<=DateTime.UtcNow;}}
  public string Label {get{return Period+"  "+(Expired?"待更新":Used.ToString("0.#")+"% 已用");}}
  public string ResetLabel {get{return Reset>0?"重置 "+new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Reset).ToLocalTime().ToString("MM-dd HH:mm"):"";}}
 }
 public DateTimeOffset Time;
 public Window[] Windows;
 public bool FromAccount;
 public long SessionTokens;
 public string Summary {get{return Windows.Length>0?String.Join("   ",Windows.Select(x=>x.Label)):SessionTokens.ToString("N0")+" tokens";}}
 static IDictionary<string,object> Map(IDictionary<string,object> map,string key){object value;return map!=null&&map.TryGetValue(key,out value)?value as IDictionary<string,object>:null;}
 static string Field(IDictionary<string,object> map,string key){object value;return map!=null&&map.TryGetValue(key,out value)?Convert.ToString(value,CultureInfo.InvariantCulture):null;}
 public static CodexUsage Parse(string line,JavaScriptSerializer json){
  if(line.IndexOf("\"token_count\"",StringComparison.Ordinal)<0)return null;
  var row=json.DeserializeObject(line) as IDictionary<string,object>;
  var payload=Map(row,"payload");var limits=Map(payload,"rate_limits");
  if(Field(row,"type")!="event_msg"||Field(payload,"type")!="token_count")return null;
  string id=Field(limits,"limit_id");if(!String.IsNullOrEmpty(id)&&id!="codex")return null;
  DateTimeOffset time;if(!DateTimeOffset.TryParse(Field(row,"timestamp"),CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out time))return null;
  var quota=FromLimits(limits,time,false);
  long tokens;
  if(Int64.TryParse(Field(Map(Map(payload,"info"),"total_token_usage"),"total_tokens"),out tokens)&&tokens>0){
   if(quota==null)quota=new CodexUsage{Time=time,Windows=new Window[0]};
   quota.SessionTokens=tokens;
  }
  return quota;
 }
 static CodexUsage FromLimits(IDictionary<string,object> limits,DateTimeOffset time,bool account){
  var windows=new List<Window>();
  foreach(string name in new[]{"primary","secondary"}){
   var data=Map(limits,name);double used;
   if(!Double.TryParse(Field(data,account?"usedPercent":"used_percent"),NumberStyles.Float,CultureInfo.InvariantCulture,out used)||Double.IsNaN(used)||Double.IsInfinity(used)||used<0)continue;
   long minutes,reset;Int64.TryParse(Field(data,account?"windowDurationMins":"window_minutes"),out minutes);Int64.TryParse(Field(data,account?"resetsAt":"resets_at"),out reset);
   windows.Add(new Window{Used=used,Minutes=minutes,Reset=reset>0&&reset<253402300799L?reset:0});
  }
  return windows.Count==0?null:new CodexUsage{Time=time,Windows=windows.ToArray(),FromAccount=account};
 }
 public static CodexUsage ReadAccount(){
  string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  var candidates=(Environment.GetEnvironmentVariable("PATH")??"").Split(';').Where(p=>Path.IsPathRooted(p)).Select(p=>Path.Combine(p,"codex.exe")).ToList();
  candidates.Add(Path.Combine(local,@"Programs\OpenAI\Codex\bin\codex.exe"));
  string exe=candidates.FirstOrDefault(File.Exists);
  if(exe==null)return null;
  var start=new ProcessStartInfo(exe,"app-server"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
  using(var process=Process.Start(start)){
   try{
    var json=new JavaScriptSerializer();var timer=Stopwatch.StartNew();
    process.BeginErrorReadLine();
    process.StandardInput.WriteLine("{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"screen-studio\",\"version\":\"1.5.0\"}}}");
    if(ReadReply(process,json,1,timer)==null)return null;
    process.StandardInput.WriteLine("{\"method\":\"initialized\"}");
    process.StandardInput.WriteLine("{\"id\":2,\"method\":\"account/rateLimits/read\"}");
    var reply=ReadReply(process,json,2,timer);
    var limits=Map(Map(reply,"rateLimitsByLimitId"),"codex")??Map(reply,"rateLimits");
    return FromLimits(limits,DateTimeOffset.Now,true);
   }finally{
    try{process.StandardInput.Close();}catch(IOException){}
    try{if(!process.WaitForExit(300))process.Kill();}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   }
  }
 }
 static IDictionary<string,object> ReadReply(Process process,JavaScriptSerializer json,int id,Stopwatch timer){
  while(timer.ElapsedMilliseconds<8000){
   var read=process.StandardOutput.ReadLineAsync();
   if(!read.Wait(Math.Max(1,8000-(int)timer.ElapsedMilliseconds))||read.Result==null)return null;
   var message=json.DeserializeObject(read.Result) as IDictionary<string,object>;
   if(Field(message,"id")==id.ToString(CultureInfo.InvariantCulture))return Map(message,"result");
  }
  return null;
 }
 public static CodexUsage ReadRecent(){
  string home=Environment.GetEnvironmentVariable("CODEX_HOME");
  if(String.IsNullOrWhiteSpace(home))home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
  string sessions=Path.Combine(home,"sessions");
  if(!Directory.Exists(sessions))return null;
  var today=DateTime.Today;var files=new List<FileInfo>();
  for(int i=0;i<8;i++){
   string folder=Path.Combine(sessions,today.AddDays(-i).ToString("yyyy/MM/dd",CultureInfo.InvariantCulture));
   if(Directory.Exists(folder))files.AddRange(new DirectoryInfo(folder).EnumerateFiles("rollout-*.jsonl"));
  }
  var json=new JavaScriptSerializer();CodexUsage latest=null,latestTokens=null;
  foreach(var file in files.OrderByDescending(x=>x.LastWriteTimeUtc).Take(12)){
   try{using(var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
    stream.Seek(Math.Max(0,stream.Length-1024*1024),SeekOrigin.Begin);
    bool skip=stream.Position>0;
    using(var reader=new StreamReader(stream)){
     if(skip)reader.ReadLine();
     string line;
     while((line=reader.ReadLine())!=null){
      CodexUsage sample;try{sample=Parse(line,json);}catch(ArgumentException){continue;}catch(InvalidOperationException){continue;}
      if(sample==null)continue;
      if(sample.Windows.Length>0&&(latest==null||sample.Time>latest.Time))latest=sample;
      if(sample.SessionTokens>0&&(latestTokens==null||sample.Time>latestTokens.Time))latestTokens=sample;
     }
    }
   }}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  return latest??latestTokens;
 }
}

public sealed class MonitorPage : UserControl {
 readonly Label usage,network,system,storage;
 readonly ComboBox adapter;
 readonly CheckBox codex;
 bool syncing;
 public MonitorPage(Action<string> selectAdapter,Action<bool> enableCodex){
  Dock=DockStyle.Fill;BackColor=Color.FromArgb(20,27,39);ForeColor=Color.FromArgb(230,238,249);
  var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=3,Padding=new Padding(24),AutoScroll=true};
  grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
  grid.RowStyles.Add(new RowStyle(SizeType.Absolute,62));grid.RowStyles.Add(new RowStyle(SizeType.Percent,54));grid.RowStyles.Add(new RowStyle(SizeType.Percent,46));
  Controls.Add(grid);
  var title=new Label{Text="实时监控",Dock=DockStyle.Fill,Font=new Font("Microsoft YaHei UI",17,FontStyle.Bold)};grid.Controls.Add(title,0,0);grid.SetColumnSpan(title,2);
  network=Card(grid,"网络传输",0,1);usage=Card(grid,"Codex 用量",1,1);system=Card(grid,"系统负载",0,2);storage=Card(grid,"系统盘与运行时间",1,2);
  adapter=new ComboBox{Dock=DockStyle.Bottom,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="监控网卡"};network.Parent.Controls.Add(adapter);
  adapter.SelectedIndexChanged+=(s,e)=>{if(!syncing&&adapter.SelectedIndex>=0)selectAdapter(adapter.SelectedIndex==0?"":adapter.Text);};
  codex=new CheckBox{Text="启用 Codex 用量监控",Dock=DockStyle.Bottom,Height=29};usage.Parent.Controls.Add(codex);
  codex.CheckedChanged+=(s,e)=>{if(!syncing)enableCodex(codex.Checked);};
 }
 Label Card(TableLayoutPanel grid,string title,int col,int row){
  var panel=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0,0,14,14),Padding=new Padding(18),BackColor=Color.FromArgb(31,43,61)};
  var content=new Label{Dock=DockStyle.Fill,Padding=new Padding(0,10,0,0),Font=new Font("Microsoft YaHei UI",12)};
  panel.Controls.Add(content);panel.Controls.Add(new Label{Text=title,Dock=DockStyle.Top,Height=33,ForeColor=Color.FromArgb(125,220,216),Font=new Font("Microsoft YaHei UI",11,FontStyle.Bold)});
  grid.Controls.Add(panel,col,row);return content;
 }
 [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern ulong GetTickCount64();
 public void UpdateReadings(Sensors s,AppSettings settings){
  var names=new[]{"所有活动网卡"}.Concat(s.Network.Names).ToList();
  if(!String.IsNullOrEmpty(settings.networkAdapter)&&!names.Contains(settings.networkAdapter))names.Add(settings.networkAdapter);
  syncing=true;
  try{
   if(!adapter.Items.Cast<string>().SequenceEqual(names)){adapter.Items.Clear();adapter.Items.AddRange(names.ToArray());}
   adapter.SelectedIndex=String.IsNullOrEmpty(settings.networkAdapter)?0:names.IndexOf(settings.networkAdapter);
   codex.Checked=settings.codexUsage;
  }finally{syncing=false;}
  network.Text=s.Network.Ready?"下载  "+NetworkMeter.Rate(s.Down)+"\n上传  "+NetworkMeter.Rate(s.Up):"等待网卡数据";
  var current=s.Usage;
  usage.Text=!settings.codexUsage?"监控已关闭":current==null?"暂无用量数据\n等待 Codex 生成用量记录":(current.Windows.Length>0?String.Join("\n",current.Windows.Select(x=>x.Label+"   "+x.ResetLabel)):"最近会话  "+current.Summary)+"\n"+(current.FromAccount?"查询于 ":"本机记录于 ")+current.Time.ToLocalTime().ToString("MM-dd HH:mm");
  system.Text=String.Format("CPU  {0:0}%     内存  {1:0}%\nGPU  {2}     {3}",s.Cpu,s.Ram,s.Gpu,s.GpuTemp);
  var up=TimeSpan.FromMilliseconds(GetTickCount64());string disk="—";
  try{var drive=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));disk=String.Format("{0}  剩余 {1:0.0} / {2:0.0} GiB",drive.Name,drive.AvailableFreeSpace/1073741824.0,drive.TotalSize/1073741824.0);}catch(IOException){}catch(UnauthorizedAccessException){}
  storage.Text=disk+String.Format("\n已运行 {0} 天 {1} 小时 {2} 分",up.Days,up.Hours,up.Minutes);
 }
}
