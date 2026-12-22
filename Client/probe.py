import ctypes as c,time,uuid
from ctypes.wintypes import MSG
from PIL import Image,ImageDraw,ImageFont
P,I=c.c_void_p,c.c_int
ref=c.byref
u=c.windll.user32
u.SetProcessDPIAware()
u.CreateWindowExW.restype=P
def win(name,y,flags):
    h=P(u.CreateWindowExW(0x08000088|flags,'STATIC',name,0x80000201,24,y,230,40,None,None,None,None))
    assert h.value
    u.ShowWindow(h,4)
    return h
def guid(s):return c.create_string_buffer(uuid.UUID(s).bytes_le)
def check(hr):
    if hr<0:raise RuntimeError(hex(hr&0xffffffff))
def call(o,i,*args):
    addr=c.cast(o,c.POINTER(c.POINTER(P)))[0][i]
    check(c.WINFUNCTYPE(I,P,*[I if isinstance(a,int) else P for a in args])(addr)(o,*args))
def obj(o,i,*args):
    x=P();call(o,i,*args,ref(x));return x
dev,ctx=P(),P()
check(c.windll.d3d11.D3D11CreateDevice(None,1,None,32,None,0,7,ref(dev),None,ref(ctx)))
dx=obj(dev,0,guid('54ec77fa-1377-44e6-8c32-88fd5f44c84c'))
adapter=obj(dx,7)
factory=obj(adapter,6,guid('50c83a1c-e072-4c48-87b0-3630fa36a6d0'))
desc=(I*12)(230,40,87,0,1,0,32,2,0,3,1,0)
swap=obj(factory,24,dev,desc,None)
comp=P()
check(c.windll.dcomp.DCompositionCreateDevice(dx,guid('c37ea93a-e7aa-450d-b16f-9746cb0407f3'),ref(comp)))
b=win('B   DirectComposition',234,0x200000)
target=obj(comp,6,b,1)
visual=obj(comp,7)
call(visual,15,swap)
call(target,3,visual)
im=Image.new('RGBA',(230,40),'#3455de')
ImageDraw.Draw(im).text((12,9),'B   DirectComposition',font=ImageFont.truetype('arialbd.ttf',18))
buf=obj(swap,9,0,guid('6f15aaf2-d208-4e89-9ab4-489535d34f9c'))
call(ctx,48,buf,0,None,c.create_string_buffer(im.tobytes('raw','BGRA')),920,0)
call(swap,8,1,0)
call(comp,3)
a=win('A   Win32',182,0)
m=MSG()
start=time.monotonic()
while time.monotonic()-start<300:
    while u.PeekMessageW(ref(m),None,0,0,1):u.DispatchMessageW(ref(m))
    if not u.IsWindow(a) or not u.IsWindow(b):break
    for h in (a,b):u.SetWindowPos(h,-1,0,0,0,0,0x13)
    time.sleep(.35)
