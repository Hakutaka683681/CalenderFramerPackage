using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Models;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Core.Tests;

public class CalendarGeneratorTests
{
    [Fact]
    public void GenerateMonthGrid_LeapYearAndNormalYearAndFixed42Cells()
    {
        var feb24 = CalendarGenerator.GenerateMonthGrid(2024, 2, WeekStart.Sunday);
        feb24.Should().HaveCount(42);
        feb24.Count(c => c.Date.HasValue).Should().Be(29);

        var feb26 = CalendarGenerator.GenerateMonthGrid(2026, 2, WeekStart.Sunday);
        feb26.Should().HaveCount(42);
        feb26.Count(c => c.Date.HasValue).Should().Be(28);
    }

    [Fact]
    public void GenerateMonthGrid_MondayStart_Places2027Jan1AtIndex4()
    {
        var monStart = CalendarGenerator.GenerateMonthGrid(2027, 1, WeekStart.Monday);
        monStart[4].Date.Should().Be(1);
        monStart[4].DayOfWeek.Should().Be(5); // Friday
    }

    [Fact]
    public void GenerateMonthGrid_IncludeHolidaysFlag_ControlsHolidayData()
    {
        var on = CalendarGenerator.GenerateMonthGrid(2027, 3, WeekStart.Sunday, includeHolidays: true);
        var off = CalendarGenerator.GenerateMonthGrid(2027, 3, WeekStart.Sunday, includeHolidays: false);

        var mar22 = on.Single(c => c.Date == 22);
        mar22.IsHoliday.Should().BeTrue();
        mar22.HolidayName.Should().Be("振替休日");

        off.Should().OnlyContain(c => !c.IsHoliday && c.HolidayName == string.Empty);
    }

    [Fact]
    public void StartMonthRollover_ComputesEffectiveYearPeriodAndMonths()
    {
        CalendarGenerator.GetEffectiveYear(2027, 4, 4).Should().Be(2027);
        CalendarGenerator.GetEffectiveYear(2027, 12, 4).Should().Be(2027);
        CalendarGenerator.GetEffectiveYear(2027, 1, 4).Should().Be(2028);
        CalendarGenerator.GetEffectiveYear(2027, 3, 4).Should().Be(2028);

        CalendarGenerator.GetPeriodLabel(2027, 1).Should().Be("2027");
        CalendarGenerator.GetPeriodLabel(2027, 4).Should().Be("2027 - 2028");

        CalendarGenerator.GetMonthsForSheet(CalendarMode.Mode1M, 0, 4).Should().Equal(4);
        CalendarGenerator.GetMonthsForSheet(CalendarMode.Mode1M, 11, 4).Should().Equal(3);
        CalendarGenerator.GetMonthsForSheet(CalendarMode.Mode3M, 3, 4).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void AprilStart2027_RollsOverToLeapFeb2028AndMarch20Equinox()
    {
        var febYear = CalendarGenerator.GetEffectiveYear(2027, 2, 4);
        febYear.Should().Be(2028);
        CalendarGenerator.GenerateMonthGrid(febYear, 2, WeekStart.Sunday).Count(c => c.Date.HasValue).Should().Be(29);

        var marYear = CalendarGenerator.GetEffectiveYear(2027, 3, 4);
        marYear.Should().Be(2028);
        var marGrid = CalendarGenerator.GenerateMonthGrid(marYear, 3, WeekStart.Sunday, includeHolidays: true);
        marGrid.Single(c => c.Date == 20).HolidayName.Should().Be("春分の日");
        marGrid.Single(c => c.Date == 21).IsHoliday.Should().BeFalse();
    }
}
