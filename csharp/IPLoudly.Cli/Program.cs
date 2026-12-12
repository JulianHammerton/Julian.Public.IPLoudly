using System;
using System.Collections.Generic;
using IPLoudly;

const string seedEnv = "IPLOUDLY_SEED";
const string usage =
    "usage: dotnet run --project IPLoudly.Cli -- [--seed TEXT] <ip-address>\n" +
    "       dotnet run --project IPLoudly.Cli -- [--seed TEXT] <word> <word> ...   (4 words for IPv4, 16 for IPv6)\n" +
    "The seed scrambles the words; it can also be set with the " + seedEnv + " environment variable.";

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine(usage);
    return args.Length == 0 ? 2 : 0;
}

var seed = Environment.GetEnvironmentVariable(seedEnv);
var rest = new List<string>();
for (var i = 0; i < args.Length; i++)
{
    if (args[i] is "-s" or "--seed")
    {
        if (i + 1 >= args.Length)
        {
            Console.Error.WriteLine($"error: {args[i]} needs a value");
            return 1;
        }
        seed = args[++i];
    }
    else if (args[i].StartsWith("--seed=", StringComparison.Ordinal))
        seed = args[i].Substring("--seed=".Length);
    else
        rest.Add(args[i]);
}

if (rest.Count == 0)
{
    Console.WriteLine(usage);
    return 2;
}

try
{
    if (rest.Count == 1 && IsAddress(rest[0]))
        Console.WriteLine(IpWords.ToWords(rest[0], seed: seed));
    else
        Console.WriteLine(IpWords.ToIp(rest, seed));
    return 0;
}
catch (FormatException ex)
{
    Console.Error.WriteLine($"error: {ex.Message}");
    return 1;
}

static bool IsAddress(string text)
{
    try { IpWords.ParseAddress(text); return true; }
    catch (FormatException) { return false; }
}
