using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Text.RegularExpressions;
using EventTicket.Application.Common;
using EventTicket.Application.Resources;
using EventTicket.Application.ViewModels;
using EventTicket.Domain.Constants;
using EventTicket.Domain.Enums;
using EventTicket.Tests.Setup;

namespace EventTicket.Tests.Localization;

/// <summary>Every text that the application uses must exist in all languages.</summary>
public partial class ResourceTests
{
    // The only places where a key is not written in the code itself. EnumAndRoleKeys has the keys they use.
    private static readonly string[] ComputedKeys = ["$\"{typeof(TEnum).Name}.{value}\"", "$\"Role.{role}\""];

    public static TheoryData<string> AllLanguages => [.. Languages.All];

    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void Every_text_exists_in_every_language(string language)
    {
        var texts = GetTexts(language);
        var expected = Languages.All.SelectMany(l => GetTexts(l).Keys).Union(UsedKeys());

        Assert.Empty(expected.Where(key => string.IsNullOrWhiteSpace(texts.GetValueOrDefault(key))).Order());
    }

    [Fact]
    public void There_are_no_unused_texts() =>
        Assert.Empty(GetTexts(Languages.Default).Keys.Except(UsedKeys()).Order());

    /// <summary>A missing {0} loses a value, and an extra one makes the page fail.</summary>
    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void Translations_have_the_same_placeholders(string language) =>
        Assert.All(GetTexts(language), text => Assert.Equal(Placeholders(text.Key), Placeholders(text.Value)));

    [Theory]
    [InlineData("az", "1.234,50 AZN")]
    [InlineData("en", "1,234.50 AZN")]
    [InlineData("ru", "1\u00A0234,50 AZN")]
    public void Prices_follow_the_language_and_always_show_AZN(string language, string expected)
    {
        using var _ = CurrentLanguage.Use(language);

        Assert.Equal(expected, 1234.5m.ToAzn());
    }

    [Fact]
    public void Texts_are_only_changed_until_the_end_of_the_scope()
    {
        using var outer = CurrentLanguage.Use(Languages.English);
        using (CurrentLanguage.Use(Languages.Russian))
        {
            Assert.Equal("Билеты", TestTexts.Localizer["Tickets"]);
        }

        Assert.Equal("Tickets", TestTexts.Localizer["Tickets"]);
    }

    private static Dictionary<string, string> GetTexts(string language)
    {
        var resources = new ResourceManager(typeof(Texts).FullName!, typeof(Texts).Assembly)
            .GetResourceSet(CultureInfo.GetCultureInfo(language), createIfNotExists: true, tryParents: false);

        Assert.NotNull(resources);
        return resources.Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);
    }

    private static string[] Placeholders(string text) =>
        Placeholder().Matches(text).Select(m => m.Value).Distinct().Order().ToArray();

    private static HashSet<string> UsedKeys()
    {
        var keys = SourceKeys().Concat(ModelKeys()).Concat(EnumAndRoleKeys()).ToHashSet();
        Assert.True(keys.Count > 400, "The keys were not found in the source code.");
        return keys;
    }

    private static IEnumerable<string> EnumAndRoleKeys() =>
    [
        .. Enum.GetValues<EventStatus>().Select(s => $"{nameof(EventStatus)}.{s}"),
        .. Enum.GetValues<OrderStatus>().Select(s => $"{nameof(OrderStatus)}.{s}"),
        .. Enum.GetValues<DiscountCodeStatus>().Select(s => $"{nameof(DiscountCodeStatus)}.{s}"),
        $"Role.{RoleNames.User}", $"Role.{RoleNames.Manager}", $"Role.{RoleNames.Admin}"
    ];

    /// <summary>The names and messages on the form models. The API models use the names of their fields.</summary>
    private static IEnumerable<string> ModelKeys() =>
        from type in typeof(Texts).Assembly.GetTypes()
        from property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        from attribute in property.GetCustomAttributes()
        let key = attribute switch
        {
            DisplayAttribute display => display.Name,
            DataTypeAttribute and not EmailAddressAttribute => null,
            ValidationAttribute validation => validation.ErrorMessage ?? ValidationMessages.GetKey(validation)
                ?? throw new InvalidOperationException($"{attribute} on {type.Name}.{property.Name} has no message."),
            _ => null
        }
        where key is not null
        select key;

    /// <summary>The literals in L["..."] and texts["..."] in all views and classes.</summary>
    private static IEnumerable<string> SourceKeys()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "EventTicket.sln")))
        {
            root = root.Parent ?? throw new InvalidOperationException("The source code was not found.");
        }

        var separator = Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(Path.Combine(root.FullName, "src"), "*.cs*", SearchOption.AllDirectories)
            .Where(f => Path.GetExtension(f) is ".cs" or ".cshtml" && !f.Contains($"{separator}obj{separator}"))
            .SelectMany(file => FindKeys(File.ReadAllText(file), Path.GetFileName(file)))
            .ToList();
    }

    private static IEnumerable<string> FindKeys(string source, string file)
    {
        foreach (Match start in Indexer().Matches(source))
        {
            var key = GetFirstArgument(source, start.Index + start.Length);
            if (ComputedKeys.Contains(key))
            {
                continue;
            }

            // Also finds both texts of L[count == 1 ? "..." : "..."].
            var literals = Literal().Matches(key);
            Assert.True(literals.Count > 0 && !key.Contains('$'), $"{file}: the test cannot read the key {key}.");
            foreach (Match literal in literals)
            {
                yield return Regex.Unescape(literal.Groups[1].Value);
            }
        }
    }

    private static string GetFirstArgument(string source, int start)
    {
        var depth = 0;
        for (var i = start; ; i++)
        {
            switch (source[i])
            {
                case '"':
                    i += Literal().Match(source, i).Length - 1;
                    break;
                case '(' or '[' or '{':
                    depth++;
                    break;
                case ',' or ']' when depth == 0:
                    return source[start..i].Trim();
                case ')' or ']' or '}':
                    depth--;
                    break;
            }
        }
    }

    [GeneratedRegex(@"\b(?:L|texts)\[")]
    private static partial Regex Indexer();

    [GeneratedRegex("""
        "((?:[^"\\]|\\.)*)"
        """)]
    private static partial Regex Literal();

    [GeneratedRegex(@"\{\d+[^}]*\}")]
    private static partial Regex Placeholder();
}
