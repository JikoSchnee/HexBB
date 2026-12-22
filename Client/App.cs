using System.Windows.Media.Animation;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Interop;
using System.Runtime.InteropServices;
public partial class Party:Window{
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")] static extern bool GetCursorPos(out CursorPoint point);
 [StructLayout(LayoutKind.Sequential)] struct CursorPoint {public int x,y;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out Bounds rect);
 [DllImport("user32.dll")]static extern int MapWindowPoints(IntPtr from,IntPtr to,ref Bounds rect,uint count);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 static bool Target(IntPtr h,out Bounds area){
  area=new Bounds();
  if(h==IntPtr.Zero || IsIconic(h) || !IsWindowVisible(h) || !GetClientRect(h,out area) || area.right<200 || area.bottom<150)return false;
  MapWindowPoints(h,IntPtr.Zero,ref area,2);
  return true;
 }
 static void Place(Window win,Bounds area,bool bottom,bool probe){
  win.UpdateLayout();
  var h=new WindowInteropHelper(win).Handle;
  Bounds size;
  if(!GetWindowRect(h,out size))return;
  int width=size.right-size.left,height=size.bottom-size.top;
  int x=probe?area.left+24:area.left+(area.right-area.left-width)/2;
  int y=bottom?area.bottom-height-(probe?112:48):area.top+(probe?100:32);
  x=Math.Max(area.left,Math.Min(area.right-width,x));
  y=Math.Max(area.top,Math.Min(area.bottom-height,y));
  if(size.left!=x || size.top!=y)SetWindowPos(h,IntPtr.Zero,x,y,0,0,0x15);
 }
 [StructLayout(LayoutKind.Sequential)] struct Bounds{public int left,top,right,bottom;}
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Bounds rect);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr window,StringBuilder name,int count);
 static bool MatchWindow(IntPtr h){
  if(h==IntPtr.Zero)return false;
  var name=new StringBuilder(128);
  GetClassName(h,name,name.Capacity);
  if(name.ToString()=="RiotWindowClass")return true;
  uint pid;GetWindowThreadProcessId(h,out pid);
  try{using(var process=Process.GetProcessById((int)pid))return String.Equals(process.ProcessName,"League of Legends",StringComparison.OrdinalIgnoreCase);}
  catch(ArgumentException){return false;}catch(InvalidOperationException){return false;}catch(System.ComponentModel.Win32Exception){return false;}
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint cmd);
 static bool Above(IntPtr game,IntPtr probe){
  for(int i=0;i<512;i++){
   game=GetWindow(game,3);
   if(game==IntPtr.Zero)return false;
   if(game==probe)return true;
  }
  return false;
 }
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int n);
 [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int n,int v);
 Process p;
 StackPanel panel,nav;
 Grid pages=new Grid();
 Button current;
 System.Windows.Controls.Primitives.UniformGrid row;
 TextBlock status=T("启动中"),list=T(""),room=T(""),hud=T("");
 static Brush B(string s){return (Brush)new BrushConverter().ConvertFromString("#"+s);}
 static TextBlock T(string s,double size=14,string color="F7F4E8"){
  return new TextBlock{Text=s,FontSize=size,TextWrapping=TextWrapping.Wrap,Foreground=B(color),Margin=new Thickness(6,8,6,8)};
 }
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int bytes);
 event Action<bool> SidebarChanged;
 // Morphicons website/lib/icon-sets/lucide-outline.ts (see icons.LICENSE).
 static void CaptionIcon(Button button,string name,string path){
  var canvas=new Canvas{Width=24,Height=24};
  canvas.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Stroke=B("F7F4E8"),StrokeThickness=2,
   StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
  button.Content=new Viewbox{Width=19,Height=19,Child=canvas};
  button.ToolTip=name;System.Windows.Automation.AutomationProperties.SetName(button,name);
 }
 static Button CaptionButton(DockPanel bar,Dock dock,bool close=false){
  var b=new Button{Style=null,Width=46,Height=34,Background=Brushes.Transparent};
  var face=new FrameworkElementFactory(typeof(Border));
  face.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
  var content=new FrameworkElementFactory(typeof(ContentPresenter));
  content.SetValue(ContentPresenter.ContentProperty,new TemplateBindingExtension(ContentControl.ContentProperty));
  face.AppendChild(content);
  b.Template=new ControlTemplate(typeof(Button)){VisualTree=face};
  b.MouseEnter+=(o,e)=>b.Background=B(close?"C92028":"282D39");
  b.MouseLeave+=(o,e)=>b.Background=Brushes.Transparent;
  System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(b,true);
  DockPanel.SetDock(b,dock);bar.Children.Add(b);return b;
 }
 Button TitleBar(DockPanel root){
  var chrome=new System.Windows.Shell.WindowChrome{CaptionHeight=29,ResizeBorderThickness=new Thickness(5),
   GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false};
  System.Windows.Shell.WindowChrome.SetWindowChrome(this,chrome);
  var bar=new DockPanel{Height=34,Background=B("07080D")};
  DockPanel.SetDock(bar,Dock.Top);root.Children.Add(bar);
  var fold=CaptionButton(bar,Dock.Left);
  var close=CaptionButton(bar,Dock.Right,true);
  CaptionIcon(close,"关闭","M18 6L6 18M6 6l12 12");close.Click+=(o,e)=>Close();
  var max=CaptionButton(bar,Dock.Right);
  Action refresh=()=>{
   bool full=WindowState==WindowState.Maximized;
   root.Margin=full?SystemParameters.WindowResizeBorderThickness:new Thickness(0);
   CaptionIcon(max,full?"还原":"最大化",full?
    "M8 3v3a2 2 0 0 1-2 2H3m18 0h-3a2 2 0 0 1-2-2V3M3 16h3a2 2 0 0 1 2 2v3m8 0v-3a2 2 0 0 1 2-2h3":
    "M8 3H5a2 2 0 0 0-2 2v3m18 0V5a2 2 0 0 0-2-2h-3M3 16v3a2 2 0 0 0 2 2h3m8 0h3a2 2 0 0 0 2-2v-3");
  };
  StateChanged+=(o,e)=>refresh();refresh();
  max.Click+=(o,e)=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;
  var min=CaptionButton(bar,Dock.Right);CaptionIcon(min,"最小化","M5 12h14");
  min.Click+=(o,e)=>WindowState=WindowState.Minimized;
  bar.LastChildFill=false;
  return fold;
 }
 void Shell(){
  Title="海斗宝宝助手";Width=1150;Height=810;MinWidth=900;MinHeight=630;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;UseLayoutRounding=true;
  FontFamily=new FontFamily("Microsoft YaHei UI");FontSize=14;
  var asm=typeof(Party).Assembly;
  using(var stream=asm.GetManifestResourceStream("Atlas.xaml"))Resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Load(stream);
  using(var stream=asm.GetManifestResourceStream("Atlas.ico")){
   var frames=new System.Windows.Media.Imaging.IconBitmapDecoder(stream,System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames;
   Icon=frames[frames.Count-1];
  }
  SourceInitialized+=(o,e)=>{
   int square=1,dark=1;var handle=new WindowInteropHelper(this).Handle;
   DwmSetWindowAttribute(handle,33,ref square,4);DwmSetWindowAttribute(handle,20,ref dark,4);
  };
  Background=new LinearGradientBrush(((SolidColorBrush)B("07080D")).Color,((SolidColorBrush)B("10141F")).Color,25);
  var root=new DockPanel{Background=Background};Content=root;Background=Brushes.Black;
  var fold=TitleBar(root);
  Footer(root);Loaded+=(sender,args)=>CheckUpdate(false);
  var rail=new Border{Width=234,BorderBrush=B("333640"),BorderThickness=new Thickness(0,0,1,0),Background=B("07080D")};root.Children.Add(rail);
  var sidebar=new DockPanel{ClipToBounds=true};rail.Child=sidebar;
  var header=new StackPanel{Width=203,ClipToBounds=true,Margin=new Thickness(15,0,15,0)};
  DockPanel.SetDock(header,Dock.Top);sidebar.Children.Add(header);
  var halo=new RadialGradientBrush(Color.FromArgb(110,250,42,41),Color.FromArgb(0,250,42,41));
  var orbit=new Grid{Height=178,Background=halo};header.Children.Add(orbit);
  var atlas=new Image{Source=Icon,Width=132,Height=132};orbit.Children.Add(atlas);
  var brand=T("海斗宝宝助手",25);brand.HorizontalAlignment=HorizontalAlignment.Center;brand.FontWeight=FontWeights.Bold;header.Children.Add(brand);
  var title=T("HexBB",14,"FF6351");title.HorizontalAlignment=HorizontalAlignment.Center;title.Margin=new Thickness(0,0,0,32);header.Children.Add(title);
  nav=new StackPanel{Margin=new Thickness(15,0,15,8)};
  bool compact=false;
  header.Measure(new Size(234,double.PositiveInfinity));
  double fullHeight=header.DesiredSize.Height;
  Action updateRail=()=>{
   CaptionIcon(fold,compact?"展开侧边栏":"折叠侧边栏",compact?"m9 18l6-6l-6-6":"m15 18l-6-6l6-6");
   header.Visibility=Visibility.Visible;
   var duration=TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?250:0);
   Action<FrameworkElement,DependencyProperty,double,double> animate=(element,property,from,to)=>{
    var motion=new DoubleAnimation(from,to,duration){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseInOut}};
    if(property==HeightProperty)motion.Completed+=(sender,args)=>{
     if(compact && header.Height==0)header.Visibility=Visibility.Collapsed;
    };
    element.BeginAnimation(property,motion);
   };
   animate(rail,WidthProperty,rail.Width,compact?80:234);
   animate(header,HeightProperty,double.IsNaN(header.Height)?fullHeight:header.Height,compact?0:fullHeight);
   animate(header,OpacityProperty,header.Opacity,compact?0:1);
   nav.Margin=compact?new Thickness(0,0,0,8):new Thickness(15,0,15,8);
   if(SidebarChanged!=null)SidebarChanged(compact);
  };
  fold.Click+=(o,e)=>{compact=!compact;updateRail();};updateRail();
  sidebar.Children.Add(new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  root.Children.Add(pages);
 }
 void Page(string s){
  int n=pages.Children.Count+1;
  panel=new StackPanel{Margin=new Thickness(24,20,24,32),MaxWidth=1120};
  var view=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Visibility=Visibility.Collapsed};
  pages.Children.Add(view);
  var caption=new StackPanel{Orientation=Orientation.Horizontal};
  string glyph=s=="主页"?"":s=="生涯"?"":s=="开黑工具"?"":s=="对局信息"?"":s=="对局指导"?"":"";
  var icon=T(glyph,19);icon.FontFamily=new FontFamily("Segoe MDL2 Assets");icon.VerticalAlignment=VerticalAlignment.Center;
  var label=T(s,16);caption.Children.Add(icon);caption.Children.Add(label);
  var tab=new Button{Content=caption,Height=48,HorizontalContentAlignment=HorizontalAlignment.Left,Background=Brushes.Transparent,BorderBrush=Brushes.Transparent};
  nav.Children.Add(tab);
  System.Windows.Automation.AutomationProperties.SetName(tab,s);
  SidebarChanged+=compact=>{
   label.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
   tab.HorizontalContentAlignment=compact?HorizontalAlignment.Center:HorizontalAlignment.Left;
   tab.ToolTip=compact?s:null;
  };
  Action select=()=>{
   if(current!=null){current.Background=Brushes.Transparent;current.BorderBrush=Brushes.Transparent;}
   current=tab;tab.Background=B("40120F");tab.BorderBrush=B("FA2A29");
   foreach(UIElement page in pages.Children)page.Visibility=page==view?Visibility.Visible:Visibility.Collapsed;
  };
  tab.Click+=(o,e)=>select();if(n==1)select();
  var heading=new StackPanel{Orientation=Orientation.Horizontal};
  var mark=T(glyph,27,"FF6351");mark.FontFamily=icon.FontFamily;mark.VerticalAlignment=VerticalAlignment.Center;
  heading.Children.Add(mark);heading.Children.Add(T(s,30));Add(heading);
 }
 void Add(UIElement e){panel.Children.Add(e);}
 void Section(string s){
  Add(new Border{Height=1,Background=B("3D59616C"),Margin=new Thickness(6,14,6,4)});
  Add(T(s,13,"FF7869"));
 }
 TextBox Field(string name,string value=""){
  Add(T(name,13,"BDC2CD"));var f=new TextBox{Text=value,Margin=new Thickness(6,0,6,7)};Add(f);return f;
 }
 void Row(){row=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};Add(row);}
 Button Button(string title,Action act){
  var b=new Button{Content=title};b.Click+=(o,e)=>act();row.Children.Add(b);return b;
 }
 void Send(params string[] a){try{p.StandardInput.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join("\t",a))));}catch{ServiceDown("服务不可用");}}
 Action<bool> runSetup;
 void Toggle(string title,string key){
 var c=new CheckBox{Content=T(title),IsChecked=key.StartsWith("share")};
 c.Click+=(o,e)=>Send(key,c.IsChecked==true?"1":"0");Add(c);
 if(key!="scan")return;
 string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HEXGangUp");
 string file=Path.Combine(dir,"screen-recognition.txt");
 Action save=()=>{
  try{Directory.CreateDirectory(dir);File.WriteAllText(file,c.IsChecked==true?"1":"0");}
  catch(Exception ex){Log("识别设置保存失败 · "+ex.Message);}
 };
 c.Click+=(o,e)=>save();
 runSetup=replay=>{
  string saved=null;
  try{if(!replay && File.Exists(file))saved=File.ReadAllText(file);}catch(IOException ex){Log(ex.Message);}catch(UnauthorizedAccessException ex){Log(ex.Message);}
  bool requested=Array.IndexOf(Environment.GetCommandLineArgs(),"--scan")>=0;
  if(saved=="1" || saved=="0")c.IsChecked=saved=="1" || requested;
  else{
   var body=new StackPanel{Margin=new Thickness(22)};
   var dialog=new Window{Owner=this,Title="首次设置",WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=540,SizeToContent=SizeToContent.Height,MaxHeight=SystemParameters.WorkArea.Height*.9,Background=B("10141F"),Resources=Resources,Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
   body.Children.Add(T("免责声明与首次设置",24));
   body.Children.Add(T("本助手提供统计与选取建议。数据可能延迟，画面识别也可能出错。请遵守游戏规则，自行判断并承担使用风险。",14,"BDC2CD"));
   body.Children.Add(T("设置游戏画面",17,"FF7869"));
   body.Children.Add(T("请在主显示器上使用无边框窗口或窗口模式。按住 Tab 可查看战绩和出装推荐，无需开启识别。"));
   body.Children.Add(T("如需选人头像胜率和候选海克斯提示，请勾选下方选项。助手会在本机采集主屏画面，识别头像、海克斯和投票信息，可能增加系统负载。"));
   var choice=new CheckBox{Content=T("启用游戏画面识别"),IsChecked=requested};body.Children.Add(choice);
   body.Children.Add(T("入房后，房员可见游戏 ID 和已开启共享的对局信息。可在「开黑工具」调整共享范围，在「主页 → 基础设置」随时关闭识别。",13,"BDC2CD"));
   body.Children.Add(ActionButton("我已了解，保存设置",()=>dialog.DialogResult=true));
   if(dialog.ShowDialog()!=true)return;
   c.IsChecked=choice.IsChecked;save();
  }
  if(replay || c.IsChecked==true)Send("scan",c.IsChecked==true?"1":"0");
 };
 Loaded+=(o,e)=>runSetup(false);
 }
 static readonly string[] themeDefaults={"10141F","F7F4E8","FF6351"};
 static readonly SolidColorBrush overlayInk=new SolidColorBrush(),overlayAccent=new SolidColorBrush();
 static TextBlock GuideLine(string line){
  bool section=line.StartsWith("◆");
  var t=T(section?line.Substring(1).Trim():line,section?13:14);
  t.Foreground=section?overlayAccent:overlayInk;
  t.Margin=new Thickness(0,section?8:2,0,1);
  if(section)t.Inlines.InsertBefore(t.Inlines.FirstInline,new System.Windows.Documents.Run(line.Contains("推荐")?"✦  ":"⚔  "){FontFamily=new FontFamily("Segoe UI Symbol")});
  return t;
 }
 static double PanelScale(int width,int height,double content,bool right){
  return Math.Min(right?1.15:1.3,Math.Min(width*(right ? .235/296 : .245/330),height*(right ? .88 : .85)/content));
 }
 static int BadgeTop(int height,int y){return height*y/10000-height/60;}
 static int BadgeLeft(int width,int x,int bw){return width*x/10000-bw/2;}
 void OverlayPreview(string dir,Window[] badges,params Window[] windows){
  Section("悬浮窗效果预览");
  var sample=new StackPanel{Margin=new Thickness(14,10,14,12)};
  foreach(string s in new[]{"◆ 核心三件套","心之钢 · 狂徒铠甲 · 无终恨意","◆ 棱彩   /   推荐榜","巨像的勇气     53.46%    顶级"})sample.Children.Add(GuideLine(s));
  var scene=new Grid{UseLayoutRounding=false};
  var photo=new Image{Stretch=Stretch.Uniform};scene.Children.Add(photo);
  var card=new Border{Child=sample,Margin=new Thickness(8),Width=296,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
  var records=new Border{Child=T("⚑  我方 · 近 20 场\n蒙多医生    12 胜 8 负    60%"),Margin=new Thickness(8),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
  var badge=new Border{Child=T("高等英雄\n53.46%\n12 / 170"),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,12)};
  ((TextBlock)badge.Child).TextAlignment=TextAlignment.Center;
  var second=new Border{Child=T("普通英雄\n49.32%\n88 / 170")};
  scene.Children.Add(card);scene.Children.Add(records);scene.Children.Add(badge);scene.Children.Add(second);
  // The game viewport starts at (9,38) and measures 1440 x 900.
  foreach(var item in new[]{card,records}){
   bool right=item==card;
   item.Width=right?296:330;
   item.Measure(new Size(item.Width,double.PositiveInfinity));
   double scale=PanelScale(1440,900,item.DesiredSize.Height,right);
   item.LayoutTransform=new ScaleTransform(scale,scale);
   item.Margin=right?new Thickness(0,38,19,9):new Thickness(17,38,0,9);
  }
  // portraits.bench coordinates for f373a631.png.
  foreach(var item in new[]{badge,second}){
   int width=(int)Math.Round(2001*25.0/648);
   item.Width=width;item.HorizontalAlignment=HorizontalAlignment.Left;item.VerticalAlignment=VerticalAlignment.Top;
   item.Margin=new Thickness(BadgeLeft(2001,item==badge?2932:3395,width),BadgeTop(1126,1050),0,0);
   var text=(TextBlock)item.Child;text.TextAlignment=TextAlignment.Center;text.Margin=new Thickness(0);text.FontSize=15;
  }
  var tabs=new StackPanel{Orientation=Orientation.Horizontal};Add(tabs);
  var board=new Button{Content="Tab 计分板",Height=32};var pick=new Button{Content="选人界面",Height=32};
  tabs.Children.Add(board);tabs.Children.Add(pick);tabs.Children.Add(T("示例数据",12,"9098A4"));
  Action<bool> switchScene=select=>{
   using(var stream=typeof(Party).Assembly.GetManifestResourceStream(select?"preview-select.jpg":"preview-tab.jpg"))
    photo.Source=System.Windows.Media.Imaging.BitmapFrame.Create(stream,System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
   var bitmap=(System.Windows.Media.Imaging.BitmapSource)photo.Source;
   scene.Width=bitmap.PixelWidth;scene.Height=bitmap.PixelHeight;
   card.Visibility=records.Visibility=select?Visibility.Collapsed:Visibility.Visible;
   badge.Visibility=second.Visibility=select?Visibility.Visible:Visibility.Collapsed;
   board.BorderBrush=B(select?"333640":"FA2A29");pick.BorderBrush=B(select?"FA2A29":"333640");
  };
  board.Click+=(o,e)=>switchScene(false);pick.Click+=(o,e)=>switchScene(true);switchScene(false);
  Add(new Viewbox{Child=scene,Margin=new Thickness(6),MaxHeight=480});
  string file=Path.Combine(dir,"overlay-transparency.txt");
  int[] values={5,0};
  var colors=(string[])themeDefaults.Clone();
  var swatches=new Border[3];
  try{if(File.Exists(file)){
   var saved=File.ReadAllLines(file);
   for(int i=0;i<3 && i+2<saved.Length;i++)if(System.Text.RegularExpressions.Regex.IsMatch(saved[i+2],"^[0-9a-fA-F]{6}$"))colors[i]=saved[i+2];
   for(int i=0;i<2 && i<saved.Length;i++){int v;if(int.TryParse(saved[i],out v) && v>=0 && v<=100)values[i]=v;}
  }}catch(Exception ex){Log(ex.Message);}
  var all=new System.Collections.Generic.List<Window>(windows);all.AddRange(badges);
  ((TextBlock)records.Child).Foreground=overlayInk;
  ((TextBlock)badge.Child).Foreground=overlayAccent;
  ((TextBlock)second.Child).Foreground=overlayInk;
  rosterNote.Foreground=overlayInk;
  foreach(var win in all)if(win.Content is TextBlock)((TextBlock)win.Content).Foreground=overlayInk;
  Action apply=()=>{
   for(int i=0;i<3;i++){swatches[i].Background=B(colors[i]);swatches[i].ToolTip="#"+colors[i];}
   overlayInk.Color=((SolidColorBrush)swatches[1].Background).Color;
   overlayAccent.Color=((SolidColorBrush)swatches[2].Background).Color;
   var bg=B(colors[0]);bg.Opacity=1-values[0]/100.0;bg.Freeze();
   foreach(var panel in new[]{card,records,badge,second}){panel.Background=bg;panel.Child.Opacity=1-values[1]/100.0;}
   foreach(var win in all){win.Background=bg;((UIElement)win.Content).Opacity=sample.Opacity;}
  };
  var saveTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
  Action save=()=>{saveTimer.Stop();try{Directory.CreateDirectory(dir);File.WriteAllLines(file,new[]{values[0].ToString(),values[1].ToString(),colors[0],colors[1],colors[2]});}catch(Exception ex){Log(ex.Message);}};
  saveTimer.Tick+=(o,e)=>save();Closed+=(o,e)=>{if(saveTimer.IsEnabled)save();};
  for(int i=0;i<2;i++){
   int index=i;var row=new DockPanel();row.Children.Add(T(i==0?"背景透明度":"文字透明度"));
   var percent=T(values[i]+"%",14,"F7CF7B");percent.Width=50;DockPanel.SetDock(percent,Dock.Right);row.Children.Add(percent);
   var slider=new Slider{Maximum=100,Value=values[i],IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,10,0)};
   slider.ValueChanged+=(o,e)=>{values[index]=(int)slider.Value;percent.Text=values[index]+"%";apply();saveTimer.Stop();saveTimer.Start();};
   row.Children.Add(slider);Add(row);
  }
  var palette=new WrapPanel();Add(palette);
  for(int i=0;i<3;i++){
   int index=i;
   var content=new StackPanel{Orientation=Orientation.Horizontal};
   swatches[i]=new Border{Width=16,Height=16,BorderThickness=new Thickness(1),BorderBrush=B("707786")};
   content.Children.Add(swatches[i]);content.Children.Add(T(new[]{"背景色","文字色","强调色"}[i]));
   var choose=new Button{Content=content,Height=38};palette.Children.Add(choose);
   choose.Click+=(o,e)=>{
    using(var picker=new System.Windows.Forms.ColorDialog{FullOpen=true,Color=System.Drawing.ColorTranslator.FromHtml("#"+colors[index])}){
     if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
     colors[index]=(picker.Color.ToArgb()&0xFFFFFF).ToString("X6");apply();save();
    }
   };
  }
  var reset=new Button{Content="默认颜色",Height=38};palette.Children.Add(reset);
  reset.Click+=(o,e)=>{themeDefaults.CopyTo(colors,0);apply();save();};
  apply();
 }
 public Party(){
 Shell();
 var w=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=B("ED10141F"),Content=hud,Topmost=true,ShowActivated=false,ShowInTaskbar=false,Top=32,SizeToContent=SizeToContent.WidthAndHeight,MaxWidth=980};
 w.SourceInitialized+=(o,e)=>{var h=new WindowInteropHelper(w).Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x080000A0);};
 const bool bottom=true;
 string overlayDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HEXGangUp");
 string overlayFile=Path.Combine(overlayDir,"hidden-overlays.txt");
 var hidden=new System.Collections.Generic.HashSet<string>();
 try{if(File.Exists(overlayFile))hidden.UnionWith(File.ReadAllLines(overlayFile));}catch(Exception ex){Log("读取浮窗设置失败 · "+ex.Message);}
 string noticeText="",teamText="";bool held=false;
 var badges=new Window[20];
 string[] labels=new string[0];
 for(int i=0;i<badges.Length;i++){
  var text=T("");text.FontSize=14;text.TextAlignment=TextAlignment.Center;text.Margin=new Thickness(8,4,8,4);
  var badge=new Window{Content=text,WindowStyle=WindowStyle.None,AllowsTransparency=true,ShowActivated=false,ShowInTaskbar=false,Topmost=true,SizeToContent=SizeToContent.WidthAndHeight,Background=B("F010141F")};
  badge.SourceInitialized+=(o,e)=>{var h=new WindowInteropHelper(badge).Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x080000A0);};
  badges[i]=badge;
 }
 Closed+=(o,e)=>{foreach(var b in badges)b.Close();};
 var demoUntil=DateTime.MinValue;
 Page("主页");Add(homeProfile);
 var test=new CheckBox{Content="常驻测试浮窗 · 独立于 OCR"};
 var clock=T("");
 var probe=new Window{Title="HexParty Overlay Probe",WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=B("F010141F"),Content=clock,Topmost=true,ShowActivated=false,ShowInTaskbar=false,Left=24,Top=100,SizeToContent=SizeToContent.WidthAndHeight};
 probe.SourceInitialized+=(o,e)=>{var h=new WindowInteropHelper(probe).Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x080000A0);};
 var monitor=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(32)};
 string[] marks=new string[0];DateTime until=DateTime.MinValue;
 string guide="",simGuide="",rendered=null;
 var lines=new StackPanel{Margin=new Thickness(14,10,14,12),Width=268};
 var side=new Window{Title="HexParty Guide",Content=new Viewbox{Child=lines,Stretch=Stretch.Uniform},WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=B("F410141F"),Topmost=true,ShowActivated=false,ShowInTaskbar=false};
 side.SourceInitialized+=(o,e)=>{var h=new WindowInteropHelper(side).Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x080000A0);};
 Closed+=(o,e)=>side.Close();
 bool entered=false;
 IntPtr checkedWindow=IntPtr.Zero;bool matchForeground=false;
 string lastTabState=null;
 monitor.Tick+=(o,e)=>{
  bool preview=DateTime.UtcNow<demoUntil;

  var foreground=GetForegroundWindow();
  if(checkedWindow!=foreground){checkedWindow=foreground;matchForeground=MatchWindow(foreground);}
  var game=matchForeground?foreground:FindWindow(null,"League of Legends (TM) Client");
  Bounds rect;
  bool valid=Target(game,out rect);
  bool playing=valid && game==foreground;
  var sim=FindWindow(null,"HexParty - Augment Simulator");
  Bounds guideRect=rect;
  bool demoGuide=sim!=IntPtr.Zero && sim==GetForegroundWindow() && Target(sim,out guideRect);
  var board=FindWindow(null,"HexParty - Tab Simulator");
  bool simulated=board!=IntPtr.Zero && board==GetForegroundWindow() && Target(board,out guideRect);
  bool tabDown=(GetAsyncKeyState(9)&0x8000)!=0;
  bool showTab=simulated || ((playing || demoGuide) && tabDown);
  ShowRecords(showTab && !hidden.Contains("records"),guideRect,simulated || demoGuide);
  string info=simulated || demoGuide?"模拟 · 对局指导\n"+simGuide:guide;
  if(String.IsNullOrWhiteSpace(info))info="对局指导\n等待游戏返回当前英雄…";
  if(!hidden.Contains("guide") && showTab){
   if(rendered!=info){
    lines.Children.Clear();rendered=info;
    foreach(string line in info.Split((char)10)){
     lines.Children.Add(GuideLine(line));
    }
    lines.Measure(new Size(296,double.PositiveInfinity));
   }
   double scale=PanelScale(guideRect.right-guideRect.left,guideRect.bottom-guideRect.top,lines.DesiredSize.Height,true);
   int sw=(int)(296*scale),sh=(int)(lines.DesiredSize.Height*scale);
   if(!side.IsVisible)side.Show();
   SetWindowPos(new WindowInteropHelper(side).Handle,new IntPtr(-1),guideRect.right-sw-10,(guideRect.top+guideRect.bottom-sh)/2,sw,sh,0x10);
  }else if(side.IsVisible)side.Hide();
  if(playing || entered){
   string state="game="+playing+" tab="+tabDown+" records="+statsWindow.IsVisible+" guide="+side.IsVisible;
   if(state!=lastTabState){
    lastTabState=state;
    try{
     Directory.CreateDirectory(overlayDir);
     string trace=Path.Combine(overlayDir,"tab-overlay.log");
     using(var writer=new StreamWriter(trace,File.Exists(trace) && new FileInfo(trace).Length<65536))writer.WriteLine(DateTime.Now.ToString("s")+" "+state);
    }catch(IOException){}catch(UnauthorizedAccessException){}
   }
  }
  bool down=playing && (GetAsyncKeyState(1)&0x8000)!=0;
  CursorPoint pt;
  if(down && !held && labels.Length>0 && GetCursorPos(out pt))
   Send("pick",((pt.x-rect.left)*10000/(rect.right-rect.left)).ToString(),((pt.y-rect.top)*10000/(rect.bottom-rect.top)).ToString());
  held=down;
  if(!valid && !Target(FindWindow(null,"League of Legends"),out rect))
   Target(new WindowInteropHelper(this).Handle,out rect);
  if(probe.IsVisible && rect.right>rect.left)Place(probe,rect,bottom,true);
  var client=GetForegroundWindow();
  PositionPool(client,hidden.Contains("pool"));
  bool augSim=client!=IntPtr.Zero && client==FindWindow(null,"HexParty - Augment Simulator");
  bool picking=marks.Length>0 && DateTime.UtcNow<until && (augSim || client==FindWindow(null,"League of Legends") || client==FindWindow(null,"HexParty - Select Simulator")) && Target(client,out rect);
  var items=picking?marks:labels;
  for(int i=0;i<badges.Length;i++){
   var b=badges[i];
   if(hidden.Contains(picking?"portrait":"cards") || (!playing && !picking) || i>=items.Length){if(b.IsVisible)b.Hide();continue;}
   var fields=items[i].Split(new[]{','},3);
   int x,y;
   if(fields.Length!=3 || !int.TryParse(fields[0],out x) || !int.TryParse(fields[1],out y)){b.Hide();continue;}
   var txt=(TextBlock)b.Content;
   double iconWidth=Math.Round((rect.right-rect.left)*25.0/648)/VisualTreeHelper.GetDpi(this).DpiScaleX;
   bool heroBadge=picking && !augSim;
   double font=Math.Min(15,iconWidth*.27);
   double dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;
   if(!heroBadge)iconWidth=Math.Ceiling((rect.right-rect.left)*.21)/dpi;
   b.SizeToContent=SizeToContent.Height;
   b.Width=b.MaxWidth=txt.Width=iconWidth;
   txt.TextWrapping=heroBadge?TextWrapping.NoWrap:TextWrapping.Wrap;
   txt.FontSize=heroBadge?Math.Min(15,iconWidth*.21):font;
   txt.Margin=new Thickness(0);
   string badgeText=heroBadge || fields[2].StartsWith("★")?fields[2]:"✦  "+fields[2];
   if(txt.Text!=badgeText){
    txt.Text=badgeText;txt.Foreground=txt.Text.Contains("★") || txt.Text.StartsWith("高等英雄")?overlayAccent:overlayInk;
   }
   txt.MaxWidth=iconWidth;
   txt.Padding=heroBadge?new Thickness(0):new Thickness(6,3,6,4);
   if(!b.IsVisible)b.Show();
   b.UpdateLayout();
   var handle=new WindowInteropHelper(b).Handle;
   Bounds sz;
   if(!GetWindowRect(handle,out sz))continue;
   int bw=sz.right-sz.left,bh=sz.bottom-sz.top;
   int left=rect.left+BadgeLeft(rect.right-rect.left,x,bw);
   int height=rect.bottom-rect.top;
   int top=rect.top+(heroBadge?BadgeTop(height,y):height*y/10000-bh-Math.Max(22,height/36));
   left=Math.Max(rect.left,Math.Min(left,rect.right-bw));top=Math.Max(rect.top,top);
   int desired=(int)Math.Round(iconWidth*VisualTreeHelper.GetDpi(this).DpiScaleX);
   if(sz.left!=left || sz.top!=top || bw!=desired || !entered)SetWindowPos(handle,new IntPtr(-1),left,top,desired,bh,0x10);
  }
  string visibleText="";
  if(!hidden.Contains("alerts") && noticeText!="")visibleText+=(visibleText==""?"":Environment.NewLine)+noticeText;
  string content=preview?"演示   /   亚索     A 56%      B 52%      C 48%    虚构数据":(playing?((GetAsyncKeyState(9)&0x8000)!=0 && !hidden.Contains("team") && teamText!=""?teamText:visibleText):"");
  if(content==""){if(w.IsVisible)w.Hide();}
  else{
   if(hud.Text!=content)hud.Text=content;
   if(!w.IsVisible)w.Show();
   if(rect.right>rect.left)Place(w,rect,bottom,false);
  }
  if(!playing){entered=false;return;}
  foreach(var win in new[]{probe,w}){
   if(!win.IsVisible)continue;
   var h=new WindowInteropHelper(win).Handle;
   if(!entered || !Above(game,h))SetWindowPos(h,new IntPtr(-1),0,0,0,0,0x13);
  }
  entered=true;
 };
 monitor.Start();Closed+=(o,e)=>monitor.Stop();
 var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
 Action tick=()=>clock.Text="◆  HexBB   /   常驻测试     "+DateTime.Now.ToString("HH:mm:ss");
 timer.Tick+=(o,e)=>tick();
 test.Checked+=(o,e)=>{tick();probe.Show();timer.Start();};
 test.Unchecked+=(o,e)=>{timer.Stop();probe.Hide();};
 Closed+=(o,e)=>{timer.Stop();probe.Close();};
 Loaded+=(o,e)=>test.IsChecked=Array.IndexOf(Environment.GetCommandLineArgs(),"--probe")>=0;
 var reminder=T("请将客户端调成无边框窗口或窗口模式，以使用悬浮窗功能。",22,"FFAA92");
 reminder.FontWeight=FontWeights.SemiBold;Add(reminder);
 Section("基础设置");
 Toggle("启用游戏画面识别","scan");Add(new CheckBox{Content=T("候选海克斯语音 · 暂不可用"),IsEnabled=false,Opacity=.45});
 Section("悬浮窗显示");
 var options=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};Add(options);
 Action<string,string> overlay=(key,label)=>{
  var check=new CheckBox{Content=T(label),IsChecked=!hidden.Contains(key)};options.Children.Add(check);
  check.Click+=(o,e)=>{
   if(check.IsChecked==true)hidden.Remove(key);else hidden.Add(key);
   try{Directory.CreateDirectory(overlayDir);File.WriteAllLines(overlayFile,hidden);}catch(Exception ex){Log("保存浮窗设置失败 · "+ex.Message);}
  };
 };
 Closed+=(o,e)=>{if(poolWindow!=null)poolWindow.Close();};
 overlay("pool","选人英雄池 · 右侧指导");
 overlay("portrait","选人头像胜率 · 需画面识别");
 overlay("cards","海克斯候选 · 需画面识别");overlay("records","对局战绩 · Tab 左侧");
 overlay("guide","对局指导 · Tab 右侧");overlay("team","队友海克斯 · 联机 Tab");
 overlay("alerts","联机提醒 · 投票与夯级刷新");
 var appearance=new StackPanel();Add(appearance);
 var showAdvanced=new CheckBox{Content=T("开发者选项"),IsChecked=false};
 var advanced=new StackPanel{Visibility=Visibility.Collapsed};
 showAdvanced.Checked+=(o,e)=>advanced.Visibility=Visibility.Visible;
 showAdvanced.Unchecked+=(o,e)=>advanced.Visibility=Visibility.Collapsed;
 Add(showAdvanced);Add(advanced);
 panel=advanced;
 Row();Button("重新体验首次启动引导",()=>runSetup(true));
 Section("浮窗测试");Add(test);Row();Button("演示浮窗 · 6 秒",()=>demoUntil=DateTime.UtcNow.AddSeconds(6));
 Section("服务设置");
 var url=Field("本地统计服务","http://127.0.0.1:5080");
 CareerPage();Page("开黑工具"); RoomPanel();
 Section("共享给房员");
 Toggle("本局英雄","shareHero");Toggle("已选海克斯","sharePicks");Toggle("首次选取时间","shareTime");
 Toggle("投降投票与压力榜计数","shareVote");Toggle("夯级海克斯刷新","shareLucky");
 Add(T("海克斯和投票识别需要在主页开启游戏画面识别。",12,"BDC2CD"));
 Add(T("进房后会共享游戏 ID，队友直连时可以看到你的网络地址。只和信任的朋友开房。",12,"BDC2CD"));
 Section("联机语音");
 Add(new Button{Content="开启语音 · 暂未开放",IsEnabled=false,Opacity=.42,Height=38,Width=180,HorizontalAlignment=HorizontalAlignment.Left});
 RecordsPage();GuidancePage();CatalogPage();var id=Field("英雄 ID");var patch=Field("版本 · 常规模式","16.24");var ids=Field("海克斯 ID，空格分隔 · 查询前两个，上传全部");
 Row();Button("国服 · 当前英雄",()=>Send("cnpair",id.Text,patch.Text,ids.Text));Button("国服 · 全部英雄",()=>Send("cnpair","all",patch.Text,ids.Text));
 Row();Button("本地 · 当前英雄",()=>Send("pairs",url.Text,id.Text,patch.Text,ids.Text));Button("本地 · 全部英雄",()=>Send("pairs",url.Text,"0",patch.Text,ids.Text));
 Section("自愿贡献本人赛后样本");Row();foreach(string win in new[]{"胜","负"})Button("上传 · "+win,()=>{if(MessageBox.Show(url.Text+"\n"+id.Text+" / "+patch.Text+" / "+ids.Text+" / "+win,"确认上传",MessageBoxButton.YesNo)==MessageBoxResult.Yes)Send("sample",url.Text,id.Text,patch.Text,ids.Text,win);});
 var lastPanel=panel;panel=appearance;OverlayPreview(overlayDir,badges,side,statsWindow,w,probe);panel=lastPanel;
 string dir=Path.GetDirectoryName(typeof(Party).Assembly.Location);string EnginePath=Path.Combine(dir,"Engine","Engine.exe");if(!File.Exists(EnginePath))EnginePath=null;string py=Path.Combine(dir,@"..\.venv\Scripts\python.exe");
 try{
 p=Process.Start(new ProcessStartInfo(EnginePath??(File.Exists(py)?py:"python.exe"),EnginePath==null?"-X utf8 -u worker.py":""){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.UTF8});
 p.OutputDataReceived+=(o,e)=>Dispatcher.BeginInvoke(new Action(()=>{
 if(e.Data==null){ServiceDown("服务退出，请检查依赖");return;}
 if(RecordEvent(e.Data) || CatalogEvent(e.Data))return;
 var a=e.Data.Split('\t');if(a.Length!=2)return;string v=a[1].Replace("\\n","\n");
 switch(a[0]){case "guide":guide=v;break;case "simGuide":simGuide=v;break;case "portraits":marks=v.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries);until=DateTime.UtcNow.AddSeconds(3);break;case "labels":labels=v.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries);break;case "list":list.Text=v;break;case "room":room.Text=v;break;case "clearHero":SetLocalHero("");break;case "id":id.Text=v;SetLocalHero(v);break;case "team":teamText=v;break;case "notice":noticeText=v;break;case "hud":break;default:RoomEvent(a[0],v);break;}
 }));p.BeginOutputReadLine();
 }catch{ServiceDown("需要 Python");}
 Closed+=(o,e)=>{w.Close();if(p!=null)p.StandardInput.Close();};
 }
 [STAThread]static void Main(string[] args){Velopack.VelopackApp.Build().Run();new Application().Run(new Party());}
}
