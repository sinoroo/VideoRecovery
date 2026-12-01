using Microsoft.Extensions.Logging;
using VideoRecovery.Core.Abstractions.Analysis;
using VideoRecovery.Core.Abstractions.Infrastructure;
using VideoRecovery.Core.Models;

namespace VideoRecovery.Analysis;

/// <summary>
/// 프레임 이상 탐지기. 프레임 무결성 스캔(디코더 오류/누락 프레임)과 GOP 손상 전파를
/// 기반으로 프레임별 Analysis Score를 산출한다. 직접 오류/누락 프레임은 높은 점수,
/// 손상된 참조 프레임 때문에 화면이 오염된 후속 프레임은 그보다 약간 낮은 점수를 받는다.
/// 픽셀 단위 시각 분석은 OpenCV 연동(Phase 3)에서 확장한다.
/// </summary>
public sealed class FrameAnalyzer : IFrameAnalyzer
{
    private const double DirectDamageScore = 0.95;
    private const double PropagatedDamageScore = 0.8;
    private const double HealthyScore = 0.05;

    private readonly IFFprobeService _ffprobe;
    private readonly ILogger<FrameAnalyzer> _logger;

    public FrameAnalyzer(IFFprobeService ffprobe, ILogger<FrameAnalyzer> logger)
    {
        _ffprobe = ffprobe;
        _logger = logger;
    }

    public async Task<FrameAnalysisResult> AnalyzeAsync(string path, CancellationToken cancellationToken = default)
    {
        var map = await _ffprobe.ScanFrameIntegrityAsync(path, cancellationToken).ConfigureAwait(false);
        return FromIntegrity(map, GopDamageCalculator.Compute(map));
    }

    public FrameAnalysisResult FromIntegrity(FrameIntegrityMap map, IReadOnlyList<DamagedRange> damagedRanges)
    {
        var frames = new List<FrameAnomaly>();

        foreach (var range in damagedRanges)
        {
            foreach (var entry in map.Frames.Where(f => f.Index >= range.StartFrame && f.Index <= range.EndFrame))
            {
                var direct = entry.IsDirectlyDamaged;
                frames.Add(new FrameAnomaly
                {
                    FrameIndex = entry.Index,
                    PtsSeconds = entry.PtsSeconds,
                    AnomalyScore = direct ? DirectDamageScore : PropagatedDamageScore,
                    IsAnomaly = true,
                    Reason = direct
                        ? entry.Message ?? "디코드 오류"
                        : $"손상 참조 프레임 전파(프레임 {range.StartFrame}부터 다음 키프레임까지)"
                });
            }
        }

        _logger.LogInformation(
            "프레임 이상 탐지: {Path} — 손상 구간 {Ranges}개, 이상 프레임 {Count}개",
            map.FullPath, damagedRanges.Count, frames.Count);

        return new FrameAnalysisResult
        {
            FullPath = map.FullPath,
            Threshold = 0.5,
            Frames = frames
        };
    }

    /// <summary>테스트/시각 분석 단계에서 정상 프레임 점수를 생성할 때 사용하는 기본값.</summary>
    public static double DefaultHealthyScore => HealthyScore;
}
