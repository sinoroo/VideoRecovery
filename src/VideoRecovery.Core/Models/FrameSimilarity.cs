namespace VideoRecovery.Core.Models;

/// <summary>
/// 두 영상의 동일 시각 프레임 간 유사도(PSNR). 복구 전/후 비교 검증에 사용한다.
/// </summary>
public sealed class FrameSimilarity
{
    /// <summary>비교 대상(후보) 영상의 프레임 인덱스.</summary>
    public long FrameIndex { get; init; }

    /// <summary>프레임 시각(초, 시작 기준 0).</summary>
    public double PtsSeconds { get; init; }

    /// <summary>평균 PSNR(dB). 완전히 동일하면 <see cref="double.PositiveInfinity"/>.</summary>
    public double Psnr { get; init; }
}
