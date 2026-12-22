#include <windows.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Storage.h>
#include <winrt/Windows.ApplicationModel.Activation.h>
#include <winrt/Windows.UI.Core.h>
#include <winrt/Windows.UI.Xaml.h>
#include <winrt/Windows.UI.Xaml.Controls.h>
#include <winrt/Windows.UI.Xaml.Media.h>
#include <winrt/Microsoft.Gaming.XboxGameBar.h>
using namespace winrt;
using namespace Windows::UI::Xaml;
using namespace Windows::ApplicationModel::Activation;
using namespace Microsoft::Gaming::XboxGameBar;
struct App:ApplicationT<App>{
 XboxGameBarWidget widget{nullptr};
 DispatcherTimer timer{nullptr};
 void log(wchar_t const* text){
  auto path=Windows::Storage::ApplicationData::Current().LocalFolder().Path()+L"\\clock.log";
  FILE* fp=nullptr;
  if(!_wfopen_s(&fp,path.c_str(),L"a")){fwprintf(fp,L"%ls\n",text);fclose(fp);}
 }
 void OnLaunched(LaunchActivatedEventArgs const&){log(L"desktop");show(nullptr);}
 void OnActivated(IActivatedEventArgs const& args){
  log(L"activated");
  show(args.try_as<XboxGameBarWidgetActivatedEventArgs>());
 }
 void show(XboxGameBarWidgetActivatedEventArgs const& a){
  auto w=Window::Current();
  Controls::Frame f;
  w.Content(f);
  if(a)try{widget=XboxGameBarWidget(a,w.CoreWindow(),f);log(L"widget created");}
  catch(hresult_error const& e){log(e.message().c_str());}
  Controls::TextBlock label;
  label.Foreground(Media::SolidColorBrush({255,100,240,198}));
  label.FontSize(21);
  label.HorizontalAlignment(HorizontalAlignment::Center);
  label.VerticalAlignment(VerticalAlignment::Center);
  f.Background(Media::SolidColorBrush({255,13,27,44}));
  Controls::Page page;
  page.Content(label);
  f.Content(page);
  label.Loaded([this](auto&&,auto&&){log(L"clock loaded");});
  auto refresh=[label](){
   SYSTEMTIME t;GetLocalTime(&t);
   wchar_t s[64];swprintf_s(s,L"HexParty    /    %02d:%02d:%02d",t.wHour,t.wMinute,t.wSecond);
   label.Text(s);
  };
  refresh();
  timer=DispatcherTimer();
  timer.Interval(std::chrono::seconds(1));
  timer.Tick([refresh](auto&&,auto&&){refresh();});
  timer.Start();w.Activate();
 }
};
int WINAPI wWinMain(HINSTANCE,HINSTANCE,PWSTR,int){
 init_apartment(apartment_type::single_threaded);
 Application::Start([](auto&&){make<App>();});return 0;
}

