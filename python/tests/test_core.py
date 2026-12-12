import csv
import ipaddress
import random
import unittest
from pathlib import Path

from iploudly import WORDS, ip_to_word_list, ip_to_words, words_to_bytes, words_to_ip
from iploudly.__main__ import main

REPO = Path(__file__).resolve().parents[2]


class WordListTests(unittest.TestCase):
    def test_has_256_unique_lowercase_alpha_words(self):
        self.assertEqual(len(WORDS), 256)
        self.assertEqual(len(set(WORDS)), 256)
        for w in WORDS:
            self.assertTrue(w.isalpha() and w.islower() and 3 <= len(w) <= 8, w)

    def test_first_three_letters_are_unique(self):
        self.assertEqual(len({w[:3] for w in WORDS}), 256)


class RoundTripTests(unittest.TestCase):
    def test_shared_vectors(self):
        with open(REPO / "testdata" / "vectors.csv", newline="") as f:
            for row in csv.DictReader(f):
                self.assertEqual(ip_to_words(row["ip"]), row["words"])
                self.assertEqual(words_to_ip(row["words"]), row["ip"])

    def test_every_byte_value_round_trips(self):
        for b in range(256):
            ip = f"{b}.{255 - b}.{b}.{(b * 7) % 256}"
            self.assertEqual(words_to_ip(ip_to_words(ip)), ip)

    def test_random_ipv4_and_ipv6(self):
        rng = random.Random(1234)
        for _ in range(2000):
            v4 = ipaddress.IPv4Address(rng.getrandbits(32))
            v6 = ipaddress.IPv6Address(rng.getrandbits(128))
            self.assertEqual(words_to_ip(ip_to_words(v4)), str(v4))
            self.assertEqual(words_to_ip(ip_to_words(v6)), str(v6))

    def test_word_counts(self):
        self.assertEqual(len(ip_to_word_list("1.2.3.4")), 4)
        self.assertEqual(len(ip_to_word_list("::1")), 16)


class ParsingTests(unittest.TestCase):
    def test_lenient_separators_and_case(self):
        for text in ["Ribbon-Panda-Actor-Attic", "ribbon, panda, actor, attic", " RIBBON  panda.actor_attic "]:
            self.assertEqual(words_to_ip(text), "192.168.1.10")
        self.assertEqual(words_to_ip(["ribbon", "panda", "actor", "attic"]), "192.168.1.10")

    def test_custom_separator(self):
        self.assertEqual(ip_to_words("1.2.3.4", "-"), "actor-alarm-album-anchor")

    def test_wrong_word_count(self):
        with self.assertRaises(ValueError):
            words_to_ip("ribbon panda actor")

    def test_unknown_word_suggests_close_match(self):
        with self.assertRaisesRegex(ValueError, "did you mean 'ribbon'"):
            words_to_ip("ribbons panda actor attic")

    def test_invalid_ip(self):
        for bad in ["256.1.1.1", "1.2.3", "hello", "fe80::1%eth0"]:
            with self.assertRaises(ValueError):
                ip_to_words(bad)

    def test_words_to_bytes(self):
        self.assertEqual(words_to_bytes("acorn actor zebra zipper"), bytes([0, 1, 254, 255]))


class SeedTests(unittest.TestCase):
    def test_seeded_vectors(self):
        with open(REPO / "testdata" / "seeded_vectors.csv", newline="", encoding="utf-8") as f:
            rows = list(csv.DictReader(f))
        self.assertTrue(rows)
        for row in rows:
            self.assertEqual(ip_to_words(row["ip"], seed=row["seed"]), row["words"])
            self.assertEqual(words_to_ip(row["words"], seed=row["seed"]), row["ip"])

    def test_seeded_round_trip(self):
        rng = random.Random(99)
        for _ in range(500):
            for ip in (ipaddress.IPv4Address(rng.getrandbits(32)), ipaddress.IPv6Address(rng.getrandbits(128))):
                self.assertEqual(words_to_ip(ip_to_words(ip, seed="projectA"), seed="projectA"), str(ip))

    def test_every_word_sequence_decodes_and_seeds_differ(self):
        words = "ribbon panda actor attic"
        self.assertNotEqual(words_to_ip(words, seed="projectA"), words_to_ip(words, seed="projectB"))
        self.assertNotEqual(words_to_ip(words, seed="projectA"), words_to_ip(words))
        self.assertNotEqual(ip_to_words("192.168.1.10", seed="projectA"), ip_to_words("192.168.1.10"))

    def test_empty_seed_is_unscrambled(self):
        self.assertEqual(ip_to_words("192.168.1.10", seed=""), "ribbon panda actor attic")
        self.assertEqual(words_to_ip("ribbon panda actor attic", seed=None), "192.168.1.10")

    def test_seed_must_be_text(self):
        with self.assertRaises(TypeError):
            ip_to_words("1.2.3.4", seed=123)


class CliTests(unittest.TestCase):
    def test_cli_both_directions(self):
        from contextlib import redirect_stdout
        from io import StringIO

        out = StringIO()
        with redirect_stdout(out):
            self.assertEqual(main(["192.168.1.10"]), 0)
            self.assertEqual(main(["ribbon", "panda", "actor", "attic"]), 0)
            self.assertEqual(main(["ribbon-panda-actor-attic"]), 0)
        self.assertEqual(out.getvalue().split("\n")[:3], ["ribbon panda actor attic", "192.168.1.10", "192.168.1.10"])

    def test_cli_seed(self):
        from contextlib import redirect_stdout
        from io import StringIO

        out = StringIO()
        with redirect_stdout(out):
            self.assertEqual(main(["--seed", "projectA", "192.168.1.10"]), 0)
            self.assertEqual(main(["--seed=projectA", "beetle", "pepper", "glove", "icicle"]), 0)
        self.assertEqual(out.getvalue().split("\n")[:2], [ip_to_words("192.168.1.10", seed="projectA"), "192.168.1.10"])


if __name__ == "__main__":
    unittest.main()
