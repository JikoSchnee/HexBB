import json,sqlite3,urllib.request,pathlib
db=pathlib.Path(__file__).with_name("aram.db")
import datetime as dt
from urllib.parse import urlencode
import re

TIERS=('拉完了','NPC','人上人','顶级','夯')

def save(key,obj):
    with sqlite3.connect(db) as c:
        c.execute('replace into cn values(?,?)',(key,json.dumps(obj)))
    return obj

def fetch(path):
    req=urllib.request.Request('https://mlol.qt.qq.com/go/'+path,headers={'Referer':'https://101.qq.com/'})
    with urllib.request.urlopen(req,timeout=10) as response:raw=json.load(response)
    if raw['code'] or not raw.get('data'):raise ValueError(raw.get('message') or '腾讯暂无数据')
    return raw['data']

def version():
    old=cached('version')
    if old.get('date')!=day():
        versions=fetch('database/versionlist?zone=lol&from=h5')
        patch=next(v['name'] for v in versions if re.fullmatch(r'[0-9]+[.][0-9]+',v['name']))
        old=save('version',dict(date=day(),patch=patch))
    return old['patch']

def parse_performance(details,pair=False):
    stats={}
    for line in details.strip('#').split('#'):
        if not line:continue
        cols=line.split('_')
        if len(cols)!=(6 if pair else 10) or not cols[1].isdigit():raise ValueError('腾讯胜率格式变化')
        n,rate=cols[2:4] if pair else cols[4:6]
        n,rate=int(n),float(rate)
        if n<0 or not 0<=rate<=100:raise ValueError('腾讯胜率异常')
        if n:stats[cols[1]]=dict(games=n,rate=rate,pick=None if pair else cols[6])
    if not stats:raise ValueError('该版本暂无数据')
    if not pair:
        grades=cluster([(k,v['rate']) for k,v in stats.items() if v['games']>=100],TIERS)
        for k,v in stats.items():v['grade']=grades.get(k,'异食癖' if v['games']<100 else '未评级')
    return stats

def performance(hero,patch='',first='',force=False):
    patch=patch.strip() or version()
    if not re.fullmatch(r'[0-9]{1,2}[.][0-9]{1,2}',patch):raise ValueError('版本格式应为 16.24')
    if hero!='all':hero=str(int(hero))
    params=dict(version_id=patch,championid=hero,sort_metric=1,sort_order=2)
    if first:
        path='hex_augments_relative'
        params.update(augmentid=int(first),relation_type=255)
    else:
        path='hex_hero_augment_performance'
        params.update(city_id=255,stage=255,rarity=255,gain_filter=255)
    key=f'perf:{hero}:{patch}:{first}'
    old=cached(key)
    if not force and old.get('checked')==day() and (first or 'pick' in next(iter(old['stats'].values()),{})):return old
    raw=fetch('battle_info/odp_proxy/'+path+'?'+urlencode(params))
    obj=json.loads(raw.get('result') or next(iter(raw['_fieldValues'].values())))
    stats=parse_performance(obj['data_details'],bool(first))
    return save(key,dict(checked=day(),date=obj['dtstatdate'],patch=patch,stats=stats))

def update_rates(hero,force=False):
    return save('rates:'+hero,performance(hero,force=force))

def summary(v,full=False):
    if not v:return '暂无胜率'
    label=f"{v['rate']:.2f}%"
    if full:label+=f" · {v['games']:,} 场"
    if v['games']<100:label+=' 小样本'
    return (label+' '+v.get('grade','')).strip()

def pair_result(hero,patch,ids):
    keys=ids.split()
    if len(keys)<2 or not all(i.isdigit() for i in keys[:2]) or int(keys[0])==int(keys[1]):
        raise ValueError('请输入两个不同的海克斯 ID')
    a,b=map(str,map(int,keys[:2]))
    snap=performance(hero,patch,a)
    label='全部英雄' if hero=='all' else '英雄 '+hero
    return f"腾讯国服 {snap['patch']} · {label} · {a} + {b} · "+summary(snap['stats'].get(b),True)

def day():
    return (dt.datetime.now(dt.timezone(dt.timedelta(hours=8))).date()-dt.timedelta(days=1)).strftime('%Y%m%d')
def cached(k):
    with sqlite3.connect(db) as c:
        c.execute('create table if not exists cn(k text primary key,v text)')
        r=c.execute('select v from cn where k=?',(k,)).fetchone()
        return json.loads(r[0]) if r else {}
def sync(k='board',force=False):
    old=cached(k)
    if not force and old.get('date')==day() and (k=='board' or 'guide' in old):return old
    path='fuwen_aram_hero_rank_v2?dtstatdate='+day() if k=='board' else 'fuwen_hero_rank?championid='+str(int(k))
    req=urllib.request.Request('https://mlol.qt.qq.com/go/battle_info/odp_proxy/'+path,headers={'Referer':'https://101.qq.com/'})
    with urllib.request.urlopen(req,timeout=20) as r:raw=json.load(r)
    if raw['code']!=0:raise ValueError('腾讯数据不可用')
    obj=json.loads(raw['data']['result'])
    rows={}
    if k=='board':
        for line in obj['listcollect'].strip('#').split('#'):
            hero,rank,_,win,pick,*_=line.split('_')
            if not hero.isdigit() or not (0<=float(win)<=1 and 0<=float(pick)<=1):raise ValueError('榜单格式变化')
            rows[hero]=[int(rank),float(win),float(pick)]
        if len(rows)<100:raise ValueError('榜单不完整')
    else:
        group=next(g for g in obj['augment_json_irank'].split('&') if g.startswith('255:'))
        for line in group[4:].strip('#').split('#'):
            rank,hero,key,_,rate,tier=line.split('|')
            if hero!=k:raise ValueError('英雄不匹配')
            rows[key]=[int(rank),tier]
    snapshot={'date':str(obj.get('dtstatdate') or day()),'rows':rows}
    if k!='board':snapshot['guide']=guide(obj)
    if not rows:raise ValueError('暂无数据')
    with sqlite3.connect(db) as c:c.execute('replace into cn values(?,?)',(k,json.dumps(snapshot)))
    return snapshot
def read():
    return json.loads(pathlib.Path(__file__).with_name('names.json').read_text('utf8'))

def recommend(order,key):
    if key not in order:return '暂无评级'
    rank,tier=order[key]
    return f'国服#{rank} {tier}'

def cluster(rows,labels):
    import numpy as np
    values,counts=np.unique([v for k,v in rows],return_counts=True)
    n=len(values)
    if n<len(labels):return {}
    # Exact 1D k-means via interval sums and dynamic programming.
    def spans(x):
        sums=np.r_[0,np.cumsum(x)]
        return sums[None,:]-sums[:,None]
    weight=spans(counts)
    cost=spans(counts*values**2)-spans(counts*values)**2/np.maximum(weight,1)
    cost[weight<=0]=np.inf
    best=np.full(n+1,np.inf);best[0]=0
    cuts=[]
    for _ in labels:
        options=best[:,None]+cost
        cuts.append(options.argmin(axis=0))
        best=options.min(axis=0)
    result={};end=n
    for label,cut in reversed(list(zip(labels,cuts))):
        start=cut[end]
        result.update(dict.fromkeys(values[start:end],label))
        end=start
    return {k:result[v] for k,v in rows}

def guide(obj):
    groups={}
    for block in obj['augment_json_irank'].split('&'):
        kind,_,body=block.partition(':')
        entries=[line.split('|') for line in body.split('#') if line]
        groups[kind]=[e[2] for e in sorted(entries,key=lambda e:int(e[0]))[:3]]
    core=json.loads(obj.get('itemcore_json') or '{}').get('1',{}).get('itemcore','')
    shoes=[s.split('$') for s in obj.get('itemshoes','').split('#') if s.count('$')==2]
    full=next((s.split('_')[1] for s in obj.get('itemover_rec','').split(';') if s.startswith('1_')),'')
    return dict(groups=groups,core=core.split('&') if core else [],full=full.split(',') if full else [],
                shoes=[max(shoes,key=lambda s:float(s[1]))[0]] if shoes else [])

def item_names():
    old=cached('items')
    if old.get('date')==day():return
    with urllib.request.urlopen('https://game.gtimg.cn/images/lol/act/img/js/items/items.js',timeout=6) as r:
        names={str(i['itemId']):i['name'] for i in json.load(r)['items']}
    with sqlite3.connect(db) as c:c.execute('replace into cn values(?,?)',('items',json.dumps(dict(date=day(),names=names))))

def panel(d,k):
    snap=cached(k);info=snap.get('guide');hero=d['heroes'][k]['name']
    if not info:return hero+' · 暂无腾讯推荐数据'
    names=cached('items').get('names',{})
    perf=cached('rates:'+k)
    stats=perf.get('stats',{})
    lines=[hero+'   /   腾讯国服   '+snap['date']]
    if stats:lines.append('胜率版本 '+perf['patch']+' · '+perf['date'])
    for label,key in [('核心三件套','core'),('鞋子 · 登场率最高','shoes'),('六神装','full')]:
        items=[names.get(i,'#'+i) for i in info[key]]
        lines.extend(['◆ '+label,' · '.join(items) or '暂无数据'])
    for label,key in [('银','kSilver'),('金','kGold'),('棱彩','kPrismatic')]:
        lines.append('◆ '+label+'   /   推荐榜')
        for i in info['groups'].get(key,[]):
            name=d['augments'].get(i,{}).get('name','#'+i)
            lines.append(name+'    '+(summary(stats[i]) if i in stats else recommend(snap['rows'],i)))
    return '\n'.join(lines)

def stat(s):
    n=s['games']
    return ('%.1f%%   %d 场'%(100*s['wins']/n,n) if n else '无样本')+('  小样本' if s.get('low_sample') else '')
def search(d,q):
    board=cached('board')
    ranks=board.get('rows',{})
    out=['腾讯国服 · '+board.get('date','暂无榜单缓存')]
    aug=d['augments']
    matches={i for i,v in aug.items() if q and (q==i or q in v['name'])}
    for i in sorted(matches):out.append('#'+i+'   '+aug[i]['name'])
    for k,v in sorted(d['heroes'].items(),key=lambda x:ranks.get(x[0],[999])[0]):
        match=q==k or q in v['name'] or q in v['title']
        if match:
            info='暂无排名'
            if k in ranks:
                rank,win,pick=ranks[k]
                info=f'国服 #{rank}   胜率 {win:.2%}   登场 {pick:.2%}'
            out.append(k+'   '+v['name']+'  '+v['title']+'     '+info)
        if not q or not (match or matches):continue
        rec=cached(k)
        order=rec.get('rows',{})
        if match and order:out.append('腾讯推荐 · '+rec['date'])
        perf=cached('rates:'+k)
        stats=perf.get('stats',{})
        if stats and match:out.append('胜率版本 '+perf['patch']+' · '+perf['date']+' · 按英雄胜率聚类')
        for i in sorted(order.keys() | stats.keys(),key=lambda i:order.get(i,[999])[0]):
            if match or i in matches:
                name=aug.get(i,{}).get('name','#'+i)
                out.append(f"    {recommend(order,i)}    {v['name']}   {name}  #{i}    {summary(stats.get(i),True)}")
    return '\n'.join(out) if len(out)>1 else '没有匹配的英雄或海克斯'


def augment_board(force=False):
    old=cached('augboard')
    if not force and old.get('checked')==day():return old
    raw=fetch('battle_info/odp_proxy/hex_station_augment_rank?rarity=0&sort_metric=1&sort_order=2&version_id='+version())
    obj=json.loads(raw.get('result') or next(iter(raw['_fieldValues'].values())))
    rows={}
    for line in obj['datadetails'].strip('#').split('#'):
        cols=line.split('_')
        rows[cols[1]]=float(cols[4])
    return save('augboard',dict(checked=day(),date=obj['dtstatdate'],rows=rows))


def catalog(d,key):
    if key=='heroes':
        snap=cached('board'); ranks=snap.get('rows',{})
        rows=[]
        for k,v in sorted(d['heroes'].items(),key=lambda e:ranks.get(e[0],[999])[0]):
            info='暂无排名'
            if k in ranks:
                rank,win,pick=ranks[k]
                grade=next((g for limit,g in zip((10,30,60,100),reversed(TIERS)) if rank<=limit),TIERS[0])
                info=f'#{rank}   {grade}     胜率 {win:.2%}     登场 {pick:.2%}'
            rows.append(dict(key=k,name=v['name']+'  ·  '+v['title'],icon='champion/'+v['alias'] if v.get('alias') else '',info=info))
        return dict(title='国服  '+snap.get('date','')+'     按排名分级  夯 前10 / 顶级 前30 / 人上人 前60 / NPC 前100 / 拉完了 其余',entries=rows)
    if key=='augments':
        snap=cached('augboard');rates=snap.get('rows',{})
        rows=[]
        for k,v in d[key].items():
            rate=f'{rates[k]:.2f}%' if k in rates else '--'
            rows.append(dict(key=k,name=v['name'],icon=v.get('icon'),info=v.get('tier','--')+'    胜率 '+rate,desc=v.get('desc')))
        return dict(title='海克斯强化    /    国服 '+snap.get('date',''),entries=rows)
    hero=d['heroes'][key];snap=cached(key);order=snap.get('rows',{})
    perf=cached('rates:'+key);stats=perf.get('stats',{});rows=[]
    for i in sorted(order.keys()|stats.keys(),key=lambda i:(order.get(i,[999])[0],i)):
        a=d['augments'].get(i,{});v=stats.get(i);pick=(v or {}).get('pick')
        rows.append(dict(key=i,name=a.get('name','#'+i),icon=a.get('icon'),desc=a.get('desc'),
                         info=recommend(order,i)+'    '+summary(v)+'   选取 '+(pick+'%' if pick else '--')))
    names=cached('items').get('names',{});builds=[]
    for field,label in [('core','核心装备'),('shoes','推荐鞋子'),('full','完整出装')]:
        builds.append(dict(name=label,entries=[dict(name=names.get(i,'#'+i),icon='item/'+i) for i in snap.get('guide',{}).get(field,[]) if i and i!='0']))
    return dict(title=hero['name']+'   /   海克斯与装备    '+perf.get('patch','')+'    '+snap.get('date',''),entries=rows,builds=builds)
