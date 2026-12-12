using System;
using IPLoudly;

const string usage =
    "usage: dotnet run --project IPLoudly.Cli -- <ip-address>\n" +
    "       dotnet run --project IPLoudly.Cli -- <word> <word> ...   (4 words for IPv4, 16 for IPv6)";

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    Console.WriteLine(usage);
    return args.Length == 0 ? 2 : 0;
}

try
{
    if (args.Length == 1 && IsAddress(args[0]))
        Console.WriteLine(IpWords.ToWords(args[0]));
    else
        Console.WriteLine(IpWords.ToIp(args));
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
