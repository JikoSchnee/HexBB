import ctypes, tkinter as tk
from pathlib import Path
from PIL import Image,ImageTk,ImageDraw,ImageFont
def augment_scene(reverse):
    im=Image.new('RGB',(1280,720),'#081521');d=ImageDraw.Draw(im)
    font=ImageFont.truetype('msyh.ttc',26)
    d.text((640,104),'模拟 · 蒙多医生   /   选择海克斯',font=font,fill='#edd8ac',anchor='mm')
    names=['坦克引擎','歌利亚巨人','重量级打击手']
    if reverse:names.append(names.pop(0))
    for x,name in zip([300,640,980],names):
        d.rounded_rectangle((x-142,180,x+142,550),20,fill='#10283a',outline='#bd9e65',width=2)
        d.regular_polygon((x,278,51),6,outline='#cbb072',width=3)
        d.text((x,405),name,font=font,fill='white',anchor='mm')
    return im
ctypes.windll.user32.SetProcessDPIAware()
r=tk.Tk();r.title('HexParty - Select Simulator');r.resizable(False,False)
photos=[Image.open(Path(__file__).with_name(f+'.png')) for f in ('f373a631','f83d884d','7b4115ae')]
canvas=tk.Label(r,borderwidth=0,highlightthickness=0);canvas.pack()
menu=tk.Menu(r);r.config(menu=menu)
scene=0;width=1280
def show(i,w):
    global scene,width
    scene,width=i,w
    if i==5:
        r.title('HexParty - Tab Simulator')
        source=Image.open(Path(__file__).with_name('Tab-game.png')).crop((9,38,1449,938))
        # Cover the retired HUD baked into the original capture, only in preview.
        band=Image.new('RGB',(570,2))
        for row,y in enumerate((32,76)):
            band.paste(source.crop((435,y,1005,y+1)),(0,row))
        source.paste(band.resize((570,43),Image.Resampling.BILINEAR),(435,33))
        h=round(w*source.height/source.width)
    else:
        h=round(w*9/16)
        r.title('HexParty - Augment Simulator' if i>=3 else 'HexParty - Select Simulator')
        source=augment_scene(i==4) if i>=3 else photos[i]
    canvas.photo=ImageTk.PhotoImage(source.resize((w,h),Image.Resampling.LANCZOS))
    canvas.config(image=canvas.photo)
    r.geometry(f'{w}x{h}+{max(0,(r.winfo_screenwidth()-w)//2)}+{max(0,(r.winfo_screenheight()-h)//2-32)}')
    menu.entryconfigure(6,label=f'头像 {round(w*25/648)} px')
for i,label in enumerate(['双候选','单候选','卡片选将']):
    menu.add_command(label=label,command=lambda i=i:show(i,width))
    r.bind(str(i+1),lambda e,i=i:show(i,width))
for w in (960,1280,1920):menu.add_command(label=str(w),command=lambda w=w:show(scene,w))
menu.add_command(label='头像',state='disabled')
for i,label in [(3,'海克斯'),(4,'海克斯换位'),(5,'Tab 计分板')]:
    menu.add_command(label=label,command=lambda i=i:show(i,width))
    r.bind(str(i+1),lambda e,i=i:show(i,width))
r.bind('<Tab>',lambda e:show(5,width))
show(5,width);r.after(300,r.focus_force);r.mainloop()
