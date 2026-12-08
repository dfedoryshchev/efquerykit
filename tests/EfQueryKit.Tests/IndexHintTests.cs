using EfQueryKit.Hints;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EfQueryKit.Tests;

public class IndexHintTests
{
    [Fact]
    public void Inject_adds_force_index_after_from_table()
    {
        const string sql = "SELECT `w`.`Id` FROM `Widget` AS `w` WHERE `w`.`Status` = 1";
        var result = IndexHint.Inject(sql, "Widget", "ix_widget_status", IndexHintKind.Force);
        Assert.Contains("FROM `Widget` AS `w` FORCE INDEX (`ix_widget_status`)", result);
    }

    [Fact]
    public void Inject_adds_use_index_keyword()
    {
        const string sql = "SELECT `w`.`Id` FROM `Widget` AS `w`";
        var result = IndexHint.Inject(sql, "Widget", "ix_widget_status", IndexHintKind.Use);
        Assert.Contains("USE INDEX (`ix_widget_status`)", result);
    }

    [Fact]
    public void Inject_returns_unchanged_when_table_absent()
    {
        const string sql = "SELECT 1";
        Assert.Equal(sql, IndexHint.Inject(sql, "Widget", "ix", IndexHintKind.Force));
    }

    [Theory]
    [InlineData("Widget", "ix_widget_status")]
    [InlineData("Widget", "ix:status")]
    [InlineData("app:Widget", "ix_widget_status")]
    [InlineData("app:Widget", "ix:a:b")]
    public void Tag_round_trips_through_parser(string table, string index)
    {
        using var db = new HintContext();
        var sql = db.Widgets.UseIndex(table, index).ToQueryString();

        var tag = sql.Split('\n')
            .Select(l => l.TrimStart('-', ' ').TrimEnd('\r'))
            .Single(l => l.StartsWith(IndexHintExtensions.TagPrefix, StringComparison.Ordinal));
        Assert.True(IndexHintExtensions.TryParseTag(tag, out var parsedTable, out var parsedIndex, out var kind));
        Assert.Equal(table, parsedTable);
        Assert.Equal(index, parsedIndex);
        Assert.Equal(IndexHintKind.Use, kind);
    }

    [Fact]
    public void Inject_keeps_a_colon_in_the_index_name()
    {
        const string sql = "SELECT `w`.`Id` FROM `Widget` AS `w`";
        var result = IndexHint.Inject(sql, "Widget", "ix:status", IndexHintKind.Force);
        Assert.Contains("FORCE INDEX (`ix:status`)", result);
    }

    [Theory]
    [InlineData("ix`) OR 1=1 -- ")]
    [InlineData("ix`")]
    [InlineData("ix\nstatus")]
    [InlineData("ix\0")]
    public void Inject_rejects_an_index_that_breaks_out_of_the_identifier(string index)
    {
        const string sql = "SELECT `w`.`Id` FROM `Widget` AS `w`";
        var ex = Assert.Throws<ArgumentException>(() => IndexHint.Inject(sql, "Widget", index, IndexHintKind.Force));
        Assert.Equal("index", ex.ParamName);
    }

    [Fact]
    public void Inject_rejects_an_index_longer_than_mysql_allows()
    {
        const string sql = "SELECT `w`.`Id` FROM `Widget` AS `w`";
        Assert.Throws<ArgumentException>(() => IndexHint.Inject(sql, "Widget", new string('i', 65), IndexHintKind.Force));
        Assert.Contains(new string('i', 64), IndexHint.Inject(sql, "Widget", new string('i', 64), IndexHintKind.Force));
    }

    [Theory]
    [InlineData("Widget", "ix`) OR 1=1 -- ")]
    [InlineData("Wid`get", "ix")]
    public void ForceIndex_rejects_a_name_that_breaks_out_of_the_identifier(string table, string index)
    {
        var source = Array.Empty<int>().AsQueryable();
        Assert.Throws<ArgumentException>(() => source.ForceIndex(table, index));
        Assert.Throws<ArgumentException>(() => source.UseIndex(table, index));
    }

    [Theory]
    [InlineData("2")]
    [InlineData("-1")]
    public void TryParseTag_rejects_an_unknown_kind(string kind)
    {
        var tag = $"{IndexHintExtensions.TagPrefix}{kind}:`Widget`:`ix`";
        Assert.False(IndexHintExtensions.TryParseTag(tag, out _, out _, out _));
    }

    private sealed class Widget
    {
        public int Id { get; set; }
    }

    private sealed class HintContext : DbContext
    {
        public DbSet<Widget> Widgets => Set<Widget>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
            => optionsBuilder.UseSqlite("DataSource=:memory:");
    }
}
