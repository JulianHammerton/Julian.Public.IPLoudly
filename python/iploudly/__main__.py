"""Command line: ``python -m iploudly 192.168.1.10`` or ``python -m iploudly apple tiger moon river``.

Add ``--seed TEXT`` (or set the ``IPLOUDLY_SEED`` environment variable) to scramble the words
so they only decode to the right address with the same seed.
"""

from __future__ import annotations

import ipaddress
import os
import sys
from typing import List, Optional, Tuple

from .core import ip_to_words, words_to_ip

SEED_ENV = "IPLOUDLY_SEED"

USAGE = (
    "usage: python -m iploudly [--seed TEXT] <ip-address>\n"
    "       python -m iploudly [--seed TEXT] <word> <word> ...   (4 words for IPv4, 16 for IPv6)\n"
    f"The seed scrambles the words; it can also be set with the {SEED_ENV} environment variable."
)


def _parse_args(args: List[str]) -> Tuple[Optional[str], List[str]]:
    seed = os.environ.get(SEED_ENV) or None
    rest: List[str] = []
    i = 0
    while i < len(args):
        arg = args[i]
        if arg in ("-s", "--seed"):
            if i + 1 >= len(args):
                raise ValueError(f"{arg} needs a value")
            seed = args[i + 1]
            i += 2
            continue
        if arg.startswith("--seed="):
            seed = arg[len("--seed="):]
        else:
            rest.append(arg)
        i += 1
    return seed, rest


def main(argv: Optional[List[str]] = None) -> int:
    args = sys.argv[1:] if argv is None else argv
    if not args or args[0] in ("-h", "--help"):
        print(USAGE)
        return 0 if args else 2
    try:
        seed, args = _parse_args(args)
        if not args:
            print(USAGE)
            return 2
        if len(args) == 1:
            try:
                ipaddress.ip_address(args[0].strip())
            except ValueError:
                print(words_to_ip(args, seed=seed))
            else:
                print(ip_to_words(args[0], seed=seed))
        else:
            print(words_to_ip(args, seed=seed))
    except ValueError as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
