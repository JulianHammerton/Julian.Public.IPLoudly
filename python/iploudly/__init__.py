"""IP Loudly: say an IP address out loud as plain-English words, and back again."""

from .core import (
    IPv4_WORD_COUNT,
    IPv6_WORD_COUNT,
    WORDS,
    ip_to_word_list,
    ip_to_words,
    words_to_address,
    words_to_bytes,
    words_to_ip,
)

__all__ = [
    "IPv4_WORD_COUNT",
    "IPv6_WORD_COUNT",
    "WORDS",
    "ip_to_word_list",
    "ip_to_words",
    "words_to_address",
    "words_to_bytes",
    "words_to_ip",
]
