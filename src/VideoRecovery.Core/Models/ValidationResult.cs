namespace VideoRecovery.Core.Models;

/// <summary>
/// 복구 결과 재분석(검증) 결과. 복구 전/후 분석 결과를 비교할 수 있게 한다.
/// </summary>
public sealed class ValidationResult
{
    /// <summary>검증 대상(복구 결과물) 경로.</summary>
    public required string RecoveredPath { get; init; }

    /// <summary>복구 전 건강 리포트.</summary>
    public HealthReport? Before { get; init; }

    /// <summary>복구 후 건강 리포트.</summary>
    public HealthReport? After { get; init; }

    /// <summary>정상 재생 가능 여부.</summary>
    public bool Playable { get; init; }

    /// <summary>전체 프레임 디코딩 성공 여부.</summary>
    public bool FullyDecodable { get; init; }

    /// <summary>복구가 개선으로 판정되었는지 여부.</summary>
    public bool Improved { get; init; }

    /// <summary>개선 점수(0.0 ~ 1.0, 복구 전 대비).</summary>
    public double ImprovementScore { get; init; }

    /// <summary>원본 대비 프레임 시각 비교(PSNR)가 수행되었는지 여부.</summary>
    public bool VisualCheckPerformed { get; init; }

    /// <summary>시각 비교 대상이 된 원본 손상 구간 프레임 수.</summary>
    public int DamagedFramesChecked { get; init; }

    /// <summary>
    /// 원본 손상 화면이 그대로 남아 있는 프레임 수(원본 손상 프레임과 PSNR이 임계값 이상).
    /// 0이 아니면 손상이 재인코딩되어 "복구된 것처럼 보이지만 화면은 그대로"인 상태다.
    /// </summary>
    public int ResidualDamagedFrames { get; init; }

    /// <summary>손상 외 정상 구간의 원본 대비 평균 PSNR(dB, 미측정 시 null). 재인코딩 화질 확인용.</summary>
    public double? HealthyFramePsnr { get; init; }

    /// <summary>손상 화면이 남지 않고 모든 프레임이 디코딩되는 완전 복구 상태인지 여부.</summary>
    public bool FullyRepaired => Playable && FullyDecodable && ResidualDamagedFrames == 0;

    /// <summary>개선되지 않았거나 부분 개선인 경우 원인/개선 방안 설명.</summary>
    public IReadOnlyList<string> Diagnosis { get; init; } = Array.Empty<string>();

    /// <summary>요약.</summary>
    public string Summary { get; init; } = string.Empty;
}
