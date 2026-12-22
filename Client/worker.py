import sys,json,asyncio,base64,uuid,os,ctypes,psutil,aiohttp,data,lcu
from aiortc import RTCPeerConnection,RTCSessionDescription,RTCConfiguration,RTCIceServer
from urllib.parse import urlparse
def out(k,v):
    print(k+'\t'+str(v).replace('\t',' ').replace('\n','\\n'),flush=True)
d=data.read()
query=''
async def refresh(k,force=False):
    try:
        jobs=[asyncio.to_thread(data.sync,k,force)]
        if k!='board':jobs.append(asyncio.to_thread(data.update_rates,k,force))
        results=await asyncio.gather(*jobs,return_exceptions=True)
        for result in results:
            if isinstance(result,Exception):out('status','腾讯更新失败，保留缓存 · '+str(result))
        if k=='36':out('simGuide',data.panel(d,k))
        if k==active:out('guide',data.panel(d,k))
        if k=='board' and active:show_hero(active)
        out('list',data.search(d,query))
    except Exception as e:out('status','腾讯更新失败，保留缓存 · '+str(e))
opts=dict(scan=False,voice=False,shareHero=True,sharePicks=True,shareTime=True,shareVote=True,shareLucky=True)
vote='未知'
people={}
cards=''
active=None
headline=''
def show_hero(hero):
    global headline,active
    active=hero
    out('guide',data.panel(d,hero) if hero else '')
    headline=''
    if hero:
        name=d['heroes'][hero]['name']
        board=data.cached('board')
        entry=board.get('rows',{}).get(hero)
        if entry:
            rank,win,pick=entry
            headline=f"{name}    腾讯国服 #{rank}    胜率 {win:.2%}    登场率 {pick:.2%}    ·    {board['date']}"
        else:headline=name+'    腾讯国服数据暂不可用'
    draw()
def compact(items):
    return ';'.join(f'{x},{y},{detail}' for x,y,detail in items)

import team
match=team.Match()
notice=''
speaker=None
def speak(text,option="teamvoice"):
    global speaker
    if not opts.get(option,False):return
    try:
        import comtypes.client
        if speaker is None:speaker=comtypes.client.CreateObject('SAPI.SpVoice',dynamic=True)
        speaker.Speak(text,17)
    except Exception as exc:out('error',exc)

def draw():
    out('hud',headline);out('notice',notice)
    out('labels',compact(cards))
async def room(session,url,code,nick,profile=lambda:None):
    global notice
    nick=''.join(c for c in nick if c.isprintable() and c!=chr(92))[:16] or '玩家'
    creating=not code
    failure='房间连接已断开'
    icons={}
    order=[]
    mine='local'
    previous=None
    pcs={};channels=[]
    async def peer(ws,key,offer=None):
        ice=[RTCIceServer(os.getenv('STUN','stun:stun.l.google.com:19302'))] if os.getenv('STUN','1') else []
        if os.getenv('TURN'):ice.append(RTCIceServer(os.environ['TURN'],os.getenv('TURN_USER'),os.getenv('TURN_PASSWORD')))
        pc=pcs[key]=RTCPeerConnection(RTCConfiguration(ice))
        @pc.on('datachannel')
        def bind(ch):
            channels.append(ch)
            @ch.on('message')
            def receive(msg):
                if isinstance(msg,str) and msg.startswith('avatar:'):
                    value=msg[7:]
                    if value.isascii() and value.isdigit() and len(value)<=7:icons[key]=int(value)
                    return
                row=team.decode(msg,d)
                if row:people[key]=row
            @ch.on('close')
            def close():people.pop(key,None)
        if not offer and not os.getenv('TURN'):
            async def report():
                for _ in range(30):
                    await asyncio.sleep(1)
                    if key not in pcs or ws.closed:return
                    if pc.connectionState in ('connected','failed'):break
                result='connected' if pc.connectionState=='connected' else 'failed'
                await ws.send_json(dict(to=key,type=result))
            tasks.append(asyncio.create_task(report()))
        if offer:await pc.setRemoteDescription(offer)
        else:bind(pc.createDataChannel('state'))
        await pc.setLocalDescription(await pc.createAnswer() if offer else await pc.createOffer())
        await ws.send_json(dict(to=key,type=pc.localDescription.type,sdp=pc.localDescription.sdp))
    tasks=[]
    try:
        out('room','正在连接…')
        async with session.post(url+'/ticket',json={'code':code},allow_redirects=False) as response:
            response.raise_for_status()
            ticket=await response.json()
        code=ticket['code']
        if code=='000000':raise ValueError('无效房间号，请重试')
        headers={'Authorization':'Bearer '+ticket['token']}
        async with session.ws_connect(url+'/ws/rooms?roster=1',headers=headers) as ws:
            first=await ws.receive_json(timeout=12)
            order=first['peers']+[mine]
            out('created' if creating else 'joined',code)
            for k in first['peers']:tasks.append(asyncio.create_task(peer(ws,k)))
            async def signal():
                nonlocal order,mine
                async for m in ws:
                    x=m.json()
                    if 'members' in x:
                        order,mine=x['members'],x['selfId']
                    elif 'left' in x:
                        key=x['left']
                        if key in order:order.remove(key)
                        old=pcs.pop(key,None)
                        if old:await old.close()
                    elif 'peers' in x:
                        for k in x['peers']:tasks.append(asyncio.create_task(peer(ws,k)))
                    else:
                        desc=RTCSessionDescription(x['sdp'],x['type'])
                        if desc.type=='offer':
                            if x['src'] not in order:order.append(x['src'])
                            tasks.append(asyncio.create_task(peer(ws,x['src'],desc)))
                        else:await pcs[x['src']].setRemoteDescription(desc)
            t=asyncio.create_task(signal());tasks.append(t)
            requested=set()
            refresh_id=0
            while not t.done():
                if asyncio.get_running_loop().time()>=refresh_id:
                    identity=await player_id(session)
                    refresh_id=asyncio.get_running_loop().time()+5
                local=match.state(identity or nick,active,opts)
                state=json.dumps(local,ensure_ascii=False)
                for ch in channels:
                    if ch.readyState=='open':
                        ch.send(state)
                        icon=(profile() or {}).get('profileIconId')
                        if icon is not None:ch.send('avatar:'+str(icon))
                icons[mine]=(profile() or {}).get('profileIconId')
                members=[]
                for key in order:
                    own=key==mine
                    pc=pcs.get(key)
                    failed=pc and pc.connectionState in ('closed','failed','disconnected')
                    name=local[0] if own else people.get(key,['等待队友连接'])[0]
                    status='连接异常' if failed else '已连接' if own or key in people else '连接中'
                    members.append(dict(name=name,icon=icons.get(key),own=own,state=status))
                if members!=previous:
                    out('members',json.dumps(members,ensure_ascii=False))
                    previous=members
                peers=[people.get(k,['连接中']) for k,pc in pcs.items() if pc.connectionState not in ('closed','failed','disconnected')]
                for row in peers:
                    if len(row)==8 and row[5] and row[1] and row[1] not in requested:
                        requested.add(row[1])
                        asyncio.create_task(refresh(row[1]))
                board,notice,tab,lines=match.render(local,peers,d)
                out('room',board);out('team',tab);draw()
                for line in lines:speak(line)
                await asyncio.sleep(.5)
            await t
    except asyncio.CancelledError:
        failure='已离开房间'
        raise
    except aiohttp.ClientResponseError as e:
        failure={403:'房间码错误或已失效',409:'房间已满',429:'操作过快，请稍后再试'}.get(e.status,'信令服务返回 '+str(e.status))
    except Exception as e:failure='连接失败 · '+str(e)
    finally:
        for t in tasks:t.cancel()
        await asyncio.gather(*tasks,return_exceptions=True)
        await asyncio.gather(*(pc.close() for pc in pcs.values()))
        people.clear();notice='';out('team','');draw();out('roomEnd',failure)
ocr=None
def compare(hero,rows,w,h):
    import re
    def clean(x):return re.sub(r'[\W_]+','',x).lower()
    names={clean(v['name']):k for k,v in d['augments'].items()}
    hits=[]
    for box,text,score in rows:
        key=names.get(clean(text))
        if not key or score<.78:continue
        x=sum(p[0] for p in box)/4
        y=sum(p[1] for p in box)/4
        if .08*w<x<.92*w:hits.append((x,y,key))
    for _,y,_ in hits:
        group=sorted(t for t in hits if abs(t[1]-y)<h*.045)
        if len(group) not in (3,4) or len(set(t[2] for t in group))!=len(group):continue
        if any(b[0]-a[0]<w*.10 for a,b in zip(group,group[1:])):continue
        return describe(hero,group,w,h)
    return []

def describe(hero,group,w,h):
    order=data.cached(hero).get('rows',{})
    stats=data.cached('rates:'+hero).get('stats',{})
    rates=[stats[key]['rate'] for _,_,key in group if key in stats and stats[key]['games']>=100]
    parts=[]
    for _,_,key in group:
        name=d['augments'][key]['name']
        v=stats.get(key)
        best=len(rates)>1 and v and v['games']>=100 and v['rate']==max(rates)
        parts.append(('★ ' if best else '')+name+'\n'+(data.summary(v) if v else data.recommend(order,key)))
    return [(round(x*10000/w),round((cy+int(.20*h))*10000/h),s) for (x,cy,_),s in zip(group,parts)]

_slots={}
def read_cards(engine,frame,hero,previous):
    import cv2,re
    h,w=frame.shape[:2];start=int(.20*h)
    channel='portraits' if engine is not ocr else 'labels'
    cache=_slots.get(channel)
    def crop(x,y,r):return frame[y-h//43:y+h//43,x-r:x+r]
    if previous and cache and cache[0]==(hero,w,h):
        slots=cache[1];dirty=[]
        for slot in slots:
            x,y,r,ref,key=slot
            if not key or cv2.matchTemplate(crop(x,y,r),ref,cv2.TM_CCOEFF_NORMED)[0,0]<.94:
                slot[4]=None;dirty.append(slot)
        def current():return describe(hero,[(x,y-start,k) for x,y,_,_,k in slots if k],w,h)
        if dirty:
            out(channel,compact(current()))
            def clean(t):return re.sub(r'[^一-龥a-zA-Z0-9]','',t).lower()
            names={clean(v['name']):k for k,v in d['augments'].items()}
            for slot in dirty:
                x,y,r=slot[:3];patch=crop(x,y,r)
                for box,text,score in engine(patch,use_cls=False)[0] or []:
                    key=names.get(clean(text))
                    if key and score>=.78:
                        slot[3:]=[patch.copy(),key];break
        return current(),[]
    rows=engine(frame[start:int(.84*h)],use_cls=False)[0] or []
    hits=compare(hero,rows,w,h)
    if hits:
        radius=int(min(b[0]-a[0] for a,b in zip(hits,hits[1:]))*w/10000*.45)
        slots=[]
        for px,py,detail in hits:
            x,y=round(px*w/10000),round(py*h/10000)
            name=detail.removeprefix('★ ').splitlines()[0].split(' 国服#')[0]
            key=next(k for k,v in d['augments'].items() if v['name']==name)
            r=min(radius,x,w-x)
            slots.append([x,y,r,crop(x,y,r).copy(),key])
        _slots[channel]=((hero,w,h),slots)
    return hits,rows

def capture(hero):
    global ocr
    from ctypes.wintypes import RECT
    user=ctypes.windll.user32;pid=ctypes.c_ulong()
    hwnd=user.GetForegroundWindow()
    user.GetWindowThreadProcessId(hwnd,ctypes.byref(pid))
    if psutil.Process(pid.value).name().lower()!='league of legends.exe':return '','未知'
    if ocr is None:
        from rapidocr_onnxruntime import RapidOCR
        ocr=RapidOCR(intra_op_num_threads=2,inter_op_num_threads=1)
        ocr.text_det.limit_type='max'
        ocr.width_height_ratio=100
    import numpy as np
    from PIL import ImageGrab
    user.SetThreadDpiAwarenessContext(ctypes.c_void_p(-4))
    rect=RECT()
    if hwnd!=user.GetForegroundWindow() or not user.GetClientRect(hwnd,ctypes.byref(rect)):return '','未知'
    user.MapWindowPoints(hwnd,0,ctypes.byref(rect),2)
    if rect.right-rect.left<400:return '','未知'
    frame=np.asarray(ImageGrab.grab((rect.left,rect.top,rect.right,rect.bottom),all_screens=True))[:,:,::-1].copy()
    h,w=frame.shape[:2]
    hits,rows=read_cards(ocr,frame,hero,cards)
    state='未知'
    for box,text,score in rows:
        if score<.88:continue
        if box[0][0]>.65*w:
            if text in ('你已同意投降','你已发起投降','你已拒绝投降'):state=text[2:]
    return hits,state
def client_connection():
    return lcu.connection()

async def player_id(s):
    try:
        async with s.get('https://127.0.0.1:2999/liveclientdata/activeplayer',ssl=False,allow_redirects=False,timeout=.5) as r:
            if r.status==200:
                p=await r.json()
                name=p.get('riotId') or p.get('riotIdGameName') or p.get('summonerName') or ''
                if name and '#' not in name and p.get('riotIdTagLine'):name+='#'+p['riotIdTagLine']
                if name and name.isprintable() and chr(92) not in name and len(name)<=32:return name
    except (aiohttp.ClientError,TimeoutError,OSError,ValueError,AttributeError,TypeError):pass
    return await lobby_id(s)

async def lobby_id(s):
    try:
        connection=await asyncio.to_thread(client_connection)
        if not connection:return ''
        url,auth=connection
        async with s.get(url+'/lol-summoner/v1/current-summoner',auth=auth,ssl=False,allow_redirects=False,timeout=2) as response:
            response.raise_for_status()
            profile=await response.json()
        name=(profile.get('gameName') or profile.get('displayName') or '').strip()
        tag=(profile.get('tagLine') or '').strip()
        if name and tag and '#' not in name:name+='#'+tag
        return name if name.isprintable() and chr(92) not in name and len(name)<=32 else ''
    except (aiohttp.ClientError,TimeoutError,OSError,ValueError,AttributeError,psutil.Error):return ''

async def selection(s):
    connection=client_connection()
    if not connection:return
    url,auth=connection
    async with s.get(url+'/lol-champ-select/v1/session',auth=auth,ssl=False,allow_redirects=False,timeout=2) as r:
        if r.status!=200:return
        x=await r.json()
    return x, str(next((i.get('championId') for i in x.get('myTeam',[]) if i.get('cellId')==x.get('localPlayerCellId')),0))

def pool_packet(session):
    ids={str(row.get('championId')) for field in ('myTeam','benchChampions') for row in (session or {}).get(field) or []}
    ids.update(map(str,(session or {}).get('championIds') or []))
    entries=[]
    if ids:
        for row in data.catalog(d,'heroes')['entries']:
            if row['key'] in ids:
                row['name']=d['heroes'][row['key']]['name']
                row['info']=row['info'].split('     登场')[0]
                entries.append(row)
    return json.dumps(dict(token='pool',entries=entries),ensure_ascii=False)

async def live(s):
    global cards,vote,query
    prev=None
    last_pool=pool_packet(None)
    game_state=None
    while True:
        await asyncio.sleep((.06 if active else .55) if opts['scan'] else 2)
        x=None
        try:
            async with s.get('https://127.0.0.1:2999/liveclientdata/allgamedata',ssl=False,allow_redirects=False,timeout=.45) as r:
                r.raise_for_status()
                x=await r.json()
            state='已连接' if isinstance(x,dict) and 'gameData' in x else '连接异常'
        except aiohttp.ClientConnectorError:state='等待进入游戏'
        except Exception:state='连接异常'
        if state!=game_state:
            out('gameState',state)
            game_state=state
        try:
            me=next(i for i in x['allPlayers'] if i['summonerName']==x['activePlayer']['summonerName'])
            hero=next(k for k,v in d['heroes'].items() if v['name']==me['championName'] or v.get('title')==me['championName'])
        except Exception:
            if active or cards or vote!='未知':cards='';vote='未知';show_hero(None)
            try:session,sel=await selection(s) or (None,None)
            except Exception:session,sel=None,None
            packet=pool_packet(session)
            if last_pool!=packet:
                out('catalog',packet);last_pool=packet
            if sel!=prev and sel in d.get('heroes',{}):
                out('id',sel);out('status','选人 · '+d['heroes'][sel]['name']);out('list',data.search(d,sel))
            if prev and sel not in d["heroes"]:out("clearHero",1)
            prev=sel
            continue
        if last_pool!=pool_packet(None):
            last_pool=pool_packet(None);out('catalog',last_pool)
        match.sync(hero,x['gameData']['gameTime'])
        if hero!=active:
            out('portraits','')
            cards=''
            show_hero(hero)
            out('id',hero);out('status','游戏中 · '+me['championName']);prev=hero
            query=hero
            out('list',data.search(d,hero))
            asyncio.create_task(refresh(hero))
        if opts['scan']:
            try:
                new,v=await asyncio.to_thread(capture,hero)
                if opts['scan']:
                    if new and new!=cards and opts['voice']:
                        speak('。'.join(i[2] for i in new),'voice')
                    cards,vote=new,v
                    if isinstance(new,list):
                        match.record(v)
                        match.observe(new,d)
                    else:match.pending=None
                    draw()
            except Exception as e:cards='';draw();out('error',e)
async def lobby():
    import portraits
    pending=None
    extra=[]
    simulated=[]
    await asyncio.to_thread(portraits.templates)
    while True:
        await asyncio.sleep(.08)
        try:
            frame=await asyncio.to_thread(portraits.capture_client) if opts['scan'] else ''
            if isinstance(frame,str) or not opts['scan']:
                extra=[]
                if pending:pending.cancel();pending=None
                out('portraits','')
                await asyncio.sleep(.1)
                continue
            if ctypes.windll.user32.GetForegroundWindow()==ctypes.windll.user32.FindWindowW(None,'HexParty - Augment Simulator'):
                h,w=frame.shape
                engine,_=await asyncio.to_thread(portraits.reader)
                import cv2
                if pending:await asyncio.gather(pending,return_exceptions=True);pending=None
                simulated,_=await asyncio.to_thread(read_cards,engine,cv2.cvtColor(frame,cv2.COLOR_GRAY2BGR),'36',simulated)
                out('portraits',compact(simulated))
                continue
            if pending and pending.done():
                done,pending=pending,None
                extra=done.result()
            hits=portraits.bench(frame)+extra
            out('portraits',portraits.format_marks(hits,data.cached('board').get('rows',{})))
            if pending is None:
                pending=asyncio.create_task(asyncio.to_thread(portraits.titles_in_frame,frame))
        except Exception as exc:out('error',str(exc))

async def load_items():
    try:await asyncio.to_thread(data.item_names)
    except Exception as exc:out('status','装备名称更新失败 '+str(exc))
    if active:out('guide',data.panel(d,active))
    if '36' in d.get('heroes',{}):out('simGuide',data.panel(d,'36'))

async def browse(token,key,force):
    def send(message):
        packet=data.catalog(d,key)
        out('catalog',json.dumps(dict(token=token,message=message,**packet),ensure_ascii=False))
    try:
        send('正在更新…')
        if key=='heroes':jobs=[asyncio.to_thread(data.sync,'board',force)]
        elif key=='augments':jobs=[asyncio.to_thread(data.augment_board,force)]
        else:jobs=[asyncio.to_thread(data.sync,key,force),asyncio.to_thread(data.update_rates,key,force)]
        results=await asyncio.gather(*jobs,return_exceptions=True)
        send('部分更新失败，显示缓存' if any(isinstance(r,Exception) for r in results) else '')
    except Exception:out('catalog',json.dumps(dict(token=token,entries=[],message='加载失败，请刷新重试')))

async def main():
    global d,cards,vote,query
    asyncio.create_task(load_items())
    asyncio.create_task(refresh('board'))
    asyncio.create_task(refresh('36'))
    out('status','本地服务已启动 · 等待游戏');out('list',data.search(d,''))
    task=None
    async with aiohttp.ClientSession(timeout=aiohttp.ClientTimeout(total=15)) as s:
        from records import Records
        records=Records(s,client_connection,out,d.get('heroes',{}))
        watcher=asyncio.create_task(records.run())
        lobby_task=asyncio.create_task(lobby())
        game=asyncio.create_task(live(s))
        game.add_done_callback(lambda t:out('status',str(t.exception())) if not t.cancelled() else None)
        while line:=await asyncio.to_thread(sys.stdin.readline):
            try:
                cmd,*a=base64.b64decode(line).decode().split('\t')
                if cmd=='records':records.command(a)
                elif cmd=='browse':asyncio.create_task(browse(a[0],a[1],a[2]=='1'))
                elif cmd in opts:
                    opts[cmd]=a[0]=='1'
                    if cmd=='scan':out('status','识别开关 '+str(opts[cmd]))
                    if not opts['scan']:out('portraits','');cards='';vote='未知';draw()
                elif cmd=='pick':
                    if cards and active:match.click(*map(int,a))
                elif cmd=='demo':
                    out('hud','演示   /   亚索     A 56%      B 52%      C 48%    虚构数据')
                    asyncio.get_running_loop().call_later(6,draw)
                elif cmd=='cnpair':
                    out('status','正在查询腾讯国服组合胜率…')
                    out('status',await asyncio.to_thread(data.pair_result,*a))
                elif cmd=='cn':
                    asyncio.create_task(refresh('board',True))
                elif cmd=='find':
                    query=a[0].strip() if a else ''
                    out('list',data.search(d,query))
                    matches=[k for k,v in d['heroes'].items() if query and (query==k or query in v['name'] or query in v.get('title',''))]
                    if len(matches)==1:asyncio.create_task(refresh(matches[0]))
                else:
                    if cmd in ('leave','join','create'):
                        code=a[0] if cmd=='join' else ''
                        if cmd=='join' and not (code.isascii() and code.isdigit() and len(code)==6):
                            out('status','请输入六位数字房间码');continue
                        if task:
                            task.cancel();await asyncio.gather(task,return_exceptions=True)
                        if cmd!='leave':
                            url=os.getenv('HEX_SIGNAL','https://jiko-official.top/hexparty')
                            if not url.startswith(('https://','http://127.0.0.1:')):out('roomEnd','房间服务地址错误，需要 HTTPS');continue
                            task=asyncio.create_task(room(s,url,code,'玩家',lambda:records.me))
                        continue
                    url=a[0].rstrip('/');u=urlparse(url)
                    if u.scheme!='https' and not (u.scheme=='http' and u.hostname in ('localhost','127.0.0.1')):raise ValueError('远程服务需要 HTTPS')
                    ids=list(map(int,a[3].split()))
                    if cmd=='sample':
                        payload=dict(id=uuid.uuid4().hex,hero=int(a[1]),patch=a[2],ids=ids,win=a[4]=='胜')
                        async with s.post(url+'/api/v1/samples',json=payload,allow_redirects=False) as r:
                            r.raise_for_status();out('status','上传成功' if r.status==200 else '未提交')
                    elif cmd=='pairs':
                        async with s.get(url+'/api/v1/pairs',params=dict(hero=a[1],patch=a[2],a=ids[0],b=ids[1])) as r:
                            r.raise_for_status();x=await r.json();n=x['games']
                            out('status',('全部英雄' if a[1]=='0' else a[1])+' · '+('样本不足 '+str(n) if n<30 else data.stat(x)+(' 小样本' if n<100 else '')))
            except Exception as e:out('error',e)
        lobby_task.cancel();game.cancel();watcher.cancel()
        await asyncio.gather(watcher,return_exceptions=True)
        if task:task.cancel();await asyncio.gather(task,return_exceptions=True)
if __name__=='__main__':asyncio.run(main())
