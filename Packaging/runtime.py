import asyncio,os,sys,types,shutil
from pathlib import Path
sys.stdout.reconfigure(encoding='utf-8',write_through=True)
sys.stdin.reconfigure(encoding='utf-8')
# Standalone builds use live game data and do not inspect other processes for login credentials.
sys.modules['lcu']=types.SimpleNamespace(connection=lambda:None,status=lambda:((), '登录资料不可用'))
import data,worker
root=Path(os.environ['LOCALAPPDATA'])/'HEXGangUp'
root.mkdir(parents=True,exist_ok=True)
os.environ['DB']=str(root/'party.sqlite')
if not (root/'aram.db').exists():shutil.copyfile(data.db,root/'aram.db')
data.db=root/'aram.db'
async def run():
    from aiohttp import web
    import main as server
    runner=web.AppRunner(server.app,access_log=None)
    await runner.setup()
    try:
        try:await web.TCPSite(runner,'127.0.0.1',5080).start()
        except OSError:worker.out('status','本地统计端口已被占用')
        await worker.main()
    finally:await runner.cleanup()
if __name__=='__main__':
    if '--check' in sys.argv:
        import portraits,records,main
        from rapidocr_onnxruntime import RapidOCR
        assert portraits.templates() and data.read()['heroes']
        RapidOCR();print('runtime OK')
    else:asyncio.run(run())
