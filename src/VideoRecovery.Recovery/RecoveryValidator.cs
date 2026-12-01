using Microsoft.Extensions.Logging;
using VideoRecovery.Core.Abstractions.Analysis;
using VideoRecovery.Core.Abstractions.Infrastructure;
using VideoRecovery.Core.Abstractions.Recovery;
using VideoRecovery.Core.Models;

namespace VideoRecovery.Recovery;

/// <summary>
/// 복구 결과 검증기. 복구 결과물을 재분석하여 복구 전/후를 비교하고 개선 여부를 판정한다.
/// <para>
/// 디코드 오류 수만 비교하면 "은닉된 깨진 화면을 그대로 재인코딩한" 결과도 오류 0으로 보여
/// 100% 개선으로 오판한다. 따라서 원본의 손상 구간 프레임을 복구본의 같은 시각 프레임과
/// PSNR로 비교하여, 원본의 깨진 화면이 그대로 남아 있는지(잔존 손상)를 함께 판정한다.
/// </para>
/// </summary>
public sealed class RecoveryValidator : IRecoveryValidator
{
    /// <summary>
    /// 원본 손상 프레임과 복구본 프레임의 PSNR이 이 값 이상이면 "같은 화면"(손상 잔존)으로 본다(하한).
    /// 실제 임계값은 정상 구간 PSNR(재인코딩 손실 수준) - <see cref="CarryOverMarginDb"/>와 이 값 중 큰 값이다.
    /// 재인코딩(CRF 18~20)만 거친 화면은 보통 40dB 이상, 다른 화면으로 교체된 경우 30dB 안팎이다.
    /// </summary>
    public const double CarryOverPsnrThreshold = 35.0;

    /// <summary>정상 구간 PSNR에서 이 마진 이내면 "원본 화면을 재인코딩한 것"으로 본다.</summary>
    public const double CarryOverMarginDb = 6.0;

    /// <summary>정상 구간 PSNR이 이 값 미만이면 재인코딩 화질 저하로 경고한다.</summary>
    public const double HealthyPsnrWarning = 32.0;

    private const double PsnrCap = 60.0;

    private readonly IHealthAnalyzer _healthAnalyzer;
    private readonly IFFmpegService _ffmpeg;
    private readonly ILogger<RecoveryValidator> _logger;

    public RecoveryValidator(IHealthAnalyzer healthAnalyzer, IFFmpegService ffmpeg, ILogger<RecoveryValidator> logger)
    {
        _healthAnalyzer = healthAnalyzer;
        _ffmpeg = ffmpeg;
        _logger = logger;
    }

    public async Task<ValidationResult> ValidateAsync(
        RecoveryResult recovery,
        HealthReport before,
        CancellationToken cancellationToken = default)
    {
        if (!recovery.Succeeded || recovery.RecoveredPath is null)
        {
            return new ValidationResult
            {
                RecoveredPath = recovery.RecoveredPath ?? string.Empty,
                Before = before,
                Playable = false,
                FullyDecodable = false,
                Improved = false,
                ImprovementScore = 0,
                Summary = "복구 실패 — 검증 생략"
            };
        }

        var after = await _healthAnalyzer.AnalyzeAsync(recovery.RecoveredPath, cancellationToken).ConfigureAwait(false);

        var playable = after.Metadata is { ProbeFailed: false } && after.Metadata.PrimaryVideo is not null;
        var fullyDecodable = after.ErrorFrameCount == 0;
        var decodeImprovement = ComputeDecodeImprovement(before, after);

        var visual = await CompareVisuallyAsync(recovery, before, cancellationToken).ConfigureAwait(false);

        var improvement = visual is { Checked: > 0 }
            ? Math.Min(decodeImprovement, 1.0 - (double)visual.Residual / visual.Checked)
            : decodeImprovement;

        var diagnosis = BuildDiagnosis(before, after, visual, playable);

        var result = new ValidationResult
        {
            RecoveredPath = recovery.RecoveredPath,
            Before = before,
            After = after,
            Playable = playable,
            FullyDecodable = fullyDecodable,
            Improved = improvement > 0,
            ImprovementScore = improvement,
            VisualCheckPerformed = visual is not null,
            DamagedFramesChecked = visual?.Checked ?? 0,
            ResidualDamagedFrames = visual?.Residual ?? 0,
            HealthyFramePsnr = visual?.HealthyPsnr,
            Diagnosis = diagnosis,
            Summary = BuildSummary(before, after, visual, improvement)
        };

        _logger.LogInformation(
            "복구 검증: {Path} — 재생가능={Playable}, 전체디코딩={Decodable}, 손상잔존={Residual}/{Checked}, 개선={Score:P0}",
            recovery.RecoveredPath, playable, fullyDecodable, result.ResidualDamagedFrames,
            result.DamagedFramesChecked, improvement);

        return result;
    }

    /// <summary>원본 손상 구간 프레임과 복구본의 같은 시각 프레임을 PSNR로 비교한다.</summary>
    private async Task<VisualComparison?> CompareVisuallyAsync(
        RecoveryResult recovery, HealthReport before, CancellationToken cancellationToken)
    {
        if (before.DamagedRanges.Count == 0)
        {
            return null;
        }

        var similarities = await _ffmpeg
            .CompareFramesAsync(recovery.OriginalPath, recovery.RecoveredPath!, cancellationToken)
            .ConfigureAwait(false);

        if (similarities.Count == 0)
        {
            return null;
        }

        var fps = before.Metadata?.PrimaryVideo?.Fps ?? 0;
        if (fps <= 0)
        {
            fps = 30.0;
        }

        var tolerance = 0.5 / fps;

        // 원본에서 디코더가 출력하지 못한(누락) 프레임 시각은 비교할 원본 화면이 없으므로 제외한다.
        var missingTimes = before.FrameIntegrity?.Frames
            .Where(e => !e.Decoded)
            .Select(e => e.PtsSeconds)
            .ToArray() ?? Array.Empty<double>();

        var damagedPsnr = new List<double>();
        var healthy = new List<double>();

        foreach (var s in similarities)
        {
            var inDamaged = before.DamagedRanges.Any(r => r.Contains(s.PtsSeconds, tolerance));
            if (!inDamaged)
            {
                healthy.Add(Math.Min(s.Psnr, PsnrCap));
                continue;
            }

            if (missingTimes.Any(m => Math.Abs(m - s.PtsSeconds) < tolerance))
            {
                continue;
            }

            damagedPsnr.Add(s.Psnr);
        }

        double? healthyPsnr = healthy.Count > 0 ? healthy.Average() : null;
        var threshold = Math.Max(CarryOverPsnrThreshold, (healthyPsnr ?? 0) - CarryOverMarginDb);
        var residual = damagedPsnr.Count(p => p >= threshold);

        return new VisualComparison(damagedPsnr.Count, residual, healthyPsnr, threshold);
    }

    private static double ComputeDecodeImprovement(HealthReport before, HealthReport after)
    {
        var beforeErrors = before.ErrorFrameCount;
        var afterErrors = after.ErrorFrameCount;

        if (beforeErrors == 0)
        {
            // 원래 오류가 없었다면 오류가 늘지 않았을 때만 개선(유지)으로 본다.
            return afterErrors == 0 ? 1.0 : 0.0;
        }

        var reduced = Math.Max(0, beforeErrors - afterErrors);
        return Math.Clamp((double)reduced / beforeErrors, 0, 1);
    }

    private static IReadOnlyList<string> BuildDiagnosis(
        HealthReport before, HealthReport after, VisualComparison? visual, bool playable)
    {
        var notes = new List<string>();

        if (!playable)
        {
            notes.Add("복구본을 재생할 수 없음(비디오 스트림 없음/컨테이너 손상).");
        }

        if (after.ErrorFrameCount > 0)
        {
            notes.Add($"복구본에 손상 프레임 {after.ErrorFrameCount}개 잔존 — 스트림 복사(재먹싱)는 손상된 " +
                      "비트스트림을 그대로 옮긴다. 개선: 프레임 복구(손상 구간 교체 + 재인코딩) 적용.");
        }

        if (visual is { Residual: > 0 } v)
        {
            notes.Add($"디코드 오류와 무관하게 손상 구간 {v.Residual}/{v.Checked}프레임이 원본의 깨진 화면과 동일" +
                      $"(PSNR≥{v.Threshold:0.#}dB) — 디코더가 은닉한 화면이 그대로 재인코딩되었다. " +
                      "개선: 오류 프레임부터 다음 키프레임 직전까지(참조 전파 구간)를 정상 프레임으로 교체.");
        }
        else if (visual is { Checked: > 0 })
        {
            notes.Add("원본 손상 구간의 깨진 화면은 모두 교체됨. 해당 구간은 직전 정상 프레임 유지(정지 화면)로 " +
                      "표시된다. 추가 개선: Cross-Video 참조 프레임 삽입 또는 AI 프레임 보간(Phase 4/5).");
        }
        else if (visual is null && before.DamagedRanges.Count > 0)
        {
            notes.Add("원본/복구본 프레임 비교를 수행하지 못해 디코드 오류 기준으로만 판정함(화면 잔존 손상 미확인).");
        }

        if (before.MissingFrameCount > 0)
        {
            notes.Add($"원본 누락 프레임 {before.MissingFrameCount}개(디코더 미출력)는 시간 슬롯을 유지하도록 채워짐.");
        }

        if (visual?.HealthyPsnr is { } psnr && psnr < HealthyPsnrWarning)
        {
            notes.Add($"정상 구간 화질 저하(원본 대비 PSNR {psnr:0.0}dB) — 재인코딩 품질(CRF) 상향 필요.");
        }

        return notes;
    }

    private static string BuildSummary(
        HealthReport before, HealthReport after, VisualComparison? visual, double improvement)
    {
        var text = $"손상 프레임 {before.ErrorFrameCount} → {after.ErrorFrameCount} " +
                   $"(심각도 {before.Severity} → {after.Severity})";

        if (visual is { Checked: > 0 })
        {
            text += $", 화면 잔존 손상 {visual.Residual}/{visual.Checked}";
        }

        if (visual?.HealthyPsnr is { } psnr)
        {
            text += $", 정상구간 PSNR {psnr:0.0}dB";
        }

        return text + $", 개선 {improvement:P0}";
    }

    private sealed record VisualComparison(int Checked, int Residual, double? HealthyPsnr, double Threshold);
}
