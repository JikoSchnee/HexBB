import asyncio,json,unittest
from unittest.mock import patch,AsyncMock
from records import Records,roster,parse


def team(start,groups):
    return [dict(summonerId=start+i,teamParticipantId=g,championId=157,puuid='p'+str(start+i)) for i,g in enumerate(groups)]


game=dict(teamOne=team(1,[1,1,1,2,2]),teamTwo=team(6,[1,1,3,None,0]),gameId=7)
me=dict(summonerId=6)

def match(i):
    return dict(gameId=i,gameDuration=350,gameCreation=1700000000000,queueId=2400,participants=[dict(championId=157,
        stats=dict(win=True,kills=2,deaths=0,assists=3,item0=5,totalMinionsKilled=4,neutralMinionsKilled=1))])


class TestRecords(unittest.IsolatedAsyncioTestCase):
    @patch('records.client_status',return_value=((1,2),'连接文件为空'))
    async def test_live_reconnect(self,status):
        from unittest.mock import MagicMock,AsyncMock
        session=MagicMock()
        response=session.get.return_value.__aenter__.return_value
        response.status=200
        response.json=AsyncMock(return_value=dict(activePlayer=dict(riotId='me'),allPlayers=[
            dict(riotId='enemy',team='CHAOS'),dict(riotId='me',team='ORDER')]))
        r=Records(session,lambda:None,lambda *args:None,{})
        await r.poll()
        self.assertEqual([p['name'] for p in r.rows],['me','enemy'])
        self.assertEqual(r.rows[1]['group'],'未知')
        gen=r.gen
        await r.poll()
        self.assertEqual(gen,r.gen)
        r.command([gen,1]);await asyncio.wait_for(r.detail,1)
        status.return_value=((3,4),'已启动')
        r.connect=lambda:('local',None)
        r.get=AsyncMock(return_value={'phase':'Lobby'})
        self.assertIn('等待进入对局',await r.poll())
        self.assertFalse(r.rows)

    @patch('records.client_status',return_value=((1,2),'公开版不读取登录凭据'))
    async def test_public_status_explained(self,status):
        outputs=[]
        r=Records(None,lambda:None,lambda k,v:outputs.append((k,json.loads(v))),{})
        r.fallback=AsyncMock(return_value='等待游戏')
        await r.poll()
        career=[v for k,v in outputs if k=='career'][-1]
        self.assertIn('公开版',career['message'])
        self.assertEqual(r.career_message,status.return_value[1])

    def test_groups(self):
        rows=roster(game,me)
        self.assertEqual([r['group'] for r in rows],['2排 A']*2+['—','未知','未知']+['3排 A']*3+['2排 B']*2)
        self.assertEqual(roster(game,{}),[])
        for n in (4,5):
            self.assertEqual(roster(dict(teamOne=team(6,[2]*n)),me)[0]['group'],str(n)+'排 A')

    def test_match(self):
        g=match(0)
        g['participants'].insert(0,dict(puuid='p1'))
        g['participants'][1]['puuid']='p6'
        row=parse(g,'p6',{}, {'5':'装备'})
        self.assertEqual((row['items'],row['cs'],row['mode']),('装备',5,'海克斯大乱斗'))
        g['gameDuration']=70
        self.assertEqual(parse(g,'p6',{}, {})['result'],'重开')

    @patch('records.client_status',new=lambda:((1,2),'已启动'))
    @patch('records.data.cached',return_value={})
    async def test_pages(self,_):
        events=[]
        r=Records(None,lambda:('local',None),lambda k,v:events.append((k,json.loads(v))),{})
        r.aliases={'157':'Yasuo'}
        async def get(path):
            if 'gameflow' in path:return dict(phase='InProgress',gameData=game)
            if 'current-summoner' in path:return me
            if 'matches' in path:
                if '/p1/' in path:return {}
                start=int(path.split('begIndex=')[1].split('&')[0])
                return dict(games=dict(games=[match(i) for i in range(start,start+20)]))
            return {}
        r.get=get
        await r.poll()
        await asyncio.gather(*r.tasks)
        self.assertEqual(len(r.cache[0]),20)
        self.assertEqual(r.rows[5]['state'],'战绩不可用')
        r.command([r.gen,0]);await r.detail
        self.assertEqual(len(events[-1][1]['games']),100)
        await r.poll()
        self.assertEqual(len(r.cache[0]),100)
        old=r.gen;r.command([]);r.command([old,0]);self.assertIsNone(r.detail)

    @patch('records.client_status',return_value=((1,), 'ok'))
    async def test_career(self,_):
        events=[]
        r=Records(None,lambda:('local',None),lambda k,v:events.append(json.loads(v)),{})
        profile=dict(gameName='test',tagLine='12',puuid='p6')
        async def get(path):
            if 'current-summoner' in path:return profile
            if 'gameflow' in path:return dict(phase='Lobby')
            if 'matches' in path:
                start=int(path.split('begIndex=')[1].split('&')[0])
                return dict(games=dict(games=[match(i) for i in range(start,start+20)]))
            return dict(queueMap=dict(RANKED_SOLO_5x5=dict(wins=3,losses=1)))
        r.get=get
        await r.poll();await r.career_task
        self.assertEqual(len(events[-1]['games']),100)
        self.assertEqual(events[-1]['row']['ranks'][0][1],'75.0%')
        profile=dict(gameName='other',puuid='p7')
        await r.poll();await r.career_task
        self.assertEqual(events[-1]['row']['name'],'other')
        profile={};await r.poll();self.assertEqual(events[-1]['games'],[])

if __name__=='__main__':unittest.main()
