"""Reversible mapping between IP addresses and plain-English words.

Every byte of the address becomes one word from a fixed list of 256 simple
words (``words.txt``), so an IPv4 address is 4 words and an IPv6 address is
16 words. The same list is used by the C# implementation, so both languages
produce identical output.
"""

from __future__ import annotations

import ipaddress
import re
from importlib import resources
from typing import List, Sequence, Union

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


def ip_to_word_list(ip: IPInput) -> List[str]:
    """Return the words for ``ip`` as a list (4 for IPv4, 16 for IPv6)."""
    return [WORDS[b] for b in _parse_ip(ip).packed]


def ip_to_words(ip: IPInput, separator: str = " ") -> str:
    """Convert an IP address to a string of plain-English words."""
    return separator.join(ip_to_word_list(ip))


def _split(words: Union[str, Sequence[str]]) -> List[str]:
    if isinstance(words, str):
        parts = [words]
    else:
        parts = list(words)
    tokens: List[str] = []
    for part in parts:
        tokens.extend(t for t in _SEPARATORS.split(part.strip().lower()) if t)
    return tokens


def words_to_bytes(words: Union[str, Sequence[str]]) -> bytes:
    """Convert words back to the raw address bytes (4 or 16 bytes)."""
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
    return bytes(values)


def words_to_address(words: Union[str, Sequence[str]]) -> Union[ipaddress.IPv4Address, ipaddress.IPv6Address]:
    """Convert words back to an ``ipaddress`` object."""
    return ipaddress.ip_address(words_to_bytes(words))


def words_to_ip(words: Union[str, Sequence[str]]) -> str:
    """Convert words back to an IP address string (dotted IPv4 or RFC 5952 IPv6)."""
    return str(words_to_address(words))
