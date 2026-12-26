using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Export;
using CalenderFramer.Core.Models;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Core.Tests;

public sealed class ExportFileNamingTests
{
    [Fact]
    public void PeriodTag_MatchesHtmlV20Convention()
    {
        ExportFileNaming.GetPeriodFileTag(2027, 1).Should().Be("2027");
        ExportFileNaming.GetPeriodFileTag(2027, 4).Should().Be("2027-2028_m04");
        ExportFileNaming.GetPeriodFileTag(2027, 12).Should().Be("2027-2028_m12");
    }

    [Theory]
    [InlineData(CalendarMode.Mode1M, "1m")]
    [InlineData(CalendarMode.Mode2M, "2m")]
    [InlineData(CalendarMode.Mode3M, "3m")]
    public void PdfAndRasterNames_MatchHtmlV20Convention(CalendarMode mode, string modeWire)
    {
        var state = CalendarState.CreateInitial();
        state.Year = 2027;
        state.StartMonth = 4;
        state.Mode = mode;
        state.SelectedSheetIndex = 2;
        state.Sheets = CalendarGenerator.BuildSheetsForMode(mode, null, 4).ToList();

        // PDF
        state.Cover.Enabled = false;
        ExportFileNaming.GetDefaultFileName(state, ExportFormat.Pdf, ExportScope.All, false)
            .Should().Be($"CalenderFramer_2027-2028_m04_{modeWire}_all.pdf");
        ExportFileNaming.GetDefaultFileName(state, ExportFormat.Pdf, ExportScope.Single, false)
            .Should().Be($"CalenderFramer_2027-2028_m04_{modeWire}_sheet03.pdf");

        state.Cover.Enabled = true;
        ExportFileNaming.GetDefaultFileName(state, ExportFormat.Pdf, ExportScope.All, false)
            .Should().Be($"CalenderFramer_2027-2028_m04_{modeWire}_all_with_cover.pdf");
        ExportFileNaming.GetDefaultFileName(state, ExportFormat.Pdf, ExportScope.Single, true)
            .Should().Be($"CalenderFramer_2027-2028_m04_{modeWire}_cover.pdf");

        // JPG / PNG
        ExportFileNaming.GetDefaultFileName(state, ExportFormat.Jpg, ExportScope.All, false)
            .Should().Be($"CalenderFramer_2027-2028_m04_{modeWire}_JPG_all.zip");
        ExportFileNaming.GetDefaultFileName(state, ExportFormat.Png, ExportScope.All, false)
            .Should().Be($"CalenderFramer_2027-2028_m04_{modeWire}_PNG_all.zip");
        ExportFileNaming.GetDefaultFileName(state, ExportFormat.Jpg, ExportScope.Single, false)
            .Should().Be($"CalenderFramer_2027-2028_m04_{modeWire}_sheet03.jpg");
        ExportFileNaming.GetDefaultFileName(state, ExportFormat.Png, ExportScope.Single, true)
            .Should().Be($"CalenderFramer_2027-2028_m04_{modeWire}_cover.png");

        ExportFileNaming.WillProduceZipArchive(state, ExportFormat.Jpg, ExportScope.All, false).Should().BeTrue();
        ExportFileNaming.WillProduceZipArchive(state, ExportFormat.Pdf, ExportScope.All, false).Should().BeFalse();
        ExportFileNaming.WillProduceZipArchive(state, ExportFormat.Png, ExportScope.Single, false).Should().BeFalse();

        // ZIP エントリ名
        ExportFileNaming.GetZipCoverEntryName("2027-2028_m04", mode, ExportFormat.Png)
            .Should().Be($"CalenderFramer_2027-2028_m04_{modeWire}_00_cover.png");
        ExportFileNaming.GetZipSheetEntryName("2027-2028_m04", mode, 0, ExportFormat.Jpg)
            .Should().Be($"CalenderFramer_2027-2028_m04_{modeWire}_sheet01.jpg");
    }
}
