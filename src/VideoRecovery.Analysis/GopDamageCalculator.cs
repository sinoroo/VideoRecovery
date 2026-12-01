using VideoRecovery.Core.Models;

namespace VideoRecovery.Analysis;

/// <summary>
/// GOP 기반 손상 전파 계산기. 인터 프레임(P/B)은 이전 프레임을 참조하므로, 한 프레임이
/// 디코드 오류(은닉)나 누락으로 손상되면 그 손상은 다음 키프레임(IDR)이 나오기 전까지 모든
/// 후속 프레임에 그대로 전파된다. 디코더는 첫 프레임에서만 오류를 보고하므로, 오류 프레임만
/// 손상으로 세면 "디코드는 정상인데 화면이 깨진" 프레임을 놓치게 된다.
/// </summary>
public static class GopDamageCalculator
{
    /// <summary>
    /// 무결성 지도에서 시각적 손상 구간을 계산한다. 각 구간은 직접 손상 프레임에서 시작해
    /// 다음 키프레임 직전(없으면 영상 끝)까지이며, 겹치거나 인접한 구간은 병합된다.
    /// </summary>
    public static IReadOnlyList<DamagedRange> Compute(FrameIntegrityMap map)
    {
        if (!map.Available || map.Frames.Count == 0)
        {
            return Array.Empty<DamagedRange>();
        }

        var frames = map.Frames;
        var ranges = new List<DamagedRange>();
        var i = 0;

        while (i < frames.Count)
        {
            if (!frames[i].IsDirectlyDamaged)
            {
                i++;
                continue;
            }

            var start = i;

            // 다음 키프레임 직전까지 전파. 키프레임 자체가 손상이면 그 GOP 전체로 이어진다.
            var end = start;
            while (end + 1 < frames.Count && !(frames[end + 1].IsKeyFrame && !frames[end + 1].IsDirectlyDamaged))
            {
                end++;
            }

            var errors = 0;
            var missing = 0;
            string? detail = null;
            for (var k = start; k <= end; k++)
            {
                if (frames[k].HasDecodeError)
                {
                    errors++;
                }

                if (!frames[k].Decoded)
                {
                    missing++;
                }

                detail ??= frames[k].Message;
            }

            ranges.Add(new DamagedRange
            {
                StartFrame = frames[start].Index,
                EndFrame = frames[end].Index,
                StartSeconds = frames[start].PtsSeconds,
                EndSeconds = frames[end].PtsSeconds,
                ErrorFrames = errors,
                MissingFrames = missing,
                ReachesEnd = end == frames.Count - 1,
                Detail = detail
            });

            i = end + 1;
        }

        return ranges;
    }
}
