import psutil
import aiohttp
from pathlib import Path


UX_NAMES = ('leagueclientux.exe', 'leagueclientux')


def _flag_value(args, names):
    for i, arg in enumerate(args):
        for name in names:
            prefix = name + '='
            if arg.startswith(prefix):
                return arg.split('=', 1)[1]
            if arg == name and i + 1 < len(args):
                return args[i + 1]
    return ''


def parse_cmdline(args):
    port = _flag_value(args, ('--app-port',))
    token = _flag_value(args, ('--remoting-auth-token',))
    server = _flag_value(args, ('--rso_platform_id', '--rso-platform-id'))
    if port.isdigit() and token:
        return dict(port=int(port), token=token, server=server, source='cmdline')
    return None


def _read_lockfile(folder):
    try:
        raw = (Path(folder) / 'lockfile').read_text(encoding='utf-8', errors='ignore').strip()
    except OSError:
        return None
    parts = raw.split(':')
    if len(parts) < 4 or not parts[2].isdigit() or not parts[3]:
        return None
    return dict(port=int(parts[2]), token=parts[3], server='', source='lockfile')


def find_info():
    ux = []
    game = []
    for proc in psutil.process_iter(['name', 'exe']):
        try:
            name = (proc.info.get('name') or '').lower()
            if name in UX_NAMES:
                ux.append((proc.pid, proc.info.get('exe') or ''))
            elif name == 'leagueclient.exe':
                game.append((proc.pid, proc.info.get('exe') or ''))
        except (psutil.Error, OSError):
            continue
    for pid, exe in ux:
        try:
            info = parse_cmdline(psutil.Process(pid).cmdline())
        except (psutil.Error, OSError, ValueError):
            info = None
        if info:
            info['pid'] = pid
            return info
    for _, exe in ux + game:
        if not exe:
            continue
        info = _read_lockfile(Path(exe).parent)
        if info:
            return info
    return None


def connection():
    info = find_info()
    if not info:
        return None
    return f"https://127.0.0.1:{info['port']}", aiohttp.BasicAuth('riot', info['token'])


def status():
    pids = []
    has_ux = False
    for proc in psutil.process_iter(['name']):
        try:
            name = (proc.info.get('name') or '').lower()
            if name in UX_NAMES:
                pids.append(proc.pid)
                has_ux = True
            elif name == 'leagueclient.exe':
                pids.append(proc.pid)
        except (psutil.Error, OSError):
            continue
    if not pids:
        return (), '等待英雄联盟客户端启动'
    if find_info():
        return tuple(sorted(pids)), '客户端已启动 · 连接参数已找到'
    return tuple(sorted(pids)), ('客户端已启动 · 等待连接参数' if has_ux else '客户端已启动 · 等待连接参数')
