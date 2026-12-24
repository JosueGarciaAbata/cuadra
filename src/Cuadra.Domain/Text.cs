using System.Globalization;
using System.Text;

namespace Cuadra.Domain;

public static class Text
{
    /// <summary>Upper case, no accents, trimmed: banks rarely keep accents or casing.</summary>
    public static string Normalize(string value)
    {
        var chars = value.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return new string(chars.ToArray()).ToUpperInvariant().Trim();
    }

    public static double JaroWinkler(string a, string b)
    {
        if (a == b) return 1;
        if (a.Length == 0 || b.Length == 0) return 0;

        var window = Math.Max(0, Math.Max(a.Length, b.Length) / 2 - 1);
        var inA = new bool[a.Length];
        var inB = new bool[b.Length];
        var matches = 0;

        for (var i = 0; i < a.Length; i++)
            for (var j = Math.Max(0, i - window); j < Math.Min(b.Length, i + window + 1); j++)
                if (!inB[j] && a[i] == b[j])
                {
                    inA[i] = inB[j] = true;
                    matches++;
                    break;
                }

        if (matches == 0) return 0;

        var left = a.Where((_, i) => inA[i]).ToArray();
        var right = b.Where((_, i) => inB[i]).ToArray();
        var transpositions = left.Where((c, i) => c != right[i]).Count() / 2.0;
        double m = matches;
        var jaro = (m / a.Length + m / b.Length + (m - transpositions) / m) / 3;

        var prefix = 0;
        while (prefix < 4 && prefix < a.Length && prefix < b.Length && a[prefix] == b[prefix]) prefix++;

        return jaro + prefix * 0.1 * (1 - jaro);
    }
}
