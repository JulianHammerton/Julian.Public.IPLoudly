using System;
using System.IO;
using System.Linq;
using System.Net;
using IPLoudly;
using Xunit;

public class IpWordsTests
{
    [Fact]
    public void WordList_Has256UniqueWordsWithUniquePrefixes()
    {
        Assert.Equal(256, IpWords.Words.Count);
        Assert.Equal(256, IpWords.Words.Distinct().Count());
        Assert.Equal(256, IpWords.Words.Select(w => w.Substring(0, 3)).Distinct().Count());
        Assert.All(IpWords.Words, w => Assert.Matches("^[a-z]{3,8}$", w));
    }

    [Fact]
    public void SharedVectors_MatchPythonOutput()
    {
        var lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "vectors.csv")).Skip(1)
            .Where(l => l.Length > 0).ToList();
        Assert.NotEmpty(lines);
        foreach (var line in lines)
        {
            var comma = line.IndexOf(',');
            var ip = line.Substring(0, comma);
            var words = line.Substring(comma + 1);
            Assert.Equal(words, IpWords.ToWords(ip));
            Assert.Equal(ip, IpWords.ToIp(words));
        }
    }

    [Fact]
    public void RandomAddresses_RoundTrip()
    {
        var rng = new Random(1234);
        for (var i = 0; i < 2000; i++)
        {
            var v4 = new byte[4]; rng.NextBytes(v4);
            var v6 = new byte[16]; rng.NextBytes(v6);
            foreach (var bytes in new[] { v4, v6 })
            {
                var address = new IPAddress(bytes);
                Assert.Equal(address, IpWords.ToAddress(IpWords.ToWords(address)));
                Assert.Equal(address.ToString(), IpWords.ToIp(IpWords.ToWordList(address)));
            }
        }
    }

    [Theory]
    [InlineData("Ribbon-Panda-Actor-Attic")]
    [InlineData("ribbon, panda, actor, attic")]
    [InlineData(" RIBBON  panda.actor_attic ")]
    public void Decoding_IsLenientAboutCaseAndSeparators(string words) =>
        Assert.Equal("192.168.1.10", IpWords.ToIp(words));

    [Fact]
    public void CustomSeparator() =>
        Assert.Equal("actor-alarm-album-anchor", IpWords.ToWords("1.2.3.4", "-"));

    [Fact]
    public void WrongWordCount_Throws() =>
        Assert.Throws<FormatException>(() => IpWords.ToIp("ribbon panda actor"));

    [Fact]
    public void UnknownWord_SuggestsCloseMatch()
    {
        var ex = Assert.Throws<FormatException>(() => IpWords.ToIp("ribbons panda actor attic"));
        Assert.Contains("did you mean 'ribbon'", ex.Message);
    }

    [Theory]
    [InlineData("256.1.1.1")]
    [InlineData("1.2.3")]
    [InlineData("01.2.3.4")]
    [InlineData("0x7f.0.0.1")]
    [InlineData("hello")]
    [InlineData("fe80::1%eth0")]
    public void InvalidAddresses_Throw(string ip) =>
        Assert.Throws<FormatException>(() => IpWords.ToWords(ip));
}
