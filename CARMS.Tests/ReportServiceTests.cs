using CARMS.Api.Services;

namespace CARMS.Tests;

/// <summary>Quarter/Year range math that drives every report query.</summary>
public class ReportServiceTests
{
    [Theory]
    [InlineData(2026, 1, "January", "March")]
    [InlineData(2026, 2, "April", "June")]
    [InlineData(2026, 3, "July", "September")]
    [InlineData(2026, 4, "October", "December")]
    public void QuarterRange_starts_first_of_month_and_covers_three_months(
        int year, int quarter, string startMonth, string endMonth)
    {
        var (start, end) = ReportService.QuarterRange(year, quarter);

        Assert.Equal(new DateTime(year, (quarter - 1) * 3 + 1, 1), start);
        Assert.Equal(startMonth, start.ToString("MMMM"));
        Assert.Equal(endMonth, end.ToString("MMMM"));
        Assert.True(end > start);
    }

    [Fact]
    public void QuarterRange_end_includes_last_moment_of_quarter()
    {
        var (_, end) = ReportService.QuarterRange(2026, 1);

        // 23:59:59 of Mar 31 — an apprehension at any time in Q1 falls inside the range
        Assert.Equal(new DateTime(2026, 3, 31, 23, 59, 59), end);
    }

    [Fact]
    public void YearRange_spans_jan_1_to_dec_31()
    {
        var (start, end) = ReportService.YearRange(2026);

        Assert.Equal(new DateTime(2026, 1, 1), start);
        Assert.Equal(new DateTime(2026, 12, 31, 23, 59, 59), end);
    }

    [Theory]
    [InlineData(2026, 1, "January - March 2026")]
    [InlineData(2026, 4, "October - December 2026")]
    public void QuarterLabel_formats_first_and_last_month_of_quarter(
        int year, int quarter, string expected)
    {
        Assert.Equal(expected, ReportService.QuarterLabel(year, quarter));
    }

    [Fact]
    public void QuarterRange_wraps_year_end_correctly()
    {
        var (start, end) = ReportService.QuarterRange(2026, 4);

        Assert.Equal(new DateTime(2026, 10, 1), start);
        Assert.Equal(new DateTime(2027, 1, 1).AddSeconds(-1), end);
    }
}
