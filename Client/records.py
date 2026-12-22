import asyncio, json
from datetime import datetime
from urllib.parse import quote
import data
import aiohttp
import lcu


def client_status():
    pids,reason=lcu.status()
    return pids,reason+' · 自动重试中'


def live_rows(payload):
    active=payload.get('activePlayer') or {}
    players=payload.get('allPlayers') or []
    own=None
    for field in ('riotId','summonerName'):
        matches=[p for p in players if active.get(field) and p.get(field)==active[field]]
        if len(matches)==1:
            own=matches[0].get('team')
            break
    if not own:return []
    return [dict(side=int(p['team']!=own),hero=p.get('championName') or '未知英雄',
                 name=p.get('riotId') or p.get('summonerName') or '未知玩家',
                 state='战绩不可用',group='未知',color=-1)
            for p in sorted(players,key=lambda p:p.get('team')!=own) if p.get('team')]

MODES={420:'单双排',440:'灵活排位',450:'极地大乱斗',2400:'海克斯大乱斗',430:'匹配',1700:'斗魂竞技场',900:'无限火力'}
TIERS=dict(zip('IRON BRONZE SILVER GOLD PLATINUM EMERALD DIAMOND MASTER GRANDMASTER CHALLENGER'.split(),
               '黑铁 青铜 白银 黄金 铂金 翡翠 钻石 大师 宗师 王者'.split()))


def valid(v):
    return str(v or '').strip() not in ('','0','-1','00000000-0000-0000-0000-000000000000')


def roster(game, me):
    teams=[game.get(k) or [] for k in ('teamOne','teamTwo')]
    mine=[i for i,t in enumerate(teams) if any(valid(me.get(k)) and str(p.get(k))==str(me[k])
          for p in t for k in ('summonerId','puuid'))]
    if len(mine)!=1:return []
    rows=[]
    for side,team in enumerate((teams[mine[0]],teams[1-mine[0]])):
        groups={}
        for p in team:
            sid,g=p.get('summonerId'),p.get('teamParticipantId')
            row=dict(side=side,sid=sid,uid=p.get('puuid'),champion=p.get('championId') or 0,
                     name=p.get('summonerName') or '未知玩家',group='未知',color=-1,state='查询中')
            rows.append(row)
            if valid(sid) and valid(g):groups.setdefault(str(g),[]).append(row)
        color=0
        for members in groups.values():
            if len(members)==1:
                members[0]['group']='—'
                continue
            for row in members:row.update(color=color,group=f'{len(members)}排 {chr(65+color)}')
            color+=1
    return rows


def queue(raw,key):
    q=(raw.get('queueMap') or {}).get(key) or next((r for r in raw.get('queues') or [] if r.get('queueType')==key),{})
    return q


def standings(raw,key):
    q=queue(raw,key)
    def tier(prefix):
        t=TIERS.get(q.get(prefix+'Tier'))
        return t+(q.get(prefix+'Division') or '') if t else '--'
    w,l=q.get('wins'),q.get('losses')
    n=w+l if isinstance(w,int) and isinstance(l,int) else None
    return [str(n) if n is not None else '--',f'{100*w/n:.1f}%' if n else '--',
            str(w) if w is not None else '--',str(l) if l is not None else '--',rank(raw,key),
            tier('highest'),tier('previousSeasonEnd')]


def rank(raw,key):
    q=queue(raw,key)
    if not q:return '未知'
    tier=TIERS.get(q.get('tier'))
    return tier+(q.get('division') or '')+' '+str(q.get('leaguePoints',0))+'点' if tier else '未定级'


def parse(g,uid,heroes,items):
    players=g['participants']
    if len(players)==1:p=players[0]
    else:
        pid=next((i['participantId'] for i in g.get('participantIdentities',[]) if i['player'].get('puuid')==uid),None)
        p=next(p for p in players if p.get('puuid')==uid or (pid is not None and p.get('participantId')==pid))
    s=p.get('stats') or p
    duration=int(g['gameDuration'])
    hero=str(p['championId'])
    queue=int(g['queueId'])
    result='重开' if s.get('gameEndedInEarlySurrender') or duration<180 else ('胜利' if s['win'] else '失败')
    equipment=[str(s.get('item'+str(i)) or 0) for i in range(7)]
    mode=MODES.get(queue,f"{g.get('gameMode','队列')} {queue}")
    if g.get('gameMode')=='KIWI':mode='海克斯大乱斗'
    if g.get('gameType')=='CUSTOM_GAME':mode='自定义 · '+mode
    return dict(id=str(g['gameId']),mode=mode,hero=heroes.get(hero,{}).get('name') or '#'+hero,
                alias=heroes.get(hero,{}).get('alias'),equipment=equipment,level=s.get('champLevel'),
                spells=[str(p.get(f'spell{i}Id') or p.get(f'summoner{i}Id') or 0) for i in (1,2)],
                result=result,k=int(s['kills']),d=int(s['deaths']),a=int(s['assists']),
                cs=(s.get('totalMinionsKilled') or 0)+(s.get('neutralMinionsKilled') or 0),gold=s.get('goldEarned','—'),
                items=' · '.join(items.get(i,'#'+i) for i in equipment if i!='0') or '无装备',
                time=datetime.fromtimestamp(g['gameCreation']/1000).strftime('%Y/%m/%d %H:%M'),duration=f'{duration//60}:{duration%60:02}')


class Records:
    def __init__(self,session,connect,out,heroes):
        self.session,self.connect,self.out,self.heroes=session,connect,out,heroes
        self.limit=asyncio.Semaphore(4)
        self.key=self.connection=self.message=self.me=None
        self.rows,self.tasks=[],set()
        self.gen=0
        self.wake=asyncio.Event()
        self.aliases={k:v.get('alias') for k,v in heroes.items()}
        self.career_task=None
        self.phase=None
        self.login_state=None
        self.career_message=None
        self.pids=()

    async def get(self,path):
        base,auth=self.connection
        async with self.limit:
            async with self.session.get(base+path,auth=auth,ssl=False,allow_redirects=False,timeout=6) as r:
                if r.status!=200:
                    if path=='/lol-gameflow/v1/session':r.raise_for_status()
                    return {}
                return await r.json()

    def publish(self,kind,**payload):
        self.out(kind,json.dumps(dict(gen=self.gen,**payload),ensure_ascii=False,separators=(',',':')))

    def spawn(self,coro):
        task=asyncio.create_task(coro)
        self.tasks.add(task)
        task.add_done_callback(self.tasks.discard)
        return task

    def reset(self,message,rows=None):
        for task in self.tasks:task.cancel()
        self.gen+=1
        self.key,self.message=None,message
        self.rows=rows or []
        self.cache=[[] for _ in self.rows]
        self.ready=[asyncio.Event() for _ in self.rows]
        self.detail=None
        self.publish('roster',message=message,rows=self.rows)

    async def fallback(self,reason):
        if not self.me:self.connection=None
        try:
            async with self.session.get('https://127.0.0.1:2999/liveclientdata/allgamedata',
                                        ssl=False,allow_redirects=False,timeout=1) as response:
                if response.status!=200:return reason
                rows=live_rows(await response.json())
        except (aiohttp.ClientError,OSError,asyncio.TimeoutError,ValueError,KeyError,TypeError):return reason
        if not rows:return reason
        key=('live',str(rows),reason)
        if key!=self.key:
            self.reset('仅显示实时阵容 · '+reason,rows)
            self.key=key
            for event in self.ready:event.set()
        return None

    def clear_account(self,message='等待账号登录'):
        if self.career_task:self.career_task.cancel()
        self.career_task=None
        if self.me or message!=self.career_message:
            self.career_message=message
            self.publish('career',row=None,games=[],message=message)
        self.me=None

    async def career(self,profile):
        uid=profile['puuid']
        name=profile.get('gameName') or profile.get('displayName') or '未知玩家'
        row=dict(name=name+('#'+profile['tagLine'] if profile.get('tagLine') else ''),
                 icon=profile.get('profileIconId'),level=profile.get('summonerLevel'))
        games=[]
        self.publish('career',row=row,games=[],message='正在读取个人战绩…')
        try:
            raw=await self.optional('/lol-ranked/v1/ranked-stats/'+quote(uid,safe=''))
            row['ranks']=[standings(raw,k) for k in ('RANKED_SOLO_5x5','RANKED_FLEX_SR')]
            start=0
            while start<100:
                n=await self.fetch_page(uid,start,games)
                if not n:break
                start+=n
                if start==20:self.publish('career',row=row,games=games,message='正在加载更多对局…')
            message='' if games else '暂无可显示的战绩'
        except Exception:message='部分战绩不可用 · 请刷新重试'
        self.publish('career',row=row,games=games,message=message)

    async def poll(self):
        pids,reason=await asyncio.to_thread(client_status)
        if self.pids!=pids:
            self.pids=pids
            self.clear_account()
            self.connection=self.key=None
            if self.rows:self.reset('客户端已切换 · 正在重连')
        connection=await asyncio.to_thread(self.connect)
        if not connection:
            self.clear_account(reason)
            return await self.fallback(reason)
        changed=self.connection!=connection
        if changed:
            self.clear_account()
            self.connection=connection
        account=await self.optional('/lol-summoner/v1/current-summoner')
        if any(account.get(k)!=(self.me or {}).get(k) for k in ('puuid','gameName','tagLine','profileIconId','summonerLevel')):
            self.clear_account()
            self.key=None
            if self.rows:self.reset('正在更新账号')
        self.me=account
        try:session=await self.get('/lol-gameflow/v1/session')
        except (OSError,asyncio.TimeoutError,ValueError,aiohttp.ClientError):session=None
        phase=(session or {}).get('phase')
        if valid(account.get('puuid')) and (not self.career_task or (self.phase in ('InProgress','WaitingForStats','PreEndOfGame','EndOfGame') and phase in ('Lobby','EndOfGame','None') and phase!=self.phase)):
            if self.career_task:self.career_task.cancel()
            self.career_task=asyncio.create_task(self.career(account))
        self.phase=phase
        if not session or not phase:
            return await self.fallback('客户端接口未就绪 · 自动重试中')
        if changed:self.key=None
        if session.get('phase') not in ('InProgress','GameStart','Reconnect','WaitingForStats','PreEndOfGame','EndOfGame'):
            return '等待进入对局 · 游戏中按住 Tab 查看双方战绩'
        if not any(valid(account.get(k)) for k in ('puuid','summonerId')):return await self.fallback('等待账号登录')
        game=session.get('gameData') or {}
        rows=roster(game,self.me)
        if not rows:
            return '等待客户端提供双方阵容'
        key=(game.get('gameId'),str(rows))
        if self.key==key:return
        if not self.aliases:
            try:
                import portraits
                self.aliases=await asyncio.to_thread(portraits.aliases)
            except Exception:pass
        for row in rows:
            row['hero']=self.heroes.get(str(row['champion']),{}).get('name') or '未知英雄'
            row['alias']=self.aliases.get(str(row['champion']))
        self.reset('近 20 场  ·  点击玩家查看最近 100 场',rows)
        self.key=key
        for i in range(len(rows)):self.spawn(self.load(i))

    async def run(self):
        try:
            while True:
                self.wake.clear()
                try:message=await self.poll()
                except Exception:
                    self.clear_account()
                    message='客户端连接不可用 · 自动重试中'
                state='已连接' if self.me and valid(self.me.get('puuid')) else ('未授权' if self.pids and self.career_message and '公开版' in self.career_message else ('连接中' if self.pids else '未连接'))
                if state!=self.login_state:
                    self.out('loginState',state)
                    self.login_state=state
                if message and message!=self.message:self.reset(message)
                try:await asyncio.wait_for(self.wake.wait(),3)
                except asyncio.TimeoutError:pass
        finally:
            if self.career_task:self.career_task.cancel()
            for task in self.tasks:task.cancel()

    async def page(self,i,start):
        return await self.fetch_page(self.rows[i]['uid'],start,self.cache[i])

    async def fetch_page(self,uid,start,cache):
        raw=await self.get('/lol-match-history/v1/products/lol/'+quote(uid,safe='')+f'/matches?begIndex={start}&endIndex={start+19}')
        games=raw['games']['games']
        items=data.cached('items').get('names',{})
        for g in games:
            if len(cache)>=100:break
            try:
                item=parse(g,uid,self.heroes,items)
                if not any(old['id']==item['id'] for old in cache):cache.append(item)
            except (KeyError,ValueError,TypeError,StopIteration,OverflowError):continue
        return len(games)

    async def optional(self,path):
        try:return await self.get(path) or {}
        except Exception:return {}

    async def load(self,i):
        row=self.rows[i]
        try:
            if valid(row['sid']):
                profile=await self.optional('/lol-summoner/v1/summoners/'+str(int(row['sid'])))
                name=profile.get('gameName') or profile.get('displayName') or row['name']
                row.update(name=name+('#'+profile['tagLine'] if profile.get('tagLine') else ''),
                           level=profile.get('summonerLevel'),icon=profile.get('profileIconId'))
                if valid(profile.get('puuid')):row['uid']=profile['puuid']
            if not valid(row['uid']):raise ValueError()
            raw=await self.optional('/lol-ranked/v1/ranked-stats/'+quote(row['uid'],safe=''))
            row.update(solo=rank(raw,'RANKED_SOLO_5x5'),flex=rank(raw,'RANKED_FLEX_SR'))
            row['offset']=await self.page(i,0)
            row['state']='' if self.cache[i] else ('暂无对局' if not row['offset'] else '战绩无法解析')
        except Exception:row['state']='战绩不可用'
        finally:
            if i<len(self.rows) and row is self.rows[i]:
                self.publish('player',index=i,row=row,games=self.cache[i][:20])
                self.ready[i].set()

    def command(self,args):
        if args==['career']:
            if self.career_task:self.career_task.cancel()
            self.career_task=None
            self.wake.set()
        elif not args:
            self.reset('正在刷新…')
            self.wake.set()
        elif int(args[0])==self.gen and 0<=int(args[1])<len(self.rows):
            if self.detail:self.detail.cancel()
            self.detail=self.spawn(self.more(int(args[1])))

    async def more(self,i):
        await self.ready[i].wait()
        row=self.rows[i]
        message=row['state']
        try:
            while 0<row.get('offset',0)<100 and not row.get('done'):
                n=await self.page(i,row['offset'])
                row['offset']+=n
                row['done']=n==0
        except Exception:message='仅显示已获取的战绩 · 点击玩家重试'
        self.publish('history',index=i,games=self.cache[i],message=message)

