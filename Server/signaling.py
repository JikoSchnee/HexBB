import secrets, time, re, json, os
from collections import deque
from aiohttp import web, WSMsgType

roster_key=web.ResponseKey('roster',bool) if hasattr(web,'ResponseKey') else 'roster'
rooms = {}
tickets = {}
limits = {}
routes = web.RouteTableDef()


def allow(key, count, period=60):
    now = time.monotonic()
    if len(limits) >= 8192:
        for k in list(limits):
            if limits[k][-1] < now-60:
                del limits[k]
        if key not in limits and len(limits) >= 8192:
            return False
    q = limits.setdefault(key, deque())
    while q and q[0] <= now-period:
        q.popleft()
    if len(q) >= count:
        return False
    q.append(now)
    return True


def client(r):
    if r.headers.get('Origin'):
        raise web.HTTPForbidden()
    ip = r.headers.get('X-Hex-IP') if os.getenv('PROXY') else r.remote
    if not ip or not allow(('request',ip),30) or not allow('global',600):
        raise web.HTTPTooManyRequests()
    return ip


@routes.post('/ticket')
async def ticket(r):
    ip = client(r)
    try:
        code = (await r.json())['code']
        if not isinstance(code,str): raise ValueError()
    except (ValueError,KeyError,TypeError,RecursionError):
        raise web.HTTPBadRequest()
    now = time.monotonic()
    for k,v in list(tickets.items()):
        if v[0] <= now: del tickets[k]
    if code == '':
        if not allow(('create',ip),5) or len(rooms)>=200: raise web.HTTPTooManyRequests()
        reserved = set(rooms) | {v[2] for v in tickets.values()}
        while True:
            code = f'{1+secrets.randbelow(999999):06d}'
            if code not in reserved: break
        group = {}
    else:
        if not allow(('join',ip),10): raise web.HTTPTooManyRequests()
        if not re.fullmatch('[0-9]{6}',code) or code not in rooms: raise web.HTTPForbidden()
        group = rooms[code]
        if len(group)>=5: raise web.HTTPConflict()
    token = secrets.token_urlsafe(32)
    tickets[token] = (now+15,ip,code,group,not group)
    return web.json_response(dict(code=code,token=token),headers={'Cache-Control':'no-store'})


@routes.get('/ws/rooms')
async def signal(r):
    ip = client(r)
    token = r.headers.get('Authorization','').removeprefix('Bearer ')
    item = tickets.pop(token,None) if r.headers.get('Authorization','').startswith('Bearer ') else None
    if not item or item[0]<=time.monotonic() or item[1]!=ip: raise web.HTTPUnauthorized()
    _,_,code,group,create = item
    ws = web.WebSocketResponse(heartbeat=20,max_msg_size=32768,compress=False)
    await ws.prepare(r)
    if len(group)>=5 or (not create and rooms.get(code) is not group) or (create and (code in rooms or len(rooms)>=200)):
        await ws.close(code=1008)
        return ws
    uid = secrets.token_hex(16)
    others = list(group)
    rooms[code] = group
    group[uid] = ws
    ws[roster_key]=r.query.get('roster')=='1'
    async def broadcast():
        for key,peer in list(group.items()):
            if peer.get(roster_key):
                try:await peer.send_json(dict(members=list(group),selfId=key))
                except ConnectionError:pass
    try:
        await ws.send_json(dict(peers=others))
        await broadcast()
        async for msg in ws:
            if msg.type!=WSMsgType.TEXT or not allow(('ws',uid),20,10): break
            try:
                x = msg.json()
                kind = x['type']
                target = group.get(x['to'])
                if kind in ('connected','failed'):
                    if target and x['to'] in others:
                        others.remove(x['to'])
                        print('direct',kind,flush=True)
                    continue
                if kind not in ('offer','answer') or not isinstance(x['sdp'],str): break
                if target and target!=ws:
                    await target.send_json(dict(src=uid,type=kind,sdp=x['sdp']))
            except (ValueError,KeyError,TypeError,RecursionError): break
    finally:
        del group[uid]
        if not group: rooms.pop(code,None)
        for peer in list(group.values()):
            try: await peer.send_json(dict(left=uid))
            except ConnectionError: pass
        await broadcast()
    return ws


def application():
    app=web.Application(client_max_size=4096)
    app.add_routes(routes)
    return app

if __name__=='__main__':
    web.run_app(application(),host='0.0.0.0',port=5080,access_log=None)
