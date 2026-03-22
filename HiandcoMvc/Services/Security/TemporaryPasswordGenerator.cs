using System.Security.Cryptography;

namespace HiandcoMvc.Services.Security;

public class TemporaryPasswordGenerator : ITemporaryPasswordGenerator
{
    private const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Lower = "abcdefghijkmnopqrstuvwxyz";
    private const string Digits = "23456789";
    private const string Symbols = "!@#$%*_-";
    private const string All = Upper + Lower + Digits + Symbols;

    public string Generate(int length = 12)
    {
        if (length < 8)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "Temporary password length must be at least 8.");
        }

        var chars = new List<char>
        {
            GetRandomChar(Upper),
            GetRandomChar(Lower),
            GetRandomChar(Digits),
            GetRandomChar(Symbols)
        };

        while (chars.Count < length)
        {
            chars.Add(GetRandomChar(All));
        }

        Shuffle(chars);
        return new string(chars.ToArray());
    }

    private static char GetRandomChar(string source)
    {
        var index = RandomNumberGenerator.GetInt32(source.Length);
        return source[index];
    }

    private static void Shuffle(IList<char> chars)
    {
        for (var index = chars.Count - 1; index > 0; index--)
        {
            var randomIndex = RandomNumberGenerator.GetInt32(index + 1);
            (chars[index], chars[randomIndex]) = (chars[randomIndex], chars[index]);
        }
    }
}
