import os,sys,asyncio,uuid
os.environ.update(DB=':memory:',STUN='')
sys.path.insert(0,'Client')
sys.path.insert(0,'Server')
import worker
from Server.main import app
from aiohttp.test_utils import TestServer,TestClient
async def smoke():
    async with TestClient(TestServer(app)) as c:
        r=await c.post('/api/v1/samples',json=dict(hero=157,patch='16.24',win=True,ids=[2,3,4],id=uuid.uuid4().hex))
        assert r.status==200
        r=await c.get('/api/v1/pairs?hero=157&patch=16.24&a=3&b=2')
        assert (await r.json())['wins']==1
        seen=set()
        created=asyncio.get_running_loop().create_future()
        def capture(k,v):
            if k=='room':seen.add(v)
            if k=='code' and not created.done():created.set_result(v)
        worker.out=capture
        url=str(c.make_url('/')).rstrip('/')
        tasks=[asyncio.create_task(worker.room(c.session,url,'','A'))]
        code=await asyncio.wait_for(created,3)
        tasks.append(asyncio.create_task(worker.room(c.session,url,code,'B')))
        await asyncio.sleep(3)
        print(seen)
        for t in tasks:t.cancel()
        await asyncio.gather(*tasks,return_exceptions=True)
        assert any('A' in v and 'B' in v for v in seen)
asyncio.run(smoke())
