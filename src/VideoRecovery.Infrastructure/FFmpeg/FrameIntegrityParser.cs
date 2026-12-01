using System.Globalization;
using System.Text.Json;
using VideoRecovery.Core.Models;

namespace VideoRecovery.Infrastructure.FFmpeg;

/// <summary>
/// ffprobe <c>-show_packets -show_frames -show_log</c> JSON 출력을 <see cref="FrameIntegrityMap"/>로 변환한다.
/// 패킷(프레임 슬롯)과 디코드된 프레임을 pts로 대응시키고, 프레임에 첨부된 디코더 오류 로그를
/// 해당 프레임의 오류로 기록한다. 프레임을 만들지 못한 패킷은 누락 프레임으로 기록한다.
/// </summary>
public static class FrameIntegrityParser
{
    /// <summary>이 값 이하 레벨(AV_LOG_ERROR=16)의 디코더 로그를 오류로 본다.</summary>
    public const int ErrorLogLevel = 16;

    /// <summary>ffprobe JSON을 파싱한다. 모든 시각은 포맷 start_time 기준(ffmpeg 필터의 t와 동일)으로 정규화된다.</summary>
    /// <param name="path">대상 파일 경로.</param>
    /// <param name="json">ffprobe JSON 출력.</param>
    public static FrameIntegrityMap Parse(string path, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var formatStart = 0.0;
        if (root.TryGetProperty("format", out var format)
            && TryGetSeconds(format, "start_time", out var fs))
        {
            formatStart = fs;
        }

        if (!root.TryGetProperty("packets_and_frames", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            return FrameIntegrityMap.Unavailable(path, "ffprobe 출력에 패킷/프레임 정보가 없습니다.");
        }

        var packets = new List<PacketSlot>();
        var frames = new List<DecodedFrame>();

        foreach (var item in items.EnumerateArray())
        {
            var type = item.TryGetProperty("type", out var t) ? t.GetString() : null;
            if (type == "packet")
            {
                if (TryGetSeconds(item, "pts_time", out var pts) || TryGetSeconds(item, "dts_time", out pts))
                {
                    var flags = item.TryGetProperty("flags", out var f) ? f.GetString() ?? string.Empty : string.Empty;
                    packets.Add(new PacketSlot(pts - formatStart, flags.Contains('K')));
                }
            }
            else if (type == "frame")
            {
                if (TryGetSeconds(item, "pts_time", out var pts)
                    || TryGetSeconds(item, "best_effort_timestamp_time", out pts))
                {
                    frames.Add(new DecodedFrame(pts - formatStart, ReadErrorLogs(item)));
                }
            }
        }

        if (packets.Count == 0)
        {
            return FrameIntegrityMap.Unavailable(path, "비디오 패킷을 찾을 수 없습니다.");
        }

        packets.Sort((a, b) => a.Pts.CompareTo(b.Pts));
        var times = packets.Select(p => p.Pts).ToArray();
        var decoded = new bool[packets.Count];
        var messages = new string?[packets.Count];

        foreach (var frame in frames)
        {
            var idx = NearestIndex(times, frame.Pts);
            decoded[idx] = true;
            if (frame.Error is not null)
            {
                messages[idx] = messages[idx] is null ? frame.Error : $"{messages[idx]} / {frame.Error}";
            }
        }

        var entries = new List<FrameIntegrityEntry>(packets.Count);
        for (var i = 0; i < packets.Count; i++)
        {
            entries.Add(new FrameIntegrityEntry
            {
                Index = i,
                PtsSeconds = packets[i].Pts,
                IsKeyFrame = packets[i].IsKey,
                Decoded = decoded[i],
                HasDecodeError = messages[i] is not null,
                Message = messages[i] ?? (decoded[i] ? null : "디코더가 프레임을 출력하지 않음(누락/참조 손상)")
            });
        }

        return new FrameIntegrityMap { FullPath = path, Available = true, Frames = entries };
    }

    private static string? ReadErrorLogs(JsonElement frame)
    {
        if (!frame.TryGetProperty("logs", out var logs) || logs.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var errors = new List<string>();
        foreach (var log in logs.EnumerateArray())
        {
            var level = log.TryGetProperty("level", out var l) && l.ValueKind == JsonValueKind.Number ? l.GetInt32() : int.MaxValue;
            if (level > ErrorLogLevel)
            {
                continue;
            }

            var message = log.TryGetProperty("message", out var m) ? m.GetString() : null;
            if (!string.IsNullOrWhiteSpace(message))
            {
                errors.Add(StripContextPrefix(message.Trim()));
            }
        }

        return errors.Count == 0 ? null : string.Join(" / ", errors);
    }

    /// <summary>"[h264 @ 000001...] message" → "h264: message".</summary>
    private static string StripContextPrefix(string message)
    {
        if (message.StartsWith('[') && message.IndexOf(']') is var end and > 0)
        {
            var context = message[1..end];
            var at = context.IndexOf(" @ ", StringComparison.Ordinal);
            var name = at > 0 ? context[..at] : context;
            return $"{name}: {message[(end + 1)..].Trim()}";
        }

        return message;
    }

    private static int NearestIndex(double[] sorted, double value)
    {
        var idx = Array.BinarySearch(sorted, value);
        if (idx >= 0)
        {
            return idx;
        }

        idx = ~idx;
        if (idx <= 0)
        {
            return 0;
        }

        if (idx >= sorted.Length)
        {
            return sorted.Length - 1;
        }

        return value - sorted[idx - 1] <= sorted[idx] - value ? idx - 1 : idx;
    }

    private static bool TryGetSeconds(JsonElement el, string name, out double seconds)
    {
        seconds = 0;
        if (!el.TryGetProperty(name, out var v))
        {
            return false;
        }

        return v.ValueKind switch
        {
            JsonValueKind.Number => v.TryGetDouble(out seconds),
            JsonValueKind.String => double.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out seconds),
            _ => false
        };
    }

    private readonly record struct PacketSlot(double Pts, bool IsKey);

    private readonly record struct DecodedFrame(double Pts, string? Error);
}
