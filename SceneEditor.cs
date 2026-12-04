using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

public sealed class SceneEditor : UserControl {
 readonly ComboBox library,screen,theme,kind;
 readonly TextBox name,caption;
 readonly CheckBox modular,includeLights;
 readonly Label message;
 readonly Button removeSaved,overwrite;
 readonly ListBox layers;
 readonly LayoutCanvas canvas;
 readonly Func<ScreenScene> current;
 readonly Func<LightingSettings> currentLights;
 readonly Func<List<ScreenScene>> saved;
 readonly Action persist;
 readonly Func<ScreenScene,bool> apply;
 ScreenScene draft;
 bool syncing,dirty;
 int editingSlot;
 ScreenSettings Target {get{return screen.SelectedIndex==1?draft.side:draft.aio;}}

 public SceneEditor(Sensors sensors,Func<ScreenScene> current,Func<LightingSettings> currentLights,
  Func<List<ScreenScene>> saved,Action persist,Func<ScreenScene,bool> apply){
  this.current=current;this.currentLights=currentLights;this.saved=saved;this.persist=persist;this.apply=apply;
  Dock=DockStyle.Fill;BackColor=Color.FromArgb(20,29,44);ForeColor=Color.FromArgb(230,238,249);
  var page=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(18),ColumnCount=1,RowCount=4};
  page.RowStyles.Add(new RowStyle(SizeType.Absolute,39));page.RowStyles.Add(new RowStyle(SizeType.Absolute,47));
  page.RowStyles.Add(new RowStyle(SizeType.Percent,100));page.RowStyles.Add(new RowStyle(SizeType.Absolute,36));Controls.Add(page);
  page.Controls.Add(new Label{Text="双屏场景",Dock=DockStyle.Fill,Font=new Font("Microsoft YaHei UI",17,FontStyle.Bold)},0,0);
  var toolbar=Row();library=Combo("场景库",230);toolbar.Controls.Add(library);
  toolbar.Controls.Add(Button("载入",LoadSelected));toolbar.Controls.Add(Button("从当前双屏开始",LoadCurrent));
  toolbar.Controls.Add(Button("应用到双屏",ApplyDraft,true));page.Controls.Add(toolbar,0,1);
  var body=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1};
  body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,322));page.Controls.Add(body,0,2);
  var left=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2};
  left.RowStyles.Add(new RowStyle(SizeType.Absolute,44));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));body.Controls.Add(left,0,0);
  var switcher=Row();screen=Combo("编辑屏幕",165,"水冷屏 · 480 × 480","侧屏 · 1920 × 462");switcher.Controls.Add(screen);
  theme=Combo("屏幕背景",175,ThemeCatalog.AllNames);switcher.Controls.Add(theme);
  left.Controls.Add(switcher,0,0);
  canvas=new LayoutCanvas(sensors){Dock=DockStyle.Fill};left.Controls.Add(canvas,0,1);
  canvas.Selected+=(index)=>Select(index);
  canvas.Edited+=()=>{MarkDirty();};
  canvas.RemoveRequested+=RemoveLayer;

  var inspector=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(13,0,0,0)};
  body.Controls.Add(inspector,1,0);
  modular=new CheckBox{Text="启用组件布局",AutoSize=true,Margin=new Padding(3,5,3,10)};inspector.Controls.Add(modular);
  var add=Row();kind=Combo("添加组件类型",153,ModuleCatalog.Names);kind.SelectedIndex=0;
  add.Controls.Add(kind);add.Controls.Add(Button("添加组件",AddLayer));inspector.Controls.Add(add);
  layers=new ListBox{Width=278,Height=116,AccessibleName="组件层级",BackColor=Color.FromArgb(12,20,33),ForeColor=ForeColor,BorderStyle=BorderStyle.FixedSingle};inspector.Controls.Add(layers);
  var layerActions=Row();layerActions.Controls.Add(Button("前移",()=>MoveLayer(1)));layerActions.Controls.Add(Button("后移",()=>MoveLayer(-1)));layerActions.Controls.Add(Button("移除组件",RemoveLayer));inspector.Controls.Add(layerActions);
  caption=new TextBox{Width=278,AccessibleName="组件标题或文字",MaxLength=80};inspector.Controls.Add(Note("组件标题 / 文字内容"));inspector.Controls.Add(caption);
  inspector.Controls.Add(Note("拖动组件来摆放，拖右下角改变尺寸。"));
  inspector.Controls.Add(Note("场景名称"));name=new TextBox{Width=278,MaxLength=60,AccessibleName="场景名称"};inspector.Controls.Add(name);
  var lightRow=Row();includeLights=new CheckBox{Text="应用时设置灯光",AutoSize=true,Margin=new Padding(3,9,6,3)};lightRow.Controls.Add(includeLights);lightRow.Controls.Add(Button("选灯光颜色",PickLight));inspector.Controls.Add(lightRow);
  var saves=Row();saves.Controls.Add(Button("另存场景",()=>SaveScene(false),true));overwrite=Button("更新",()=>SaveScene(true));saves.Controls.Add(overwrite);
  removeSaved=Button("删除",DeleteScene);saves.Controls.Add(removeSaved);inspector.Controls.Add(saves);
  message=new Label{Dock=DockStyle.Fill,ForeColor=Color.FromArgb(153,185,206),Padding=new Padding(3,7,0,0)};page.Controls.Add(message,0,3);

  screen.SelectedIndexChanged+=(s,e)=>{if(draft!=null&&!syncing)RefreshTarget(-1,true);};
  theme.SelectedIndexChanged+=(s,e)=>{if(!syncing&&theme.SelectedIndex>=0){Target.theme=theme.Text;canvas.SetBackground();MarkDirty();}};
  modular.CheckedChanged+=(s,e)=>{if(!syncing){Target.modular=modular.Checked;MarkDirty();}};
  layers.SelectedIndexChanged+=(s,e)=>{if(!syncing)Select(layers.SelectedIndex);};
  caption.TextChanged+=(s,e)=>{int index=layers.SelectedIndex;if(syncing||index<0)return;Target.modules[index].label=caption.Text;MarkDirty();};
  name.TextChanged+=(s,e)=>{if(!syncing){draft.name=name.Text;MarkDirty();}};
  includeLights.CheckedChanged+=(s,e)=>{if(syncing)return;draft.lights=includeLights.Checked?currentLights():null;MarkDirty();};
  screen.SelectedIndex=0;
  ReloadLibrary();LoadDraft(current(),0);
 }
 static FlowLayoutPanel Row(){return new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0)};}
 Label Note(string text){return new Label{Text=text,Width=282,Height=24,ForeColor=Color.FromArgb(155,185,208),Padding=new Padding(0,5,0,0)};}
 ComboBox Combo(string label,int width,params string[] items){
  var box=new ComboBox{AccessibleName=label,DropDownStyle=ComboBoxStyle.DropDownList,Width=width,Margin=new Padding(3,7,5,3)};
  box.Items.AddRange(items);return box;
 }
 Button Button(string label,Action action,bool primary=false){
  var b=new Button{Text=label,AutoSize=true,Height=32,FlatStyle=FlatStyle.Flat,BackColor=primary?Color.FromArgb(29,75,83):Color.FromArgb(34,49,68),ForeColor=ForeColor};
  b.Click+=(s,e)=>action();return b;
 }
 public void RefreshLive(){if(Visible)canvas.Invalidate();}
 public void ResetFromCurrent(){ReloadLibrary();LoadDraft(current(),0);}
 void ReloadLibrary(){
  library.Items.Clear();library.Items.Add("当前双屏");library.Items.Add("预设 · 明日香双屏");library.Items.Add("预设 · 琥珀游戏监控");
  foreach(var item in saved())library.Items.Add(item);
 }
 bool CanReplace(){return !dirty||MessageBox.Show(this,"放弃尚未保存的场景编辑？","切换场景",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;}
 void LoadCurrent(){if(CanReplace())LoadDraft(current(),0);}
 void LoadSelected(){
  int index=library.SelectedIndex;if(index<0||!CanReplace())return;
  LoadDraft(index==0?current():index<=2?ModuleCatalog.Starter(index==2):saved()[index-3],index);
 }
 void LoadDraft(ScreenScene value,int slot){
  draft=value.Copy();editingSlot=slot;dirty=false;
  syncing=true;
  try{
   library.SelectedIndex=slot;name.Text=draft.name;includeLights.Checked=draft.lights!=null;
   overwrite.Enabled=removeSaved.Enabled=slot>=3;
  }finally{syncing=false;}
  RefreshTarget(-1,true);
  message.Text="在画布摆放组件，保存后可随时切回。";
 }
 void RefreshTarget(int selected,bool background=false){
  syncing=true;try{
   modular.Checked=Target.modular;theme.SelectedItem=Target.theme;
   layers.Items.Clear();
   foreach(var item in Target.modules)layers.Items.Add(ModuleCatalog.Name(item.kind));
   layers.SelectedIndex=selected;caption.Text=selected<0?"":Target.modules[selected].label;caption.Enabled=selected>=0;
   canvas.UpdateLayout(Target,screen.SelectedIndex==1,selected,background);
  }finally{syncing=false;}
 }
 void Select(int index){
  syncing=true;try{
   layers.SelectedIndex=index;caption.Text=index<0?"":Target.modules[index].label;caption.Enabled=index>=0;canvas.Selection=index;canvas.Invalidate();
  }finally{syncing=false;}
 }
 void MarkDirty(){dirty=true;message.Text="场景有未保存的编辑";canvas.Invalidate();}
 void AddLayer(){
  if(Target.modules.Count>=24){message.Text="每块屏最多 24 个组件。";return;}
  int index=Target.modules.Count;
  Target.modules.Add(new ScreenModule{kind=ModuleCatalog.Ids[kind.SelectedIndex],x=50+index%8*50,y=50+index%8*50,w=screen.SelectedIndex==1?250:425,h=screen.SelectedIndex==1?500:225});
  Target.modular=true;RefreshTarget(index);MarkDirty();
 }
 void MoveLayer(int offset){
  int index=layers.SelectedIndex, next=index+offset;
  if(index<0||next<0||next>=Target.modules.Count)return;
  var layer=Target.modules[index];Target.modules.RemoveAt(index);Target.modules.Insert(next,layer);RefreshTarget(next);MarkDirty();
 }
 void RemoveLayer(){
  int index=layers.SelectedIndex;if(index<0)return;
  Target.modules.RemoveAt(index);RefreshTarget(Math.Min(index,Target.modules.Count-1));MarkDirty();
 }
 void PickLight(){
  var value=draft.lights??currentLights();
  Color color;LightingProtocol.TryColor(value.color,out color);
  using(var dialog=new ColorDialog{Color= color,FullOpen=true}){
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   if(!includeLights.Checked)includeLights.Checked=true;
   value.color=LightingProtocol.Hex(dialog.Color);value.followTheme=false;value.on=true;draft.lights=value;MarkDirty();
  }
 }
 void SaveScene(bool replace){
  string label=name.Text.Trim();if(label.Length==0){message.Text="请输入场景名称。";return;}
  var items=saved();int index=editingSlot-3;
  if(!replace&&items.Count>=30){message.Text="场景库最多保存 30 套。";return;}
  if(items.Where((s,i)=>!replace||i!=index).Any(s=>String.Equals(s.name,label,StringComparison.CurrentCultureIgnoreCase))){
   message.Text="已有同名场景，请更换名称或更新原场景。";return;
  }
  draft.name=label;
  if(replace)items[index]=draft.Copy();else{items.Add(draft.Copy());index=items.Count-1;}
  persist();ReloadLibrary();LoadDraft(items[index],index+3);message.Text="已保存 "+label;
 }
 void DeleteScene(){
  if(editingSlot<3||MessageBox.Show(this,"删除这套已保存场景？","删除场景",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
  saved().RemoveAt(editingSlot-3);persist();ResetFromCurrent();message.Text="场景已删除。";
 }
 void ApplyDraft(){
  if(apply(draft.Copy()))message.Text="已应用 "+name.Text.Trim();
  else message.Text="灯光正在更新，请稍后再应用场景。";
 }
}

public sealed class LayoutCanvas : Control {
 readonly Sensors sensors;
 ScreenSettings profile;
 bool wide,dragging,resizing;
 Point anchor;
 ScreenModule original;
 Bitmap background,wallpaper;
 public int Selection=-1;
 public Action<int> Selected;
 public Action Edited,RemoveRequested;
 public LayoutCanvas(Sensors sensors){this.sensors=sensors;DoubleBuffered=true;ResizeRedraw=true;TabStop=true;BackColor=Color.FromArgb(10,16,27);}
 public void UpdateLayout(ScreenSettings layout,bool wide,int selection,bool reload){
  profile=layout;this.wide=wide;Selection=selection;
  if(reload)SetBackground();Invalidate();
 }
 public void SetBackground(){
  if(background!=null)background.Dispose();
  if(wallpaper!=null){wallpaper.Dispose();wallpaper=null;}
  background=new Bitmap(wide?960:480,wide?231:480,PixelFormat.Format32bppArgb);
  using(var g=Graphics.FromImage(background)){
   if(ThemeCatalog.Contains(profile.theme))ThemeCatalog.Background(g,background.Width,background.Height,profile.theme);
   else g.Clear(Color.FromArgb(18,38,59));
  }
  try{
   string file=profile.files.FirstOrDefault();
   if(file!=null&&new[]{".png",".jpg",".jpeg",".bmp"}.Contains(Path.GetExtension(file).ToLowerInvariant()))
    using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
    using(var picture=Image.FromStream(stream))wallpaper=new Bitmap(picture);
  }catch(IOException){}catch(ArgumentException){}catch(UnauthorizedAccessException){}
  Invalidate();
 }
 Rectangle Area(){
  float ratio=wide?1920f/462:1f;int w=Math.Max(1,ClientSize.Width-30),h=Math.Max(1,ClientSize.Height-30);
  if(w/ratio>h)w=Math.Max(1,(int)(h*ratio));else h=Math.Max(1,(int)(w/ratio));
  return new Rectangle((ClientSize.Width-w)/2,(ClientSize.Height-h)/2,w,h);
 }
 Rectangle Grip(Rectangle bounds){return new Rectangle(bounds.Right-9,bounds.Bottom-9,12,12);}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);if(profile==null||background==null)return;
  var area=Area();var g=e.Graphics;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
  g.DrawImage(background,area);
  if(wallpaper!=null){
   double sx=(double)area.Width/wallpaper.Width,sy=(double)area.Height/wallpaper.Height,scale=profile.fit==1?Math.Max(sx,sy):Math.Min(sx,sy);
   int w=profile.fit==2?area.Width:(int)(scale*wallpaper.Width),h=profile.fit==2?area.Height:(int)(scale*wallpaper.Height);
   var state=g.Save();g.SetClip(area);g.DrawImage(wallpaper,area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h);g.Restore(state);
  }
  if(!profile.modular){
   if(ThemeCatalog.Contains(profile.theme)){
    var state=g.Save();g.TranslateTransform(area.X,area.Y);g.ScaleTransform((float)area.Width/background.Width,(float)area.Height/background.Height);
    ThemeCatalog.Overlay(g,background.Width,background.Height,profile,sensors,wallpaper!=null,DateTime.Now);g.Restore(state);
   }
   return;
  }
  var accent=LightingProtocol.ThemeColor(profile.theme);
  ModuleCatalog.Draw(g,area,profile.modules,sensors,accent,DateTime.Now);
  if(Selection>=0&&Selection<profile.modules.Count){
   Rectangle bounds=ModuleCatalog.Bounds(profile.modules[Selection],area);
   using(var outline=new Pen(Color.FromArgb(126,244,231),2))g.DrawRectangle(outline,bounds);
   using(var fill=new SolidBrush(Color.FromArgb(126,244,231)))g.FillRectangle(fill,Grip(bounds));
  }
 }
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);if(e.Button!=MouseButtons.Left||profile==null||!profile.modular)return;Focus();
  var area=Area();
  resizing=Selection>=0&&Grip(ModuleCatalog.Bounds(profile.modules[Selection],area)).Contains(e.Location);
  if(!resizing){
   int hit=profile.modules.FindLastIndex(m=>ModuleCatalog.Bounds(m,area).Contains(e.Location));
   if(Selected!=null)Selected(hit);
  }
  if(Selection<0)return;
  original=profile.modules[Selection].Copy();anchor=e.Location;dragging=true;Capture=true;
 }
 static int Snap(double n){return (int)Math.Round(n/25.0)*25;}
 protected override void OnMouseMove(MouseEventArgs e){
  base.OnMouseMove(e);if(!dragging||Selection<0)return;
  var area=Area();var module=profile.modules[Selection];
  int dx=Snap(1000.0*(e.X-anchor.X)/area.Width),dy=Snap(1000.0*(e.Y-anchor.Y)/area.Height);
  if(resizing){module.w=Math.Max(125,Math.Min(1000-original.x,original.w+dx));module.h=Math.Max(125,Math.Min(1000-original.y,original.h+dy));}
  else{module.x=original.x+dx;module.y=original.y+dy;module.Normalize();}
  if(Edited!=null)Edited();
 }
 protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)dragging=false;}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=false;Capture=false;}
 protected override bool IsInputKey(Keys key){return key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down||base.IsInputKey(key);}
 protected override void OnKeyDown(KeyEventArgs e){
  base.OnKeyDown(e);if(profile==null||!profile.modular||Selection<0)return;
  var module=profile.modules[Selection];
  switch(e.KeyCode){
   case Keys.Delete:if(RemoveRequested!=null)RemoveRequested();return;
   case Keys.Left:module.x-=25;break;
   case Keys.Right:module.x+=25;break;
   case Keys.Up:module.y-=25;break;
   case Keys.Down:module.y+=25;break;
   default:return;
  }
  module.Normalize();e.Handled=true;if(Edited!=null)Edited();
 }
 protected override void Dispose(bool disposing){if(disposing){if(background!=null)background.Dispose();if(wallpaper!=null)wallpaper.Dispose();}base.Dispose(disposing);}
}
