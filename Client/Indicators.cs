using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.IO;
using System.Linq;
partial class Party {
 static string ResourceText(string name){using(var r=new StreamReader(typeof(Party).Assembly.GetManifestResourceStream(name)))return r.ReadToEnd().Trim();}
 static readonly string Release=ResourceText("version.txt");
 static readonly Geometry[] frames=ResourceText("icons.frames").Split('\n').Select(s=>{var g=Geometry.Parse(s);g.Freeze();return g;}).ToArray();
 readonly System.Windows.Shapes.Path[] glyphs=new System.Windows.Shapes.Path[2];
 readonly int[] symbols=new int[2];
 int frame;
 void SetIcon(TextBlock label,string state){
  int i=label==loginLabel?0:1;
  symbols[i]=state=="已连接"?0:state=="连接中"?1:state=="等待进入游戏"?2:state=="未连接"?3:4;
  glyphs[i].Stroke=label.Foreground;glyphs[i].ToolTip=label.Text;
  glyphs[i].Data=frames[31*symbols[i]+frame];
 }
 void AddIndicators(DockPanel footer){
  var version=ActionButton("",Updates);version.Background=Brushes.Transparent;version.BorderBrush=Brushes.Transparent;version.Height=double.NaN;version.MinHeight=26;version.VerticalAlignment=VerticalAlignment.Center;version.Margin=new Thickness(2);version.ToolTip="版本与更新";
  var versionLabel=new StackPanel{Orientation=Orientation.Horizontal};
  versionLabel.Children.Add(new System.Windows.Shapes.Path{
   Width=16,Height=16,Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0),Fill=B("F7F4E8"),
   Data=Geometry.Parse("M12 0C5.37 0 0 5.37 0 12c0 5.3 3.44 9.8 8.21 11.39.6.11.82-.26.82-.58v-2.23c-3.34.73-4.04-1.42-4.04-1.42-.55-1.39-1.34-1.76-1.34-1.76-1.09-.75.08-.73.08-.73 1.2.09 1.84 1.24 1.84 1.24 1.07 1.84 2.81 1.31 3.5 1 .11-.78.42-1.31.76-1.61-2.67-.3-5.47-1.33-5.47-5.93 0-1.31.47-2.38 1.24-3.22-.12-.3-.54-1.52.12-3.18 0 0 1.01-.32 3.3 1.23a11.5 11.5 0 0 1 6 0c2.29-1.55 3.3-1.23 3.3-1.23.66 1.66.24 2.88.12 3.18.77.84 1.24 1.91 1.24 3.22 0 4.61-2.81 5.62-5.48 5.92.43.37.81 1.1.81 2.22v3.29c0 .32.22.7.83.58C20.57 21.79 24 17.3 24 12 24 5.37 18.63 0 12 0Z")
  });
  versionLabel.Children.Add(new TextBlock{Text=Release,VerticalAlignment=VerticalAlignment.Center});
  version.Content=versionLabel;System.Windows.Automation.AutomationProperties.SetName(version,Release);footer.Children.Add(version);
  var strip=new StackPanel{Orientation=Orientation.Horizontal,Background=Brushes.Transparent};footer.Children.Add(strip);
  int i=0;
  foreach(var label in new[]{loginLabel,gameLabel}){
   var icon=new System.Windows.Shapes.Path{Width=24,Height=24,StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,RenderTransform=new ScaleTransform(.73,.73),RenderTransformOrigin=new Point(.5,.5),Margin=new Thickness(4,0,4,0),VerticalAlignment=VerticalAlignment.Center};
   glyphs[i++]=icon;strip.Children.Add(icon);label.Margin=new Thickness(0);label.Width=0;label.TextWrapping=TextWrapping.NoWrap;label.VerticalAlignment=VerticalAlignment.Center;strip.Children.Add(label);
  }
  int goal=0;
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
  timer.Tick+=(s,e)=>{
   frame+=Math.Sign(goal-frame);
   for(int j=0;j<2;j++)glyphs[j].Data=frames[31*symbols[j]+frame];
   double progress=Math.Min(1,frame/12.0);
   loginLabel.Width=gameLabel.Width=168*progress*(2-progress);
   if(frame==goal)timer.Stop();
  };
  Action<bool> expand=on=>{
   goal=on?30:0;
   if(!SystemParameters.ClientAreaAnimation)frame=goal;
   timer.Start();
  };
  strip.MouseEnter+=(s,e)=>expand(true);strip.MouseLeave+=(s,e)=>expand(false);

 }
}
