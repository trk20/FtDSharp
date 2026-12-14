using System.Globalization;
using System.Text.RegularExpressions;
using FtDSharp.CodeGen.Scanning;

namespace FtDSharp.CodeGen.SchemaBuilding;

/// <summary>
/// Doc comments built from tooltips, slider ranges, item names, and descriptions.
/// </summary>
internal static partial class DocComments
{
    private const int ListedNames = 4;

    /// <summary>
    /// Member doc. <see cref="IsUndocumented"/> is true when the game doesn't have any text for it.
    /// </summary>
    public static DocComment ForMember(UiLabels labels, SliderRange? range, string memberName)
    {
        var name = Clean(LabelWithoutValue(labels.Name));
        // Readable members frequently describe themselves with a bracketed unit or range followed by a clause eg "[°], after the
        // range is applied".
        if (Clean(labels.Description) is { } bracketed && LeadingBracket().Match(bracketed) is { Success: true } lead && name is not null)
        {
            var rest = bracketed[lead.Length..].TrimStart(',', ' ');
            return new DocComment(Sentence(rest.Length > 0 ? $"{name}, {rest}" : name), UnitRemark(lead.Groups["unit"].Value));
        }
        var summary = Clean(labels.Description) ?? name ?? Words(memberName);
        return new DocComment(Sentence(summary), range is null ? null : RangeText(range, UnitOf(labels.Name)));
    }

    /// <summary>"0 to 1" becomes a range, and anything else becomes a unit: "°" becomes "In degrees."</summary>
    private static string UnitRemark(string unit) =>
        unit.Contains(" to ", StringComparison.Ordinal) ? Sentence(unit) : $"In {UnitWord(unit)}.";

    private static string UnitWord(string unit) => unit switch
    {
        "°" => "degrees",
        "m" => "metres",
        "s" => "seconds",
        "%" => "percent",
        _ => unit,
    };

    public static bool IsUndocumented(UiLabels labels) => Clean(labels.Description) is null && Clean(LabelWithoutValue(labels.Name)) is null;

    /// <summary>Slider label without its value and unit: "Hold Distance {0}m" -> "Hold Distance".</summary>
    private static string? LabelWithoutValue(string? name) => name is null ? null : ValueAndUnit().Replace(name, "").Trim();

    /// <summary>Type doc built from its items. Uses their names and also their description when there is only one item.</summary>
    public static DocComment? ForItems(IReadOnlyList<ScannedItem> items)
    {
        var names = items.Select(i => i.DisplayName).Where(n => n.Length > 0).Distinct().Order(StringComparer.OrdinalIgnoreCase).ToList();
        if (names.Count == 0) return null;
        if (names.Count == 1 && FirstSentence(items[0].Description) is { } description) return new DocComment($"{names[0]}: {description}");
        return new DocComment(Sentence(ListOf(names)));
    }

    public static DocComment BaseOf(IReadOnlyList<string> derived) => new(Sentence($"Base of {ListOf(derived)}"));

    public static string ValuesOf(IReadOnlyList<string> holders) => Sentence($"Values of {ListOf(holders)}");

    private static string ListOf(IReadOnlyList<string> names) => names.Count switch
    {
        1 => names[0],
        <= ListedNames => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}",
        _ => $"{string.Join(", ", names.Take(ListedNames))} and {names.Count - ListedNames} more",
    };

    private static string? Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text == "!!!!") return null;
        text = text.Trim();
        if (text.StartsWith("LP: ", StringComparison.Ordinal) || text.StartsWith("MC: ", StringComparison.Ordinal)) text = text[4..].Trim();
        text = Placeholder().Replace(text, "").Trim();
        return text.Length == 0 ? null : text;
    }

    private static string? FirstSentence(string text)
    {
        if (Clean(text) is not { } clean) return null;
        int end = clean.IndexOf(". ", StringComparison.Ordinal);
        return Sentence(end < 0 ? clean : clean[..(end + 1)]);
    }

    private static string Sentence(string text)
    {
        text = char.ToUpperInvariant(text[0]) + text[1..];
        return text.EndsWith('.') || text.EndsWith('?') || text.EndsWith('!') ? text : text + ".";
    }

    /// <summary>
    /// Turns "AdvControllerInstaSpinFactor" into "Adv controller insta spin factor" for members without a description instead of leaving it blank.
    /// </summary>
    private static string Words(string name) =>
        CapitalStart().Replace(name.TrimStart('@'), " $0").Trim().ToLowerInvariant();

    /// <summary>
    /// Unit that directly follows the value in a slider label: "Hold Distance {0}m" is in metres. Only units that the
    /// game shows unscaled count. A "%" or "mm" label shows the stored value multiplied, so stating those units would be inaccurate.
    /// </summary>
    private static string? UnitOf(string? name)
    {
        if (name is null || UnitAfterPlaceholder().Match(name) is not { Success: true } match) return null;
        var unit = match.Groups["unit"].Value;
        return unit is "°" or "m" or "s" or "m/s" ? UnitWord(unit) : null;
    }

    private static string? RangeText(SliderRange range, string? unit)
    {
        string suffix = unit is null ? "" : " " + unit;
        return (range.Min, range.Max) switch
        {
            ({ } min, { } max) => $"{Number(min)} to {Number(max)}{suffix}.",
            ({ } min, null) => $"At least {Number(min)}{suffix}.",
            (null, { } max) => $"At most {Number(max)}{suffix}.",
            _ => null,
        };
    }

    private static string Number(double value) => ((float)value).ToString("G", CultureInfo.InvariantCulture);

    [GeneratedRegex(@"\{\d+(:[^}]*)?\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\{0(:[^}]*)?\}\s?(?<unit>[^\s{}]{1,4})$")]
    private static partial Regex UnitAfterPlaceholder();

    [GeneratedRegex(@"\{\d+(:[^}]*)?\}\S*")]
    private static partial Regex ValueAndUnit();

    [GeneratedRegex(@"^\[(?<unit>[^\]]+)\]")]
    private static partial Regex LeadingBracket();

    [GeneratedRegex(@"(?<=[a-z0-9])[A-Z]")]
    private static partial Regex CapitalStart();
}
