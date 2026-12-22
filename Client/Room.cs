using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

partial class Party {
 readonly TextBlock loginLabel=T("",13),gameLabel=T("",13);
 readonly StackPanel logLines=new StackPanel(),memberList=new StackPanel();
 readonly TextBlock hostNumber=T("000000",22,"777D89");
 readonly StackPanel createPane=new StackPanel(),joinPane=new StackPanel();
 Button createTab,joinTab,createButton,joinButton,copyButton,leaveButton;
 TextBox joinNumber;
 bool busy,inside;
 string lastLog;
 void Connection(TextBlock label,string title,string state){
  label.Text=title+"  "+state;
  label.Foreground=B(state=="已连接"?"69E5A5":state=="连接异常"?"FF7869":state=="连接中"||state=="未授权"?"FFCB65":"BDC2CD");
  SetIcon(label,state);
 }
 readonly System.Windows.Threading.DispatcherTimer logIdle=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
 void Footer(DockPanel root){
  var footer=new DockPanel{Background=B("07080D"),Margin=new Thickness(6,0,6,0)};
  DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
  AddIndicators(footer);
  Connection(loginLabel,"登录客户端","连接中");Connection(gameLabel,"游戏客户端","等待进入游戏");

  var output=new DockPanel{HorizontalAlignment=HorizontalAlignment.Right,Background=Brushes.Transparent,Cursor=System.Windows.Input.Cursors.Hand,Height=34};
  footer.Children.Add(output);
  var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse("M2 4 H20 V18 H2 Z M6 8 L9 11 6 14 M12 14 H16"),StrokeThickness=1.6,StrokeLineJoin=PenLineJoin.Round,Width=22,Height=22,Margin=new Thickness(6,0,8,0),VerticalAlignment=VerticalAlignment.Center};
  icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new System.Windows.Data.Binding("Foreground"){Source=status});
  DockPanel.SetDock(icon,Dock.Right);output.Children.Add(icon);output.Children.Add(status);
  var log=new System.Windows.Controls.Primitives.Popup{PlacementTarget=icon,Placement=System.Windows.Controls.Primitives.PlacementMode.Custom,StaysOpen=false};
  log.CustomPopupPlacementCallback=(size,target,offset)=>new[]{new System.Windows.Controls.Primitives.CustomPopupPlacement(new Point(target.Width-size.Width,-size.Height-8),System.Windows.Controls.Primitives.PopupPrimaryAxis.Horizontal)};
  log.Child=new Border{Width=490,Padding=new Thickness(10),Background=B("13151C"),BorderBrush=B("59616C"),BorderThickness=new Thickness(1),Child=new ScrollViewer{Content=logLines,MaxHeight=280,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
  status.TextWrapping=TextWrapping.NoWrap;status.TextTrimming=TextTrimming.CharacterEllipsis;status.FontSize=13;
  status.TextAlignment=TextAlignment.Right;status.VerticalAlignment=VerticalAlignment.Center;
  Action fold=()=>{if(!output.IsMouseOver && !log.IsOpen && !logIdle.IsEnabled)status.Visibility=Visibility.Collapsed;};
  logIdle.Tick+=(o,e)=>{logIdle.Stop();fold();};
  output.MouseEnter+=(o,e)=>status.Visibility=Visibility.Visible;
  output.MouseLeave+=(o,e)=>fold();
  output.MouseLeftButtonUp+=(o,e)=>{((ScrollViewer)((Border)log.Child).Child).ScrollToTop();log.IsOpen=true;};
  log.Closed+=(o,e)=>fold();
  Closed+=(o,e)=>{logIdle.Stop();log.IsOpen=false;};
  Log("启动中");
 }
 void Log(string message,string color=null,bool background=false){
  if(String.IsNullOrWhiteSpace(message) || (background && lastLog==message))return;
  lastLog=message;
  if(color==null)color=Regex.IsMatch(message,"失败|错误|异常|断开|已满|失效|不可用|退出|报错|Error|Exception")?"FF7869":Regex.IsMatch(message,"请|稍后|提醒|等待|暂无|不足")?"FFCB65":Regex.IsMatch(message,"已复制|已加入|成功|已连接")?"69E5A5":"F7F4E8";
  string line=DateTime.Now.ToString("HH:mm:ss")+"    "+message;
  logLines.Children.Insert(0,T(line,13,color));if(logLines.Children.Count>100)logLines.Children.RemoveAt(100);
  status.Text=line.Replace("\n","  ");status.Foreground=B(color);status.Visibility=Visibility.Visible;logIdle.Stop();logIdle.Start();
 }
 void RoomPanel(){
  var choices=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
  createTab=ActionButton("创建房间",()=>ChooseRoom(true));joinTab=ActionButton("加入房间",()=>ChooseRoom(false));
  foreach(var tab in new[]{createTab,joinTab}){
   // Keep a visible inner line when fractional DPI clips the last pixel row.
   tab.BorderThickness=new Thickness(1,1,1,2);
   tab.Height=double.NaN;tab.MinHeight=40;tab.Margin=new Thickness(0);choices.Children.Add(tab);
  }
  choices.Margin=new Thickness(6,14,6,12);Add(choices);
  var parent=panel;Add(createPane);Add(joinPane);
  panel=createPane;
  var line=new DockPanel{LastChildFill=false};Add(line);
  createButton=ActionButton("新建房间",()=>StartRoom(true));createButton.Height=42;
  createButton.Width=180;line.Children.Add(createButton);
  var label=T("房间号",14,"BDC2CD");label.Margin=new Thickness(24,0,8,0);label.VerticalAlignment=VerticalAlignment.Center;line.Children.Add(label);
  hostNumber.FontFamily=new FontFamily("Consolas");hostNumber.VerticalAlignment=VerticalAlignment.Center;hostNumber.Margin=new Thickness(0,0,5,0);
  var code=new StackPanel{Orientation=Orientation.Horizontal,Background=Brushes.Transparent};
  code.Children.Add(hostNumber);code.Children.Add(copyIcon);
  copyButton=ActionButton("",CopyNumber);copyButton.MinWidth=0;copyButton.Margin=new Thickness(0);
  copyButton.Template=new ControlTemplate(typeof(Button)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))};
  copyButton.Content=code;copyButton.ToolTip="复制房间号";copyButton.Cursor=System.Windows.Input.Cursors.Hand;line.Children.Add(copyButton);
  leaveButton=ActionButton("离开房间",()=>{leaveButton.IsEnabled=false;Send("leave");});
  leaveButton.Height=42;leaveButton.Width=110;DockPanel.SetDock(leaveButton,Dock.Right);line.Children.Add(leaveButton);
  copyTimer.Tick+=(o,e)=>AnimateCopy();
  panel=joinPane;
  joinNumber=Field("房间号");joinNumber.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;StartRoom(false);}};
  Row();joinButton=Button("加入房间",()=>StartRoom(false));
  panel=parent;Add(memberList);Add(room);
  ChooseRoom(true);RoomState(false,false);
 }
 void ChooseRoom(bool create){
  if(busy||inside)return;
  createPane.Visibility=create?Visibility.Visible:Visibility.Collapsed;joinPane.Visibility=create?Visibility.Collapsed:Visibility.Visible;
  createTab.BorderBrush=B(create?"FA2A29":"333640");joinTab.BorderBrush=B(create?"333640":"FA2A29");
  createTab.Background=B(create?"40120F":"1C2028");joinTab.Background=B(create?"1C2028":"40120F");
 }
 void RoomState(bool pending,bool connected){
  busy=pending;inside=connected;
  foreach(var b in new[]{createTab,joinTab,createButton,joinButton}){b.IsEnabled=!busy&&!inside;b.Opacity=b.IsEnabled?1:.55;}
  joinNumber.IsEnabled=!busy&&!inside;
  copyButton.IsEnabled=inside && hostNumber.Text!="000000";
  hostNumber.Foreground=B(copyButton.IsEnabled?"F7F4E8":"777D89");
  copyButton.Opacity=copyButton.IsEnabled?1:.4;
  leaveButton.Visibility=inside?Visibility.Visible:Visibility.Collapsed;leaveButton.IsEnabled=inside;
  if(!inside && !busy && createButton.Visibility==Visibility.Collapsed){createButton.Visibility=Visibility.Visible;ChooseRoom(false);}
  if(!inside){hostNumber.Text="000000";copyTimer.Stop();DrawCopy(0);memberList.Children.Clear();room.Text=busy?"正在连接…":"";}
 }
 void StartRoom(bool create){
  if(busy||inside)return;
  string number=joinNumber.Text.Trim();
  if(!create&&(number=="000000"||!Regex.IsMatch(number,"^[0-9]{6}$"))){Log("请输入 6 位数字房间号");return;}
  RoomState(true,false);Log(create?"正在创建房间…":"正在加入房间…");
  if(create)Send("create");else Send("join",number);
 }
 // WPF adaptation of guillermolg00/morphicons CopyButton and core/spring.ts.
 readonly System.Windows.Shapes.Path copyIcon=new System.Windows.Shapes.Path{Width=24,Height=24,StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
 readonly System.Windows.Threading.DispatcherTimer copyTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
 readonly System.Diagnostics.Stopwatch copyClock=new System.Diagnostics.Stopwatch();
 void AnimateCopy(){
  double t=copyClock.Elapsed.TotalSeconds;
  bool reverse=t>=1.6;
  if(reverse)t-=1.6;
  double x=0,v=0;
  for(int i=0;i<Math.Min(160,t*240);i++){
   v+=(250*(1-x)-24*v)/240;x+=v/240;
  }
  if(t>.65){x=1;if(reverse)copyTimer.Stop();}
  DrawCopy(reverse?1-x:x);
 }
 void DrawCopy(double x){
  var g=new GeometryGroup();
  double scale=Math.Max(0,1-x);
  if(scale>0){
   var back=Geometry.Parse("M4 15 Q2 15 2 13 L2 4 Q2 2 4 2 L13 2 Q15 2 15 4").Clone();
   back.Transform=new ScaleTransform(scale,scale,9,12);g.Children.Add(back);
  }
  var path=new StreamGeometry();
  using(var c=path.Open()){
   c.BeginFigure(new Point(8-4*x,8+4*x),false,false);
   c.LineTo(new Point(8+x,22-5*x),true,false);
   c.LineTo(new Point(22-2*x,22-16*x),true,false);
   c.LineTo(new Point(22-2*x,8-2*x),true,false);
   c.LineTo(new Point(8+12*x,8-2*x),true,false);
  }
  g.Children.Add(path);copyIcon.Data=g;copyIcon.Stroke=B(x>.5?"69E5A5":"E4E8F0");
 }
 Action<string> copyText=Clipboard.SetText;
 void CopyNumber(){
  if(!copyButton.IsEnabled)return;
  try{copyText(hostNumber.Text);copyClock.Restart();copyTimer.Start();Log("已复制房间号");}catch{Log("复制失败，请重试");}
 }
#pragma warning disable 0649
 public class RoomPlayer { public string name,state;public bool own;public int? icon; }
#pragma warning restore 0649
 void ShowMembers(string json){
  if(!inside)return;
  var reader=new DataContractJsonSerializer(typeof(RoomPlayer[]));
  var players=(RoomPlayer[])reader.ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(json)));
  memberList.Children.Clear();memberList.Children.Add(T("房间成员     "+players.Length+" / 5",14,"FF998B"));
  for(int i=0;i<players.Length;i++){
   var m=players[i];var line=new DockPanel();
   line.Children.Add(Tile(m.icon.HasValue?"profileicon/"+m.icon:null,30,m.name,true));
   var state=Cell(m.state,88,m.state=="已连接"?"69E5A5":m.state=="连接异常"?"FF7869":"FFCB65");DockPanel.SetDock(state,Dock.Right);line.Children.Add(state);
   var role=Cell(i==0?"房主":"成员",70,i==0?"FFCB65":"BDC2CD");DockPanel.SetDock(role,Dock.Right);line.Children.Add(role);
   line.Children.Add(Cell(m.name+(m.own?" （我）":""),double.NaN,"F7F4E8"));memberList.Children.Add(Box(line));
  }
 }
 void ServiceDown(string message){
  Connection(loginLabel,"登录客户端","未连接");Connection(gameLabel,"游戏客户端","连接异常");RoomState(false,false);Log(message,"FF7869");
 }
 void RoomEvent(string key,string value){
  switch(key){
   case "loginState":Connection(loginLabel,"登录客户端",value);break;
   case "gameState":Connection(gameLabel,"游戏客户端",value);break;
   case "created":hostNumber.Text=value;RoomState(false,true);room.Text="";CopyNumber();break;
   case "joined":joinNumber.Text=value;hostNumber.Text=value;joinPane.Visibility=Visibility.Collapsed;createPane.Visibility=Visibility.Visible;createButton.Visibility=Visibility.Collapsed;RoomState(false,true);room.Text="";Log("已加入房间");break;
   case "members":try{ShowMembers(value);}catch(Exception){Log("成员列表读取失败");}break;
   case "roomEnd":RoomState(false,false);Log(value,value=="已离开房间"?"F7F4E8":"FF7869");break;
   case "error":Log(value,"FF7869",true);break;
   default:Log(value,null,true);break;
  }
 }
}
