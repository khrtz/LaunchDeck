using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace LaunchDeck.Services;

internal sealed partial class SteamKeyValues
{
    public Dictionary<string, SteamKeyValues> Children { get; } = new(StringComparer.OrdinalIgnoreCase);
    public string? Value { get; private init; }
    public SteamKeyValues? this[string name] => Children.GetValueOrDefault(name);
    public string? Text(string name) => this[name]?.Value;

    public static SteamKeyValues Read(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(file);
        var tokens = Tokens().Matches(reader.ReadToEnd()).Select(match => match.Value)
            .Where(token => !token.StartsWith("//", StringComparison.Ordinal)).ToArray();
        int index = 0;
        return ReadBlock(tokens, ref index, nested: false, depth: 0);
    }

    private static SteamKeyValues ReadBlock(string[] tokens, ref int index, bool nested, int depth)
    {
        if (depth > 32) throw new InvalidDataException("Steam metadata is nested too deeply.");
        var node = new SteamKeyValues();
        while (index < tokens.Length)
        {
            string key = tokens[index++];
            if (key == "}" && nested) return node;
            if (key is "{" or "}" || index == tokens.Length)
                throw new InvalidDataException("Incomplete Steam metadata.");

            string value = tokens[index++];
            node.Children[Unquote(key)] = value switch
            {
                "{" => ReadBlock(tokens, ref index, nested: true, depth: depth + 1),
                "}" => throw new InvalidDataException("Missing Steam metadata value."),
                _ => new SteamKeyValues { Value = Unquote(value) }
            };
        }
        if (nested) throw new InvalidDataException("Incomplete Steam metadata.");
        return node;
    }

    private static string Unquote(string token)
    {
        if (!token.StartsWith('"')) return token;
        var value = new StringBuilder(token.Length);
        for (int i = 1; i < token.Length - 1; i++)
        {
            if (token[i] == '\\' && i + 1 < token.Length - 1 && token[i + 1] is '\\' or '"')
                i++;
            value.Append(token[i]);
        }
        return value.ToString();
    }

    [GeneratedRegex("""//[^\r\n]*|"(?:\\.|[^"\\])*"|[{}]|[^\s{}"]+""")]
    private static partial Regex Tokens();
}
