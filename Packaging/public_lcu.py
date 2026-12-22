"""Public build adapter: report client availability without reading credentials."""
import psutil

def connection():
    return None

def status():
    pids=[]
    for proc in psutil.process_iter(['name']):
        try:
            if (proc.info.get('name') or '').lower() in ('leagueclient.exe','leagueclientux.exe'):
                pids.append(proc.pid)
        except (psutil.Error, OSError):
            continue
    if pids:
        return tuple(sorted(pids)), '客户端已启动 · 公开版不读取登录凭据，个人资料需授权'
    return (), '等待英雄联盟客户端启动'
