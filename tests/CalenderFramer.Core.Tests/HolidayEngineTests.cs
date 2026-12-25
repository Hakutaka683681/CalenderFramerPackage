using CalenderFramer.Core.Calendar;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Core.Tests;

public class HolidayEngineTests
{
    [Fact]
    public void Year2027_Contains17ExpectedHolidays()
    {
        var holidays = HolidayEngine.GetHolidaysForYear(2027);
        holidays.Should().HaveCount(17);

        HolidayEngine.GetHolidayName(2027, 1, 1).Should().Be("元日");
        HolidayEngine.GetHolidayName(2027, 1, 11).Should().Be("成人の日");
        HolidayEngine.GetHolidayName(2027, 3, 21).Should().Be("春分の日");
        HolidayEngine.GetHolidayName(2027, 3, 22).Should().Be("振替休日");
        HolidayEngine.GetHolidayName(2027, 9, 20).Should().Be("敬老の日");
        HolidayEngine.GetHolidayName(2027, 9, 23).Should().Be("秋分の日");
        HolidayEngine.GetHolidayName(2027, 11, 23).Should().Be("勤労感謝の日");
        HolidayEngine.GetHolidayName(2027, 1, 4).Should().BeEmpty();
    }

    [Fact]
    public void Year2026_HandlesGwSubstituteAndCitizensHoliday()
    {
        HolidayEngine.GetHolidayName(2026, 5, 6).Should().Be("振替休日");
        HolidayEngine.GetHolidayName(2026, 9, 22).Should().Be("国民の休日");
    }

    [Fact]
    public void Years2020And2021_HandleOlympicSpecialCases()
    {
        HolidayEngine.GetHolidayName(2020, 7, 23).Should().Be("海の日");
        HolidayEngine.GetHolidayName(2020, 7, 24).Should().Be("スポーツの日");
        HolidayEngine.GetHolidayName(2020, 8, 10).Should().Be("山の日");

        HolidayEngine.GetHolidayName(2021, 7, 22).Should().Be("海の日");
        HolidayEngine.GetHolidayName(2021, 7, 23).Should().Be("スポーツの日");
        HolidayEngine.GetHolidayName(2021, 8, 8).Should().Be("山の日");
        HolidayEngine.GetHolidayName(2021, 8, 9).Should().Be("振替休日");
    }

    [Fact]
    public void Year2028AndPre2020_MatchEquinoxAndEmperorsBirthdayRules()
    {
        HolidayEngine.GetHolidayName(2028, 9, 22).Should().Be("秋分の日");
        HolidayEngine.GetHolidayName(2028, 3, 20).Should().Be("春分の日");
        HolidayEngine.GetHolidayName(2019, 2, 23).Should().BeEmpty();
        HolidayEngine.GetHolidayName(2020, 2, 23).Should().Be("天皇誕生日");
    }
}
