using System;
using System.Net;
using System.Threading.Tasks;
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
 static string ErrorText(Exception e){
  var text=e.Message;
  for(var inner=e.InnerException;inner!=null;inner=inner.InnerException)if(!string.IsNullOrWhiteSpace(inner.Message))text=inner.Message;
  if(text.IndexOf("rate limit",StringComparison.OrdinalIgnoreCase)>=0)return "GitHub 匿名接口请求次数已达上限，请稍后重试或前往发布页下载新版";
  return text;
 }
 static string DisplayVersion(string version){
  Version v;
  if(Version.TryParse(version,out v)&&v.Major==0&&v.Minor==0&&v.Build>0)return "0.0."+(v.Build-1);
  return version;
 }
 async Task RetryUpdate(string label,Func<Task> request){
  for(int attempt=1;;attempt++){
   updateState.Text=label+"（"+attempt+"/3）…";
   try{await request();return;}
   catch(Exception e){
    var reason=ErrorText(e);
    if(attempt>=3 || reason.Contains("次数已达上限"))throw;
    Log(label+"失败，稍后重试 · "+reason);
   }
   await Task.Delay(attempt*1000);
  }
 }
 async void CheckUpdate(bool manual){
  if(updating)return;
  updating=true;RefreshButtons();
  try{
   available=null;
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   string source=ResourceText("update.config");
   string repo=source.Replace("/releases/latest/download/","").TrimEnd('/');
   string feed=repo+"/releases/latest/download/";
   for(int route=0;route<2;route++){
    string label=route==0?"检查更新清单":"检查 GitHub 匿名 API";
    try{
     updater=route==0?new UpdateManager(new SimpleWebSource(feed)):new UpdateManager(new GithubSource(repo,null,false));
     if(!updater.IsInstalled){updateState.Text="请先安装 GitHub 发布页的 Setup.exe，安装后即可使用应用内更新。";return;}
     await RetryUpdate(label,async ()=>{available=await updater.CheckForUpdatesAsync();});
     break;
    }catch(Exception e){
     if(route==1)throw;
     Log("更新清单不可用，切换到 GitHub 匿名 API · "+ErrorText(e));
    }
   }
   updateState.Text=available==null?"当前已是最新版本":"发现新版本 "+DisplayVersion(available.TargetFullRelease.Version.ToString());
   releaseNotes.Text=available==null?"":available.TargetFullRelease.NotesMarkdown;
   if(manual || available!=null)Log(updateState.Text);
  }catch(Exception e){updateState.Text="检查更新失败，请稍后重试 · "+ErrorText(e);Log(updateState.Text);}
  finally{updating=false;RefreshButtons();}
 }
 void RefreshButtons(){if(install!=null){install.IsEnabled=!updating&&available!=null;check.IsEnabled=!updating;}}
 async void InstallRelease(){
  if(updating||available==null)return;
  if(gameLabel.Text.Contains("已连接")){updateState.Text="对局结束后再更新，避免中断游戏浮窗。";return;}
  updating=true;RefreshButtons();progress.Value=0;updateState.Text="正在下载…";
  try{
   await RetryUpdate("下载更新",()=>updater.DownloadUpdatesAsync(available,n=>Dispatcher.BeginInvoke(new Action(()=>{
    if(updating){progress.Value=n;updateState.Text="正在下载  "+n+"%";}
   }))));
   if(gameLabel.Text.Contains("已连接")){updateState.Text="已下载，结束对局后再点击安装。";return;}
   updateState.Text="正在安装，助手将自动重启…";
   if(p!=null&&!p.HasExited){p.StandardInput.Close();await System.Threading.Tasks.Task.Run(()=>p.WaitForExit(8000));if(!p.HasExited)throw new InvalidOperationException("后台仍在运行，请稍后重试");}
   updater.ApplyUpdatesAndRestart(available.TargetFullRelease);
  }catch(Exception e){updateState.Text="更新失败 · "+ErrorText(e);Log(updateState.Text);}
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
