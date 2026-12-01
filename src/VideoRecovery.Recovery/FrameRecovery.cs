using Microsoft.Extensions.Logging;
using VideoRecovery.Core.Abstractions.Infrastructure;
using VideoRecovery.Core.Abstractions.Recovery;
using VideoRecovery.Core.Enums;
using VideoRecovery.Core.Models;

namespace VideoRecovery.Recovery;

/// <summary>
/// Level 2 복구 — 손상 프레임 교체 및 타임스탬프 재정렬.
/// <para>
/// 디코더는 손상 매크로블록을 "은닉(concealment)"한 번진 화면을 정상 프레임처럼 출력하고,
/// P/B 프레임은 그 화면을 참조하므로 손상은 다음 키프레임까지 전파된다. 이 상태로 단순 재인코딩하면
/// 디코드 오류만 사라지고 깨진 화면은 그대로 굳는다. 따라서 분석 단계가 계산한 손상 구간
/// (오류 프레임 ~ 다음 키프레임 직전)의 프레임을 제거하고 직전 정상 프레임을 유지(freeze)하여
/// 같은 시간 슬롯을 채운다. 영상 길이와 오디오 동기는 유지된다.
/// </para>
/// 원본은 보존되고 결과는 작업 영역에 생성된다.
/// </summary>
public sealed class FrameRecovery : IFrameRecovery
{
    /// <summary>손상 구간이 이 비율을 넘으면 freeze로 채울 수 있는 정상 프레임이 부족하다고 본다.</summary>
    public const double MaxReplaceRatio = 0.9;

    private readonly IFFmpegService _ffmpeg;
    private readonly IWorkspaceManager _workspace;
    private readonly ILogger<FrameRecovery> _logger;

    public FrameRecovery(
        IFFmpegService ffmpeg, IWorkspaceManager workspace, ILogger<FrameRecovery> logger)
    {
        _ffmpeg = ffmpeg;
        _workspace = workspace;
        _logger = logger;
    }

    public RecoveryLevel Level => RecoveryLevel.FrameRecovery;

    public bool CanHandle(CorruptionType types)
        => (types & (CorruptionType.MissingFrame | CorruptionType.DecodeError
            | CorruptionType.CorruptedFrame | CorruptionType.DuplicateFrame
            | CorruptionType.FrameOrderError)) != 0;

    public async Task<RecoveryResult> RecoverAsync(
        string originalPath,
        string sessionPath,
        CorruptionReport corruption,
        ReferenceCandidate? reference,
        CancellationToken cancellationToken = default)
    {
        var log = new List<string>();
        var outputName = $"{Path.GetFileNameWithoutExtension(originalPath)}_frames_recovered.mp4";
        var outputPath = _workspace.GetArtifactPath(sessionPath, outputName);
        var ranges = corruption.DamagedRanges;

        log.Add($"프레임 복구 시작: {Path.GetFileName(originalPath)} → {outputName}");

        bool ok;
        double confidence;

        if (ranges.Count > 0 && corruption.Fps > 0)
        {
            var damagedFrames = ranges.Sum(r => r.FrameLength);
            var ratio = corruption.TotalFrames > 0 ? (double)damagedFrames / corruption.TotalFrames : 0.0;

            if (ratio >= MaxReplaceRatio)
            {
                log.Add($"손상 구간이 전체의 {ratio:P0}로 너무 커서 프레임 교체로 복구할 수 없습니다.");
                return Failure(originalPath, log,
                    "손상 프레임 비율이 너무 높음 — 참조 영상 기반(Cross-Video) 또는 AI 복구 필요");
            }

            foreach (var r in ranges)
            {
                log.Add($"손상 구간 교체: {r} — 오류 {r.ErrorFrames}, 누락 {r.MissingFrames}, " +
                        $"{(r.StartFrame == 0 ? "다음 정상 프레임" : "직전 정상 프레임")}으로 유지");
            }

            log.Add($"총 {damagedFrames}프레임({damagedFrames / corruption.Fps:0.00}초)을 정상 프레임 유지로 교체 후 재인코딩.");
            _logger.LogInformation(
                "Frame recovery(구간 교체): {Original} → {Output}, 구간 {Ranges}개, {Frames}프레임",
                originalPath, outputPath, ranges.Count, damagedFrames);

            ok = await _ffmpeg
                .ReencodeReplaceRangesAsync(originalPath, outputPath, ranges, corruption.Fps, cancellationToken)
                .ConfigureAwait(false);

            // 교체 프레임이 많을수록 원본 움직임 정보가 줄어 신뢰도를 낮춘다.
            confidence = Math.Clamp(0.85 - ratio, 0.3, 0.85);
        }
        else
        {
            // 손상 구간 정보가 없으면(무결성 스캔 불가) 기존 방식으로 폴백.
            log.Add("손상 구간 정보 없음 — 손상 패킷 제거 후 전체 재인코딩(은닉된 화면은 남을 수 있음).");
            _logger.LogInformation("Frame recovery(폴백): {Original} → {Output}", originalPath, outputPath);

            ok = await _ffmpeg
                .ReencodeDropCorruptAsync(originalPath, outputPath, cancellationToken)
                .ConfigureAwait(false);
            confidence = 0.5;
        }

        if (ok)
        {
            log.Add("재인코딩 성공.");
            return new RecoveryResult
            {
                OriginalPath = originalPath,
                RecoveredPath = outputPath,
                AppliedLevel = Level,
                Succeeded = true,
                Confidence = confidence,
                Log = log
            };
        }

        log.Add("재인코딩 실패.");
        return Failure(originalPath, log, "ffmpeg 재인코딩 실패(바이너리 미설치 또는 복구 불가)");
    }

    private RecoveryResult Failure(string originalPath, List<string> log, string error) => new()
    {
        OriginalPath = originalPath,
        AppliedLevel = Level,
        Succeeded = false,
        Confidence = 0,
        Log = log,
        Error = error
    };
}
