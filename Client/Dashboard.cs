using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Runtime.Serialization.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

sealed class ContinuousBorder : Border {
 // Two mirrored cubics per corner. Collinear initial controls give zero
 // curvature at the straight edge. Reflection matches curvature at 45 degrees.
 static void Corner(StreamGeometryContext path,Point vertex,Vector incoming,Vector outgoing){
  Point middle=vertex+.2*(incoming+outgoing);
  path.BezierTo(vertex+.63*incoming,vertex+.4*incoming,middle,true,true);
  path.BezierTo(vertex+.4*outgoing,vertex+.63*outgoing,vertex+outgoing,true,true);
 }
 protected override Size ArrangeOverride(Size size){
  Size result=base.ArrangeOverride(size);
  double w=result.Width,h=result.Height;
  // Match the diagonal inset of the original 7 DIP round corner.
  double reach=Math.Min(7*(1-Math.Sqrt(.5))/.2,Math.Min(w,h)/2);
  Vector x=new Vector(reach,0),y=new Vector(0,reach);
  var outline=new StreamGeometry();
  using(var path=outline.Open()){
   path.BeginFigure(new Point(reach,0),true,true);
   path.LineTo(new Point(w-reach,0),true,true);
   Corner(path,new Point(w,0),-x,y);
   path.LineTo(new Point(w,h-reach),true,true);
   Corner(path,new Point(w,h),-y,-x);
   path.LineTo(new Point(reach,h),true,true);
   Corner(path,new Point(0,h),x,-y);
   path.LineTo(new Point(0,reach),true,true);
   Corner(path,new Point(),y,x);
  }
  outline.Freeze();
  Clip=outline;
  return result;
 }
}

partial class Party {
 readonly StackPanel homeProfile=new StackPanel(),careerPanel=new StackPanel();
 readonly List<Button> sideButtons=new List<Button>();
 int teamFilter=-1;
 RecordPacket careerPacket=new RecordPacket{message="等待客户端连接"};
 string careerFilter="全部";
 static Button ActionButton(string label,Action action){
  var b=new Button{Content=label,Height=34,MinWidth=76};b.Click+=(o,e)=>action();return b;
 }
 static Border Box(UIElement content,string color="1C2028"){
  return new ContinuousBorder{Child=content,Background=B(color),Padding=new Thickness(10,6,10,6),Margin=new Thickness(5,3,5,3)};
 }
 static FrameworkElement Tile(string key,int size,string hint,bool round=false){
  var box=new Grid{Width=size,Height=size,Margin=new Thickness(2),Background=B("24252C"),ToolTip=hint};
  var fallback=T(String.IsNullOrEmpty(hint)?"·":hint.Substring(0,1),12,"BDC2CD");
  fallback.Margin=new Thickness(0);fallback.HorizontalAlignment=HorizontalAlignment.Center;fallback.VerticalAlignment=VerticalAlignment.Center;box.Children.Add(fallback);
  if(!String.IsNullOrEmpty(key)){
   var img=Portrait(key,size);img.Margin=new Thickness(0);box.Children.Add(img);
  }
  if(round)box.Clip=new EllipseGeometry(new Rect(0,0,size,size));return box;
 }
 void CareerPage(){
  Page("生涯");Add(careerPanel);DrawCareer();
 }
 void DrawCareer(){
  var m=careerPacket.row;var games=careerPacket.games??new MatchRow[0];
  foreach(var target in new[]{homeProfile,careerPanel}){
   target.Children.Clear();
   var head=new DockPanel{Margin=new Thickness(6)};
   var actions=new StackPanel();DockPanel.SetDock(actions,Dock.Right);head.Children.Add(actions);
   actions.Children.Add(ActionButton("刷新",()=>Send("records","career")));
   if(m!=null)actions.Children.Add(ActionButton("复制 ID",()=>{try{Clipboard.SetText(m.name);Log("已复制游戏 ID");}catch{Log("剪贴板不可用");}}));
   var avatar=Tile(m!=null && m.icon.HasValue?"profileicon/"+m.icon:null,84,m==null?"?":m.name,true);
   head.Children.Add(new Border{Child=avatar,BorderBrush=B("FA2A29"),BorderThickness=new Thickness(2),CornerRadius=new CornerRadius(55),VerticalAlignment=VerticalAlignment.Center});
   var text=new StackPanel{Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center};
   var name=T(m==null?"未连接账号":m.name,26);name.FontWeight=FontWeights.Bold;text.Children.Add(name);
   text.Children.Add(T(m==null?careerPacket.message:"●   客户端已连接      Lv. "+(m.level.HasValue?m.level.ToString():"--"),13,"FF998B"));
   head.Children.Add(text);target.Children.Add(Box(head));
  }
  if(m==null){careerFilter="全部";return;}
  if(m.ranks!=null){
   var table=new System.Windows.Controls.Primitives.UniformGrid{Columns=8};
   foreach(var value in new[]{"类型","总场次","胜率","胜场","负场","段位 / 胜点","赛季最高","上季结算"}.Concat(new[]{"单 / 双排"}).Concat(m.ranks[0]).Concat(new[]{"灵活排位"}).Concat(m.ranks[1])){
    var t=T(value,12,table.Children.Count<8?"BDC2CD":"F0F6FA");t.TextAlignment=TextAlignment.Center;t.VerticalAlignment=VerticalAlignment.Center;table.Children.Add(t);
   }
   careerPanel.Children.Add(Box(table,"161820"));
  }
  if(!games.Any(g=>g.mode==careerFilter))careerFilter="全部";
  Games(careerPanel,games,careerFilter,careerPacket.message,v=>{careerFilter=v;DrawCareer();});
 }
 static readonly Dictionary<string,string> spells=new Dictionary<string,string>{{"1","Boost"},{"3","Exhaust"},{"4","Flash"},{"6","Haste"},{"7","Heal"},{"11","Smite"},{"12","Teleport"},{"13","Mana"},{"14","Dot"},{"21","Barrier"},{"32","Snowball"}};
 static void Games(StackPanel target,MatchRow[] history,string mode,string message,Action<string> select){
  if(!String.IsNullOrEmpty(message))target.Children.Add(T(message,13,"FFCB65"));
  if(history.Length==0)return;
  var modes=new WrapPanel();target.Children.Add(modes);
  foreach(string label in new[]{"全部"}.Concat(history.Select(g=>g.mode).Distinct())){
   var b=ActionButton(label,()=>select(label));if(mode==label)b.BorderBrush=B("FF6351");modes.Children.Add(b);
  }
  var games=history.Where(g=>mode=="全部" || g.mode==mode).ToArray();
  var summary=new WrapPanel();summary.Children.Add(T("近期对局   /   "+games.Length+" 场      "+Summary(games,true),15));
  foreach(var h in games.GroupBy(g=>g.hero).OrderByDescending(a=>a.Count()).Take(6))
   summary.Children.Add(Tile(h.First().alias==null?null:"champion/"+h.First().alias,30,h.Key+"  "+h.Count()+" 场",true));
  target.Children.Add(summary);
  foreach(var g in games){
   string color=g.result=="胜利"?"69E5C3":g.result=="失败"?"FF8879":"B7C4D2";
   var card=new DockPanel();
   card.Children.Add(Tile(g.alias==null?null:"champion/"+g.alias,52,g.hero,true));
   var info=new StackPanel{Width=126};info.Children.Add(Cell(g.result+"   "+g.hero,120,color));
   var skills=new StackPanel{Orientation=Orientation.Horizontal};skills.Children.Add(Cell("Lv."+(g.level.HasValue?g.level.ToString():"--"),42,"C3D1DF"));
   foreach(var id in g.spells??new string[0])skills.Children.Add(Tile(spells.ContainsKey(id)?"spell/Summoner"+spells[id]:null,20,"#"+id));
   info.Children.Add(skills);card.Children.Add(info);
   var date=T(g.mode+"    "+g.duration+"\n"+g.time,12,"C2D0DC");date.TextAlignment=TextAlignment.Right;date.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(date,Dock.Right);card.Children.Add(date);
   var stats=new StackPanel();stats.Children.Add(Cell(g.k+"  /  "+g.d+"  /  "+g.a+"      补刀 "+g.cs+"      金币 "+g.gold,double.NaN,"FFFFFF"));
   var items=new StackPanel{Orientation=Orientation.Horizontal,ToolTip=g.items};
   foreach(string id in g.equipment??new string[0])items.Children.Add(Tile(id=="0"?null:"item/"+id,26,id=="0"?"":g.items));
   stats.Children.Add(items);card.Children.Add(stats);
   var box=Box(card,"22"+color);box.BorderBrush=B(color);box.BorderThickness=new Thickness(3,0,0,0);target.Children.Add(box);
  }
 }

#pragma warning disable 0649
 public class Entry { public string key,name,info,icon,desc; public Entry[] entries; }
 public class Catalog { public string token,title,message; public Entry[] entries,builds; }
#pragma warning restore 0649
 StackPanel catalogBody=new StackPanel(),combos=new StackPanel(),browsePanel=new StackPanel();
 TextBox search;
 ScrollViewer catalogView;
 int requestId;
 string browseKey="heroes",previousQuery="";
 double savedOffset;
 Catalog catalog;
 Button back;
 List<Button> catalogTabs=new List<Button>();
 readonly StackPanel guidanceBody=new StackPanel();
 ScrollViewer guidanceView;
 string localHero="";
 int guidanceRequest;
 void GuidancePage(){
  Page("对局指导");
  guidanceView=(ScrollViewer)pages.Children[pages.Children.Count-1];
  Row();Button("刷新本局推荐",()=>LoadGuidance(true));Add(guidanceBody);
  guidanceView.IsVisibleChanged+=(o,e)=>{if(guidanceView.IsVisible && guidanceBody.Children.Count==0)LoadGuidance(false);};
 }
 void SetLocalHero(string hero){
  if(localHero==hero)return;
  localHero=hero;guidanceRequest++;
  guidanceBody.Children.Clear();guidanceView.ScrollToTop();
  if(guidanceView.IsVisible)LoadGuidance(false);
 }
 void LoadGuidance(bool force){
  guidanceBody.Children.Clear();
  if(localHero==""){
   guidanceBody.Children.Add(Box(T("等待选择英雄 · 选定后自动显示装备和海克斯推荐")));return;
  }
  guidanceBody.Children.Add(T("正在加载本局推荐…"));
  Send("browse","guide-"+(++guidanceRequest),localHero,force?"1":"0");
 }
 void CatalogPage(){
  Page("数据一览");catalogView=(ScrollViewer)pages.Children[pages.Children.Count-1];
  Row();foreach(var label in new[]{"英雄","海克斯","组合统计"}){
   string key=label=="英雄"?"heroes":label=="海克斯"?"augments":"pairs";
   catalogTabs.Add(Button(label,()=>{search.Text="";Browse(key,false);}));
  }
  Add(browsePanel);Add(combos);combos.Visibility=Visibility.Collapsed;
  panel=browsePanel;Row();back=Button("← 返回英雄列表",()=>{Browse("heroes",false);search.Text=previousQuery;});
  back.Visibility=Visibility.Collapsed;Button("刷新国服数据",()=>Browse(browseKey,true));
  search=Field("搜索名称或 ID");search.TextChanged+=(o,e)=>{if(catalog!=null)DrawCatalog();};Add(catalogBody);
  catalogView.IsVisibleChanged+=(o,e)=>{if(catalogView.IsVisible && requestId==0)Browse("heroes",false);};
  panel=combos;
 }
 void Browse(string key,bool force){
  bool pairs=key=="pairs";bool returning=key=="heroes" && back.Visibility==Visibility.Visible;
  browseKey=key;catalog=null;requestId++;
  browsePanel.Visibility=pairs?Visibility.Collapsed:Visibility.Visible;combos.Visibility=pairs?Visibility.Visible:Visibility.Collapsed;
  back.Visibility=key=="heroes" || key=="augments" || pairs?Visibility.Collapsed:Visibility.Visible;
  for(int i=0;i<3;i++)catalogTabs[i].BorderBrush=B(i==(pairs?2:key=="augments"?1:0)?"FF6351":"303746");
  catalogBody.Children.Clear();catalogView.ScrollToTop();
  if(pairs)return;
  if(!returning && key=="heroes")savedOffset=0;
  catalogBody.Children.Add(T("正在加载…"));Send("browse",requestId.ToString(),key,force?"1":"0");
 }
 bool CatalogEvent(string line){
  if(!line.StartsWith("catalog\t"))return false;
  try{
   var reader=new DataContractJsonSerializer(typeof(Catalog));
   var result=(Catalog)reader.ReadObject(new MemoryStream(Encoding.UTF8.GetBytes(line.Substring(8))));
   if(result.token=="pool")UpdatePool(result.entries);
   else if(result.token=="pick-"+poolSerial && poolKey!=null)ShowPoolGuide(result);
   else if(result.token=="guide-"+guidanceRequest){
    DrawEntries(guidanceBody,result,"",false,true);
   }else if(result.token==requestId.ToString()){
    bool restore=catalog==null && browseKey=="heroes" && result.entries.Length>0;
    catalog=result;DrawCatalog();
    if(restore)catalogView.ScrollToVerticalOffset(savedOffset);
   }
  }catch(Exception ex){Log("数据一览加载失败 · "+ex.Message);}
  return true;
 }
 void DrawCatalog(){
  DrawEntries(catalogBody,catalog,search.Text.Trim(),browseKey=="heroes",false);
 }
 void DrawEntries(StackPanel target,Catalog catalog,string q,bool heroes,bool guidance){
  var body=target.Children;body.Clear();body.Add(T(catalog.title+"    "+catalog.message,13,"FF7869"));
  if(guidance)body.Add(T("装备推荐",19));
  foreach(var build in catalog.builds??new Entry[0]){
   var line=new WrapPanel();line.Children.Add(Cell(build.name,86,"E3CBC6"));
   foreach(var item in build.entries){line.Children.Add(Tile(item.icon,guidance?42:30,item.name));line.Children.Add(T(item.name,12));}
   if(build.entries.Length==0)line.Children.Add(T("暂无推荐"));body.Add(Box(line));
  }
  if(guidance)body.Add(T("海克斯推荐",19));
  int count=0;
  foreach(var item in catalog.entries){
   if(q!="" && item.key!=q && item.name.IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
   count++;
   var line=new DockPanel();line.Children.Add(Tile(item.icon,38,item.name,heroes));
   var stats=Cell(item.info,heroes?275:340,"FFAAA0");DockPanel.SetDock(stats,Dock.Right);line.Children.Add(stats);
   line.Children.Add(Cell(item.name+"   #"+item.key,double.NaN,"F7F4E8"));
   if(heroes){
    var b=ActionButton("",()=>{previousQuery=search.Text;savedOffset=catalogView.VerticalOffset;Browse(item.key,false);search.Text="";});
    b.Content=line;b.Height=54;b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Margin=new Thickness(5,2,5,2);body.Add(b);
   }else{
    var col=new StackPanel();col.Children.Add(line);if(!String.IsNullOrEmpty(item.desc))col.Children.Add(T(item.desc,13,"B3C0D2"));body.Add(Box(col));
   }
  }
  if(count==0)body.Add(T(q==""?"暂无数据":"没有匹配的结果"));
 }

 Window poolWindow;
 readonly StackPanel poolList=new StackPanel(),poolDetail=new StackPanel();
 Entry[] poolRows=new Entry[0];
 string poolKey;
 int poolSerial;
 void PositionPool(IntPtr front,bool disabled){
  Bounds rect;
  if(disabled || poolRows.Length==0 || front!=FindWindow(null,"League of Legends") || !Target(front,out rect)){
   if(poolWindow!=null && poolWindow.IsVisible)poolWindow.Hide();return;
  }
  if(poolWindow==null){
   var scroll=new ScrollViewer{Content=poolList,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   poolWindow=new Window{Title="选人英雄池",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowActivated=false,ShowInTaskbar=false,Topmost=true,Background=B("10141F"),Content=scroll,Resources=Resources};
   poolWindow.SourceInitialized+=(o,e)=>{
    var handle=new System.Windows.Interop.WindowInteropHelper(poolWindow).Handle;
    SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x08000080);
   };
  }
  if(!poolWindow.IsVisible)poolWindow.Show();
  int width=Math.Max(305,Math.Min(390,(rect.right-rect.left)/4));
  SetWindowPos(new System.Windows.Interop.WindowInteropHelper(poolWindow).Handle,new IntPtr(-1),rect.right-width-6,rect.top+60,width,rect.bottom-rect.top-120,0x10);
 }
 void UpdatePool(Entry[] rows){
  poolRows=rows;
  if(!rows.Any(r=>r.key==poolKey)){poolKey=null;poolDetail.Children.Clear();}
  DrawPool();
 }
 void DrawPool(){
  poolList.Children.Clear();poolList.Children.Add(T("选人英雄池    ·    "+poolRows.Length+" 位",16,"FF8979"));
  foreach(var hero in poolRows){
   bool open=hero.key==poolKey;
   var header=new DockPanel();header.Children.Add(Tile(hero.icon,32,hero.name,true));
   var arrow=T(open?"▴":"▾",16,"FF8979");DockPanel.SetDock(arrow,Dock.Right);header.Children.Add(arrow);
   var text=new StackPanel();var name=T(hero.name,14);name.Margin=new Thickness(7,0,0,2);text.Children.Add(name);
   var stats=T(hero.info,12,"FFC2AF");stats.Margin=new Thickness(7,0,0,0);text.Children.Add(stats);header.Children.Add(text);
   var button=ActionButton("",()=>{
    poolKey=open?null:hero.key;poolSerial++;poolDetail.Children.Clear();
    if(!open){poolDetail.Children.Add(T("正在加载对局指导…"));Send("browse","pick-"+poolSerial,hero.key,"0");}
    DrawPool();
   });
   button.Content=header;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Height=58;button.Margin=new Thickness(4,2,4,2);
   poolList.Children.Add(button);
   if(open){button.BorderBrush=B("FF6351");poolList.Children.Add(poolDetail);button.BringIntoView();}
  }
 }
 void ShowPoolGuide(Catalog result){
  var body=poolDetail.Children;body.Clear();
  if(!String.IsNullOrEmpty(result.message))body.Add(T(result.message,12,"FFAA92"));
  foreach(var group in result.builds??new Entry[0]){
   var line=new WrapPanel();line.Children.Add(T(group.name,12));
   foreach(var item in group.entries)line.Children.Add(Tile(item.icon,27,item.name));
   if(group.entries.Length==0)line.Children.Add(T("暂无数据",12));body.Add(line);
  }
  body.Add(T("海克斯推荐",14,"FF8979"));
  if(result.entries.Length==0)body.Add(T("暂无推荐",12));
  foreach(var item in result.entries){
   var row=new DockPanel{ToolTip=item.desc};row.Children.Add(Tile(item.icon,29,item.name));
   row.Children.Add(T(item.name+Environment.NewLine+item.info,12));body.Add(row);
  }
 }
}
