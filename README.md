# IP Loudly

Say an IP address out loud (e.g. over Discord voice chat) as plain-English words, and turn
the words back into the address.

```
192.168.1.10   <->  ribbon panda actor attic
2001:db8::1    <->  cabin actor badge puzzle acorn acorn acorn acorn acorn acorn acorn acorn acorn acorn acorn actor
```

## Try it in your browser

**[Open the IP Loudly converter](https://julianhammerton.github.io/Julian.Public.IPLoudly/)**:
type an IP address to get the words, or type the words to get the IP back.
It uses the default word list (no seed) and runs entirely in your browser.

Jump straight to a conversion:
[192.168.1.10](https://julianhammerton.github.io/Julian.Public.IPLoudly/?q=192.168.1.10) ·
[127.0.0.1](https://julianhammerton.github.io/Julian.Public.IPLoudly/?q=127.0.0.1) ·
[2001:db8::1](https://julianhammerton.github.io/Julian.Public.IPLoudly/?q=2001:db8::1) ·
[ribbon panda actor attic](https://julianhammerton.github.io/Julian.Public.IPLoudly/?q=ribbon+panda+actor+attic)

GitHub does not allow text boxes or scripts inside a README, so the converter is a small
web page ([`docs/index.html`](docs/index.html)) published with GitHub Pages and linked from here.
You can also open `docs/index.html` straight from a local copy of the repository.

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

## Seed: scramble the words per project

Pass an optional **seed** (any text, such as a project or group name) to scramble the mapping.
With a seed, the same IP gives different words, and the same words decode to a different IP,
than with another seed or with no seed. Both sides must use the same seed to decode.

```
python -m iploudly 192.168.1.10                      # ribbon panda actor attic
python -m iploudly --seed projectA 192.168.1.10      # beetle pepper glove icicle
python -m iploudly --seed projectB 192.168.1.10      # piano arrow apron apple
python -m iploudly --seed projectB ribbon panda actor attic   # 123.83.233.83
```

The seed can also be set with the `IPLOUDLY_SEED` environment variable (`--seed` wins).
An empty seed means no scrambling, so existing word sequences keep working.

How it works: SHA-256 of the seed drives 16 seeded shuffles of the word list (one per byte
position), and each word also depends on the previous one, so a repeated byte (such as the
zeros in `2001:db8::1`) does not repeat the same word. Python and C# use the same algorithm,
checked by [`testdata/seeded_vectors.csv`](testdata/seeded_vectors.csv).

> Note: this is an encoding, not encryption. Anyone with the word list can decode the
> words. It hides the digits from a casual listener but it does not keep the address secret.
> A seed makes the words useless to someone who does not know the seed, but it is
> obfuscation, not strong encryption: anyone who knows (or guesses) the seed can decode.

## Python (3.9+, no dependencies)

```python
from iploudly import ip_to_words, words_to_ip

ip_to_words("192.168.1.10")             # 'ribbon panda actor attic'
ip_to_words("192.168.1.10", "-")        # 'ribbon-panda-actor-attic'
words_to_ip("Ribbon-Panda-Actor-Attic")   # '192.168.1.10'
ip_to_words("192.168.1.10", seed="projectA")               # 'beetle pepper glove icicle'
words_to_ip("beetle pepper glove icicle", seed="projectA")  # '192.168.1.10'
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
IpWords.ToWords("192.168.1.10", seed: "projectA");        // "beetle pepper glove icicle"
IpWords.ToIp("beetle pepper glove icicle", "projectA");   // "192.168.1.10"
```

Command line: `cd csharp && dotnet run --project IPLoudly.Cli -- 192.168.1.10`

Tests: `cd csharp && dotnet test`

## JavaScript (browser converter)

[`docs/iploudly.js`](docs/iploudly.js) is a dependency-free copy of the default (unseeded)
mapping used by the web page. It keeps its own copy of the word list, and its tests check that
copy against `words.txt` and the shared vectors.

Tests (Node.js 18+): `node --test docs/iploudly.test.js`
