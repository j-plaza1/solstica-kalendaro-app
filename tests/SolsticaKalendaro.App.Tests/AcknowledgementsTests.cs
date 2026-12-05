using System.Globalization;
using System.Resources;
using SolsticaKalendaro.App.Resources.Strings;
using Xunit;

namespace SolsticaKalendaro.App.Tests;

/// <summary>
/// The acknowledgements page, in each of the four languages: every string it shows is in every
/// string file, and the list of testers names the same fourteen people in the same order.
///
/// The list is one string per language because two of its entries carry that language's article
/// and plural (<i>els Andreus</i>, <i>la Andreuoj</i>). Taking those off leaves the name itself,
/// which is the same in all four.
/// </summary>
public class AcknowledgementsTests
{
    public static TheoryData<string> Languages => new() { "ca", "es", "en", "eo" };

    /// <summary>The fourteen, alphabetically, each as it is named without article or plural.</summary>
    private static readonly string[] Testers =
    [
        "Adrià", "Alba", "Albert", "Amanda", "Andreu", "Anna", "Emma",
        "Gerard", "Josep", "Maria", "Marina", "Marta", "Montse", "Roser",
    ];

    /// <summary>Each language's article for a family named in the plural, its plural ending, and its "and".</summary>
    private static readonly Dictionary<string, (string Article, string Plural, string And)> Grammar = new()
    {
        ["ca"] = ("els ", "s", " i "),
        ["es"] = ("los ", "s", " y "),
        ["en"] = ("the ", "s", " and "),
        ["eo"] = ("la ", "oj", " kaj "),
    };

    private static readonly string[] NewKeys =
    [
        nameof(AppStrings.MenuAcknowledgements),
        nameof(AppStrings.SectionEsperanto),
        nameof(AppStrings.AcknowledgementsEsperanto),
        nameof(AppStrings.SectionTesting),
        nameof(AppStrings.AcknowledgementsTesting),
        nameof(AppStrings.AcknowledgementsTesters),
    ];

    /// <summary>
    /// The language's own file and nothing behind it. Asking through the resource manager would
    /// fall back to the Catalan, and a key missing from one file would pass for present.
    /// </summary>
    private static ResourceSet OwnFile(string code) =>
        AppStrings.ResourceManager.GetResourceSet(
            code == "ca" ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(code),
            createIfNotExists: true, tryParents: false)
        ?? throw new InvalidOperationException($"There is no string file for {code}.");

    [Theory]
    [MemberData(nameof(Languages))]
    public void EveryFileHasThePage(string code)
    {
        ResourceSet own = OwnFile(code);

        foreach (string key in NewKeys.Append(nameof(AppStrings.HintMenu)))
            Assert.False(string.IsNullOrWhiteSpace(own.GetString(key)), $"{code} has no {key}.");

        Assert.Contains("{0}", own.GetString(nameof(AppStrings.AcknowledgementsTesting)), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void TheSameFourteenInTheSameOrder(string code)
    {
        var (article, plural, and) = Grammar[code];
        string list = OwnFile(code).GetString(nameof(AppStrings.AcknowledgementsTesters))!;

        int last = list.LastIndexOf(and, StringComparison.Ordinal);
        Assert.True(last > 0, $"The {code} list does not end in \"{and.Trim()}\".");

        string[] entries = [.. list[..last].Split(", "), list[(last + and.Length)..]];
        string[] names = entries
            .Select(entry => entry.StartsWith(article, StringComparison.Ordinal)
                && entry.EndsWith(plural, StringComparison.Ordinal)
                    ? entry[article.Length..^plural.Length]
                    : entry)
            .ToArray();

        Assert.Equal(Testers, names);
    }
}
