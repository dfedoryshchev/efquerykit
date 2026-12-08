using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace EfQueryKit.Hints;

/// <summary>
/// Tags a query so <see cref="IndexHintInterceptor"/> can inject a MySQL index hint into the
/// generated SQL. EF Core has no first-class index-hint API, so the hint travels as a query tag.
/// </summary>
public static partial class IndexHintExtensions
{
    internal const string TagPrefix = "efquerykit:index-hint:";

    /// <summary>Forces the given index for the query's main table.</summary>
    public static IQueryable<T> ForceIndex<T>(this IQueryable<T> source, string table, string index)
        => Tag(source, table, index, IndexHintKind.Force);

    /// <summary>Restricts the query's main table to the given index.</summary>
    public static IQueryable<T> UseIndex<T>(this IQueryable<T> source, string table, string index)
        => Tag(source, table, index, IndexHintKind.Use);

    private static IQueryable<T> Tag<T>(IQueryable<T> source, string table, string index, IndexHintKind kind)
    {
        ArgumentNullException.ThrowIfNull(source);
        IndexHint.ValidateName(table, nameof(table));
        IndexHint.ValidateName(index, nameof(index));
        return source.TagWith($"{TagPrefix}{(int)kind}:`{table}`:`{index}`");
    }

    internal static bool TryParseTag(string tag, out string table, out string index, out IndexHintKind kind)
    {
        table = index = string.Empty;
        kind = IndexHintKind.Force;
        if (!tag.StartsWith(TagPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var match = TagBody().Match(tag[TagPrefix.Length..]);
        if (!match.Success
            || !int.TryParse(match.Groups["kind"].ValueSpan, out var k)
            || !Enum.IsDefined((IndexHintKind)k))
        {
            return false;
        }

        kind = (IndexHintKind)k;
        table = match.Groups["table"].Value;
        index = match.Groups["index"].Value;
        return true;
    }

    [GeneratedRegex("^(?<kind>-?[0-9]+):`(?<table>[^`]+)`:`(?<index>[^`]+)`$")]
    private static partial Regex TagBody();
}
