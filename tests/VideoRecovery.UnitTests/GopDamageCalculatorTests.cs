using FluentAssertions;
using VideoRecovery.Analysis;
using VideoRecovery.Core.Models;
using Xunit;

namespace VideoRecovery.UnitTests;

public sealed class GopDamageCalculatorTests
{
    /// <summary>30fps, 지정 키프레임/오류/누락 프레임으로 무결성 지도를 만든다.</summary>
    private static FrameIntegrityMap Map(int count, int[] keys, int[] errors, int[]? missing = null)
        => new()
        {
            FullPath = "clip.mp4",
            Available = true,
            Frames = Enumerable.Range(0, count).Select(i => new FrameIntegrityEntry
            {
                Index = i,
                PtsSeconds = i / 30.0,
                IsKeyFrame = keys.Contains(i),
                HasDecodeError = errors.Contains(i),
                Decoded = missing is null || !missing.Contains(i)
            }).ToList()
        };

    [Fact]
    public void Compute_DecodeErrorInPFrame_PropagatesUntilNextKeyFrame()
    {
        // Arrange — 031.MOV 초반: 키프레임 0,30,54 / 프레임 32 디코드 오류.
        var map = Map(84, keys: new[] { 0, 30, 54 }, errors: new[] { 32 });

        // Act
        var ranges = GopDamageCalculator.Compute(map);

        // Assert
        ranges.Should().ContainSingle();
        ranges[0].StartFrame.Should().Be(32);
        ranges[0].EndFrame.Should().Be(53);
        ranges[0].FrameLength.Should().Be(22);
        ranges[0].ErrorFrames.Should().Be(1);
        ranges[0].ReachesEnd.Should().BeFalse();
    }

    [Fact]
    public void Compute_MissingFrames_StartDamageRange()
    {
        // Arrange — 031.MOV 19.6s: 589~598 누락(frame num gap) → 618 키프레임까지 손상.
        var map = Map(640, keys: new[] { 0, 564, 577, 618 }, errors: new[] { 570 },
            missing: new[] { 571, 572, 573, 574, 575, 576, 589, 590, 591, 592, 593, 594, 595, 596, 597, 598 });

        // Act
        var ranges = GopDamageCalculator.Compute(map);

        // Assert
        ranges.Should().HaveCount(2);
        ranges[0].StartFrame.Should().Be(570);
        ranges[0].EndFrame.Should().Be(576);
        ranges[0].MissingFrames.Should().Be(6);
        ranges[1].StartFrame.Should().Be(589);
        ranges[1].EndFrame.Should().Be(617);
        ranges[1].MissingFrames.Should().Be(10);
    }

    [Fact]
    public void Compute_NoKeyFrameAfterError_ReachesEnd()
    {
        // Arrange
        var map = Map(50, keys: new[] { 0 }, errors: new[] { 40 });

        // Act
        var ranges = GopDamageCalculator.Compute(map);

        // Assert
        ranges.Should().ContainSingle();
        ranges[0].EndFrame.Should().Be(49);
        ranges[0].ReachesEnd.Should().BeTrue();
    }

    [Fact]
    public void Compute_DamagedKeyFrame_ContinuesIntoNextGop()
    {
        // Arrange — 키프레임 30 자체가 손상되면 다음 정상 키프레임(60)까지 이어진다.
        var map = Map(90, keys: new[] { 0, 30, 60 }, errors: new[] { 25, 30 });

        // Act
        var ranges = GopDamageCalculator.Compute(map);

        // Assert
        ranges.Should().ContainSingle();
        ranges[0].StartFrame.Should().Be(25);
        ranges[0].EndFrame.Should().Be(59);
    }

    [Fact]
    public void Compute_HealthyOrUnavailableMap_ReturnsEmpty()
    {
        GopDamageCalculator.Compute(Map(30, keys: new[] { 0 }, errors: Array.Empty<int>())).Should().BeEmpty();
        GopDamageCalculator.Compute(FrameIntegrityMap.Unavailable("x", "err")).Should().BeEmpty();
    }
}
