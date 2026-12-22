import asyncio
from aiohttp.test_utils import TestServer, TestClient
import signaling

async def test():
    async with TestClient(TestServer(signaling.application())) as c:
        code=''
        clients=[]
        for i in range(5):
            r=await c.post('/ticket',json={'code':code})
            t=await r.json()
            code=t['code']
            assert len(code)==6 and code.isdigit()
            headers={'Authorization':'Bearer '+t['token']}
            w=await c.ws_connect('/ws/rooms',headers=headers)
            clients.append(w)
            assert len((await w.receive_json())['peers'])==i
            assert (await c.get('/ws/rooms',headers=headers)).status==401
        assert (await c.post('/ticket',json={'code':code})).status==409
        for w in clients:await w.close()
        assert (await c.post('/ticket',json={'code':code})).status==403
        for _ in range(5):r=await c.post('/ticket',json={'code':code})
        assert r.status==429
        print('OK')

if __name__=='__main__':asyncio.run(test())
