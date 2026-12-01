using System.Globalization;
using System.Text;
using VideoRecovery.Core.Models;

namespace VideoRecovery.Infrastructure.FFmpeg;

/// <summary>
/// ffmpeg 필터 문자열 빌더/결과 파서 모음. 순수 함수로 분리하여 단위 테스트가 가능하다.
/// </summary>
public static class FFmpegFilters
{
    /// <summary>
    /// 손상 구간 프레임을 제거하고(select) CFR 재샘플링(fps)으로 직전 정상 프레임을 반복시켜
    /// 시간 슬롯을 채우는 필터를 만든다. 구간이 영상 시작에 있으면 첫 정상 프레임으로 앞을 채우고,
    /// 영상 끝까지 이어지면 마지막 정상 프레임을 복제(tpad)하여 길이를 유지한다.
    /// </summary>
    /// <param name="ranges">제거할 손상 구간(시각은 포맷 시작 기준 초).</param>
    /// <param name="fps">출력 프레임레이트(0 이하이면 예외).</param>
    public static string BuildReplaceRangesFilter(IReadOnlyList<DamagedRange> ranges, double fps)
    {
        if (fps <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fps), "fps는 0보다 커야 합니다.");
        }

        var half = 0.5 / fps;
        var sb = new StringBuilder();

        var ordered = ranges.OrderBy(r => r.StartSeconds).ToList();
        if (ordered.Count > 0)
        {
            // t는 프레임 pts(초). 경계 오차를 피하려고 반 프레임 여유를 둔다(이웃 정상 프레임은 포함되지 않음).
            var terms = ordered.Select(r =>
                $"between(t\\,{F(Math.Max(0, r.StartSeconds - half))}\\,{F(r.EndSeconds + half)})");
            sb.Append("select='not(").Append(string.Join("+", terms)).Append(")',");
        }

        sb.Append("fps=").Append(F(fps));

        var first = ordered.FirstOrDefault();
        if (first is not null && first.StartFrame == 0)
        {
            // 시작부터 손상 → 원래 시작 시각부터 첫 정상 프레임으로 채운다.
            sb.Append(":start_time=").Append(F(first.StartSeconds));
        }

        var last = ordered.LastOrDefault();
        if (last is not null && last.ReachesEnd)
        {
            var duration = last.EndSeconds - last.StartSeconds + 1.0 / fps;
            sb.Append(",tpad=stop_mode=clone:stop_duration=").Append(F(duration));
        }

        return sb.ToString();
    }

    /// <summary>
    /// <c>metadata=print:key=lavfi.psnr.psnr_avg:file=...</c> 출력 파일 내용을 프레임별 PSNR 목록으로 변환한다.
    /// 형식: "frame:N pts:P pts_time:T" 다음 줄 "lavfi.psnr.psnr_avg=V". V가 inf이면 완전 동일.
    /// </summary>
    public static IReadOnlyList<FrameSimilarity> ParsePsnrMetadata(string text)
    {
        var result = new List<FrameSimilarity>();
        if (string.IsNullOrWhiteSpace(text))
        {
            return result;
        }

        long frame = -1;
        double time = 0;

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("frame:", StringComparison.Ordinal))
            {
                frame = -1;
                time = 0;
                foreach (var token in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (token.StartsWith("frame:", StringComparison.Ordinal))
                    {
                        long.TryParse(token[6..], NumberStyles.Integer, CultureInfo.InvariantCulture, out frame);
                    }
                    else if (token.StartsWith("pts_time:", StringComparison.Ordinal))
                    {
                        double.TryParse(token[9..], NumberStyles.Float, CultureInfo.InvariantCulture, out time);
                    }
                }
            }
            else if (frame >= 0 && line.StartsWith("lavfi.psnr.psnr_avg=", StringComparison.Ordinal))
            {
                var value = line["lavfi.psnr.psnr_avg=".Length..];
                var psnr = value.StartsWith("inf", StringComparison.OrdinalIgnoreCase)
                    ? double.PositiveInfinity
                    : double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN;

                if (!double.IsNaN(psnr))
                {
                    result.Add(new FrameSimilarity { FrameIndex = frame, PtsSeconds = time, Psnr = psnr });
                }

                frame = -1;
            }
        }

        return result;
    }

    /// <summary>작은따옴표로 감싼 필터 옵션 값에 넣을 파일 경로 이스케이프(C:\a\b → C\:/a/b).</summary>
    public static string EscapeFilterPath(string path)
        => path.Replace('\\', '/').Replace(":", "\\:", StringComparison.Ordinal);

    private static string F(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);
}
