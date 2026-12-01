using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VideoRecovery.Core.Abstractions.Analysis;
using VideoRecovery.Core.Abstractions.Infrastructure;
using VideoRecovery.Core.Enums;
using VideoRecovery.Core.Models;
using VideoRecovery.Recovery;
using Xunit;

namespace VideoRecovery.UnitTests;

public sealed class RecoveryValidatorTests
{
    private readonly Mock<IHealthAnalyzer> _healthAnalyzer = new();
    private readonly Mock<IFFmpegService> _ffmpeg = new();

    public RecoveryValidatorTests()
        => _ffmpeg.Setup(f => f.CompareFramesAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<FrameSimilarity>());

    private RecoveryValidator CreateSut()
        => new(_healthAnalyzer.Object, _ffmpeg.Object, NullLogger<RecoveryValidator>.Instance);

    /// <summary>031.MOV와 같은 구조: 프레임 32 디코드 오류 → 54번 키프레임 직전까지 전파(22프레임).</summary>
    private static HealthReport DamagedBefore(params FrameIntegrityEntry[] extra)
    {
        var range = TestData.Range(32, 53);
        return new HealthReport
        {
            FullPath = @"C:\videos\clip.mp4",
            Metadata = TestData.Metadata(),
            DecodeSegments = new[] { new DecodeSegment { StartFrame = 32, EndFrame = 53, IsError = true } },
            DamagedRanges = new[] { range },
            FrameIntegrity = new FrameIntegrityMap
            {
                FullPath = @"C:\videos\clip.mp4",
                Available = true,
                Frames = extra
            },
            Severity = HealthSeverity.Moderate
        };
    }

    /// <summary>0~99 프레임(30fps) PSNR 목록. 손상 구간(32~53)은 <paramref name="damagedPsnr"/>.</summary>
    private static IReadOnlyList<FrameSimilarity> Psnr(double damagedPsnr, double healthyPsnr = 45)
        => Enumerable.Range(0, 100)
            .Select(i => new FrameSimilarity
            {
                FrameIndex = i,
                PtsSeconds = i / 30.0,
                Psnr = i is >= 32 and <= 53 ? damagedPsnr : healthyPsnr
            })
            .ToList();

    [Fact]
    public async Task ValidateAsync_WhenDamagedFramesCarriedOverByReencode_ReportsNotImproved()
    {
        // Arrange — 디코드 오류는 0이 됐지만 손상 구간 화면이 원본과 같다(PSNR 42dB).
        _healthAnalyzer.Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Health(errorFrames: 0));
        _ffmpeg.Setup(f => f.CompareFramesAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Psnr(damagedPsnr: 42));
        var sut = CreateSut();

        // Act
        var result = await sut.ValidateAsync(TestData.RecoverySuccess(level: RecoveryLevel.FrameRecovery), DamagedBefore());

        // Assert
        result.FullyDecodable.Should().BeTrue();
        result.VisualCheckPerformed.Should().BeTrue();
        result.DamagedFramesChecked.Should().Be(22);
        result.ResidualDamagedFrames.Should().Be(22);
        result.ImprovementScore.Should().Be(0);
        result.Improved.Should().BeFalse();
        result.FullyRepaired.Should().BeFalse();
        result.Diagnosis.Should().Contain(d => d.Contains("은닉"));
    }

    [Fact]
    public async Task ValidateAsync_WhenDamagedFramesReplaced_ReportsFullRepair()
    {
        // Arrange — 손상 구간이 다른 화면(정상 프레임 유지)으로 교체됨(PSNR 14dB).
        _healthAnalyzer.Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Health(errorFrames: 0));
        _ffmpeg.Setup(f => f.CompareFramesAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Psnr(damagedPsnr: 14));
        var sut = CreateSut();

        // Act
        var result = await sut.ValidateAsync(TestData.RecoverySuccess(level: RecoveryLevel.FrameRecovery), DamagedBefore());

        // Assert
        result.ResidualDamagedFrames.Should().Be(0);
        result.ImprovementScore.Should().Be(1.0);
        result.FullyRepaired.Should().BeTrue();
        result.HealthyFramePsnr.Should().BeApproximately(45, 0.001);
    }

    [Fact]
    public async Task ValidateAsync_MissingOriginalFrames_AreExcludedFromVisualCheck()
    {
        // Arrange — 원본에서 프레임 40~41은 디코더가 출력하지 못함(비교 대상 없음).
        var before = DamagedBefore(
            new FrameIntegrityEntry { Index = 40, PtsSeconds = 40 / 30.0, Decoded = false },
            new FrameIntegrityEntry { Index = 41, PtsSeconds = 41 / 30.0, Decoded = false });
        _healthAnalyzer.Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Health(errorFrames: 0));
        _ffmpeg.Setup(f => f.CompareFramesAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Psnr(damagedPsnr: 14));
        var sut = CreateSut();

        // Act
        var result = await sut.ValidateAsync(TestData.RecoverySuccess(), before);

        // Assert
        result.DamagedFramesChecked.Should().Be(20);
    }

    [Fact]
    public async Task ValidateAsync_ReplacementSimilarToSlightDamage_IsNotCountedAsResidual()
    {
        // Arrange — 은닉 영역이 작은 프레임을 직전 프레임으로 교체하면 PSNR이 36dB 정도로 높게 나올 수 있다.
        // 정상 구간 재인코딩 PSNR(46dB)보다 충분히 낮으므로 원본 화면 잔존으로 보지 않는다.
        _healthAnalyzer.Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Health(errorFrames: 0));
        _ffmpeg.Setup(f => f.CompareFramesAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Psnr(damagedPsnr: 36, healthyPsnr: 46));
        var sut = CreateSut();

        // Act
        var result = await sut.ValidateAsync(TestData.RecoverySuccess(), DamagedBefore());

        // Assert
        result.ResidualDamagedFrames.Should().Be(0);
        result.FullyRepaired.Should().BeTrue();
    }

    [Fact]
    public async Task ValidateAsync_WhenFrameComparisonUnavailable_FallsBackToDecodeErrors()
    {
        // Arrange
        _healthAnalyzer.Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestData.Health(errorFrames: 0));
        var sut = CreateSut();

        // Act
        var result = await sut.ValidateAsync(TestData.RecoverySuccess(), DamagedBefore());

        // Assert
        result.VisualCheckPerformed.Should().BeFalse();
        result.ImprovementScore.Should().Be(1.0);
        result.Diagnosis.Should().Contain(d => d.Contains("비교를 수행하지 못해"));
    }

    [Fact]
    public async Task ValidateAsync_WhenRecoveryFailed_SkipsReanalysis()
    {
        // Arrange
        var sut = CreateSut();
        var recovery = TestData.RecoveryFailure();

        // Act
        var result = await sut.ValidateAsync(recovery, TestData.Health());

        // Assert
        result.Playable.Should().BeFalse();
        result.Improved.Should().BeFalse();
        _healthAnalyzer.Verify(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ValidateAsync_WhenErrorsReduced_ReportsImprovement()
    {
        // Arrange
        var before = TestData.Health(errorFrames: 10, severity: HealthSeverity.Severe);
        var after = TestData.Health(errorFrames: 0, severity: HealthSeverity.Healthy);
        _healthAnalyzer.Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(after);
        var sut = CreateSut();

        // Act
        var result = await sut.ValidateAsync(TestData.RecoverySuccess(), before);

        // Assert
        result.Playable.Should().BeTrue();
        result.FullyDecodable.Should().BeTrue();
        result.Improved.Should().BeTrue();
        result.ImprovementScore.Should().Be(1.0);
    }

    [Fact]
    public async Task ValidateAsync_WhenErrorsPartiallyReduced_ReportsPartialImprovement()
    {
        // Arrange
        var before = TestData.Health(errorFrames: 10, severity: HealthSeverity.Severe);
        var after = TestData.Health(errorFrames: 4, severity: HealthSeverity.Moderate);
        _healthAnalyzer.Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(after);
        var sut = CreateSut();

        // Act
        var result = await sut.ValidateAsync(TestData.RecoverySuccess(), before);

        // Assert — (10 - 4) / 10 = 0.6
        result.ImprovementScore.Should().BeApproximately(0.6, 0.0001);
        result.FullyDecodable.Should().BeFalse();
    }

    [Fact]
    public async Task ValidateAsync_WhenRecoveredHasNoVideoStream_NotPlayable()
    {
        // Arrange
        var after = TestData.Health(errorFrames: 0, withVideo: false);
        _healthAnalyzer.Setup(a => a.AnalyzeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(after);
        var sut = CreateSut();

        // Act
        var result = await sut.ValidateAsync(TestData.RecoverySuccess(), TestData.Health(errorFrames: 5));

        // Assert
        result.Playable.Should().BeFalse();
    }
}
