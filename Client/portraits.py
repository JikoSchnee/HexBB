import ctypes, json, psutil, urllib.request
from ctypes.wintypes import RECT
from functools import lru_cache
from concurrent.futures import ThreadPoolExecutor
import cv2
import numpy as np
from PIL import ImageGrab

BASE='https://game.gtimg.cn/images/lol/act/img/'
@lru_cache(None)
def aliases():
    with urllib.request.urlopen(BASE+'js/heroList/hero_list.js',timeout=4) as r:
        return {str(i['heroId']):i['alias'] for i in json.load(r)['hero']}

@lru_cache(200)
def icon(key):
    with urllib.request.urlopen(BASE+'champion/'+aliases()[key]+'.png',timeout=4) as r:
        return cv2.imdecode(np.frombuffer(r.read(),np.uint8),0)

@lru_cache(1)
def library():
    from pathlib import Path
    with np.load(Path(__file__).with_name('faces.npz')) as db:return dict(db)

@lru_cache(1)
def reader():
    from rapidocr_onnxruntime import RapidOCR
    import data
    titles={v['title']:k for k,v in data.read()['heroes'].items() if v.get('title')}
    engine=RapidOCR(intra_op_num_threads=2,inter_op_num_threads=1)
    engine.text_det.limit_type='max'
    engine.width_height_ratio=100
    return engine,titles

@lru_cache(1)
def templates():
    bank=library()
    matrix=np.array([cv2.resize(v,(25,25),interpolation=cv2.INTER_AREA).flatten() for v in bank.values()],np.float32)
    matrix-=matrix.mean(axis=1,keepdims=True)
    return list(bank),matrix/np.maximum(1,np.linalg.norm(matrix,axis=1,keepdims=True))

def bench(gray):
    hits=[]
    keys,bank=templates()
    small=cv2.resize(gray,(648,365),interpolation=cv2.INTER_AREA)
    for slot in range(10):
        x=round(190+slot*29.75)
        patch=small[5:30,x-12:x+13].flatten().astype(np.float32)
        if patch.std()<14:continue
        patch-=patch.mean()
        scores=bank@(patch/np.linalg.norm(patch))
        second,first=np.argsort(scores)[-2:]
        if scores[first]>.69 and scores[first]-scores[second]>.09:
            hits.append((round(x*10000/648),1050,keys[first]))
    return hits

def titles_in_frame(gray):
    hits=[]
    ocr,titles=reader()
    strip=cv2.resize(gray,(1664,936))[530:580,350:1314]
    rows=ocr(cv2.cvtColor(strip,cv2.COLOR_GRAY2BGR),use_cls=False)[0] or []
    for box,title,score in rows:
        key=titles.get(title.strip())
        if key and score>.85:
            x=350+sum(pt[0] for pt in box)/4
            hits.append((round(x*10000/1664),6350,key))
    side=cv2.resize(gray,(2560,1440))[270:1230,235:580]
    for box,title,score in ocr(cv2.cvtColor(side,cv2.COLOR_GRAY2BGR),use_cls=False)[0] or []:
        key=titles.get(title.strip())
        if key and score>.9 and box[0][0]<45:
            y=270+sum(pt[1] for pt in box)/4
            hits.append((655,round(y*10000/1440)+590,key))
    return hits

def capture_client():
    u=ctypes.windll.user32
    hwnd=u.GetForegroundWindow();pid=ctypes.c_ulong()
    u.GetWindowThreadProcessId(hwnd,ctypes.byref(pid))
    if not pid.value:return ''
    if hwnd not in (u.FindWindowW(None,'HexParty - Select Simulator'),u.FindWindowW(None,'HexParty - Augment Simulator')) and psutil.Process(pid.value).name().lower()!='leagueclientux.exe':return ''
    u.SetThreadDpiAwarenessContext(ctypes.c_void_p(-4));r=RECT()
    if hwnd!=u.GetForegroundWindow() or not u.GetClientRect(hwnd,ctypes.byref(r)) or r.bottom<300:return ''
    u.MapWindowPoints(hwnd,0,ctypes.byref(r),2)
    frame=ImageGrab.grab((r.left,r.top,r.right,r.bottom),all_screens=True).convert('L')
    if hwnd!=u.GetForegroundWindow():return ''
    return np.asarray(frame)

@lru_cache(1)
def hero_labels(rows):
    import data
    grades=data.cluster(rows,('低等英雄','普通英雄','高等英雄'))
    ranks={}
    for i,(_,rate) in enumerate(sorted(rows,key=lambda item:-item[1]),1):
        ranks.setdefault(rate,i)
    return {k:f"{grades.get(k,'未评级')}\n{rate:.2%}\n{ranks[rate]}/{len(rows)}" for k,rate in rows}

def format_marks(hits,board):
    labels=hero_labels(tuple((k,v[1]) for k,v in board.items() if v[1] is not None))
    marks=[f'{x},{y},{labels[k]}' for x,y,k in hits if k in labels]
    return ';'.join(marks)
