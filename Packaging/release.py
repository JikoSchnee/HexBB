import os
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VERSION = Path('Client/version.txt')
FILES = ['release.cmd', 'Packaging/release.py', 'Client/Release.cs']
PATTERN = r'(?:0|[1-9][0-9]{0,8})(?:[.](?:0|[1-9][0-9]{0,8})){2}'


def git(*args):
    return subprocess.check_output(['git', '-c', 'core.quotepath=false', *args],
                                   encoding='utf-8').strip()


def number(value):
    if not re.fullmatch(PATTERN, value):
        raise ValueError(f'版本号格式错误 {value!r}，请使用 0.0.3 这样的三段数字。')
    return tuple(map(int, value.split('.')))


def release():
    os.chdir(ROOT)
    if git('branch', '--show-current') != 'main' or git('ls-files', '-u'):
        raise ValueError('请先切换到 main 并解决合并冲突。')
    if git('status', '--porcelain', '--', str(VERSION)):
        raise ValueError('版本文件已有修改，请先核对。脚本会自动填写新版本号。')
    git('fetch', '--no-tags', 'origin', 'refs/heads/main:refs/remotes/origin/main')
    if git('rev-list', 'HEAD..origin/main'):
        raise ValueError('远程 main 有新提交，请先同步后再发布。')
    current = VERSION.read_text(encoding='utf-8-sig').strip()
    versions = [current, git('show', 'origin/main:Client/version.txt')]
    tags = git('ls-remote', '--tags', '--refs', 'origin', 'refs/tags/v*')
    versions.extend(tag for tag in re.findall(r'refs/tags/v(\S+)', tags) if re.fullmatch(PATTERN, tag))
    highest = max(versions, key=number)
    print(f'当前版本 {current}，新版本必须高于 {highest}。')
    while True:
        version = input('输入新版本号，直接回车取消 > ').strip().removeprefix('v')
        if not version:
            return
        if re.fullmatch(PATTERN, version) and number(version) > number(highest) and not git('tag', '-l', 'v'+version):
            break
        print('版本格式错误、未递增或标签已存在，请重新输入。')
    tag = 'v' + version
    print('推送目标', git('remote', 'get-url', '--push', 'origin'))
    print('待推送提交', git('log', '--oneline', 'origin/main..HEAD') or '无')
    print('已暂存文件', git('diff', '--cached', '--name-status') or '无')
    print('自动加入的文件', VERSION)
    files = FILES.copy()
    if not git('ls-tree', 'HEAD', '--', 'Packaging/Uninstall.cs') and Path('Packaging/Uninstall.cs').is_file():
        files.extend(['Packaging/Uninstall.cs', 'Packaging/publish.ps1', '.gitignore'])
    additions = [str(VERSION)]
    for path in files:
        staged = git('diff', '--cached', '--name-only', '--', path)
        if staged and git('diff', '--name-only', '--', path):
            raise ValueError(f'{path} 有部分暂存的修改，请先核对。')
        if not staged and git('status', '--porcelain', '--', path):
            additions.append(path)
            print(path)
    excluded = [':(exclude)' + path for path in files]
    omitted = git('diff', '--name-status', '--', '.', *excluded)
    new = git('ls-files', '--others', '--exclude-standard', '--', '.', *excluded)
    if omitted or new:
        print('以下本地改动不会发布（已暂存部分仍会发布）')
        print(omitted, new, sep=chr(10))
    if len(additions) == 1 and not git('diff', '--cached', '--name-only') and not git('log', '--oneline', 'origin/main..HEAD'):
        raise ValueError('只有版本号变化，已停止发布。请先核对本次要发布的代码。')
    confirm = 'SKIP' if omitted or new else 'Y'
    if input(f'发布 HexBB {tag}？输入 {confirm} 确认，回车取消 > ').strip().upper() != confirm:
        return
    previous = VERSION.read_bytes()
    before = git('rev-parse', 'HEAD')
    try:
        VERSION.write_bytes((version+'\n').encode('ascii'))
        git('add', '--', *additions)
        git('commit', '-m', 'Release HexBB ' + tag)
    except BaseException:
        if git('rev-parse', 'HEAD') == before:
            VERSION.write_bytes(previous)
            git('restore', '--staged', '--', *additions)
        raise
    try:
        git('push', '--atomic', 'origin', 'HEAD:refs/heads/main', 'HEAD:refs/tags/'+tag)
    except subprocess.CalledProcessError:
        print('本地提交已保留。核对远程状态后可重试同一版本，执行以下命令')
        print(f'git push --atomic origin HEAD:refs/heads/main HEAD:refs/tags/{tag}')
        raise
    print(f'{tag} 已推送，请等待 GitHub Actions 构建。')
    print('https://github.com/JikoSchnee/HexBB/actions')


if __name__ == '__main__':
    try:
        release()
    except (OSError, ValueError, subprocess.CalledProcessError, EOFError, KeyboardInterrupt) as error:
        sys.exit(f'发布已停止。{error}')
