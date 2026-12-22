import asyncio,importlib.util,json,os,sys,unittest
from pathlib import Path
from unittest.mock import AsyncMock,patch
from aiohttp import ClientSession
from aiohttp.test_utils import TestServer
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'Server'))
import signaling

class PartyTest(unittest.IsolatedAsyncioTestCase):
    @patch.dict(os.environ,{'STUN':'','TURN':''})
    async def test_members(self):
        async with TestServer(signaling.application()) as server,ClientSession() as s:
            tasks=[]
            async def start(name,code):
                spec=importlib.util.spec_from_file_location(name,Path(__file__).with_name('worker.py'))
                w=importlib.util.module_from_spec(spec);spec.loader.exec_module(w)
                result={};w.out=lambda key,value:result.update({key:value})
                w.player_id=AsyncMock(return_value=name)
                tasks.append(asyncio.create_task(w.room(s,str(server.make_url('/')).rstrip('/'),code,name,lambda:dict(profileIconId=29))))
                return result
            async def wait(test):
                async with asyncio.timeout(10):
                    while not test():await asyncio.sleep(.05)
            def ready(view,names):
                rows=json.loads(view.get('members','[]'))
                return [r['name'] for r in rows]==names and all(r['icon']==29 and r['state']=='已连接' for r in rows) and sum(r['own'] for r in rows)==1
            try:
                host=await start('Alice','');await wait(lambda:'created' in host)
                views=[host,await start('Bob',host['created']),await start('Carol',host['created'])]
                await wait(lambda:all(ready(v,['Alice','Bob','Carol']) for v in views))
                tasks[0].cancel();await wait(lambda:all(ready(v,['Bob','Carol']) for v in views[1:]))
                bad=await start('Invalid','111111' if host['created']!='111111' else '222222')
                await wait(lambda:'roomEnd' in bad);self.assertNotIn('joined',bad);self.assertIn('错误',bad['roomEnd'])
            finally:
                for task in tasks:task.cancel()
                await asyncio.gather(*tasks,return_exceptions=True)
