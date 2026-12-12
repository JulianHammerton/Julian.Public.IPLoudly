using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace IPLoudly
{
    /// <summary>
    /// Reversible mapping between IP addresses and plain-English words. Each byte of the
    /// address becomes one word from a fixed list of 256 simple words, so IPv4 is 4 words and
    /// IPv6 is 16 words. The word list is shared with the Python package, so both produce
    /// identical output.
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

        /// <summary>Returns the words for an address (4 for IPv4, 16 for IPv6).</summary>
        public static string[] ToWordList(IPAddress address)
        {
            if (address == null) throw new ArgumentNullException(nameof(address));
            if (address.AddressFamily == AddressFamily.InterNetworkV6 && address.ScopeId != 0)
                throw new FormatException("IPv6 scope/zone IDs cannot be encoded.");
            return address.GetAddressBytes().Select(b => WordArray[b]).ToArray();
        }

        /// <summary>Returns the words for an address string (4 for IPv4, 16 for IPv6).</summary>
        public static string[] ToWordList(string ip) => ToWordList(ParseAddress(ip));

        /// <summary>Converts an IP address to a string of plain-English words.</summary>
        public static string ToWords(IPAddress address, string separator = " ") =>
            string.Join(separator, ToWordList(address));

        /// <summary>Converts an IP address string to a string of plain-English words.</summary>
        public static string ToWords(string ip, string separator = " ") =>
            string.Join(separator, ToWordList(ip));

        /// <summary>Converts words back to the raw address bytes (4 or 16 bytes).</summary>
        public static byte[] ToBytes(IEnumerable<string> words)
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
            return bytes;
        }

        /// <summary>Converts words back to an <see cref="IPAddress"/>.</summary>
        public static IPAddress ToAddress(IEnumerable<string> words) => new IPAddress(ToBytes(words));

        /// <summary>Converts a string of words back to an <see cref="IPAddress"/>.</summary>
        public static IPAddress ToAddress(string words) => ToAddress(new[] { words ?? throw new ArgumentNullException(nameof(words)) });

        /// <summary>Converts words back to an IP address string (dotted IPv4 or compressed IPv6).</summary>
        public static string ToIp(IEnumerable<string> words) => ToAddress(words).ToString();

        /// <summary>Converts a string of words back to an IP address string.</summary>
        public static string ToIp(string words) => ToAddress(words).ToString();
    }
}
