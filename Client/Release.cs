using System;
using System.Windows;
using System.Windows.Controls;
using Velopack;
using Velopack.Sources;
partial class Party {
 UpdateManager updater;
 UpdateInfo available;
 bool updating;
 readonly TextBlock updateState=T("准备检查版本"),releaseNotes=T("");
 readonly ProgressBar progress=new ProgressBar{Minimum=0,Maximum=100,Height=6,Margin=new Thickness(6),Foreground=B("FF6351")};
 Button install,check;
 static string DisplayVersion(string version){
  Version v;
  if(Version.TryParse(version,out v)&&v.Major==0&&v.Minor==0&&v.Build>0)return "0.0."+(v.Build-1);
  return version;
 }
 async void CheckUpdate(bool manual){
  if(updating)return;
  updating=true;RefreshButtons();
  try{
   if(updater==null)updater=new UpdateManager(new GithubSource(ResourceText("update.config"),null,false));
   if(!updater.IsInstalled){updateState.Text="请先安装 GitHub 发布页的 Setup.exe，安装后即可使用应用内更新。";return;}
   updateState.Text="正在检查 GitHub 正式版…";
   available=await updater.CheckForUpdatesAsync();
   updateState.Text=available==null?"当前已是最新版本":"发现新版本 "+DisplayVersion(available.TargetFullRelease.Version.ToString());
   releaseNotes.Text=available==null?"":available.TargetFullRelease.NotesMarkdown;
   if(manual || available!=null)Log(updateState.Text);
  }catch(Exception e){updateState.Text="检查更新失败，请稍后重试 · "+e.Message;Log(updateState.Text);}
  finally{updating=false;RefreshButtons();}
 }
 void RefreshButtons(){if(install!=null){install.IsEnabled=!updating&&available!=null;check.IsEnabled=!updating;}}
 async void InstallRelease(){
  if(updating||available==null)return;
  if(gameLabel.Text.Contains("已连接")){updateState.Text="对局结束后再更新，避免中断游戏浮窗。";return;}
  updating=true;RefreshButtons();progress.Value=0;updateState.Text="正在下载…";
  try{
   await updater.DownloadUpdatesAsync(available,n=>Dispatcher.BeginInvoke(new Action(()=>{
    if(updating){progress.Value=n;updateState.Text="正在下载  "+n+"%";}
   })));
   if(gameLabel.Text.Contains("已连接")){updateState.Text="已下载，结束对局后再点击安装。";return;}
   updateState.Text="正在安装，助手将自动重启…";
   if(p!=null&&!p.HasExited){p.StandardInput.Close();await System.Threading.Tasks.Task.Run(()=>p.WaitForExit(8000));if(!p.HasExited)throw new InvalidOperationException("后台仍在运行，请稍后重试");}
   updater.ApplyUpdatesAndRestart(available.TargetFullRelease);
  }catch(Exception e){updateState.Text="更新失败 · "+e.Message;Log(updateState.Text);}
  finally{updating=false;RefreshButtons();}
 }
 void Updates(){
  var body=new StackPanel{Margin=new Thickness(20)};
  var dialog=new Window{Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title="HexBB · 版本与更新",Width=470,Height=420,Background=B("10141F"),Content=body};
  body.Children.Add(T("海斗宝宝助手    "+Release,20));body.Children.Add(updateState);body.Children.Add(progress);
  var scroll=new ScrollViewer{Content=releaseNotes,Height=100,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};body.Children.Add(scroll);
  check=ActionButton("检查更新",()=>CheckUpdate(true));install=ActionButton("下载并更新 · 完成后自动重启",InstallRelease);
  body.Children.Add(check);body.Children.Add(install);RefreshButtons();
  dialog.Closed+=(s,e)=>{scroll.Content=null;body.Children.Clear();};dialog.ShowDialog();
 }
}
