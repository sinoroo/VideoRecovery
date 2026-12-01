using FluentAssertions;
using VideoRecovery.Infrastructure.FFmpeg;
using Xunit;

namespace VideoRecovery.UnitTests;

public sealed class FrameIntegrityParserTests
{
    // ffprobe -show_format -show_packets -show_frames -show_log 16 -of json 축약 형태.
    // 프레임 0.0667에 디코더 오류, 패킷 0.1333은 프레임을 만들지 못함(누락).
    private const string Json = """
        {
          "packets_and_frames": [
            { "type": "packet", "pts_time": "0.000000", "flags": "K__" },
            { "type": "frame", "key_frame": 1, "pts_time": "0.000000", "logs": [] },
            { "type": "packet", "pts_time": "0.033333", "flags": "___" },
            { "type": "frame", "key_frame": 0, "pts_time": "0.033333", "logs": [] },
            { "type": "packet", "pts_time": "0.066667", "flags": "___" },
            { "type": "frame", "key_frame": 0, "pts_time": "0.066667",
              "logs": [
                { "level": 16, "message": "[h264 @ 000001] error while decoding MB 39 27, bytestream 69446" },
                { "level": 32, "message": "[h264 @ 000001] concealing 4930 DC, 4930 AC, 4930 MV errors in P frame" }
              ] },
            { "type": "packet", "pts_time": "0.133333", "flags": "___" },
            { "type": "packet", "pts_time": "0.100000", "flags": "___" },
            { "type": "frame", "key_frame": 0, "pts_time": "0.100000", "logs": [] }
          ],
          "format": { "start_time": "0.000000" }
        }
        """;

    [Fact]
    public void Parse_MapsErrorsAndMissingFramesToPtsOrderedSlots()
    {
        // Act
        var map = FrameIntegrityParser.Parse("clip.mp4", Json);

        // Assert
        map.Available.Should().BeTrue();
        map.Frames.Should().HaveCount(5);
        map.Frames.Select(f => f.PtsSeconds).Should().BeInAscendingOrder();
        map.Frames[0].IsKeyFrame.Should().BeTrue();

        map.Frames[2].HasDecodeError.Should().BeTrue();
        map.Frames[2].Message.Should().Be("h264: error while decoding MB 39 27, bytestream 69446");

        map.Frames[4].Decoded.Should().BeFalse();
        map.Frames[4].IsDirectlyDamaged.Should().BeTrue();

        map.ErrorFrameCount.Should().Be(1);
        map.MissingFrameCount.Should().Be(1);
    }

    [Fact]
    public void Parse_NormalizesTimesByFormatStart()
    {
        // Arrange
        const string json = """
            {
              "packets_and_frames": [
                { "type": "packet", "pts_time": "1.400000", "flags": "K__" },
                { "type": "frame", "pts_time": "1.400000", "logs": [] }
              ],
              "format": { "start_time": "1.400000" }
            }
            """;

        // Act
        var map = FrameIntegrityParser.Parse("clip.ts", json);

        // Assert
        map.Frames.Should().ContainSingle().Which.PtsSeconds.Should().BeApproximately(0, 1e-9);
    }

    [Fact]
    public void Parse_NoPackets_ReturnsUnavailable()
    {
        var map = FrameIntegrityParser.Parse("clip.mp4", """{ "packets_and_frames": [] }""");

        map.Available.Should().BeFalse();
        map.Error.Should().NotBeNullOrEmpty();
    }
}
