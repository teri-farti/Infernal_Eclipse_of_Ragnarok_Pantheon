"""Verify the join snapshot independently of when the boss fires its next volley."""
import unittest

from test_multiplayer import check_reconnect


class ReconnectTests(unittest.TestCase):
    log = (
        "combat (1, {X:66028 Y:7927 Width:2200 Height:1320}, 9925, False)\n"
        "snapshot (1, {X:66028 Y:7927 Width:2200 Height:1320}, 9924, False) "
        "ai=1,10188,67128,8587 bolts=2 unique=2\n"
    )

    def test_wait_for_volley(self):
        check_reconnect(self.log)
        check_reconnect(self.log.replace("10188", "9925"))
        check_reconnect(self.log.replace("9924", "9865"))

    def test_bad_join_or_volley(self):
        for before, after in (
            ("9924", "9864"), ("combat (1", "combat (2"), ("ai=1", "ai=2"),
            ("67128", "67129"), ("10188", "8123"), ("combat ", "missing "),
            ("bolts=2", "bolts=3"), ("bolts=2 unique=2", "bolts=0 unique=0"),
        ):
            with self.subTest(change=before), self.assertRaises(RuntimeError):
                check_reconnect(self.log.replace(before, after))


if __name__ == "__main__":
    unittest.main()
