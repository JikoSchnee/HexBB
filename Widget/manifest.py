from pathlib import Path
from PIL import Image,ImageDraw
import shutil
p=Path('App')
for f in [*Path('runtimes/win10-x64/native').glob('*'),*Path('lib/uap10.0').glob('*'),*Path('private').glob('*.winmd')]:shutil.copy(f,p)
(p/'Public').mkdir(exist_ok=True)
for n in (44,50,150):
 im=Image.new('RGBA',(n,n))
 ImageDraw.Draw(im).line([(n*x//10,n*y//10) for x,y in [(2,2),(2,8),(2,5),(8,5),(8,2),(8,8)]],'#64efca',max(2,n//9))
 im.save(p/f'L{n}.png')
im.save(p/'Public/Icon.png')
s=Path('readme.txt').read_text(encoding='utf-8-sig')
proxy='\n'.join(line for line in s[s.index('<Extension Category='):s.index('</Extensions>')].splitlines() if 'IXboxGameBarWidgetNotificationHost' not in line)
(p/'AppxManifest.xml').write_text('''<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10" xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10" xmlns:uap3="http://schemas.microsoft.com/appx/manifest/uap/windows10/3" IgnorableNamespaces="uap uap3">
<Identity Name="HexParty.Clock" Version="1.0.7.0" ProcessorArchitecture="x64" Publisher="CN=HexParty"/>
<Properties><DisplayName>HexParty</DisplayName><PublisherDisplayName>HexParty</PublisherDisplayName><Logo>L50.png</Logo></Properties>
<Dependencies><TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.19041.0" MaxVersionTested="10.0.26100.0"/><PackageDependency Name="Microsoft.VCLibs.140.00" MinVersion="14.0.0.0" Publisher="CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US"/></Dependencies>
<Resources><Resource Language="en-US"/></Resources>
<Applications><Application Id="App" Executable="HexPartyWidget.exe" EntryPoint="HexParty.App">
<uap:VisualElements DisplayName="HexParty" Description="HexParty Clock" BackgroundColor="#101C2D" Square44x44Logo="L44.png" Square150x150Logo="L150.png"><uap:SplashScreen Image="Splash.png"/></uap:VisualElements>
<Extensions><uap3:Extension Category="windows.appExtension"><uap3:AppExtension Name="microsoft.gameBarUIExtension" Id="Clock" DisplayName="HexParty" Description="HexParty Clock" PublicFolder="Public"><uap3:Properties>
<GameBarWidget Type="Standard"><HomeMenuVisible>true</HomeMenuVisible><PinningSupported>true</PinningSupported><Window><Size><Height>150</Height><Width>320</Width></Size></Window></GameBarWidget>
</uap3:Properties></uap3:AppExtension></uap3:Extension></Extensions></Application></Applications>
<Extensions>'''+proxy+'''<Extension Category="windows.activatableClass.inProcessServer"><InProcessServer><Path>Microsoft.Gaming.XboxGameBar.dll</Path><ActivatableClass ActivatableClassId="Microsoft.Gaming.XboxGameBar.XboxGameBarWidget" ThreadingModel="both"/></InProcessServer></Extension></Extensions></Package>''')





