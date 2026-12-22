using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Linq;
using System.IO;
using System.Text;
using System.Runtime.Serialization.Json;

partial class Party {
#pragma warning disable 0649 // Populated by DataContractJsonSerializer
 public class MatchRow {
  public string alias; public string[] equipment,spells; public int? level; public string hero,mode,result,items,time,duration;
  public int k,d,a;
  public object gold,cs;
 }
 public class Member {
  public string hero,name,group,state,solo,flex,alias;
  public int side,color,champion;
  public int? level,icon; public string[][] ranks;
 }
 public class RecordPacket {
  public int gen,index;
  public Member[] rows;
  public Member row;
  public string message;
  public MatchRow[] games;
 }
#pragma warning restore 0649
 readonly StackPanel lineup=new StackPanel(), mini=new StackPanel{Width=330}, details=new StackPanel();
 readonly TextBlock recordStatus=T("等待客户端连接");
 Member[] members=new Member[0];
 MatchRow[][] recent;
 int generation,selected=-1;
 Window statsWindow;
 string filter="全部";
 MatchRow[] history;
 string historyMessage;
 void RecordsPage(){
  Page("对局信息");
  Row();foreach(string label in new[]{"全部","我方","敌方"}){
   int side=sideButtons.Count-1;
   sideButtons.Add(Button(label,()=>{teamFilter=side;selected=-1;details.Children.Clear();DrawRoster();}));
  }DrawRoster();
  var bar=new DockPanel();var refresh=new Button{Content="刷新战绩",Width=105};
  refresh.Click+=(s,e)=>Send("records");DockPanel.SetDock(refresh,Dock.Right);bar.Children.Add(refresh);
  recordStatus.VerticalAlignment=VerticalAlignment.Center;bar.Children.Add(recordStatus);Add(bar);Add(lineup);Add(details);
  statsWindow=new Window{Content=new Viewbox{Child=mini},WindowStyle=WindowStyle.None,AllowsTransparency=true,
   Background=B("F2090D17"),Topmost=true,ShowActivated=false,ShowInTaskbar=false,FontFamily=FontFamily};
  statsWindow.SourceInitialized+=(s,e)=>{var h=new WindowInteropHelper(statsWindow).Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x080000A0);};
  Closed+=(s,e)=>statsWindow.Close();
 }
 readonly TextBlock rosterNote=new TextBlock{Width=330,Padding=new Thickness(14),TextWrapping=TextWrapping.Wrap,Foreground=Brushes.White,FontSize=16,LineHeight=26};
 void ShowRecords(bool visible,Bounds rect,bool simulated){
  if(statsWindow==null)return;
  if(!visible){if(statsWindow.IsVisible)statsWindow.Hide();return;}
  FrameworkElement body=mini;
  if(simulated || members.Length==0){
   rosterNote.Text=simulated?"模拟 · 我方    /    近 20 场\n蒙多医生     12 胜 8 负     60%\n示例战绩，仅供预览":"对局战绩\n"+(String.IsNullOrWhiteSpace(recordStatus.Text)?"等待阵容数据…":recordStatus.Text);
   body=rosterNote;
  }
  var box=(Viewbox)statsWindow.Content;
  if(box.Child!=body)box.Child=body;
  body.Measure(new Size(330,double.PositiveInfinity));
  double scale=PanelScale(rect.right-rect.left,rect.bottom-rect.top,body.DesiredSize.Height,false);
  int height=(int)Math.Ceiling(body.DesiredSize.Height*scale);
  if(!statsWindow.IsVisible)statsWindow.Show();
  SetWindowPos(new WindowInteropHelper(statsWindow).Handle,new IntPtr(-1),rect.left+8,(rect.top+rect.bottom-height)/2,(int)(330*scale),height,0x10);
 }
 bool RecordEvent(string line){
  int sep=line.IndexOf((char)9);if(sep<0)return false;
  string kind=line.Substring(0,sep);
  if(kind!="career" && kind!="roster" && kind!="player" && kind!="history")return false;
  try{
   var reader=new DataContractJsonSerializer(typeof(RecordPacket));
   var packet=(RecordPacket)reader.ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(line.Substring(sep+1))));
   if(kind=="career"){careerPacket=packet;DrawCareer();}
   else if(kind=="roster"){
    if(careerPacket.row==null){careerPacket.message=packet.message;DrawCareer();}
    generation=packet.gen;members=packet.rows;recent=new MatchRow[members.Length][];
    selected=-1;recordStatus.Text=packet.message;details.Children.Clear();DrawRoster();
   }else if(packet.gen==generation && packet.index>=0 && packet.index<members.Length){
    if(kind=="player"){
     members[packet.index]=packet.row;recent[packet.index]=packet.games;DrawRoster();
     if(selected==packet.index){history=packet.games;DrawHistory();}
    }else if(selected==packet.index){history=packet.games;historyMessage=packet.message;DrawHistory();}
   }
  }catch(Exception ex){recordStatus.Text="战绩显示异常 · "+ex.Message;}
  return true;
 }
 static string Summary(MatchRow[] games,bool full){
  var played=games.Where(g=>g.result!="重开").ToArray();int n=played.Length;
  if(n==0)return "暂无有效对局";
  int wins=played.Count(g=>g.result=="胜利");
  double ratio=(played.Sum(g=>g.k)+played.Sum(g=>g.a))/(double)Math.Max(1,played.Sum(g=>g.d));
  return (full?wins+" 胜  "+(n-wins)+" 负    ":"")+(100.0*wins/n).ToString("0.#")+"%   KDA "+ratio.ToString("0.0");
 }
 static TextBlock Cell(string text,double width,string color){
  var t=T(text,13,color);t.Width=width;t.Margin=new Thickness(3,3,3,3);t.TextWrapping=TextWrapping.NoWrap;
  t.VerticalAlignment=VerticalAlignment.Center;t.TextTrimming=TextTrimming.CharacterEllipsis;t.ToolTip=text;return t;
 }
 static readonly System.Collections.Generic.Dictionary<string,BitmapImage> images=new System.Collections.Generic.Dictionary<string,BitmapImage>();
 static Image Portrait(string key,int size){
  var image=new Image{Width=size,Height=size,Margin=new Thickness(4)};
  if(images.ContainsKey(key)){image.Source=images[key];return image;}
  image.ImageFailed+=(o,e)=>{images.Remove(key);image.Source=null;};
  var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.UriSource=new Uri("https://game.gtimg.cn/images/lol/act/img/"+key+".png");bitmap.DecodePixelWidth=Math.Max(96,size*2);bitmap.EndInit();if(images.Count>=1200)images.Clear();images[key]=bitmap;image.Source=bitmap;
  return image;
 }
 void DrawRoster(){
  for(int i=0;i<sideButtons.Count;i++)sideButtons[i].BorderBrush=B(teamFilter==i-1?"FF6351":"303746");
  lineup.Children.Clear();mini.Children.Clear();int last=-1;
  for(int i=0;i<members.Length;i++){
   int index=i;var m=members[i];string accent=m.side==0?"69E5C3":"FF8879";
   if(last!=m.side){
    last=m.side;string side=m.side==0?"己方":"对手";
    if(teamFilter<0 || teamFilter==last)lineup.Children.Add(T(side+"      /      英雄与玩家                         段位                  近期表现             组队",13,accent));
    var heading=T("⚑  "+side+"    /    近 20 场");heading.Foreground=overlayAccent;mini.Children.Add(heading);
   }
   string group=m.color<0?"9EA8B7":m.color==0?"C39AFF":"FFCB65";
   string summary=String.IsNullOrEmpty(m.state) && recent[i]!=null?Summary(recent[i],false):m.state;
   string rank=m.solo==null?"—":m.solo=="未定级" || m.solo=="未知"?m.flex:m.solo;
   var line=new StackPanel{Orientation=Orientation.Horizontal};
   line.Children.Add(Cell(m.hero,80,"F7F4E8"));line.Children.Add(Cell((rank??"—").Split(' ')[0],60,"B9C6D5"));
   line.Children.Add(Cell(summary,114,accent));line.Children.Add(Cell(m.group,50,group));
   foreach(TextBlock cell in line.Children)cell.Foreground=overlayInk;
   mini.Children.Add(line);
   if(teamFilter>=0 && teamFilter!=m.side)continue;
   var dock=new DockPanel();
   foreach(var t in new[]{Cell(m.group,46,group),Cell(summary,120,accent),Cell(rank,88,"D0D7E0")}){DockPanel.SetDock(t,Dock.Right);dock.Children.Add(t);}
   if(!String.IsNullOrEmpty(m.alias))dock.Children.Add(Portrait("champion/"+Uri.EscapeDataString(m.alias),32));
   if(m.icon.HasValue)dock.Children.Add(Portrait("profileicon/"+m.icon,28));
   var label=Cell(m.hero+"   "+m.name,double.NaN,"F7F4E8");dock.Children.Add(label);
   var b=new Button{Content=dock,Height=48,HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(5,2,5,2),BorderBrush=B(selected==i?accent:"303746")};
   b.Click+=(s,e)=>{
    selected=index;filter="全部";history=recent[index]??new MatchRow[0];historyMessage="正在加载战绩…";
    DrawRoster();DrawHistory();details.BringIntoView(new Rect(0,0,10,260));Send("records",generation.ToString(),index.ToString());
   };
   lineup.Children.Add(b);
  }
 }
 void DrawHistory(){
  details.Children.Clear();var m=members[selected];var head=new DockPanel{Margin=new Thickness(0,14,0,0)};
  if(m.icon.HasValue)head.Children.Add(Portrait("profileicon/"+m.icon,50));
  head.Children.Add(T(m.name+(m.level.HasValue?"    Lv. "+m.level:"")+"\n单双排  "+(m.solo??"—")+"      灵活排位  "+(m.flex??"—"),15));details.Children.Add(head);
  Games(details,history,filter,historyMessage,v=>{filter=v;DrawHistory();});
 }
}
