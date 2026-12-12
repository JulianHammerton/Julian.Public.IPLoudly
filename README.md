# IP Loudly

Say an IP address out loud (e.g. over Discord voice chat) as plain-English words, and turn
the words back into the address.

```
192.168.1.10   <->  ribbon panda actor attic
2001:db8::1    <->  cabin actor badge puzzle acorn acorn acorn acorn acorn acorn acorn acorn acorn acorn acorn actor
```

## How it works

Each byte of the address is replaced by one word from a fixed list of 256 simple English
words ([`python/iploudly/words.txt`](python/iploudly/words.txt)); word *n* stands for byte value *n*.

* IPv4 = 4 bytes = **4 words**; IPv6 = 16 bytes = **16 words**. Every IPv4 and IPv6 address
  can be mapped, and the mapping is exactly reversible.
* The words are common, concrete nouns (animals, food, everyday objects). The list avoids
  number words and common homophones (e.g. *bear/bare*, *flower/flour*), and **no two words
  share their first three letters**, so they are hard to mix up when heard.
* Decoding ignores case and accepts spaces, hyphens, commas, dots, underscores or slashes
  between words. An unknown word gives an error that suggests the closest word
  (`'ribbons' is not in the word list (did you mean 'ribbon'?)`).
* Python and C# both read the **same** `words.txt` (C# embeds it at build time), and both
  test suites check the shared vectors in [`testdata/vectors.csv`](testdata/vectors.csv),
  so the two languages always give the same output.

> Note: this is an encoding, not encryption. Anyone with the word list can decode the
> words. It hides the digits from a casual listener but it does not keep the address secret.

## Python (3.9+, no dependencies)

```python
from iploudly import ip_to_words, words_to_ip

ip_to_words("192.168.1.10")             # 'ribbon panda actor attic'
ip_to_words("192.168.1.10", "-")        # 'ribbon-panda-actor-attic'
words_to_ip("Ribbon-Panda-Actor-Attic")   # '192.168.1.10'
```

Command line (from `python/`, or anywhere after `pip install ./python`, which also installs an `iploudly` command):

```
python -m iploudly 192.168.1.10
python -m iploudly ribbon panda actor attic
```

Tests: `cd python && python -m pytest`

## C# (.NET Standard 2.0 library)

```csharp
using IPLoudly;

IpWords.ToWords("192.168.1.10");          // "ribbon panda actor attic"
IpWords.ToIp("ribbon panda actor attic");  // "192.168.1.10"
IpWords.ToAddress("ribbon panda actor attic"); // System.Net.IPAddress
```

Command line: `cd csharp && dotnet run --project IPLoudly.Cli -- 192.168.1.10`

Tests: `cd csharp && dotnet test`
