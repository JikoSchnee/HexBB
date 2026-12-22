import unittest
from lcu import parse_cmdline, _flag_value


class TestLcu(unittest.TestCase):
    def test_seraphine_cmdline(self):
        info = parse_cmdline([
            'LeagueClientUx.exe',
            '--app-port=57518',
            '--remoting-auth-token=test-token',
            '--rso_platform_id=HN1',
        ])
        self.assertEqual(info, dict(port=57518, token='test-token', server='HN1', source='cmdline'))

    def test_separate_flag_values(self):
        info = parse_cmdline([
            'LeagueClientUx.exe',
            '--app-port', '12345',
            '--remoting-auth-token', 'abc=123',
            '--rso_platform_id', 'TJ100',
        ])
        self.assertEqual(info['port'], 12345)
        self.assertEqual(info['token'], 'abc=123')
        self.assertEqual(info['server'], 'TJ100')

    def test_missing_token_is_not_connection(self):
        self.assertIsNone(parse_cmdline(['LeagueClientUx.exe', '--app-port=57518']))
        self.assertEqual(_flag_value(['--remoting-auth-token=x'], ('--remoting-auth-token',)), 'x')


if __name__ == '__main__':
    unittest.main()
