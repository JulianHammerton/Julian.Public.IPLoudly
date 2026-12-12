using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace IPLoudly
{
    /// <summary>
    /// Reversible mapping between IP addresses and plain-English words. Each byte of the
    /// address becomes one word from a fixed list of 256 simple words, so IPv4 is 4 words and
    /// IPv6 is 16 words. The word list is shared with the Python package, so both produce
    /// identical output.
    /// <para>An optional <c>seed</c> (any text, e.g. a project name or shared secret) scrambles
    /// the mapping, so the same words decode to a different address under a different seed.</para>
    /// </summary>
    public static class IpWords
    {
        public const int IPv4WordCount = 4;
        public const int IPv6WordCount = 16;

        private static readonly Regex Separators = new Regex(@"[\s\-,._/]+", RegexOptions.Compiled);
        private static readonly Regex StrictIPv4 = new Regex(
            @"^(25[0-5]|2[0-4][0-9]|1[0-9]{2}|[1-9]?[0-9])(\.(25[0-5]|2[0-4][0-9]|1[0-9]{2}|[1-9]?[0-9])){3}$",
            RegexOptions.Compiled);

        private static readonly string[] WordArray = LoadWords();
        private static readonly Dictionary<string, int> Index =
            WordArray.Select((w, i) => (w, i)).ToDictionary(p => p.w, p => p.i, StringComparer.Ordinal);
        private static readonly Dictionary<string, string> ByPrefix =
            WordArray.ToDictionary(w => w.Substring(0, 3), w => w, StringComparer.Ordinal);

        /// <summary>The 256 words; the word at index <c>n</c> represents byte value <c>n</c>.</summary>
        public static IReadOnlyList<string> Words => WordArray;

        private static string[] LoadWords()
        {
            using var stream = typeof(IpWords).Assembly.GetManifestResourceStream("IPLoudly.words.txt")
                ?? throw new InvalidOperationException("Embedded word list not found.");
            using var reader = new StreamReader(stream);
            var words = reader.ReadToEnd()
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(w => w.Trim())
                .Where(w => w.Length > 0)
                .ToArray();
            if (words.Length != 256 || words.Distinct(StringComparer.Ordinal).Count() != 256)
                throw new InvalidOperationException("words.txt must contain exactly 256 unique words.");
            return words;
        }

        /// <summary>Parses an IPv4 (strict dotted-decimal) or IPv6 address string.</summary>
        public static IPAddress ParseAddress(string ip)
        {
            if (ip == null) throw new ArgumentNullException(nameof(ip));
            var text = ip.Trim();
            if (text.Contains("%"))
                throw new FormatException("IPv6 scope/zone IDs (the '%...' suffix) cannot be encoded.");
            if (text.Contains(":"))
            {
                if (IPAddress.TryParse(text, out var v6) && v6.AddressFamily == AddressFamily.InterNetworkV6)
                    return v6;
            }
            else if (StrictIPv4.IsMatch(text))
            {
                return IPAddress.Parse(text);
            }
            throw new FormatException($"'{ip}' is not a valid IPv4 or IPv6 address.");
        }

        /// <summary>
        /// Returns the words for an address (4 for IPv4, 16 for IPv6). A non-empty
        /// <paramref name="seed"/> scrambles the words; decode them with the same seed.
        /// </summary>
        public static string[] ToWordList(IPAddress address, string? seed = null)
        {
            if (address == null) throw new ArgumentNullException(nameof(address));
            if (address.AddressFamily == AddressFamily.InterNetworkV6 && address.ScopeId != 0)
                throw new FormatException("IPv6 scope/zone IDs cannot be encoded.");
            var bytes = address.GetAddressBytes();
            if (!string.IsNullOrEmpty(seed))
                bytes = Scrambler.For(seed!).Scramble(bytes);
            return bytes.Select(b => WordArray[b]).ToArray();
        }

        /// <summary>Returns the words for an address string (4 for IPv4, 16 for IPv6).</summary>
        public static string[] ToWordList(string ip, string? seed = null) => ToWordList(ParseAddress(ip), seed);

        /// <summary>Converts an IP address to a string of plain-English words.</summary>
        public static string ToWords(IPAddress address, string separator = " ", string? seed = null) =>
            string.Join(separator, ToWordList(address, seed));

        /// <summary>Converts an IP address string to a string of plain-English words.</summary>
        public static string ToWords(string ip, string separator = " ", string? seed = null) =>
            string.Join(separator, ToWordList(ip, seed));

        /// <summary>
        /// Converts words back to the raw address bytes (4 or 16 bytes). <paramref name="seed"/>
        /// must match the seed used to produce the words (null or empty for unscrambled).
        /// </summary>
        public static byte[] ToBytes(IEnumerable<string> words, string? seed = null)
        {
            if (words == null) throw new ArgumentNullException(nameof(words));
            var tokens = words
                .SelectMany(part => Separators.Split(part.Trim().ToLowerInvariant()))
                .Where(t => t.Length > 0)
                .ToList();
            if (tokens.Count != IPv4WordCount && tokens.Count != IPv6WordCount)
                throw new FormatException(
                    $"expected {IPv4WordCount} words (IPv4) or {IPv6WordCount} words (IPv6), got {tokens.Count}");
            var bytes = new byte[tokens.Count];
            for (var i = 0; i < tokens.Count; i++)
            {
                if (!Index.TryGetValue(tokens[i], out var value))
                {
                    var hint = tokens[i].Length >= 3 && ByPrefix.TryGetValue(tokens[i].Substring(0, 3), out var h)
                        ? $" (did you mean '{h}'?)"
                        : "";
                    throw new FormatException($"'{tokens[i]}' is not in the word list{hint}");
                }
                bytes[i] = (byte)value;
            }
            return string.IsNullOrEmpty(seed) ? bytes : Scrambler.For(seed!).Unscramble(bytes);
        }

        /// <summary>Converts words back to an <see cref="IPAddress"/>.</summary>
        public static IPAddress ToAddress(IEnumerable<string> words, string? seed = null) =>
            new IPAddress(ToBytes(words, seed));

        /// <summary>Converts a string of words back to an <see cref="IPAddress"/>.</summary>
        public static IPAddress ToAddress(string words, string? seed = null) =>
            ToAddress(new[] { words ?? throw new ArgumentNullException(nameof(words)) }, seed);

        /// <summary>Converts words back to an IP address string (dotted IPv4 or compressed IPv6).</summary>
        public static string ToIp(IEnumerable<string> words, string? seed = null) => ToAddress(words, seed).ToString();

        /// <summary>Converts a string of words back to an IP address string.</summary>
        public static string ToIp(string words, string? seed = null) => ToAddress(words, seed).ToString();

        /// <summary>
        /// Keyed, reversible byte scrambling derived from a text seed. Mirrors the Python
        /// <c>_Scrambler</c> exactly (version 1):
        /// key = SHA-256(UTF-8(seed)); stream = SHA-256(key || uint32_be(n)) for n = 0, 1, ...;
        /// 16 Fisher-Yates permutations of 0..255 (one per byte position, j drawn from 0..i by
        /// rejection sampling single stream bytes); encoding chains positions:
        /// out[k] = perm[k][in[k] XOR out[k-1]], out[-1] = 0.
        /// </summary>
        private sealed class Scrambler
        {
            private static readonly object CacheLock = new object();
            private static readonly Dictionary<string, Scrambler> Cache = new Dictionary<string, Scrambler>(StringComparer.Ordinal);

            private readonly byte[][] _forward = new byte[IPv6WordCount][];
            private readonly byte[][] _inverse = new byte[IPv6WordCount][];

            public static Scrambler For(string seed)
            {
                lock (CacheLock)
                {
                    if (!Cache.TryGetValue(seed, out var scrambler))
                    {
                        if (Cache.Count >= 32) Cache.Clear();
                        scrambler = new Scrambler(seed);
                        Cache[seed] = scrambler;
                    }
                    return scrambler;
                }
            }

            private Scrambler(string seed)
            {
                using var sha = SHA256.Create();
                var key = sha.ComputeHash(new UTF8Encoding(false, true).GetBytes(seed));
                var block = Array.Empty<byte>();
                var pos = 0;
                uint counter = 0;
                byte Next()
                {
                    if (pos >= block.Length)
                    {
                        var input = new byte[key.Length + 4];
                        Buffer.BlockCopy(key, 0, input, 0, key.Length);
                        input[key.Length] = (byte)(counter >> 24);
                        input[key.Length + 1] = (byte)(counter >> 16);
                        input[key.Length + 2] = (byte)(counter >> 8);
                        input[key.Length + 3] = (byte)counter;
                        counter++;
                        block = sha.ComputeHash(input);
                        pos = 0;
                    }
                    return block[pos++];
                }

                for (var k = 0; k < IPv6WordCount; k++)
                {
                    var perm = new byte[256];
                    for (var i = 0; i < 256; i++) perm[i] = (byte)i;
                    for (var i = 255; i > 0; i--)
                    {
                        var n = i + 1;
                        var limit = 256 - (256 % n);
                        int r;
                        do { r = Next(); } while (r >= limit);
                        var j = r % n;
                        (perm[i], perm[j]) = (perm[j], perm[i]);
                    }
                    var inv = new byte[256];
                    for (var i = 0; i < 256; i++) inv[perm[i]] = (byte)i;
                    _forward[k] = perm;
                    _inverse[k] = inv;
                }
            }

            public byte[] Scramble(byte[] data)
            {
                var output = new byte[data.Length];
                byte prev = 0;
                for (var k = 0; k < data.Length; k++)
                    output[k] = prev = _forward[k][data[k] ^ prev];
                return output;
            }

            public byte[] Unscramble(byte[] data)
            {
                var output = new byte[data.Length];
                byte prev = 0;
                for (var k = 0; k < data.Length; k++)
                {
                    output[k] = (byte)(_inverse[k][data[k]] ^ prev);
                    prev = data[k];
                }
                return output;
            }
        }
    }
}
