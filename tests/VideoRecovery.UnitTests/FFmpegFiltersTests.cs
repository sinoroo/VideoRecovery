using FluentAssertions;
using VideoRecovery.Infrastructure.FFmpeg;
using Xunit;

namespace VideoRecovery.UnitTests;

public sealed class FFmpegFiltersTests
{
    [Fact]
    public void BuildReplaceRangesFilter_SelectsOutRangesWithHalfFrameMarginAndResamples()
    {
        // Arrange — 프레임 32~53 @30fps.
        var ranges = new[] { TestData.Range(32, 53) };

        // Act
        var filter = FFmpegFilters.BuildReplaceRangesFilter(ranges, 30);

        // Assert — 1.066667-0.016667=1.05, 1.766667+0.016667=1.783333.
        filter.Should().Be(@"select='not(between(t\,1.05\,1.783333))',fps=30");
    }

    [Fact]
    public void BuildReplaceRangesFilter_MultipleRanges_AreSummed()
    {
        var filter = FFmpegFilters.BuildReplaceRangesFilter(
            new[] { TestData.Range(570, 576), TestData.Range(32, 53) }, 30);

        filter.Should().StartWith(@"select='not(between(t\,1.05\,1.783333)+between(t\,18.983333\,19.216667))'");
    }

    [Fact]
    public void BuildReplaceRangesFilter_RangeAtStart_PadsFromOriginalStart()
    {
        var filter = FFmpegFilters.BuildReplaceRangesFilter(new[] { TestData.Range(0, 9) }, 30);

        filter.Should().EndWith("fps=30:start_time=0");
    }

    [Fact]
    public void BuildReplaceRangesFilter_RangeReachingEnd_ClonesLastGoodFrame()
    {
        var filter = FFmpegFilters.BuildReplaceRangesFilter(new[] { TestData.Range(90, 99, reachesEnd: true) }, 30);

        // 10프레임 = 0.333333초.
        filter.Should().EndWith(",tpad=stop_mode=clone:stop_duration=0.333333");
    }

    [Fact]
    public void BuildReplaceRangesFilter_InvalidFps_Throws()
    {
        var act = () => FFmpegFilters.BuildReplaceRangesFilter(new[] { TestData.Range(1, 2) }, 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ParsePsnrMetadata_ParsesFramesTimesAndInfinity()
    {
        // Arrange
        const string text =
            "frame:0    pts:0       pts_time:0\n" +
            "lavfi.psnr.psnr_avg=47.62\n" +
            "frame:1    pts:512     pts_time:0.0333333\n" +
            "lavfi.psnr.psnr_avg=inf\n";

        // Act
        var result = FFmpegFilters.ParsePsnrMetadata(text);

        // Assert
        result.Should().HaveCount(2);
        result[0].Psnr.Should().BeApproximately(47.62, 1e-9);
        result[1].FrameIndex.Should().Be(1);
        result[1].PtsSeconds.Should().BeApproximately(0.0333333, 1e-9);
        double.IsPositiveInfinity(result[1].Psnr).Should().BeTrue();
    }

    [Fact]
    public void EscapeFilterPath_EscapesDriveColonAndBackslashes()
        => FFmpegFilters.EscapeFilterPath(@"C:\Temp\a.txt").Should().Be(@"C\:/Temp/a.txt");
}
