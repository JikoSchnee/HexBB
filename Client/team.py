import json
import time
import data

VOTES = ('未知','同意投降','发起投降','拒绝投降')

class Match:
    def __init__(self):
        self.hero = None
        self.seconds = 0
        self.updated = self.last_vote = self.lucky_at = -1000
        self.vote = VOTES[0]
        self.points = self.first = 0
        self.picks = []
        self.pending = None
        self.misses = 0
        self.seen = set()
        self.lucky = []
        self.spoken = set()
        self.finished = False

    def sync(self, hero, seconds):
        if hero != self.hero or seconds < self.seconds - 5:
            self.__init__()
        self.hero, self.seconds, self.updated = hero, seconds, time.monotonic()

    def record(self, vote):
        if vote not in VOTES[1:]: return
        now = time.monotonic()
        if now-self.last_vote > 30:
            self.points += int(vote in VOTES[1:3])
            self.vote = vote
        elif self.vote == VOTES[1] and vote == VOTES[2]:
            self.vote = vote
        self.last_vote = now

    def observe(self, hits, db):
        now = time.monotonic()
        if not hits:
            self.misses += 1
            if self.pending and self.misses >= 2:
                key, stamp, clicked = self.pending
                if now-clicked < 5 and key not in self.picks:
                    if not self.picks and stamp < 180: self.first = stamp
                    self.picks.append(key)
                    self.seen.clear()
                self.pending = None
            return
        self.misses = 0
        names = {v['name']: k for k,v in db['augments'].items()}
        self.slots = [(x,y,names.get(detail.removeprefix('★ ').splitlines()[0].split(' 国服#')[0])) for x,y,detail in hits]
        if self.pending and (now-self.pending[2]>1 or self.pending[0] not in [s[2] for s in self.slots]):
            self.pending = None
        lucky = [k for (_,_,k),(_,_,detail) in zip(self.slots,hits) if k and detail.endswith(' 夯') and k not in self.seen]
        if lucky:
            self.seen.update(lucky)
            self.lucky, self.lucky_at = lucky, now

    def click(self,x,y):
        if self.misses or not getattr(self,'slots',None): return
        cx,cy,key = min(self.slots,key=lambda s:abs(s[0]-x))
        now = time.monotonic()
        if key and abs(cx-x)<900 and -1200<y-cy<2000:
            self.pending = key, self.seconds + now-self.updated, now

    def state(self,nick,share,options=None):
        now = time.monotonic()
        if not share or not self.hero or now-self.updated>8: return [nick]
        opt=options or {}
        visible=opt.get('shareHero',True)
        def enabled(key):return opt.get('scan',True) and opt.get(key,True)
        votes=enabled('shareVote')
        if not (visible or votes or enabled('sharePicks') or enabled('shareTime') or enabled('shareLucky')):return [nick]
        return [nick,self.hero if visible else '',int(self.seconds),self.vote if votes and now-self.last_vote<20 else '未知',
                self.points if votes else None,self.picks[:12] if enabled('sharePicks') else [],
                self.first if enabled('shareTime') else 0,self.lucky if enabled('shareLucky') and now-self.lucky_at<5 else []]

    def render(self,local,peers,db):
        rows = [local,*peers]
        shared = [r for r in rows if len(r)==8 and abs(r[2]-self.seconds)<10 and self.hero]
        shared.sort(key=lambda r:-(r[4] or 0))
        board = ['队内压力榜 · 本局']
        votes, tab, alerts, speech = [], [], [], []
        for r in shared:
            name,hero,_,vote,points,picks,first,lucky = r
            board.append(f'{name}   {points} 次   {vote}' if points is not None else name+' · 未共享投票')
            if vote!='未知': votes.append(name+' · '+vote)
            if r is not local:
                labels=[]
                stats=data.cached('rates:'+hero).get('stats',{}) if hero and picks else {}
                for key in picks:
                    labels.append(db['augments'][key]['name']+' '+data.summary(stats.get(key)))
                tab.append(name+' · '+(db['heroes'][hero]['name'] if hero else '未共享英雄')+'    '+('   '.join(labels) or '暂无已选记录'))
            if lucky:
                msg=name+' 刷出了夯级海克斯，'+'、'.join(db['augments'][k]['name'] for k in lucky)
                alerts.append('欧皇！'+msg)
                event=(name,hero,tuple(lucky))
                if event not in self.spoken:
                    self.spoken.add(event)
                    speech.append('欧皇！'+msg)
        if not self.finished and 1<len(shared)==len(rows) and all(r[6] for r in shared):
            self.finished=True
            order=sorted(shared,key=lambda r:r[6])
            if order[-1][6]-order[-2][6]>.1 and self.seconds<190:
                speech.append(order[-1][0]+'是最后一个选完海克斯的，真的慢')
        board.extend(r[0]+' · 未共享或未同步' for r in rows if r not in shared)
        return ('\n'.join(board),'\n'.join(['   '.join(votes),*alerts]).strip(),
                '\n'.join(['队友已选海克斯',*tab]) if tab else '',speech)

def decode(msg,db):
    if not isinstance(msg,str) or len(msg)>1024: return
    try:
        r=json.loads(msg)
        if type(r)!=list or len(r) not in (1,8): return
        if not isinstance(r[0],str) or not r[0].isprintable() or len(r[0])>32 or chr(92) in r[0]: return
        if len(r)==1: return r
        if (r[1]!='' and r[1] not in db['heroes']) or r[3] not in VOTES: return
        if not all(type(r[i]) in (int,float) and 0<=r[i]<100000 for i in ((2,6) if r[4] is None else (2,4,6))): return
        for keys in (r[5],r[7]):
            if type(keys)!=list or len(keys)>12 or any(k not in db['augments'] for k in keys): return
        return r
    except (ValueError,TypeError,RecursionError): return
