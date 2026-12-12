"""Reversible mapping between IP addresses and plain-English words.

Every byte of the address becomes one word from a fixed list of 256 simple
words (``words.txt``), so an IPv4 address is 4 words and an IPv6 address is
16 words. The same list is used by the C# implementation, so both languages
produce identical output.

An optional *seed* (any text, e.g. a project name or shared secret) scrambles the
mapping: with a seed, the same words decode to a different address than they do
with another seed or with no seed. See ``_Scrambler`` for the exact algorithm,
which the C# implementation mirrors byte for byte.
"""

from __future__ import annotations

import hashlib
import ipaddress
import re
from functools import lru_cache
from importlib import resources
from typing import List, Optional, Sequence, Tuple, Union

IPv4_WORD_COUNT = 4
IPv6_WORD_COUNT = 16

IPInput = Union[str, ipaddress.IPv4Address, ipaddress.IPv6Address]

# Words may be separated by whitespace, hyphens, commas, dots, underscores or slashes.
_SEPARATORS = re.compile(r"[\s\-,._/]+")


def _load_words() -> List[str]:
    text = resources.files(__package__).joinpath("words.txt").read_text(encoding="utf-8")
    words = [line.strip() for line in text.splitlines() if line.strip()]
    if len(words) != 256 or len(set(words)) != 256:
        raise RuntimeError("words.txt must contain exactly 256 unique words")
    return words


WORDS: Sequence[str] = tuple(_load_words())
_INDEX = {word: i for i, word in enumerate(WORDS)}
_BY_PREFIX = {word[:3]: word for word in WORDS}


class _Scrambler:
    """Keyed, reversible byte scrambling derived from a text seed.

    Algorithm (version 1, shared with C#):

    * ``key = SHA-256(UTF-8(seed))``; a byte stream is ``SHA-256(key || uint32_be(n))``
      for ``n = 0, 1, 2, ...`` concatenated.
    * From that stream, 16 permutations of 0..255 are built, one per byte position,
      with a Fisher-Yates shuffle (``i`` from 255 down to 1, ``j`` drawn uniformly
      from ``0..i`` by rejection sampling one stream byte at a time).
    * Encoding chains the positions: ``out[k] = perm[k][in[k] XOR out[k-1]]`` with
      ``out[-1] = 0``, so changing one byte of the address changes that word and
      every word after it. Decoding reverses this exactly.
    """

    def __init__(self, seed: str) -> None:
        key = hashlib.sha256(seed.encode("utf-8")).digest()
        stream = self._stream(key)
        perms: List[Tuple[int, ...]] = []
        for _ in range(IPv6_WORD_COUNT):
            perm = list(range(256))
            for i in range(255, 0, -1):
                n = i + 1
                limit = 256 - (256 % n)
                while True:
                    r = next(stream)
                    if r < limit:
                        break
                j = r % n
                perm[i], perm[j] = perm[j], perm[i]
            perms.append(tuple(perm))
        self._forward = perms
        inverse = []
        for perm in perms:
            inv = [0] * 256
            for i, v in enumerate(perm):
                inv[v] = i
            inverse.append(tuple(inv))
        self._inverse = inverse

    @staticmethod
    def _stream(key: bytes):
        counter = 0
        while True:
            yield from hashlib.sha256(key + counter.to_bytes(4, "big")).digest()
            counter += 1

    def scramble(self, data: bytes) -> bytes:
        out = bytearray()
        prev = 0
        for k, b in enumerate(data):
            prev = self._forward[k][b ^ prev]
            out.append(prev)
        return bytes(out)

    def unscramble(self, data: bytes) -> bytes:
        out = bytearray()
        prev = 0
        for k, c in enumerate(data):
            out.append(self._inverse[k][c] ^ prev)
            prev = c
        return bytes(out)


@lru_cache(maxsize=32)
def _scrambler(seed: str) -> _Scrambler:
    return _Scrambler(seed)


def _check_seed(seed: Optional[str]) -> Optional[str]:
    if seed is None or seed == "":
        return None
    if not isinstance(seed, str):
        raise TypeError("seed must be a string or None")
    return seed


def _parse_ip(ip: IPInput) -> Union[ipaddress.IPv4Address, ipaddress.IPv6Address]:
    if isinstance(ip, (ipaddress.IPv4Address, ipaddress.IPv6Address)):
        address = ip
    elif isinstance(ip, str):
        try:
            address = ipaddress.ip_address(ip.strip())
        except ValueError:
            raise ValueError(f"'{ip}' is not a valid IPv4 or IPv6 address") from None
    else:
        raise TypeError("ip must be a string or an ipaddress.IPv4Address/IPv6Address")
    if getattr(address, "scope_id", None):
        raise ValueError("IPv6 scope/zone IDs (the '%...' suffix) cannot be encoded")
    return address


def ip_to_word_list(ip: IPInput, seed: Optional[str] = None) -> List[str]:
    """Return the words for ``ip`` as a list (4 for IPv4, 16 for IPv6).

    With a non-empty ``seed`` the words are scrambled; decode them with the same seed.
    """
    data = _parse_ip(ip).packed
    seed = _check_seed(seed)
    if seed is not None:
        data = _scrambler(seed).scramble(data)
    return [WORDS[b] for b in data]


def ip_to_words(ip: IPInput, separator: str = " ", seed: Optional[str] = None) -> str:
    """Convert an IP address to a string of plain-English words."""
    return separator.join(ip_to_word_list(ip, seed=seed))


def _split(words: Union[str, Sequence[str]]) -> List[str]:
    if isinstance(words, str):
        parts = [words]
    else:
        parts = list(words)
    tokens: List[str] = []
    for part in parts:
        tokens.extend(t for t in _SEPARATORS.split(part.strip().lower()) if t)
    return tokens


def words_to_bytes(words: Union[str, Sequence[str]], seed: Optional[str] = None) -> bytes:
    """Convert words back to the raw address bytes (4 or 16 bytes).

    ``seed`` must match the seed used to produce the words (``None`` for unscrambled).
    """
    seed = _check_seed(seed)
    tokens = _split(words)
    if len(tokens) not in (IPv4_WORD_COUNT, IPv6_WORD_COUNT):
        raise ValueError(
            f"expected {IPv4_WORD_COUNT} words (IPv4) or {IPv6_WORD_COUNT} words (IPv6), "
            f"got {len(tokens)}"
        )
    values = []
    for token in tokens:
        index = _INDEX.get(token)
        if index is None:
            hint = _BY_PREFIX.get(token[:3])
            suffix = f" (did you mean '{hint}'?)" if hint else ""
            raise ValueError(f"'{token}' is not in the word list{suffix}")
        values.append(index)
    data = bytes(values)
    if seed is not None:
        data = _scrambler(seed).unscramble(data)
    return data


def words_to_address(
    words: Union[str, Sequence[str]], seed: Optional[str] = None
) -> Union[ipaddress.IPv4Address, ipaddress.IPv6Address]:
    """Convert words back to an ``ipaddress`` object."""
    return ipaddress.ip_address(words_to_bytes(words, seed=seed))


def words_to_ip(words: Union[str, Sequence[str]], seed: Optional[str] = None) -> str:
    """Convert words back to an IP address string (dotted IPv4 or RFC 5952 IPv6)."""
    return str(words_to_address(words, seed=seed))
