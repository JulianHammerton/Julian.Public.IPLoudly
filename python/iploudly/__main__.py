"""Command line: ``python -m iploudly 192.168.1.10`` or ``python -m iploudly apple tiger moon river``."""

from __future__ import annotations

import ipaddress
import sys
from typing import List, Optional

from .core import ip_to_words, words_to_ip

USAGE = (
    "usage: python -m iploudly <ip-address>\n"
    "       python -m iploudly <word> <word> ...   (4 words for IPv4, 16 for IPv6)"
)


def main(argv: Optional[List[str]] = None) -> int:
    args = sys.argv[1:] if argv is None else argv
    if not args or args[0] in ("-h", "--help"):
        print(USAGE)
        return 0 if args else 2
    try:
        if len(args) == 1:
            try:
                ipaddress.ip_address(args[0].strip())
            except ValueError:
                print(words_to_ip(args))
            else:
                print(ip_to_words(args[0]))
        else:
            print(words_to_ip(args))
    except ValueError as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
