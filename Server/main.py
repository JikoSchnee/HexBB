from aiohttp import web
import sqlite3,os,re,uuid,itertools
db=sqlite3.connect(os.getenv("DB","party.sqlite"))
db.executescript("""create table if not exists samples(id text primary key);
create table if not exists pairs(p text,h int,a int,b int,w int,n int,primary key(p,h,a,b));""")
rooms={}
routes=web.RouteTableDef()
@routes.post('/api/v1/samples')
async def sample(r):
    x=await r.json()
    try:
        h=x['hero'];ids=x['ids'];p=x['patch'];w=x['win'];key=uuid.UUID(x['id']).hex
        if not (re.fullmatch(r'\d\d\.\d{1,2}',p) and type(w)==bool and isinstance(ids,list) and 2<=len(set(ids))==len(ids)<=8 and all(type(i)==int and 0<i<10000000 for i in [h]+ids)):raise ValueError()
    except Exception:raise web.HTTPBadRequest()
    with db:
        if db.execute("insert or ignore into samples values(?)",(key,)).rowcount:
            for a,b in itertools.combinations(sorted(ids),2):
                for hero in (0,h):
                    db.execute("insert into pairs values(?,?,?,?,?,1) on conflict do update set w=w+excluded.w,n=n+1",(p,hero,a,b,w))
    return web.json_response({'ok':True})
@routes.get('/api/v1/stats/version')
async def version(r):return web.json_response({'revision':db.execute('select count(*) from samples').fetchone()[0]})
@routes.get('/api/v1/pairs')
async def pairs(r):
    q=r.query
    try:a,b=sorted([int(q['a']),int(q['b'])]);h=int(q['hero']);p=q['patch']
    except Exception:raise web.HTTPBadRequest()
    w,n=db.execute('select w,n from pairs where p=? and h=? and a=? and b=?',(p,h,a,b)).fetchone() or (0,0)
    return web.json_response(dict(wins=w,games=n))
app=web.Application(client_max_size=4096);app.add_routes(routes)
import signaling
app.add_routes(signaling.routes)
if __name__=='__main__':web.run_app(app,host=os.getenv('HOST','127.0.0.1'),port=5080,access_log=None)
